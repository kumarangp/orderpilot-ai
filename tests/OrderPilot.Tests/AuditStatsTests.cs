using OrderPilot.Core.Audit;

namespace OrderPilot.Tests;

public class AuditStatsTests
{
    [Fact]
    public void CountTools_SplitsTheStoredListAndRanksByUse()
    {
        var counts = AuditStats.CountTools([
            "search_customers, search_stock_items, draft_order",
            "search_customers",
            null,
            "",
            "search_customers, get_top_customers",
        ]);

        Assert.Equal(("search_customers", 3), counts[0]);
        Assert.Equal(4, counts.Count);
        Assert.Equal(6, counts.Sum(c => c.Count));
    }

    [Fact]
    public void Percentile95_NearestRank()
    {
        var values = Enumerable.Range(1, 100).ToList();          // 1..100 ms
        Assert.Equal(95, AuditStats.Percentile95(values));
        Assert.Equal(700, AuditStats.Percentile95([700]));
    }

    [Fact]
    public void Percentile95_NoValues_IsNull() => Assert.Null(AuditStats.Percentile95([]));
}
