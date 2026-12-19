using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPilot.Api.Data.App;
using OrderPilot.Api.Data.Wwi;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;
using OrderPilot.Core.Orders;

namespace OrderPilot.Api.Services;

// SCOPED. Reads customers, prices and stock from WideWorldImporters (read-only context) and writes
// new orders to the app's own database (app.SalesOrders) through the separate app login.
public sealed class OrderEntryService(
    WwiDbContext wwi,
    OrderPilotDbContext app,
    ILogger<OrderEntryService> logger) : IOrderEntryService
{
    public async Task<IReadOnlyList<StockItemLookup>> SearchStockItemsAsync(string name, CancellationToken ct)
    {
        var term = (name ?? "").Trim();
        if (term.Length is < 2 or > 50) throw new ArgumentException("Search text must be 2 to 50 characters.");

        return await wwi.StockItems
            .Where(s => s.StockItemName.Contains(term))
            .OrderBy(s => s.StockItemName)
            .Take(20)
            .Select(s => new StockItemLookup(s.StockItemID, s.StockItemName, s.UnitPrice,
                s.Holding != null ? s.Holding.QuantityOnHand : 0))
            .ToListAsync(ct);
    }

    public async Task<CustomerCredit?> GetCustomerCreditAsync(int customerId, CancellationToken ct)
    {
        var customer = await wwi.Customers
            .Where(c => c.CustomerID == customerId)
            .Select(c => new { c.CustomerID, c.CustomerName, c.CreditLimit, c.IsOnCreditHold, c.PaymentDays })
            .FirstOrDefaultAsync(ct);
        if (customer is null) return null;

        // Money still owed on unpaid invoices (customer ledger).
        var outstanding = await wwi.CustomerTransactions
            .Where(t => t.CustomerID == customerId)
            .SumAsync(t => t.OutstandingBalance, ct);

        return new CustomerCredit(customer.CustomerID, customer.CustomerName, customer.CreditLimit, outstanding,
            customer.IsOnCreditHold, customer.PaymentDays);
    }

    public async Task<OrderCheck> CheckAsync(CheckOrderRequest request, CancellationToken ct)
    {
        var customer = await GetCustomerCreditAsync(request.CustomerId, ct)
            ?? throw new ArgumentException($"Customer {request.CustomerId} does not exist.");

        var lines = request.Lines ?? [];
        var ids = lines.Select(l => l.StockItemId).Distinct().ToList();
        var items = await wwi.StockItems
            .Where(s => ids.Contains(s.StockItemID))
            .Select(s => new StockItemLookup(s.StockItemID, s.StockItemName, s.UnitPrice,
                s.Holding != null ? s.Holding.QuantityOnHand : 0))
            .ToDictionaryAsync(i => i.StockItemId, ct);

        return OrderCheckCalculator.Build(customer, lines, items);
    }

    public async Task<CreatedOrder> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        if (request.IdempotencyKey == Guid.Empty) throw new ArgumentException("IdempotencyKey is required.");
        if (request.Source is not ("Manual" or "AI")) throw new ArgumentException("Source must be 'Manual' or 'AI'.");
        if (request.CustomerPurchaseOrder is { Length: > 50 }) throw new ArgumentException("Customer PO is limited to 50 characters.");
        if (request.EntrySeconds is < 0 or > 86_400) throw new ArgumentException("EntrySeconds must be between 0 and 86400.");
        if (request.EntryClicks is < 0 or > 100_000) throw new ArgumentException("EntryClicks must be between 0 and 100000.");

        var check = await CheckAsync(new CheckOrderRequest(request.CustomerId, request.Lines), ct);

        // 1st idempotency guard: this key was already used -> return that order, create nothing.
        var existingId = await FindByKeyAsync(request.IdempotencyKey, ct);
        if (existingId is not null) return new CreatedOrder(existingId.Value, true, check);

        if (!check.CanSave) throw new ArgumentException(check.BlockReason);

        var order = new SalesOrder
        {
            IdempotencyKey = request.IdempotencyKey,
            CustomerId = request.CustomerId,
            CustomerPO = string.IsNullOrWhiteSpace(request.CustomerPurchaseOrder) ? null : request.CustomerPurchaseOrder.Trim(),
            RequiredDate = request.RequiredDate,
            Source = request.Source,
            EntrySeconds = request.EntrySeconds,
            EntryClicks = request.EntryClicks,
            Lines = check.Lines.Select(l => new SalesOrderLine
            {
                StockItemId = l.StockItemId,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,          // price from the database, never from the client
            }).ToList(),
        };

        app.SalesOrders.Add(order);
        try
        {
            await app.SaveChangesAsync(ct);   // header + lines in ONE transaction
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            // 2nd guard: two identical requests arrived at the same moment. The UNIQUE index let
            // only one through; return that one.
            app.ChangeTracker.Clear();
            var winner = await FindByKeyAsync(request.IdempotencyKey, ct)
                ?? throw new InvalidOperationException("Duplicate key reported but no order found.");
            return new CreatedOrder(winner, true, check);
        }

        logger.LogInformation("Order {OrderId} created ({Source}) for customer {CustomerId}, total {Total}",
            order.Id, order.Source, order.CustomerId, check.Total);
        return new CreatedOrder(order.Id, false, check);
    }

    private async Task<int?> FindByKeyAsync(Guid key, CancellationToken ct) =>
        await app.SalesOrders.AsNoTracking()
            .Where(o => o.IdempotencyKey == key)
            .Select(o => (int?)o.Id)
            .FirstOrDefaultAsync(ct);

    // 2627 = unique constraint, 2601 = unique index
    private static bool IsDuplicateKey(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2627 or 2601 };
}
