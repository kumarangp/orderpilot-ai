namespace OrderPilot.Core.MasterData;

// How many units to order for an item below its reorder level: enough to get back to the target
// stock level, rounded UP to whole outer packs (suppliers ship full cartons).
public static class ReorderCalculator
{
    public static int SuggestedQuantity(int quantityOnHand, int targetStockLevel, int quantityPerOuter)
    {
        var perOuter = Math.Max(1, quantityPerOuter);
        var needed = Math.Max(0, targetStockLevel - quantityOnHand);
        if (needed == 0) return perOuter;                    // below reorder but at target: one pack
        var packs = (needed + perOuter - 1) / perOuter;      // integer ceiling
        return packs * perOuter;
    }
}
