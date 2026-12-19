using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Controllers;

// Day 6: Traditional way > Transactions (Sales orders) and Reports. Read-only.
[ApiController]
[Route("api/reports")]
[Produces("application/json")]
public sealed class ReportsController(IReportService reports) : ControllerBase
{
    /// <summary>Orders saved by OrderPilot, newest first. source = Manual, AI or empty for both.</summary>
    [HttpGet("orders")]
    public async Task<ActionResult<OrderRegister>> Orders(
        [FromQuery] string? source, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
        => Ok(await reports.GetOrdersAsync(source, from, to, ct));

    /// <summary>Order value per customer, highest first.</summary>
    [HttpGet("sales-by-customer")]
    public async Task<ActionResult<IReadOnlyList<CustomerSalesTotal>>> SalesByCustomer(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
        => Ok(await reports.GetSalesByCustomerAsync(from, to, ct));

    /// <summary>Average time and clicks per order, manual entry vs AI draft + confirm.</summary>
    [HttpGet("manual-vs-ai")]
    public async Task<ActionResult<IReadOnlyList<EntryEffort>>> ManualVsAi(CancellationToken ct)
        => Ok(await reports.GetManualVsAiAsync(ct));

    /// <summary>Items below their reorder level, with a suggested order quantity.</summary>
    [HttpGet("stock-reorder")]
    public async Task<ActionResult<IReadOnlyList<ReorderRow>>> StockReorder(CancellationToken ct)
        => Ok(await reports.GetStockReorderAsync(ct));
}
