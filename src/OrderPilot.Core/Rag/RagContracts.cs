using OrderPilot.Core.Models;

namespace OrderPilot.Core.Rag;

// RAG = Retrieval-Augmented Generation:
//   1. INGEST : extract text -> split into chunks -> turn each chunk into an embedding (vector) -> store
//   2. RETRIEVE: turn the question into a vector -> find the closest chunks (vector search)
//   3. GENERATE: give those chunks to the model, which answers and cites them

/// <summary>Pulls plain text out of an uploaded file, one entry per page.</summary>
public interface ITextExtractor
{
    bool CanRead(string fileName);
    IReadOnlyList<string> ExtractPages(Stream file, string fileName);
}

/// <summary>Splits page text into overlapping chunks small enough to embed and to quote.</summary>
public interface ITextChunker
{
    IReadOnlyList<TextChunk> Chunk(IReadOnlyList<string> pages);
}

/// <summary>Storage for documents, chunks and their vectors (SQL Server 2025 VECTOR column).</summary>
public interface IDocumentStore
{
    Task<int> AddDocumentAsync(string fileName, int pageCount, IReadOnlyList<TextChunk> chunks, CancellationToken ct);
    Task<IReadOnlyList<DocumentInfo>> ListAsync(CancellationToken ct);
    Task<IReadOnlyList<PendingChunk>> GetChunksWithoutEmbeddingAsync(int documentId, CancellationToken ct);
    Task SaveEmbeddingAsync(long chunkId, float[] vector, CancellationToken ct);
    Task SetStatusAsync(int documentId, string status, CancellationToken ct);
    Task<IReadOnlyList<int>> GetUnfinishedDocumentIdsAsync(CancellationToken ct);
    Task<IReadOnlyList<PolicyChunk>> SearchAsync(float[] queryVector, int top, CancellationToken ct);
    Task<bool> DeleteAsync(int documentId, CancellationToken ct);
}

/// <summary>What controllers and the AI tool use.</summary>
public interface IDocumentService
{
    Task<DocumentInfo> UploadAsync(string fileName, Stream content, CancellationToken ct);
    Task<IReadOnlyList<DocumentInfo>> ListAsync(CancellationToken ct);
    Task<IReadOnlyList<PolicyChunk>> SearchAsync(string question, int top, CancellationToken ct);
    Task<bool> DeleteAsync(int documentId, CancellationToken ct);
}

/// <summary>Queue of documents waiting to be embedded (read by the background worker).</summary>
public interface IEmbeddingQueue
{
    ValueTask EnqueueAsync(int documentId, CancellationToken ct = default);
    IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct);
}
