using Microsoft.Extensions.AI;
using OrderPilot.Core.Rag;

namespace OrderPilot.Api.Rag;

// BackgroundService (a hosted service, registered as a SINGLETON for the app's lifetime).
// It turns the chunks of each queued document into embeddings and stores them.
//
// Interview point: a Singleton can't take Scoped services (DocumentStore) in its constructor,
// that would be a captive dependency. So it asks IServiceScopeFactory for a fresh scope per document.
public sealed class EmbeddingWorker(
    IEmbeddingQueue queue,
    IServiceScopeFactory scopes,
    IEmbeddingGenerator<string, Embedding<float>> embedder,
    ILogger<EmbeddingWorker> logger) : BackgroundService
{
    private const int BatchSize = 16;                                     // chunks per embedding request
    private static readonly TimeSpan PauseBetweenBatches = TimeSpan.FromMilliseconds(500);   // gentle on the free tier

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeueUnfinishedAsync(stoppingToken);

        await foreach (var documentId in queue.ReadAllAsync(stoppingToken))
        {
            await ProcessAsync(documentId, stoppingToken);
        }
    }

    // After a restart, finish documents that were still waiting.
    private async Task RequeueUnfinishedAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            foreach (var id in await store.GetUnfinishedDocumentIdsAsync(ct))
                await queue.EnqueueAsync(id, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // e.g. database not reachable yet: log and carry on; new uploads still work.
            logger.LogWarning(ex, "Could not re-queue unfinished documents at startup");
        }
    }

    private async Task ProcessAsync(int documentId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();

        try
        {
            await store.SetStatusAsync(documentId, "Embedding", ct);
            var pending = await store.GetChunksWithoutEmbeddingAsync(documentId, ct);
            logger.LogInformation("Embedding document {DocumentId}: {Count} chunks", documentId, pending.Count);

            foreach (var batch in pending.Chunk(BatchSize))
            {
                var embeddings = await embedder.GenerateAsync(batch.Select(c => c.Content), cancellationToken: ct);
                for (var i = 0; i < batch.Length; i++)
                {
                    var vector = EmbeddingMath.FitTo(embeddings[i].Vector.Span);
                    await store.SaveEmbeddingAsync(batch[i].ChunkId, vector, ct);
                }
                await Task.Delay(PauseBetweenBatches, ct);
            }

            await store.SetStatusAsync(documentId, "Indexed", ct);
            logger.LogInformation("Document {DocumentId} indexed", documentId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // App shutting down: the document stays "Embedding" and is re-queued on next start.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Embedding failed for document {DocumentId}", documentId);
            await store.SetStatusAsync(documentId, "Failed", CancellationToken.None);
        }
    }
}
