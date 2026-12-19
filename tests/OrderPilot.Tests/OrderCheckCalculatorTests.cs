using OrderPilot.Core.Models;
using OrderPilot.Core.Orders;

namespace OrderPilot.Tests;

// The business rules every order goes through (manual screen, AI draft, final save).
public class OrderCheckCalculatorTests
{
    private static readonly Dictionary<int, StockItemLookup> Items = new()
    {
        [1] = new(1, "USB rocket launcher (Gray)", 25.00m, 18),
        [2] = new(2, "Shipping carton (Brown) 356x229x229mm", 1.14m, 410),
    };

    private static CustomerCredit Customer(decimal? limit, decimal outstanding = 0) =>
        new(1012, "Tailspin Toys (Jessie, ND)", limit, outstanding);

    [Fact]
    public void ValidOrder_TotalsLinesAndCanSave()
    {
        var check = OrderCheckCalculator.Build(Customer(8000m, 3900m), [new(1, 10), new(2, 10)], Items);

        Assert.True(check.CanSave);
        Assert.Equal(261.40m, check.Total);                 // 10 x 25.00 + 10 x 1.14
        Assert.Empty(check.Warnings);
    }

    [Fact]
    public void QuantityAboveStock_IsAllowedWithBackorderWarning()
    {
        var check = OrderCheckCalculator.Build(Customer(8000m), [new(1, 20)], Items);

        Assert.True(check.CanSave);
        Assert.Equal(2, check.Lines[0].Backordered);
        Assert.Contains(check.Warnings, w => w.Contains("2 will be backordered"));
    }

    [Fact]
    public void OverAvailableCredit_IsBlocked()
    {
        var check = OrderCheckCalculator.Build(Customer(5000m, 4900m), [new(1, 10)], Items);   // 250 > 100 available

        Assert.False(check.CanSave);
        Assert.Contains("available credit $100.00", check.BlockReason);
    }

    [Fact]
    public void NoCreditLimit_IsAllowedWithWarning()
    {
        var check = OrderCheckCalculator.Build(Customer(null), [new(1, 1)], Items);

        Assert.True(check.CanSave);
        Assert.Contains(check.Warnings, w => w.Contains("head office"));
    }

    [Fact]
    public void SameItemTwice_IsMergedIntoOneLine()
    {
        var check = OrderCheckCalculator.Build(Customer(8000m), [new(2, 5), new(2, 7)], Items);

        var line = Assert.Single(check.Lines);
        Assert.Equal(12, line.Quantity);
    }

    [Theory]
    [InlineData(99, 1, "does not exist")]
    [InlineData(1, 0, "must be between 1")]
    [InlineData(1, 20000, "must be between 1")]
    public void InvalidLines_AreBlocked(int stockItemId, int quantity, string expected)
    {
        var check = OrderCheckCalculator.Build(Customer(8000m), [new(stockItemId, quantity)], Items);

        Assert.False(check.CanSave);
        Assert.Contains(expected, check.BlockReason);
    }

    [Fact]
    public void NoLines_IsBlocked()
    {
        Assert.False(OrderCheckCalculator.Build(Customer(8000m), [], Items).CanSave);
    }

    [Fact]
    public void CustomerOnCreditHold_IsBlocked()
    {
        var held = new CustomerCredit(1060, "Anand Mudaliyar", 4000m, 0m, IsOnCreditHold: true);

        var check = OrderCheckCalculator.Build(held, [new(2, 1)], Items);

        Assert.False(check.CanSave);
        Assert.Contains("credit hold", check.BlockReason);
    }
}
