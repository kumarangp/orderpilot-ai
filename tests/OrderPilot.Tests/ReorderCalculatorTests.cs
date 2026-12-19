using OrderPilot.Core.MasterData;

namespace OrderPilot.Tests;

public class ReorderCalculatorTests
{
    [Theory]
    [InlineData(18, 200, 25, 200)]   // need 182 -> 8 cartons of 25
    [InlineData(6, 20, 1, 14)]       // singles: exactly the gap
    [InlineData(40, 40, 12, 12)]     // already at target: one carton
    [InlineData(0, 100, 0, 100)]     // bad pack size treated as 1
    public void SuggestsEnoughWholePacksToReachTarget(int onHand, int target, int perOuter, int expected) =>
        Assert.Equal(expected, ReorderCalculator.SuggestedQuantity(onHand, target, perOuter));
}
