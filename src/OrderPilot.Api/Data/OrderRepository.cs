using Microsoft.EntityFrameworkCore;
using OrderPilot.Api.Data.Wwi;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;
// ---- BEFORE (Dapper) these were used: ----
// using Dapper;
// using OrderPilot.Api.Infrastructure;

namespace OrderPilot.Api.Data;

// SCOPED: one per request. Reads WideWorldImporters through the READ-ONLY login (orderpilot_reader).
//
// MIGRATION NOTE (Dapper -> EF Core):
// Each method keeps the original Dapper + hand-written SQL version COMMENTED OUT ("BEFORE"),
// followed by the EF Core LINQ version ("AFTER"), so the two can be compared side by side.
//  - BEFORE: SQL Server-specific T-SQL strings, columns mapped by name/position to records.
//  - AFTER : LINQ over the WwiDbContext model; EF generates the SQL for the configured provider,
//            so switching database (e.g. to PostgreSQL) means changing the provider, not every query.
// Both versions are parameterised, so neither is open to SQL injection.
public sealed class OrderRepository(WwiDbContext db) : IOrderRepository
// BEFORE: public sealed class OrderRepository(ISqlConnectionFactory db) : IOrderRepository
{
    public async Task<DateOnly> GetBusinessTodayAsync(CancellationToken ct)
    {
        // ===================== BEFORE: Dapper + hand-written SQL =====================
        // // The sample data ends in 2016, so "today" = the latest order date in the data.
        // await using var conn = db.CreateWwiReadOnly();
        // var latest = await conn.ExecuteScalarAsync<DateTime>(
        //     new CommandDefinition("SELECT MAX(OrderDate) FROM Sales.Orders;", cancellationToken: ct));
        // return DateOnly.FromDateTime(latest);
        // ===================== AFTER: EF Core LINQ ===================================
        // The sample data ends in 2016, so "today" = the latest order date in the data.
        return await db.Orders.MaxAsync(o => o.OrderDate, ct);
    }

    public async Task<IReadOnlyList<CustomerSales>> GetTopCustomersAsync(DateOnly from, DateOnly to, int top, CancellationToken ct)
    {
        // ===================== BEFORE: Dapper + hand-written SQL =====================
        // const string sql = """
        //     SELECT TOP (@top)
        //         c.CustomerID                         AS CustomerId,
        //         c.CustomerName,
        //         CAST(SUM(il.ExtendedPrice) AS decimal(18,2)) AS TotalSales,
        //         COUNT(DISTINCT i.InvoiceID)          AS InvoiceCount
        //     FROM Sales.Invoices i
        //     JOIN Sales.InvoiceLines il ON il.InvoiceID = i.InvoiceID
        //     JOIN Sales.Customers c     ON c.CustomerID = i.CustomerID
        //     WHERE i.InvoiceDate BETWEEN @from AND @to
        //     GROUP BY c.CustomerID, c.CustomerName
        //     ORDER BY TotalSales DESC;
        //     """;
        // await using var conn = db.CreateWwiReadOnly();
        // var rows = await conn.QueryAsync<CustomerSales>(new CommandDefinition(sql,
        //     new { top, from = ToDate(from), to = ToDate(to) }, cancellationToken: ct));
        // return rows.AsList();
        // ===================== AFTER: EF Core LINQ ===================================
        return await db.InvoiceLines
            .Where(il => il.Invoice.InvoiceDate >= from && il.Invoice.InvoiceDate <= to)
            .GroupBy(il => new { il.Invoice.CustomerID, il.Invoice.Customer.CustomerName })
            .OrderByDescending(g => g.Sum(x => x.ExtendedPrice))
            .Take(top)
            .Select(g => new CustomerSales(
                g.Key.CustomerID,
                g.Key.CustomerName,
                g.Sum(x => x.ExtendedPrice),
                g.Select(x => x.InvoiceID).Distinct().Count()))      // -> COUNT(DISTINCT InvoiceID)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UnshippedOrder>> GetUnshippedOrdersAsync(DateOnly today, int olderThanDays, int top, CancellationToken ct)
    {
        // ===================== BEFORE: Dapper + hand-written SQL =====================
        // // "Unshipped" = no invoice has been raised for the order yet.
        // const string sql = """
        //     SELECT TOP (@top)
        //         o.OrderID                                   AS OrderId,
        //         o.CustomerID                                AS CustomerId,
        //         c.CustomerName,
        //         CAST(o.OrderDate AS datetime2)              AS OrderDate,
        //         CAST(o.ExpectedDeliveryDate AS datetime2)   AS ExpectedDeliveryDate,
        //         DATEDIFF(day, o.OrderDate, @today)          AS DaysWaiting,
        //         CAST(ISNULL(SUM(ol.Quantity * ol.UnitPrice), 0) AS decimal(18,2)) AS OrderValue
        //     FROM Sales.Orders o
        //     JOIN Sales.Customers c        ON c.CustomerID = o.CustomerID
        //     LEFT JOIN Sales.OrderLines ol ON ol.OrderID = o.OrderID
        //     WHERE NOT EXISTS (SELECT 1 FROM Sales.Invoices i WHERE i.OrderID = o.OrderID)
        //       AND DATEDIFF(day, o.OrderDate, @today) >= @olderThanDays
        //     GROUP BY o.OrderID, o.CustomerID, c.CustomerName, o.OrderDate, o.ExpectedDeliveryDate
        //     ORDER BY o.OrderDate ASC, o.OrderID ASC;
        //     """;
        // await using var conn = db.CreateWwiReadOnly();
        // var rows = await conn.QueryAsync<UnshippedOrder>(new CommandDefinition(sql,
        //     new { top, olderThanDays, today = ToDate(today) }, cancellationToken: ct));
        // return rows.AsList();
        // ===================== AFTER: EF Core LINQ ===================================
        // "Unshipped" = no invoice has been raised for the order yet.
        // OrderDate <= cutoff is "sargable" (can use an index), unlike DATEDIFF(day, OrderDate, @today) >= n.
        var cutoff = today.AddDays(-olderThanDays);

        var rows = await db.Orders
            .Where(o => o.OrderDate <= cutoff && !db.Invoices.Any(i => i.OrderID == o.OrderID))
            .OrderBy(o => o.OrderDate).ThenBy(o => o.OrderID)
            .Take(top)
            .Select(o => new
            {
                o.OrderID,
                o.CustomerID,
                o.Customer.CustomerName,
                o.OrderDate,
                o.ExpectedDeliveryDate,
                OrderValue = o.Lines.Sum(l => l.Quantity * (l.UnitPrice ?? 0m)),
            })
            .ToListAsync(ct);

        // Days waiting is simple date arithmetic, so it's done in C# after the query.
        return rows.Select(r => new UnshippedOrder(
                r.OrderID, r.CustomerID, r.CustomerName,
                r.OrderDate.ToDateTime(TimeOnly.MinValue), r.ExpectedDeliveryDate.ToDateTime(TimeOnly.MinValue),
                today.DayNumber - r.OrderDate.DayNumber, r.OrderValue))
            .ToList();
    }

    public async Task<IReadOnlyList<LowStockItem>> GetLowStockItemsAsync(int top, CancellationToken ct)
    {
        // ===================== BEFORE: Dapper + hand-written SQL =====================
        // // Items closest to (or below) their reorder level first.
        // const string sql = """
        //     SELECT TOP (@top)
        //         si.StockItemID     AS StockItemId,
        //         si.StockItemName,
        //         h.QuantityOnHand,
        //         h.ReorderLevel,
        //         h.TargetStockLevel,
        //         CAST(CASE WHEN h.QuantityOnHand < h.ReorderLevel THEN 1 ELSE 0 END AS bit) AS BelowReorderLevel
        //     FROM Warehouse.StockItems si
        //     JOIN Warehouse.StockItemHoldings h ON h.StockItemID = si.StockItemID
        //     WHERE h.ReorderLevel > 0
        //     ORDER BY CAST(h.QuantityOnHand AS decimal(18,4)) / h.ReorderLevel ASC, si.StockItemName;
        //     """;
        // await using var conn = db.CreateWwiReadOnly();
        // var rows = await conn.QueryAsync<LowStockItem>(new CommandDefinition(sql, new { top }, cancellationToken: ct));
        // return rows.AsList();
        // ===================== AFTER: EF Core LINQ ===================================
        // Items closest to (or below) their reorder level first.
        return await db.StockItemHoldings
            .Where(h => h.ReorderLevel > 0)
            .OrderBy(h => (decimal)h.QuantityOnHand / h.ReorderLevel)
            .ThenBy(h => h.StockItem.StockItemName)
            .Take(top)
            .Select(h => new LowStockItem(
                h.StockItemID,
                h.StockItem.StockItemName,
                h.QuantityOnHand,
                h.ReorderLevel,
                h.TargetStockLevel,
                h.QuantityOnHand < h.ReorderLevel))
            .ToListAsync(ct);
    }

    public async Task<OrderDetails?> GetOrderDetailsAsync(int orderId, CancellationToken ct)
    {
        // ===================== BEFORE: Dapper + hand-written SQL =====================
        // // Two result sets in one round trip: header, then lines.
        // const string sql = """
        //     SELECT
        //         o.OrderID                                 AS OrderId,
        //         o.CustomerID                              AS CustomerId,
        //         c.CustomerName,
        //         CAST(o.OrderDate AS datetime2)            AS OrderDate,
        //         CAST(o.ExpectedDeliveryDate AS datetime2) AS ExpectedDeliveryDate,
        //         o.CustomerPurchaseOrderNumber,
        //         CAST(CASE WHEN EXISTS (SELECT 1 FROM Sales.Invoices i WHERE i.OrderID = o.OrderID)
        //                   THEN 1 ELSE 0 END AS bit)       AS IsInvoiced
        //     FROM Sales.Orders o
        //     JOIN Sales.Customers c ON c.CustomerID = o.CustomerID
        //     WHERE o.OrderID = @orderId;
        //
        //     SELECT
        //         ol.StockItemID AS StockItemId,
        //         ol.Description,
        //         ol.Quantity,
        //         CAST(ol.UnitPrice AS decimal(18,2))               AS UnitPrice,
        //         CAST(ol.Quantity * ol.UnitPrice AS decimal(18,2)) AS LineTotal
        //     FROM Sales.OrderLines ol
        //     WHERE ol.OrderID = @orderId
        //     ORDER BY ol.OrderLineID;
        //     """;
        // await using var conn = db.CreateWwiReadOnly();
        // using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { orderId }, cancellationToken: ct));
        // var header = await multi.ReadSingleOrDefaultAsync<OrderHeader>();
        // if (header is null) return null;
        // var lines = (await multi.ReadAsync<OrderLineItem>()).AsList();
        // return new OrderDetails(header, lines);
        // ===================== AFTER: EF Core LINQ ===================================
        // EF version uses two small queries (header, then lines). The Dapper version above did it
        // in one round trip with QueryMultiple - a trade-off worth mentioning in an interview.
        var header = await db.Orders
            .Where(o => o.OrderID == orderId)
            .Select(o => new
            {
                o.OrderID,
                o.CustomerID,
                o.Customer.CustomerName,
                o.OrderDate,
                o.ExpectedDeliveryDate,
                o.CustomerPurchaseOrderNumber,
                IsInvoiced = db.Invoices.Any(i => i.OrderID == o.OrderID),
            })
            .FirstOrDefaultAsync(ct);

        if (header is null) return null;

        var lines = await db.OrderLines
            .Where(l => l.OrderID == orderId)
            .OrderBy(l => l.OrderLineID)
            .Select(l => new OrderLineItem(
                l.StockItemID,
                l.Description,
                l.Quantity,
                l.UnitPrice ?? 0m,
                l.Quantity * (l.UnitPrice ?? 0m)))
            .ToListAsync(ct);

        return new OrderDetails(
            new OrderHeader(
                header.OrderID, header.CustomerID, header.CustomerName,
                header.OrderDate.ToDateTime(TimeOnly.MinValue), header.ExpectedDeliveryDate.ToDateTime(TimeOnly.MinValue),
                header.CustomerPurchaseOrderNumber, header.IsInvoiced),
            lines);
    }

    public async Task<IReadOnlyList<SalesSummaryRow>> GetSalesSummaryAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        // ===================== BEFORE: Dapper + hand-written SQL =====================
        // const string sql = """
        //     SELECT
        //         YEAR(i.InvoiceDate)                          AS [Year],
        //         MONTH(i.InvoiceDate)                         AS [Month],
        //         CAST(SUM(il.ExtendedPrice) AS decimal(18,2)) AS TotalSales,
        //         COUNT(DISTINCT i.InvoiceID)                  AS InvoiceCount
        //     FROM Sales.Invoices i
        //     JOIN Sales.InvoiceLines il ON il.InvoiceID = i.InvoiceID
        //     WHERE i.InvoiceDate BETWEEN @from AND @to
        //     GROUP BY YEAR(i.InvoiceDate), MONTH(i.InvoiceDate)
        //     ORDER BY [Year], [Month];
        //     """;
        // await using var conn = db.CreateWwiReadOnly();
        // var rows = await conn.QueryAsync<SalesSummaryRow>(new CommandDefinition(sql,
        //     new { from = ToDate(from), to = ToDate(to) }, cancellationToken: ct));
        // return rows.AsList();
        // ===================== AFTER: EF Core LINQ ===================================
        return await db.InvoiceLines
            .Where(il => il.Invoice.InvoiceDate >= from && il.Invoice.InvoiceDate <= to)
            .GroupBy(il => new { il.Invoice.InvoiceDate.Year, il.Invoice.InvoiceDate.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new SalesSummaryRow(
                g.Key.Year,
                g.Key.Month,
                g.Sum(x => x.ExtendedPrice),
                g.Select(x => x.InvoiceID).Distinct().Count()))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerLookup>> SearchCustomersAsync(string name, int top, CancellationToken ct)
    {
        // ===================== BEFORE: Dapper + hand-written SQL =====================
        // const string sql = """
        //     SELECT TOP (@top)
        //         c.CustomerID   AS CustomerId,
        //         c.CustomerName,
        //         c.PhoneNumber,
        //         ci.CityName,
        //         CAST(c.CreditLimit AS decimal(18,2)) AS CreditLimit
        //     FROM Sales.Customers c
        //     JOIN Application.Cities ci ON ci.CityID = c.DeliveryCityID
        //     WHERE c.CustomerName LIKE @pattern
        //     ORDER BY c.CustomerName;
        //     """;
        // await using var conn = db.CreateWwiReadOnly();
        // var rows = await conn.QueryAsync<CustomerLookup>(new CommandDefinition(sql,
        //     new { top, pattern = "%" + EscapeLike(name) + "%" }, cancellationToken: ct));
        // return rows.AsList();
        // ===================== AFTER: EF Core LINQ ===================================
        // string.Contains(...) becomes LIKE '%...%' and EF escapes % and _ for us,
        // so the hand-written EscapeLike helper is no longer needed.
        return await db.Customers
            .Where(c => c.CustomerName.Contains(name))
            .OrderBy(c => c.CustomerName)
            .Take(top)
            .Select(c => new CustomerLookup(
                c.CustomerID,
                c.CustomerName,
                c.PhoneNumber,
                c.DeliveryCity.CityName,
                c.CreditLimit))
            .ToListAsync(ct);
    }

    // ===================== BEFORE: helpers only the Dapper version needed =====================
    // private static DateTime ToDate(DateOnly d) => d.ToDateTime(TimeOnly.MinValue);
    //
    // // Stops a user typing "%" or "_" from turning a search into "match everything".
    // private static string EscapeLike(string s) =>
    //     s.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
