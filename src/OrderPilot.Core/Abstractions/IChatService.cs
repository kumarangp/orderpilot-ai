using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

public interface IChatService
{
    /// <summary>Answers the latest user message, streaming tool calls and text as they happen.</summary>
    IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, CancellationToken ct);

    /// <summary>Most recent AI requests, newest first.</summary>
    Task<IReadOnlyList<AuditLogRow>> GetAuditLogAsync(int top, CancellationToken ct);
}
