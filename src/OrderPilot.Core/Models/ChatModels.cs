namespace OrderPilot.Core.Models;

// ---------- What React sends to POST /api/chat ----------
// The server is stateless: the browser keeps the conversation and sends recent turns each time.
public sealed record ChatTurn(string Role, string Content);          // Role: "user" or "assistant"
public sealed record ChatRequest(IReadOnlyList<ChatTurn> Messages);

// ---------- What the API streams back (one JSON object per server-sent event) ----------
//   { "type": "tool",  "tool": "get_top_customers", "args": "{\"period\":\"last-quarter\"}" }
//   { "type": "text",  "text": "Tailspin Toys led..." }       (many of these, word by word)
//   { "type": "done",  "tokens": 1840, "ms": 2100, "tools": ["get_top_customers"] }
//   { "type": "error", "message": "..." }
//   { "type": "draft", "draft": { customerId, lines, check... } }  (AI order draft waiting for Confirm)
public sealed record ChatStreamEvent(
    string Type,
    string? Text = null,
    string? Tool = null,
    string? Args = null,
    long? Tokens = null,
    long? Ms = null,
    IReadOnlyList<string>? Tools = null,
    string? Message = null,
    OrderDraft? Draft = null,
    OrderUpdatePreview? Change = null)       // Day 8: a proposed change to a saved order
{
    public static ChatStreamEvent TextChunk(string text) => new("text", Text: text);
    public static ChatStreamEvent ToolCall(string tool, string args) => new("tool", Tool: tool, Args: args);
    public static ChatStreamEvent Done(long? tokens, long ms, IReadOnlyList<string> tools) => new("done", Tokens: tokens, Ms: ms, Tools: tools);
    public static ChatStreamEvent Error(string message) => new("error", Message: message);
    public static ChatStreamEvent DraftOrder(OrderDraft draft) => new("draft", Draft: draft);
    public static ChatStreamEvent OrderChange(OrderUpdatePreview change) => new("orderChange", Change: change);
}

// ---------- AI audit log row (GET /api/chat/audit) ----------
public sealed record AuditLogRow(
    long Id,
    DateTime CreatedAtUtc,
    string Question,
    string? ToolsUsed,
    string Model,
    int? InputTokens,
    int? OutputTokens,
    int DurationMs,
    bool Succeeded,
    string? ErrorMessage);
