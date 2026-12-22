using Microsoft.EntityFrameworkCore;
using OrderPilot.Api.Data.App;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Audit;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Services;

// SCOPED, read-only. Everything the AI did, from ai.AuditLog: in-app chat (Gemini) and MCP tool calls.
public sealed class AuditService(OrderPilotDbContext appDb) : IAuditService
{
    public async Task<AuditSummary> GetSummaryAsync(int days, CancellationToken ct)
    {
        if (days is < 1 or > 365) throw new ArgumentException("days must be between 1 and 365.");
        var since = DateTime.UtcNow.Date.AddDays(1 - days);
        var rows = appDb.AuditLog.AsNoTracking().Where(a => a.CreatedAtUtc >= since);

        // Totals and groupings run in SQL...
        var requests = await rows.CountAsync(ct);
        var failed = await rows.CountAsync(a => !a.Succeeded, ct);
        double? avgMs = requests == 0 ? null : await rows.AverageAsync(a => (double)a.DurationMs, ct);
        var inputTokens = await rows.SumAsync(a => (long?)a.InputTokens, ct) ?? 0;
        var outputTokens = await rows.SumAsync(a => (long?)a.OutputTokens, ct) ?? 0;

        var bySource = (await rows.GroupBy(a => a.Provider)
                .Select(g => new { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToListAsync(ct))
            .Select(x => new NameCount(x.Name, x.Count))
            .ToList();

        var daily = await rows.GroupBy(a => a.CreatedAtUtc.Date)
            .Select(g => new { Day = g.Key, Ok = g.Count(a => a.Succeeded), Failed = g.Count(a => !a.Succeeded) })
            .ToListAsync(ct);

        // ...the comma-separated tool list and the percentile are worked out in memory (small columns only).
        var tools = AuditStats.CountTools(await rows.Select(a => a.ToolsUsed).ToListAsync(ct))
            .Select(t => new NameCount(t.Tool, t.Count)).ToList();
        var p95 = AuditStats.Percentile95(await rows.Select(a => a.DurationMs).ToListAsync(ct));

        // Every day in the range, including days with no requests, so the chart has no gaps.
        var byDay = daily.ToDictionary(d => DateOnly.FromDateTime(d.Day));
        var first = DateOnly.FromDateTime(since);
        var series = Enumerable.Range(0, days)
            .Select(i => first.AddDays(i))
            .Select(d => byDay.TryGetValue(d, out var x) ? new DailyRequests(d, x.Ok, x.Failed) : new DailyRequests(d, 0, 0))
            .ToList();

        return new AuditSummary(days, requests, failed, avgMs is null ? null : Math.Round(avgMs.Value), p95,
            inputTokens, outputTokens, bySource, tools, series);
    }

    public async Task<IReadOnlyList<AuditEntry>> GetEntriesAsync(string? source, bool failedOnly, int top, CancellationToken ct)
    {
        if (top is < 1 or > 500) throw new ArgumentException("top must be between 1 and 500.");
        var query = appDb.AuditLog.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(source)) query = query.Where(a => a.Provider == source);
        if (failedOnly) query = query.Where(a => !a.Succeeded);

        return await query
            .OrderByDescending(a => a.Id)
            .Take(top)
            .Select(a => new AuditEntry(a.Id, a.CreatedAtUtc, a.Provider, a.Question, a.ToolsUsed, a.Model,
                a.InputTokens, a.OutputTokens, a.DurationMs, a.Succeeded, a.ErrorMessage))
            .ToListAsync(ct);
    }
}
