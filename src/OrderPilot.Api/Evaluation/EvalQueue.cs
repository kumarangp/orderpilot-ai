using System.Threading.Channels;

namespace OrderPilot.Api.Evaluation;

// SINGLETON. Hands run IDs from the API request to the background worker (same pattern as the embedding queue).
public sealed class EvalQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(int runId, CancellationToken ct) => _channel.Writer.WriteAsync(runId, ct);
    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
