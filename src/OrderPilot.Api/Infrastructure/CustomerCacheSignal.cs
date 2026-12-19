using Microsoft.Extensions.Primitives;

namespace OrderPilot.Api.Infrastructure;

// SINGLETON. Cache invalidation for customer searches.
// Each cached search is tied to Token; Invalidate() cancels it, so every cached search expires at once
// (IMemoryCache can't remove "all keys starting with customers:"). Called after a customer is saved or deleted,
// so a new customer shows up in the order screen and the AI's search_customers tool immediately.
public sealed class CustomerCacheSignal
{
    private readonly Lock _gate = new();
    private CancellationTokenSource _source = new();

    public IChangeToken Token
    {
        get { lock (_gate) return new CancellationChangeToken(_source.Token); }
    }

    public void Invalidate()
    {
        CancellationTokenSource old;
        lock (_gate)
        {
            old = _source;
            _source = new CancellationTokenSource();
        }
        old.Cancel();     // expires every cache entry that holds the old token
        old.Dispose();
    }
}
