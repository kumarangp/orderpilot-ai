namespace OrderPilot.Core.Audit;

// Pure helpers for the AI audit dashboard (unit-tested).
public static class AuditStats
{
    /// <summary>
    /// ToolsUsed is stored as "search_customers, search_stock_items, draft_order" per request.
    /// Returns how often each tool was called, most used first.
    /// </summary>
    public static IReadOnlyList<(string Tool, int Count)> CountTools(IEnumerable<string?> toolsUsed) =>
        toolsUsed
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .SelectMany(t => t!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .GroupBy(t => t)
            .Select(g => (g.Key, g.Count()))
            .OrderByDescending(x => x.Item2).ThenBy(x => x.Key)
            .ToList();

    /// <summary>95th percentile (nearest-rank): 95% of requests were at least this fast.</summary>
    public static int? Percentile95(IReadOnlyList<int> values)
    {
        if (values.Count == 0) return null;
        var sorted = values.Order().ToArray();
        var rank = (int)Math.Ceiling(0.95 * sorted.Length);
        return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
    }
}
