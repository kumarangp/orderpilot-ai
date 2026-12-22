using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPilot.Api.Data.App;
using OrderPilot.Api.Data.Wwi;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Errors;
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

    // ======================= Day 8: changing a saved order =======================

    public async Task<EditableOrder?> GetOrderAsync(int orderId, CancellationToken ct)
    {
        var order = await app.SalesOrders.AsNoTracking().Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null) return null;

        // Names live in WideWorldImporters, the order in OrderPilot: two small queries, joined by ID.
        var itemIds = order.Lines.Select(l => l.StockItemId).Distinct().ToList();
        var names = await wwi.StockItems.Where(s => itemIds.Contains(s.StockItemID))
            .ToDictionaryAsync(s => s.StockItemID, s => s.StockItemName, ct);
        var customer = await wwi.Customers.Where(c => c.CustomerID == order.CustomerId)
            .Select(c => c.CustomerName).FirstOrDefaultAsync(ct) ?? $"Customer {order.CustomerId}";

        var lines = order.Lines.OrderBy(l => l.Id).Select(l => new SalesOrderLineView(
            l.StockItemId, names.GetValueOrDefault(l.StockItemId, $"Item {l.StockItemId}"),
            l.Quantity, l.UnitPrice, Math.Round(l.Quantity * l.UnitPrice, 2))).ToList();

        return new EditableOrder(order.Id, order.CustomerId, customer, order.CustomerPO, order.RequiredDate, order.Source,
            Convert.ToBase64String(order.RowVersion), order.CreatedAtUtc, order.ModifiedAtUtc, lines, lines.Sum(l => l.LineTotal));
    }

    public async Task<OrderUpdatePreview?> PreviewUpdateAsync(int orderId, UpdateOrderRequest request, CancellationToken ct)
    {
        var current = await GetOrderAsync(orderId, ct);
        return current is null ? null : await PreviewAsync(current, request, ct);
    }

    public async Task<OrderUpdatePreview?> PreviewChangeAsync(int orderId, string? customerPurchaseOrder, DateOnly? requiredDate,
        IReadOnlyList<OrderLineRequest>? lineChanges, CancellationToken ct)
    {
        var current = await GetOrderAsync(orderId, ct);
        if (current is null) return null;

        // "Keep everything, except what was mentioned."
        var lines = OrderChanges.Merge(current.Lines.Select(l => new OrderLineRequest(l.StockItemId, l.Quantity)).ToList(), lineChanges);
        var request = new UpdateOrderRequest(current.RowVersion,
            customerPurchaseOrder ?? current.CustomerPurchaseOrder,
            requiredDate ?? current.RequiredDate,
            lines);
        return await PreviewAsync(current, request, ct);
    }

    public async Task<UpdatedOrder?> UpdateAsync(int orderId, UpdateOrderRequest request, CancellationToken ct)
    {
        var current = await GetOrderAsync(orderId, ct);
        if (current is null) return null;

        var preview = await PreviewAsync(current, request, ct);
        if (!preview.CanSave) throw new ArgumentException(preview.BlockReason ?? "This change can't be saved.");

        byte[] seenVersion;
        try { seenVersion = Convert.FromBase64String(request.RowVersion ?? ""); }
        catch (FormatException) { throw new ArgumentException("RowVersion is not valid. Reload the order."); }

        var order = await app.SalesOrders.Include(o => o.Lines).FirstAsync(o => o.Id == orderId, ct);

        // OPTIMISTIC CONCURRENCY: EF adds "WHERE RowVersion = <the version the user saw>" to the UPDATE.
        // If someone saved the order in between, no row matches and EF throws instead of overwriting.
        app.Entry(order).Property(o => o.RowVersion).OriginalValue = seenVersion;

        order.CustomerPO = preview.Request.CustomerPurchaseOrder;
        order.RequiredDate = preview.Request.RequiredDate;
        order.ModifiedAtUtc = DateTime.UtcNow;

        // Lines are only touched when they changed. Changed lines are re-priced at today's prices,
        // like a new order; a PO or date change keeps the original prices.
        if (preview.Changes.Any(c => c.Change != "unchanged"))
        {
            order.Lines.Clear();                                 // removed from the order = deleted (required relationship)
            foreach (var l in preview.Check.Lines)
                order.Lines.Add(new SalesOrderLine { StockItemId = l.StockItemId, Quantity = l.Quantity, UnitPrice = l.UnitPrice });
        }

        try
        {
            await app.SaveChangesAsync(ct);                      // header + lines in ONE transaction
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException($"Order {orderId} was changed by someone else after you opened it. Reload it and make your change again.");
        }

        var total = order.Lines.Sum(l => Math.Round(l.Quantity * l.UnitPrice, 2));
        logger.LogInformation("Order {OrderId} updated: {Changes}", orderId,
            string.Join(", ", preview.Changes.Where(c => c.Change != "unchanged").Select(c => $"{c.Change} {c.StockItemId}")));
        return new UpdatedOrder(order.Id, total, Convert.ToBase64String(order.RowVersion));
    }

    private async Task<OrderUpdatePreview> PreviewAsync(EditableOrder current, UpdateOrderRequest request, CancellationToken ct)
    {
        var po = string.IsNullOrWhiteSpace(request.CustomerPurchaseOrder) ? null : request.CustomerPurchaseOrder.Trim();
        if (po is { Length: > 50 }) throw new ArgumentException("Customer PO is limited to 50 characters.");

        var check = await CheckAsync(new CheckOrderRequest(current.CustomerId, request.Lines ?? []), ct);
        var changes = OrderChanges.Compare(current.Lines.Select(l => (l.StockItemId, l.StockItemName, l.Quantity)).ToList(), check.Lines);
        var linesChanged = changes.Any(c => c.Change != "unchanged");
        var headerChanged = po != current.CustomerPurchaseOrder || request.RequiredDate != current.RequiredDate;
        var (canSave, reason) = OrderChanges.Decide(check, linesChanged, headerChanged);

        // A line that failed validation (unknown item, bad quantity) never reaches check.Lines,
        // so it would look "removed": block it with the real reason instead.
        if (linesChanged && check.BlockReason is not null) (canSave, reason) = (false, check.BlockReason);

        return new OrderUpdatePreview(current.OrderId, current.CustomerName,
            request with { CustomerPurchaseOrder = po, RowVersion = string.IsNullOrEmpty(request.RowVersion) ? current.RowVersion : request.RowVersion },
            current.CustomerPurchaseOrder, current.RequiredDate, current.Total, changes,
            linesChanged || headerChanged, check, canSave, reason);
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
