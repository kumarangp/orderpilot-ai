using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

// Read-only reports over orders saved by OrderPilot (app.SalesOrders) and WideWorldImporters stock.
public interface IReportService
{
    Task<OrderRegister> GetOrdersAsync(string? source, DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<IReadOnlyList<CustomerSalesTotal>> GetSalesByCustomerAsync(DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<IReadOnlyList<EntryEffort>> GetManualVsAiAsync(CancellationToken ct);
    Task<IReadOnlyList<ReorderRow>> GetStockReorderAsync(CancellationToken ct);
}
