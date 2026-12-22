using Microsoft.Extensions.Caching.Memory;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Mcp;

// SINGLETON. Remembers previewed orders for 15 minutes, keyed by a random token.
// create_order can only create an order that was previewed (and so shown to the user) first,
// and the token doubles as the idempotency key: a retry returns the same order instead of a duplicate.
public sealed class McpOrderPreviews(IMemoryCache cache)
{
    public const int MinutesValid = 15;

    public Guid Save(int customerId, string? customerPurchaseOrder, DateOnly? requiredDate, IReadOnlyList<OrderLineRequest> lines)
    {
        var token = Guid.NewGuid();
        var request = new CreateOrderRequest(token, customerId, customerPurchaseOrder, requiredDate, "AI", lines.ToList());
        cache.Set(Key(token), request, TimeSpan.FromMinutes(MinutesValid));
        return token;
    }

    public CreateOrderRequest? Find(Guid token) => cache.TryGetValue(Key(token), out CreateOrderRequest? request) ? request : null;

    // ---------- Day 8: previewed CHANGES to saved orders ----------

    public sealed record PendingChange(int OrderId, UpdateOrderRequest Request)
    {
        public UpdatedOrder? Applied { get; set; }        // set once applied, so a retry doesn't apply it twice
    }

    public Guid SaveChange(int orderId, UpdateOrderRequest request)
    {
        var token = Guid.NewGuid();
        cache.Set(ChangeKey(token), new PendingChange(orderId, request), TimeSpan.FromMinutes(MinutesValid));
        return token;
    }

    public PendingChange? FindChange(Guid token) => cache.TryGetValue(ChangeKey(token), out PendingChange? change) ? change : null;

    private static string Key(Guid token) => $"mcp-preview:{token:N}";
    private static string ChangeKey(Guid token) => $"mcp-change:{token:N}";
}
