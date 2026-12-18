using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;
using OrderPilot.Core.Models;
using OrderPilot.Core.Rag;

namespace OrderPilot.Api.Rag;

// SCOPED. Upload = extract + chunk + store + queue (fast); embedding happens in EmbeddingWorker.
// Search = embed the question + vector search.
public sealed class DocumentService(
    ITextExtractor extractor,                                   // TRANSIENT
    ITextChunker chunker,                                       // TRANSIENT
    IDocumentStore store,                                       // SCOPED
    IEmbeddingQueue queue,                                      // SINGLETON
    IEmbeddingGenerator<string, Embedding<float>> embedder,     // SINGLETON
    IMemoryCache cache) : IDocumentService                      // SINGLETON
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    private const int MaxChunks = 500;

    public async Task<DocumentInfo> UploadAsync(string fileName, Stream content, CancellationToken ct)
    {
        var name = Path.GetFileName(fileName ?? "").Trim();
        if (name.Length is 0 or > 200) throw new ArgumentException("File name is missing or too long.");
        if (!extractor.CanRead(name)) throw new ArgumentException("Only .pdf, .txt and .md files are supported.");

        // PDF parsing needs a seekable stream, so copy the upload into memory (max 10 MB).
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length > MaxFileBytes) throw new ArgumentException("File is larger than 10 MB.");
        buffer.Position = 0;

        IReadOnlyList<string> pages;
        try { pages = extractor.ExtractPages(buffer, name); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ArgumentException($"Could not read the file: {ex.Message}");
        }

        var chunks = chunker.Chunk(pages);
        if (chunks.Count == 0) throw new ArgumentException("No text found. Scanned PDFs (images) would need OCR.");
        if (chunks.Count > MaxChunks) throw new ArgumentException($"Document is too long ({chunks.Count} chunks, max {MaxChunks}).");

        var id = await store.AddDocumentAsync(name, pages.Count, chunks, ct);
        await queue.EnqueueAsync(id, ct);

        return new DocumentInfo(id, name, pages.Count, "Queued", chunks.Count, 0, DateTime.UtcNow);
    }

    public Task<IReadOnlyList<DocumentInfo>> ListAsync(CancellationToken ct) => store.ListAsync(ct);

    public async Task<IReadOnlyList<PolicyChunk>> SearchAsync(string question, int top, CancellationToken ct)
    {
        var q = (question ?? "").Trim();
        if (q.Length is < 3 or > 500) throw new ArgumentException("Question must be 3 to 500 characters.");
        if (top is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(top), top, "top must be between 1 and 10.");

        // Same question again within 30 minutes = no second embedding call (saves free-tier quota).
        var vector = await cache.GetOrCreateAsync($"embed:{q.ToLowerInvariant()}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30);
            var embedding = await embedder.GenerateAsync([q], cancellationToken: ct);
            return EmbeddingMath.FitTo(embedding[0].Vector.Span);
        });

        return await store.SearchAsync(vector!, top, ct);
    }

    public Task<bool> DeleteAsync(int documentId, CancellationToken ct) => store.DeleteAsync(documentId, ct);
}
