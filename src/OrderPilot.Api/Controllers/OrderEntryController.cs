using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Controllers;

// Endpoints for entering orders: the manual "Traditional way" screen and the AI draft's Confirm button.
[ApiController]
[Route("api/entry")]
[Produces("application/json")]
public sealed class OrderEntryController(IOrderEntryService entry) : ControllerBase
{
    /// <summary>Find stock items by part of their name, with price and quantity on hand.</summary>
    [HttpGet("stock-items")]
    public async Task<ActionResult<IReadOnlyList<StockItemLookup>>> StockItems([FromQuery] string name, CancellationToken ct)
        => Ok(await entry.SearchStockItemsAsync(name, ct));

    /// <summary>Credit limit, outstanding balance and available credit for one customer.</summary>
    [HttpGet("customers/{customerId:int}/credit")]
    public async Task<ActionResult<CustomerCredit>> Credit(int customerId, CancellationToken ct)
        => await entry.GetCustomerCreditAsync(customerId, ct) is { } credit
            ? Ok(credit)
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "Customer not found");

    /// <summary>Validate an order without saving it: prices, totals, stock warnings, credit check.</summary>
    [HttpPost("check")]
    public async Task<ActionResult<OrderCheck>> Check([FromBody] CheckOrderRequest request, CancellationToken ct)
        => Ok(await entry.CheckAsync(request, ct));

    /// <summary>Create the order. Idempotent: the same IdempotencyKey always returns the same order.</summary>
    [HttpPost("orders")]
    public async Task<ActionResult<CreatedOrder>> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        var created = await entry.CreateAsync(request, ct);
        // 201 Created for a new order; 200 OK when the key was already used (nothing new created).
        return created.AlreadyExisted ? Ok(created) : StatusCode(StatusCodes.Status201Created, created);
    }
}
