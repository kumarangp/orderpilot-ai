namespace OrderPilot.Core.Models;

// ---------- Requests ----------
public sealed record OrderLineRequest(int StockItemId, int Quantity);

public sealed record CheckOrderRequest(int CustomerId, IReadOnlyList<OrderLineRequest> Lines);

// IdempotencyKey: created ONCE by the client for this order. Sending the same key twice
// (double-click, retry after a timeout) returns the first order instead of creating a duplicate.
public sealed record CreateOrderRequest(
    Guid IdempotencyKey,
    int CustomerId,
    string? CustomerPurchaseOrder,
    DateOnly? RequiredDate,
    string Source,                       // "Manual" or "AI"
    IReadOnlyList<OrderLineRequest> Lines,
    int? EntrySeconds = null,            // Day 6: how long entering the order took (Manual vs AI report)
    int? EntryClicks = null);

// ---------- Lookups ----------
public sealed record StockItemLookup(int StockItemId, string StockItemName, decimal UnitPrice, int QuantityOnHand);

public sealed record CustomerCredit(
    int CustomerId,
    string CustomerName,
    decimal? CreditLimit,
    decimal Outstanding,
    bool IsOnCreditHold = false,         // Day 6: a held account can't take new orders
    int PaymentDays = 0)
{
    /// <summary>Null when the account has no credit limit (e.g. billed to a head office).</summary>
    public decimal? Available => CreditLimit - Outstanding;
}

// ---------- Results ----------
public sealed record CheckedLine(
    int StockItemId,
    string StockItemName,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    int QuantityOnHand,
    int Backordered);

public sealed record OrderCheck(
    CustomerCredit Customer,
    IReadOnlyList<CheckedLine> Lines,
    decimal Total,
    IReadOnlyList<string> Warnings,      // shown but allowed (e.g. backorders)
    bool CanSave,
    string? BlockReason);                // why it can't be saved (e.g. over credit limit)

public sealed record CreatedOrder(int OrderId, bool AlreadyExisted, OrderCheck Check);

// What the AI proposes. Nothing is saved until a person presses Confirm in the UI.
public sealed record OrderDraft(
    int CustomerId,
    string? CustomerPurchaseOrder,
    string? RequiredDate,
    IReadOnlyList<OrderLineRequest> Lines,
    OrderCheck Check);
