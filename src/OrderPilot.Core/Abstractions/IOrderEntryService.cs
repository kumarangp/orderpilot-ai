using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

// Order entry: used by the manual "Traditional way" screen AND by the Confirm button on an AI draft.
public interface IOrderEntryService
{
    Task<IReadOnlyList<StockItemLookup>> SearchStockItemsAsync(string name, CancellationToken ct);
    Task<CustomerCredit?> GetCustomerCreditAsync(int customerId, CancellationToken ct);
    Task<OrderCheck> CheckAsync(CheckOrderRequest request, CancellationToken ct);
    Task<CreatedOrder> CreateAsync(CreateOrderRequest request, CancellationToken ct);

    // Day 8: change a saved order (manual Edit screen, AI change drafts, MCP). Null = order not found.
    Task<EditableOrder?> GetOrderAsync(int orderId, CancellationToken ct);
    Task<OrderUpdatePreview?> PreviewUpdateAsync(int orderId, UpdateOrderRequest request, CancellationToken ct);
    /// <summary>For AI tools: "keep everything, but set these" (null = keep; line quantity 0 = remove).</summary>
    Task<OrderUpdatePreview?> PreviewChangeAsync(int orderId, string? customerPurchaseOrder, DateOnly? requiredDate,
        IReadOnlyList<OrderLineRequest>? lineChanges, CancellationToken ct);
    Task<UpdatedOrder?> UpdateAsync(int orderId, UpdateOrderRequest request, CancellationToken ct);
}
