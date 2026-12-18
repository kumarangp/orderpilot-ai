using Dapper;
using OrderPilot.Api.Infrastructure;
using OrderPilot.Core.Models;
using OrderPilot.Core.Rag;

namespace OrderPilot.Api.Rag;

// Stores documents, chunks and their embeddings in the OrderPilot database (app login).
//
// Why Dapper here when the order queries use EF Core?
// The VECTOR type and VECTOR_DISTANCE() are new SQL Server 2025 features. Hand-written SQL keeps
// them explicit and easy to read. This is the "provider-specific code" an ORM can't fully remove.
// SCOPED.
public sealed class DocumentStore(ISqlConnectionFactory db) : IDocumentStore
{
    public async Task<int> AddDocumentAsync(string fileName, int pageCount, IReadOnlyList<TextChunk> chunks, CancellationToken ct)
    {
        await using var conn = db.CreateApp();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);   // document + all chunks, or nothing

        var id = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT INTO ai.Documents (FileName, PageCount, Status)
            OUTPUT INSERTED.Id
            VALUES (@fileName, @pageCount, 'Queued');
            """, new { fileName, pageCount }, tx, cancellationToken: ct));

        // Dapper runs the INSERT once per item in the list.
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO ai.DocumentChunks (DocumentId, ChunkIndex, PageNumber, Content)
            VALUES (@DocumentId, @ChunkIndex, @PageNumber, @Content);
            """, chunks.Select(c => new { DocumentId = id, c.ChunkIndex, c.PageNumber, c.Content }), tx, cancellationToken: ct));

        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<IReadOnlyList<DocumentInfo>> ListAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT d.Id, d.FileName, d.PageCount, d.Status,
                   COUNT(c.Id)                                                    AS ChunkCount,
                   ISNULL(SUM(CASE WHEN c.Embedding IS NULL THEN 0 ELSE 1 END), 0) AS EmbeddedCount,
                   CAST(d.UploadedAtUtc AS datetime2)                             AS UploadedAtUtc
            FROM ai.Documents d
            LEFT JOIN ai.DocumentChunks c ON c.DocumentId = d.Id
            GROUP BY d.Id, d.FileName, d.PageCount, d.Status, d.UploadedAtUtc
            ORDER BY d.Id DESC;
            """;
        await using var conn = db.CreateApp();
        return (await conn.QueryAsync<DocumentInfo>(new CommandDefinition(sql, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<PendingChunk>> GetChunksWithoutEmbeddingAsync(int documentId, CancellationToken ct)
    {
        await using var conn = db.CreateApp();
        return (await conn.QueryAsync<PendingChunk>(new CommandDefinition("""
            SELECT Id AS ChunkId, Content
            FROM ai.DocumentChunks
            WHERE DocumentId = @documentId AND Embedding IS NULL
            ORDER BY ChunkIndex;
            """, new { documentId }, cancellationToken: ct))).AsList();
    }

    public async Task SaveEmbeddingAsync(long chunkId, float[] vector, CancellationToken ct)
    {
        // The vector travels as JSON text and SQL Server converts it: CAST('[...]' AS VECTOR(768)).
        await using var conn = db.CreateApp();
        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE ai.DocumentChunks
            SET Embedding = CAST(@vector AS VECTOR(768))
            WHERE Id = @chunkId;
            """, new { chunkId, vector = EmbeddingMath.ToJson(vector) }, cancellationToken: ct));
    }

    public async Task SetStatusAsync(int documentId, string status, CancellationToken ct)
    {
        await using var conn = db.CreateApp();
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE ai.Documents SET Status = @status WHERE Id = @documentId;",
            new { documentId, status }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<int>> GetUnfinishedDocumentIdsAsync(CancellationToken ct)
    {
        await using var conn = db.CreateApp();
        return (await conn.QueryAsync<int>(new CommandDefinition(
            "SELECT Id FROM ai.Documents WHERE Status IN ('Queued', 'Embedding') ORDER BY Id;",
            cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<PolicyChunk>> SearchAsync(float[] queryVector, int top, CancellationToken ct)
    {
        // Vector search: the chunks whose meaning is closest to the question (smallest cosine distance).
        // An exact search over a few hundred chunks is instant; millions of rows would use a vector index.
        const string sql = """
            DECLARE @q VECTOR(768) = CAST(@query AS VECTOR(768));
            SELECT TOP (@top)
                c.Id         AS ChunkId,
                c.DocumentId,
                d.FileName,
                c.PageNumber,
                c.ChunkIndex,
                c.Content,
                VECTOR_DISTANCE('cosine', c.Embedding, @q) AS Distance
            FROM ai.DocumentChunks c
            JOIN ai.Documents d ON d.Id = c.DocumentId
            WHERE c.Embedding IS NOT NULL
            ORDER BY Distance;
            """;
        await using var conn = db.CreateApp();
        return (await conn.QueryAsync<PolicyChunk>(new CommandDefinition(sql,
            new { top, query = EmbeddingMath.ToJson(queryVector) }, cancellationToken: ct))).AsList();
    }

    public async Task<bool> DeleteAsync(int documentId, CancellationToken ct)
    {
        await using var conn = db.CreateApp();
        var rows = await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM ai.Documents WHERE Id = @documentId;",   // chunks go too (ON DELETE CASCADE)
            new { documentId }, cancellationToken: ct));
        return rows > 0;
    }
}
