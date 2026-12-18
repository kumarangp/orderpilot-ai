namespace OrderPilot.Core.Models;

// A document as shown on the Documents page.
public sealed record DocumentInfo(
    int Id,
    string FileName,
    int? PageCount,
    string Status,            // Queued / Embedding / Indexed / Failed
    int ChunkCount,
    int EmbeddedCount,
    DateTime UploadedAtUtc);

// One piece of text extracted from a document page, before it is stored.
public sealed record TextChunk(int PageNumber, int ChunkIndex, string Content);

// One search hit: the chunk text plus where it came from and how close it is to the question.
// Distance is cosine distance: 0 = same meaning, 1 = unrelated, 2 = opposite.
public sealed record PolicyChunk(
    long ChunkId,
    int DocumentId,
    string FileName,
    int? PageNumber,
    int ChunkIndex,
    string Content,
    double Distance)
{
    /// <summary>How the AI cites it, e.g. "Returns Policy.pdf p.2".</summary>
    public string Citation => PageNumber is { } p ? $"{FileName} p.{p}" : FileName;
}

// A chunk that still needs an embedding (used by the background worker).
public sealed record PendingChunk(long ChunkId, string Content);
