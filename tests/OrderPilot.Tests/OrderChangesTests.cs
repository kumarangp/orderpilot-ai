using OrderPilot.Core.Models;
using OrderPilot.Core.Orders;

namespace OrderPilot.Tests;

// Day 8: the pure rules behind "change a saved order" (merge, before/after, may it be saved).
public class OrderChangesTests
{
    private static readonly List<OrderLineRequest> Current = [new(3, 20), new(7, 10)];

    [Fact]
    public void Merge_SetsQuantity_RemovesWithZero_AddsNewItems_KeepsTheRest()
    {
        var merged = OrderChanges.Merge(Current, [new(3, 25), new(7, 0), new(16, 2)]);

        Assert.Equal(new[] { new OrderLineRequest(3, 25), new OrderLineRequest(16, 2) }, merged);
    }

    [Fact]
    public void Merge_NoChanges_KeepsTheOrder() => Assert.Equal(Current, OrderChanges.Merge(Current, null));

    [Fact]
    public void Merge_NegativeQuantity_IsRejected() =>
        Assert.Throws<ArgumentException>(() => OrderChanges.Merge(Current, [new(3, -1)]));

    [Fact]
    public void Compare_LabelsEveryLine()
    {
        var after = new List<CheckedLine>
        {
            new(3, "USB rocket launcher (Gray)", 25, 25m, 625m, 18, 7),
            new(16, "Ride on toy sedan car (Black) 1/12 scale", 2, 285m, 570m, 6, 0),
        };

        var changes = OrderChanges.Compare([(3, "USB rocket launcher (Gray)", 20), (7, "Shipping carton", 10)], after);

        Assert.Equal(new[] { "changed", "removed", "added" }, changes.Select(c => c.Change));
        Assert.Equal((20, 25), (changes[0].QuantityBefore!.Value, changes[0].QuantityAfter!.Value));
    }

    [Fact]
    public void Decide_HeaderOnlyChange_IsAllowedEvenWhenTheOrderRulesWouldBlock()
    {
        var blocked = new OrderCheck(new CustomerCredit(1, "Held customer", 100m, 0m, IsOnCreditHold: true), [], 0m, [], false, "on credit hold");

        Assert.True(OrderChanges.Decide(blocked, linesChanged: false, headerChanged: true).CanSave);
        Assert.False(OrderChanges.Decide(blocked, linesChanged: true, headerChanged: false).CanSave);
        Assert.False(OrderChanges.Decide(blocked, linesChanged: false, headerChanged: false).CanSave);   // nothing to change
    }

    [Theory]
    [InlineData("2027-01-01", true)]
    [InlineData("01-JAN-2027", false)]
    [InlineData("2027-13-01", false)]
    public void ParseDate_OnlyIsoDates(string text, bool ok)
    {
        if (ok) Assert.Equal(new DateOnly(2027, 1, 1), OrderChanges.ParseDate(text));
        else Assert.Throws<ArgumentException>(() => OrderChanges.ParseDate(text));
    }
}
