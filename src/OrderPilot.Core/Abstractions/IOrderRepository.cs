using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

// Repository = the only place that knows SQL. Services ask for data in business terms.
// Implemented with Dapper in OrderPilot.Api/Data/OrderRepository.cs (read-only login).
public interface IOrderRepository
{
    Task<DateOnly> GetBusinessTodayAsync(CancellationToken ct);
    Task<IReadOnlyList<CustomerSales>> GetTopCustomersAsync(DateOnly from, DateOnly to, int top, CancellationToken ct);
    Task<IReadOnlyList<UnshippedOrder>> GetUnshippedOrdersAsync(DateOnly today, int olderThanDays, int top, CancellationToken ct);
    Task<IReadOnlyList<LowStockItem>> GetLowStockItemsAsync(int top, CancellationToken ct);
    Task<OrderDetails?> GetOrderDetailsAsync(int orderId, CancellationToken ct);
    Task<IReadOnlyList<SalesSummaryRow>> GetSalesSummaryAsync(DateOnly from, DateOnly to, CancellationToken ct);
    Task<IReadOnlyList<CustomerLookup>> SearchCustomersAsync(string name, int top, CancellationToken ct);
}
