using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Controllers;

// REST endpoints for the order tools. Thin on purpose: validation and logic live in the service,
// so the AI (Day 3) and these endpoints share exactly the same rules.
[ApiController]
[Route("api/orders")]
[Produces("application/json")]
public sealed class OrdersController(IOrderQueryService orders) : ControllerBase
{
    /// <summary>Top customers by invoiced sales for a period (e.g. last-quarter, 2016-Q1, ytd).</summary>
    [HttpGet("top-customers")]
    public async Task<ActionResult<ToolResult<IReadOnlyList<CustomerSales>>>> TopCustomers(
        [FromQuery] string period = "last-quarter", [FromQuery] int top = 5, CancellationToken ct = default)
        => Ok(await orders.GetTopCustomersAsync(period, top, ct));

    /// <summary>Orders that have not been invoiced yet, oldest first.</summary>
    [HttpGet("unshipped")]
    public async Task<ActionResult<ToolResult<IReadOnlyList<UnshippedOrder>>>> Unshipped(
        [FromQuery] int olderThanDays = 0, [FromQuery] int top = 20, CancellationToken ct = default)
        => Ok(await orders.GetUnshippedOrdersAsync(olderThanDays, top, ct));

    /// <summary>Monthly invoiced sales for a period (default: year to date).</summary>
    [HttpGet("sales-summary")]
    public async Task<ActionResult<ToolResult<IReadOnlyList<SalesSummaryRow>>>> SalesSummary(
        [FromQuery] string period = "ytd", CancellationToken ct = default)
        => Ok(await orders.GetSalesSummaryAsync(period, ct));

    /// <summary>One order with its lines.</summary>
    [HttpGet("{orderId:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetails>> Details(int orderId, CancellationToken ct)
    {
        var order = await orders.GetOrderDetailsAsync(orderId, ct);
        return order is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Order not found", detail: $"Order {orderId} does not exist.")
            : Ok(order);
    }
}

[ApiController]
[Route("api/stock")]
[Produces("application/json")]
public sealed class StockController(IOrderQueryService orders) : ControllerBase
{
    /// <summary>Stock items closest to (or below) their reorder level.</summary>
    [HttpGet("low")]
    public async Task<ActionResult<IReadOnlyList<LowStockItem>>> Low([FromQuery] int top = 10, CancellationToken ct = default)
        => Ok(await orders.GetLowStockItemsAsync(top, ct));
}

[ApiController]
[Route("api/customers")]
[Produces("application/json")]
public sealed class CustomersController(IOrderQueryService orders) : ControllerBase
{
    /// <summary>Find customers by part of their name (cached for 10 minutes).</summary>
    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<CustomerLookup>>> Search([FromQuery] string name, CancellationToken ct)
        => Ok(await orders.SearchCustomersAsync(name, ct));
}
