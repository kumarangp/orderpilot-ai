using System.Globalization;
using OrderPilot.Core.Models;

namespace OrderPilot.Core.Orders;

// Pure business rules for a proposed order: no database, no HTTP, so it is easy to unit-test.
// The manual screen, the AI draft and the final save all run the SAME rules.
public static class OrderCheckCalculator
{
    public const int MaxLines = 50;
    public const int MaxQuantity = 10_000;

    public static OrderCheck Build(
        CustomerCredit customer,
        IReadOnlyList<OrderLineRequest> requested,
        IReadOnlyDictionary<int, StockItemLookup> items)
    {
        var warnings = new List<string>();
        string? block = null;

        if (requested.Count == 0) block = "Add at least one order line.";
        else if (requested.Count > MaxLines) block = $"An order can have at most {MaxLines} lines.";

        // The same item twice = one line with the quantities added together.
        var lines = new List<CheckedLine>();
        foreach (var group in requested.GroupBy(l => l.StockItemId))
        {
            var quantity = group.Sum(l => l.Quantity);
            if (!items.TryGetValue(group.Key, out var item))
            {
                block ??= $"Stock item {group.Key} does not exist.";
                continue;
            }
            if (quantity is < 1 or > MaxQuantity)
            {
                block ??= $"Quantity for {item.StockItemName} must be between 1 and {MaxQuantity:N0}.";
                continue;
            }

            var backordered = Math.Max(0, quantity - item.QuantityOnHand);
            if (backordered > 0)
                warnings.Add($"Only {item.QuantityOnHand} of {item.StockItemName} in stock: {backordered} will be backordered.");

            lines.Add(new CheckedLine(item.StockItemId, item.StockItemName, quantity, item.UnitPrice,
                Math.Round(quantity * item.UnitPrice, 2), item.QuantityOnHand, backordered));
        }

        var total = lines.Sum(l => l.LineTotal);

        // Day 6: credit hold beats every other rule. Set on the customer's master record.
        if (customer.IsOnCreditHold)
            block = $"{customer.CustomerName} is on credit hold. New orders need credit team approval.";

        if (customer.CreditLimit is null)
            warnings.Add("No credit limit on this account (it is billed to its head office).");
        else if (customer.Available is { } available && total > available)
            block ??= $"Order total {Money(total)} is above the available credit {Money(available)}. " +
                      "Credit team approval is needed (Customer Credit Terms, section 2).";

        return new OrderCheck(customer, lines, total, warnings, block is null, block);
    }

    public static string Money(decimal value) => "$" + value.ToString("N2", CultureInfo.InvariantCulture);
}
