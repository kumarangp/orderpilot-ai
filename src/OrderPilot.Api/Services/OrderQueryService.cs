using Microsoft.Extensions.Caching.Memory;
using OrderPilot.Api.Infrastructure;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;
using OrderPilot.Core.Time;

namespace OrderPilot.Api.Services;

// SCOPED service. Depends on:
//   IOrderRepository  (Scoped)    - data access
//   IPeriodParser     (Transient) - turns "last-quarter" into dates
//   IMemoryCache      (Singleton) - shared in-process cache
// All three lifetimes meet here, which is a good thing to walk through in an interview.
public sealed class OrderQueryService(
    IOrderRepository repo,
    IPeriodParser periods,
    IMemoryCache cache,
    ILogger<OrderQueryService> logger,
    CustomerCacheSignal? customerCache = null) : IOrderQueryService   // Day 6: optional, so existing tests still compile
{
    public const int MaxRows = 50;

    public async Task<ToolResult<IReadOnlyList<CustomerSales>>> GetTopCustomersAsync(string? period, int top, CancellationToken ct)
    {
        Guard.Between(top, 1, MaxRows, nameof(top));
        var range = periods.Parse(period, await GetTodayAsync(ct));
        var data = await repo.GetTopCustomersAsync(range.From, range.To, top, ct);
        return new(data, range);
    }

    public async Task<ToolResult<IReadOnlyList<UnshippedOrder>>> GetUnshippedOrdersAsync(int olderThanDays, int top, CancellationToken ct)
    {
        Guard.Between(olderThanDays, 0, 365, nameof(olderThanDays));
        Guard.Between(top, 1, MaxRows, nameof(top));
        var today = await GetTodayAsync(ct);
        var data = await repo.GetUnshippedOrdersAsync(today, olderThanDays, top, ct);
        return new(data, new DateRange(DateOnly.MinValue, today, $"waiting {olderThanDays}+ days as of {today:yyyy-MM-dd}"));
    }

    public Task<IReadOnlyList<LowStockItem>> GetLowStockItemsAsync(int top, CancellationToken ct)
    {
        Guard.Between(top, 1, MaxRows, nameof(top));
        return repo.GetLowStockItemsAsync(top, ct);
    }

    public Task<OrderDetails?> GetOrderDetailsAsync(int orderId, CancellationToken ct)
    {
        Guard.Between(orderId, 1, int.MaxValue, nameof(orderId));
        return repo.GetOrderDetailsAsync(orderId, ct);
    }

    public async Task<ToolResult<IReadOnlyList<SalesSummaryRow>>> GetSalesSummaryAsync(string? period, CancellationToken ct)
    {
        var range = periods.Parse(period ?? "ytd", await GetTodayAsync(ct));
        if (range.To.DayNumber - range.From.DayNumber > 3 * 366)
            throw new ArgumentException("Sales summary is limited to 3 years.", nameof(period));
        var data = await repo.GetSalesSummaryAsync(range.From, range.To, ct);
        return new(data, range);
    }

    public async Task<IReadOnlyList<CustomerLookup>> SearchCustomersAsync(string name, CancellationToken ct)
    {
        var term = (name ?? "").Trim();
        if (term.Length is < 2 or > 50)
            throw new ArgumentException("Search text must be 2 to 50 characters.", nameof(name));

        // Cache-aside: look in the cache first, hit the database only on a miss.
        var key = $"customers:search:{term.ToLowerInvariant()}";
        return await cache.GetOrCreateAsync(key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            if (customerCache is not null) entry.AddExpirationToken(customerCache.Token);   // expires when a customer is saved
            logger.LogDebug("Cache miss for {Key}", key);
            return await repo.SearchCustomersAsync(term, 20, ct);
        }) ?? [];
    }

    public Task<DateOnly> GetBusinessTodayAsync(CancellationToken ct) => GetTodayAsync(ct);

    // "Today" for the sample data (latest order date). Cached because it never changes at runtime.
    private async Task<DateOnly> GetTodayAsync(CancellationToken ct) =>
        await cache.GetOrCreateAsync("business-today", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            return repo.GetBusinessTodayAsync(ct);
        });
}

// Small helper so every tool validates the same way. Throws -> BadRequestExceptionHandler -> HTTP 400.
internal static class Guard
{
    public static void Between(int value, int min, int max, string name)
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(name, value, $"{name} must be between {min} and {max}.");
    }
}
