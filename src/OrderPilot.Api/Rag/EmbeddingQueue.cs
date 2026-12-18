using System.Threading.Channels;
using OrderPilot.Core.Rag;

namespace OrderPilot.Api.Rag;

// SINGLETON in-memory queue between the upload request (producer) and EmbeddingWorker (consumer).
// The upload returns at once; embedding happens in the background.
// If the app restarts, unfinished documents are re-queued from the database at startup.
public sealed class EmbeddingQueue : IEmbeddingQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(int documentId, CancellationToken ct = default) => _channel.Writer.WriteAsync(documentId, ct);

    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
