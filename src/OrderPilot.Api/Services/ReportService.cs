using Microsoft.EntityFrameworkCore;
using OrderPilot.Api.Data.App;
using OrderPilot.Api.Data.Wwi;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.MasterData;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Services;

// SCOPED, read-only. Orders live in the OrderPilot database; customer and item NAMES live in
// WideWorldImporters. A SQL join across two databases would tie the app to one server, so we
// query each database separately and join the results in memory by ID (a small "application join").
public sealed class ReportService(OrderPilotDbContext app, WwiDbContext wwi) : IReportService
{
    public const int MaxOrders = 500;

    public async Task<OrderRegister> GetOrdersAsync(string? source, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var src = NormalizeSource(source);
        var orders = await Filter(app.SalesOrders.AsNoTracking(), from, to)
            .Where(o => src == null || o.Source == src)
            .OrderByDescending(o => o.Id)
            .Take(MaxOrders)
            .Include(o => o.Lines)
            .ToListAsync(ct);

        var customerIds = orders.Select(o => o.CustomerId).Distinct().ToList();
        var itemIds = orders.SelectMany(o => o.Lines).Select(l => l.StockItemId).Distinct().ToList();
        var customers = await wwi.Customers.Where(c => customerIds.Contains(c.CustomerID))
            .ToDictionaryAsync(c => c.CustomerID, c => c.CustomerName, ct);
        var items = await wwi.StockItems.Where(s => itemIds.Contains(s.StockItemID))
            .ToDictionaryAsync(s => s.StockItemID, s => s.StockItemName, ct);

        var views = orders.Select(o =>
        {
            var lines = o.Lines.OrderBy(l => l.Id).Select(l => new SalesOrderLineView(
                l.StockItemId,
                items.GetValueOrDefault(l.StockItemId, $"Item {l.StockItemId}"),
                l.Quantity,
                l.UnitPrice,
                Math.Round(l.Quantity * l.UnitPrice, 2))).ToList();
            return new SalesOrderView(o.Id, o.CreatedAtUtc, o.CustomerId,
                customers.GetValueOrDefault(o.CustomerId, $"Customer {o.CustomerId}"),
                o.CustomerPO, o.RequiredDate, o.Source, o.EntrySeconds, o.EntryClicks,
                lines.Sum(l => l.LineTotal), lines, o.ModifiedAtUtc);
        }).ToList();

        return new OrderRegister(views, views.Count, views.Sum(v => v.Total));
    }

    public async Task<IReadOnlyList<CustomerSalesTotal>> GetSalesByCustomerAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        // GROUP BY runs in SQL; only one row per customer comes back.
        var totals = await Filter(app.SalesOrders.AsNoTracking(), from, to)
            .SelectMany(o => o.Lines, (o, l) => new { o.CustomerId, OrderId = o.Id, Amount = l.Quantity * l.UnitPrice })
            .GroupBy(x => x.CustomerId)
            .Select(g => new { CustomerId = g.Key, Orders = g.Select(x => x.OrderId).Distinct().Count(), Total = g.Sum(x => x.Amount) })
            .OrderByDescending(x => x.Total)
            .Take(50)
            .ToListAsync(ct);

        var ids = totals.Select(t => t.CustomerId).ToList();
        var names = await wwi.Customers.Where(c => ids.Contains(c.CustomerID))
            .ToDictionaryAsync(c => c.CustomerID, c => c.CustomerName, ct);

        return totals.Select(t => new CustomerSalesTotal(t.CustomerId,
            names.GetValueOrDefault(t.CustomerId, $"Customer {t.CustomerId}"), t.Orders, t.Total)).ToList();
    }

    public async Task<IReadOnlyList<EntryEffort>> GetManualVsAiAsync(CancellationToken ct)
    {
        // AVG ignores NULLs, so orders saved before Day 6 (no effort recorded) don't drag the average down.
        var rows = await app.SalesOrders.AsNoTracking()
            .GroupBy(o => o.Source)
            .Select(g => new
            {
                Source = g.Key,
                Orders = g.Count(),
                WithEffort = g.Count(o => o.EntrySeconds != null),
                AvgSeconds = g.Average(o => (double?)o.EntrySeconds),
                AvgClicks = g.Average(o => (double?)o.EntryClicks),
            })
            .ToListAsync(ct);

        // Always return both rows, even when one source has no orders yet.
        return new[] { "Manual", "AI" }.Select(source =>
        {
            var r = rows.FirstOrDefault(x => x.Source == source);
            return r is null
                ? new EntryEffort(source, 0, 0, null, null)
                : new EntryEffort(source, r.Orders, r.WithEffort,
                    r.AvgSeconds is { } s ? Math.Round(s, 1) : null,
                    r.AvgClicks is { } c ? Math.Round(c, 1) : null);
        }).ToList();
    }

    public async Task<IReadOnlyList<ReorderRow>> GetStockReorderAsync(CancellationToken ct)
    {
        var rows = await wwi.StockItemHoldings
            .Where(h => h.ReorderLevel > 0 && h.QuantityOnHand < h.ReorderLevel)
            .OrderBy(h => (decimal)h.QuantityOnHand / h.ReorderLevel)
            .ThenBy(h => h.StockItem.StockItemName)
            .Take(200)
            .Select(h => new
            {
                h.StockItemID,
                h.StockItem.StockItemName,
                Supplier = h.StockItem.Supplier.SupplierName,
                h.QuantityOnHand,
                h.ReorderLevel,
                h.TargetStockLevel,
                h.StockItem.QuantityPerOuter,
            })
            .ToListAsync(ct);

        // The suggestion is a pure business rule (unit-tested), applied after the query.
        return rows.Select(r => new ReorderRow(r.StockItemID, r.StockItemName, r.Supplier, r.QuantityOnHand,
            r.ReorderLevel, r.TargetStockLevel, r.QuantityPerOuter,
            ReorderCalculator.SuggestedQuantity(r.QuantityOnHand, r.TargetStockLevel, r.QuantityPerOuter))).ToList();
    }

    private static IQueryable<SalesOrder> Filter(IQueryable<SalesOrder> query, DateOnly? from, DateOnly? to)
    {
        if (from is { } f && to is { } t && f > t) throw new ArgumentException("'from' must be on or before 'to'.");
        if (from is { } start)
        {
            var s = start.ToDateTime(TimeOnly.MinValue);
            query = query.Where(o => o.CreatedAtUtc >= s);
        }
        if (to is { } end)
        {
            var e = end.AddDays(1).ToDateTime(TimeOnly.MinValue);    // whole "to" day included
            query = query.Where(o => o.CreatedAtUtc < e);
        }
        return query;
    }

    private static string? NormalizeSource(string? source) => source?.Trim() switch
    {
        null or "" or "All" => null,
        "Manual" => "Manual",
        "AI" => "AI",
        _ => throw new ArgumentException("source must be Manual, AI or empty."),
    };
}
