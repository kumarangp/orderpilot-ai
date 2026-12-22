using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

public interface IAuditService
{
    Task<AuditSummary> GetSummaryAsync(int days, CancellationToken ct);
    Task<IReadOnlyList<AuditEntry>> GetEntriesAsync(string? source, bool failedOnly, int top, CancellationToken ct);
}
