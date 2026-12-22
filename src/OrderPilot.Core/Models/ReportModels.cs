namespace OrderPilot.Core.Models;

// Orders saved by OrderPilot (manual entry or a confirmed AI draft), with names filled in.
public sealed record SalesOrderView(
    int OrderId,
    DateTime CreatedAtUtc,
    int CustomerId,
    string CustomerName,
    string? CustomerPurchaseOrder,
    DateOnly? RequiredDate,
    string Source,
    int? EntrySeconds,
    int? EntryClicks,
    decimal Total,
    IReadOnlyList<SalesOrderLineView> Lines,
    DateTime? ModifiedAtUtc = null);              // Day 8: last change, null = never changed

public sealed record SalesOrderLineView(int StockItemId, string StockItemName, int Quantity, decimal UnitPrice, decimal LineTotal);

public sealed record OrderRegister(IReadOnlyList<SalesOrderView> Orders, int Count, decimal Total);

public sealed record CustomerSalesTotal(int CustomerId, string CustomerName, int Orders, decimal Total);

// One row per Source ("Manual", "AI"). Averages ignore orders saved before Day 6 (no effort recorded).
public sealed record EntryEffort(string Source, int Orders, int OrdersWithEffort, double? AverageSeconds, double? AverageClicks);

public sealed record ReorderRow(
    int StockItemId,
    string StockItemName,
    string Supplier,
    int QuantityOnHand,
    int ReorderLevel,
    int TargetStockLevel,
    int QuantityPerOuter,
    int SuggestedQuantity);
