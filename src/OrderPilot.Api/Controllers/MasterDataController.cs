using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Controllers;

// Day 6: Master data (Traditional way > Master). Standard REST shape:
//   GET list (search + filter + paging), GET one, POST create (201), PUT update (204),
//   GET delete-check (explain before confirming), DELETE (204, or 409 when the record is in use).
[ApiController]
[Route("api/master")]
[Produces("application/json")]
public sealed class MasterDataController(IMasterDataService master) : ControllerBase
{
    /// <summary>Dropdown values for the customer and item forms.</summary>
    [HttpGet("lookups")]
    public async Task<ActionResult<MasterLookups>> Lookups(CancellationToken ct) => Ok(await master.GetLookupsAsync(ct));

    /// <summary>Cities whose name starts with the text, e.g. "Lisco" -> "Lisco, NE".</summary>
    [HttpGet("cities")]
    public async Task<ActionResult<IReadOnlyList<CityLookup>>> Cities([FromQuery] string name, CancellationToken ct)
        => Ok(await master.SearchCitiesAsync(name, ct));

    // ---------- Customers ----------

    [HttpGet("customers")]
    public async Task<ActionResult<PagedResult<CustomerListRow>>> Customers(
        [FromQuery] string? search, [FromQuery] int? categoryId, [FromQuery] int page = 1, CancellationToken ct = default)
        => Ok(await master.ListCustomersAsync(search, categoryId, page, ct));

    [HttpGet("customers/{id:int}")]
    public async Task<ActionResult<CustomerDetails>> GetCustomer(int id, CancellationToken ct)
        => await master.GetCustomerAsync(id, ct) is { } c ? Ok(c) : NotFoundProblem("Customer", id);

    [HttpPost("customers")]
    public async Task<ActionResult> CreateCustomer([FromBody] CustomerUpsert request, CancellationToken ct)
    {
        var id = await master.CreateCustomerAsync(request, ct);
        return CreatedAtAction(nameof(GetCustomer), new { id }, new { id });
    }

    [HttpPut("customers/{id:int}")]
    public async Task<ActionResult> UpdateCustomer(int id, [FromBody] CustomerUpsert request, CancellationToken ct)
        => await master.UpdateCustomerAsync(id, request, ct) ? NoContent() : NotFoundProblem("Customer", id);

    [HttpGet("customers/{id:int}/delete-check")]
    public async Task<ActionResult<DeleteCheck>> CustomerDeleteCheck(int id, CancellationToken ct)
        => await master.CheckCustomerDeleteAsync(id, ct) is { } check ? Ok(check) : NotFoundProblem("Customer", id);

    [HttpDelete("customers/{id:int}")]
    public async Task<ActionResult> DeleteCustomer(int id, CancellationToken ct)
        => await master.DeleteCustomerAsync(id, ct) ? NoContent() : NotFoundProblem("Customer", id);

    // ---------- Stock items ----------

    [HttpGet("items")]
    public async Task<ActionResult<PagedResult<StockItemListRow>>> Items(
        [FromQuery] string? search, [FromQuery] int? supplierId, [FromQuery] int page = 1, CancellationToken ct = default)
        => Ok(await master.ListStockItemsAsync(search, supplierId, page, ct));

    [HttpGet("items/{id:int}")]
    public async Task<ActionResult<StockItemDetails>> GetItem(int id, CancellationToken ct)
        => await master.GetStockItemAsync(id, ct) is { } s ? Ok(s) : NotFoundProblem("Stock item", id);

    [HttpPost("items")]
    public async Task<ActionResult> CreateItem([FromBody] StockItemUpsert request, CancellationToken ct)
    {
        var id = await master.CreateStockItemAsync(request, ct);
        return CreatedAtAction(nameof(GetItem), new { id }, new { id });
    }

    [HttpPut("items/{id:int}")]
    public async Task<ActionResult> UpdateItem(int id, [FromBody] StockItemUpsert request, CancellationToken ct)
        => await master.UpdateStockItemAsync(id, request, ct) ? NoContent() : NotFoundProblem("Stock item", id);

    [HttpGet("items/{id:int}/delete-check")]
    public async Task<ActionResult<DeleteCheck>> ItemDeleteCheck(int id, CancellationToken ct)
        => await master.CheckStockItemDeleteAsync(id, ct) is { } check ? Ok(check) : NotFoundProblem("Stock item", id);

    [HttpDelete("items/{id:int}")]
    public async Task<ActionResult> DeleteItem(int id, CancellationToken ct)
        => await master.DeleteStockItemAsync(id, ct) ? NoContent() : NotFoundProblem("Stock item", id);

    private ActionResult NotFoundProblem(string what, int id) =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: $"{what} not found", detail: $"{what} {id} does not exist.");
}
