namespace OrderPilot.Core.Models;

// DTOs (data transfer objects) returned by the order tools.
// Positional records: immutable, value-based equality, and Dapper fills them through the
// constructor, so the column names/types in SQL must match these parameters exactly.

public sealed record CustomerSales(
    int CustomerId,
    string CustomerName,
    decimal TotalSales,
    int InvoiceCount);

public sealed record UnshippedOrder(
    int OrderId,
    int CustomerId,
    string CustomerName,
    DateTime OrderDate,
    DateTime ExpectedDeliveryDate,
    int DaysWaiting,
    decimal OrderValue);

public sealed record LowStockItem(
    int StockItemId,
    string StockItemName,
    int QuantityOnHand,
    int ReorderLevel,
    int TargetStockLevel,
    bool BelowReorderLevel);

public sealed record SalesSummaryRow(
    int Year,
    int Month,
    decimal TotalSales,
    int InvoiceCount);

public sealed record CustomerLookup(
    int CustomerId,
    string CustomerName,
    string PhoneNumber,
    string CityName,
    decimal? CreditLimit);

public sealed record OrderHeader(
    int OrderId,
    int CustomerId,
    string CustomerName,
    DateTime OrderDate,
    DateTime ExpectedDeliveryDate,
    string? CustomerPurchaseOrderNumber,
    bool IsInvoiced);

public sealed record OrderLineItem(
    int StockItemId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record OrderDetails(OrderHeader Header, IReadOnlyList<OrderLineItem> Lines)
{
    public decimal OrderTotal => Lines.Sum(l => l.LineTotal);
}

// A date range plus the label we show to users ("2016-Q1", "last 30 days" ...)
public sealed record DateRange(DateOnly From, DateOnly To, string Label);
