namespace OrderPilot.Core.Models;

// Day 7: AI audit dashboard. "Source" is the provider column: the chat's AI provider (e.g. Gemini) or "MCP".
public sealed record AuditEntry(
    long Id,
    DateTime CreatedAtUtc,
    string Source,
    string Question,
    string? ToolsUsed,
    string Model,
    int? InputTokens,
    int? OutputTokens,
    int DurationMs,
    bool Succeeded,
    string? ErrorMessage);

public sealed record AuditSummary(
    int Days,
    int Requests,
    int Failed,
    double? AverageDurationMs,
    int? P95DurationMs,
    long InputTokens,
    long OutputTokens,
    IReadOnlyList<NameCount> BySource,
    IReadOnlyList<NameCount> ToolUsage,
    IReadOnlyList<DailyRequests> Daily);

public sealed record NameCount(string Name, int Count);

public sealed record DailyRequests(DateOnly Date, int Succeeded, int Failed);
