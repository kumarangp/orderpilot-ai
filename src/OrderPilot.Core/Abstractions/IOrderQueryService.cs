using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

// The "tools". Controllers call these today; on Day 3 the AI calls the very same methods.
// Each one validates its input, so bad values from a user OR from the model are rejected.
public interface IOrderQueryService
{
    Task<ToolResult<IReadOnlyList<CustomerSales>>> GetTopCustomersAsync(string? period, int top, CancellationToken ct);
    Task<ToolResult<IReadOnlyList<UnshippedOrder>>> GetUnshippedOrdersAsync(int olderThanDays, int top, CancellationToken ct);
    Task<IReadOnlyList<LowStockItem>> GetLowStockItemsAsync(int top, CancellationToken ct);
    Task<OrderDetails?> GetOrderDetailsAsync(int orderId, CancellationToken ct);
    Task<ToolResult<IReadOnlyList<SalesSummaryRow>>> GetSalesSummaryAsync(string? period, CancellationToken ct);
    Task<IReadOnlyList<CustomerLookup>> SearchCustomersAsync(string name, CancellationToken ct);

    /// <summary>"Today" for the sample data (latest order date). The AI is told this date.</summary>
    Task<DateOnly> GetBusinessTodayAsync(CancellationToken ct);
}

// Wraps a result with the period it covers, so the UI/AI can say "for 2016-Q1 (Jan 1 - Mar 31)".
public sealed record ToolResult<T>(T Data, DateRange Period);
