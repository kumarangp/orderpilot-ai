using System.Globalization;
using OrderPilot.Core.Models;

namespace OrderPilot.Core.Orders;

// Pure rules for CHANGING a saved order (no database, so they are unit-tested directly).
public static class OrderChanges
{
    /// <summary>
    /// Applies a list of line changes to the current lines, the way people describe changes:
    /// a new quantity for an item on the order, 0 to remove it, an item not on the order to add it.
    /// Lines not mentioned stay as they are.
    /// </summary>
    public static IReadOnlyList<OrderLineRequest> Merge(IReadOnlyList<OrderLineRequest> current, IReadOnlyList<OrderLineRequest>? changes)
    {
        var lines = current.ToList();
        foreach (var c in changes ?? [])
        {
            if (c.Quantity < 0) throw new ArgumentException($"Quantity for item {c.StockItemId} can't be negative. Use 0 to remove a line.");
            var index = lines.FindIndex(l => l.StockItemId == c.StockItemId);
            if (c.Quantity == 0)
            {
                if (index >= 0) lines.RemoveAt(index);
            }
            else if (index >= 0) lines[index] = c;
            else lines.Add(c);
        }
        return lines;
    }

    /// <summary>Each line before vs after, for the review screen.</summary>
    public static IReadOnlyList<LineChange> Compare(
        IReadOnlyList<(int StockItemId, string Name, int Quantity)> before,
        IReadOnlyList<CheckedLine> after)
    {
        var result = new List<LineChange>();
        foreach (var b in before)
        {
            var a = after.FirstOrDefault(x => x.StockItemId == b.StockItemId);
            result.Add(a is null
                ? new LineChange(b.StockItemId, b.Name, b.Quantity, null, "removed")
                : new LineChange(b.StockItemId, b.Name, b.Quantity, a.Quantity, a.Quantity == b.Quantity ? "unchanged" : "changed"));
        }
        foreach (var a in after.Where(a => before.All(b => b.StockItemId != a.StockItemId)))
            result.Add(new LineChange(a.StockItemId, a.StockItemName, null, a.Quantity, "added"));
        return result;
    }

    /// <summary>
    /// May this change be saved? Line changes run every order rule (stock, credit, credit hold).
    /// A header-only change (PO, required date) adds no value, so it is allowed even when the
    /// account is now over its limit or on hold.
    /// </summary>
    public static (bool CanSave, string? Reason) Decide(OrderCheck check, bool linesChanged, bool headerChanged)
    {
        if (!linesChanged && !headerChanged) return (false, "Nothing to change: this is what the order already says.");
        if (!linesChanged) return (true, null);
        return check.CanSave ? (true, null) : (false, check.BlockReason);
    }

    /// <summary>"2027-01-01" -> date; empty -> null; anything else -> a message the AI can fix.</summary>
    public static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : throw new ArgumentException("Dates must be yyyy-MM-dd, e.g. 2027-01-01.");
    }
}
