using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

// Order entry: used by the manual "Traditional way" screen AND by the Confirm button on an AI draft.
public interface IOrderEntryService
{
    Task<IReadOnlyList<StockItemLookup>> SearchStockItemsAsync(string name, CancellationToken ct);
    Task<CustomerCredit?> GetCustomerCreditAsync(int customerId, CancellationToken ct);
    Task<OrderCheck> CheckAsync(CheckOrderRequest request, CancellationToken ct);
    Task<CreatedOrder> CreateAsync(CreateOrderRequest request, CancellationToken ct);
}
