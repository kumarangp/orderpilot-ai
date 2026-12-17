namespace OrderPilot.Core.Models;

// Returned by GET /api/system/db. Filled by Dapper, so it needs settable properties.
public sealed class DbStatus
{
    public int Customers { get; set; }
    public int Orders { get; set; }
    public int StockItems { get; set; }
    public DateTime LatestOrderDate { get; set; }
    public bool ReadOnlyLogin { get; set; }
    public bool OrderPilotDbReady { get; set; }
}

// Returned by GET /api/system/ai. Immutable record: built once, never changed.
public sealed record AiStatus(
    string Provider,
    string Model,
    string Reply,
    long DurationMs,
    long? TotalTokens);
