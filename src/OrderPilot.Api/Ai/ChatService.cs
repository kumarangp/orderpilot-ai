using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OrderPilot.Api.Data.App;
using OrderPilot.Api.Options;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Ai;

// SCOPED: one per chat request.
//
// Flow for one question:
//   1. Build the prompt: system rules + today's business date + the recent conversation.
//   2. Send it to Gemini with the six tools attached (ChatOptions.Tools).
//   3. The FunctionInvokingChatClient middleware (registered in Program.cs) runs the tool loop:
//      model asks for a tool -> our C# method runs -> result goes back to the model -> repeat
//      until the model writes the final answer.
//   4. Tool calls and answer text are pushed into a Channel<T> as they happen, and the
//      controller streams them to React as server-sent events.
//   5. Finally one row is written to ai.AuditLog (question, tools, tokens, time, success).
public sealed class ChatService(
    IChatClient chat,
    OrderTools tools,
    IOrderQueryService orders,
    OrderPilotDbContext appDb,
    IOptions<AiSettings> aiOptions,
    IHostEnvironment env,
    ILogger<ChatService> logger) : IChatService
{
    private const int MaxTurns = 20;
    private const int MaxMessageLength = 2000;

    public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        var question = Validate(request);
        var today = await orders.GetBusinessTodayAsync(ct);
        var messages = BuildMessages(request, today);

        // Channel = thread-safe queue between the producer (the AI loop + tool calls)
        // and the consumer (this method, which yields events to the HTTP response).
        var channel = Channel.CreateUnbounded<ChatStreamEvent>(new UnboundedChannelOptions { SingleReader = true });
        tools.OnToolCall = (name, args) => channel.Writer.TryWrite(ChatStreamEvent.ToolCall(name, args));
        tools.OnDraft = draft => channel.Writer.TryWrite(ChatStreamEvent.DraftOrder(draft));
        tools.OnOrderChange = change => channel.Writer.TryWrite(ChatStreamEvent.OrderChange(change));

        var producer = RunAsync(question, messages, channel.Writer, ct);

        await foreach (var evt in channel.Reader.ReadAllAsync(ct))
            yield return evt;

        await producer;
    }

    private async Task RunAsync(string question, List<ChatMessage> messages, ChannelWriter<ChatStreamEvent> writer, CancellationToken ct)
    {
        var ai = aiOptions.Value;
        var options = new ChatOptions { Tools = tools.AsAITools(), Temperature = 0.2f };
        var stopwatch = Stopwatch.StartNew();
        UsageDetails? usage = null;
        string? error = null;
        var anyText = false;

        try
        {
            try
            {
                // Preferred path: stream the answer token by token.
                await foreach (var update in chat.GetStreamingResponseAsync(messages, options, ct))
                {
                    if (!string.IsNullOrEmpty(update.Text))
                    {
                        anyText = true;
                        writer.TryWrite(ChatStreamEvent.TextChunk(update.Text));
                    }
                    foreach (var u in update.Contents.OfType<UsageContent>())
                        usage = Add(usage, u.Details);
                }
            }
            catch (Exception ex) when (!anyText && !ct.IsCancellationRequested)
            {
                // Fallback: some OpenAI-compatible providers handle tools + streaming unreliably.
                // If streaming failed before any text was sent, retry once without streaming.
                logger.LogWarning(ex, "Streaming failed, retrying without streaming");
                var response = await chat.GetResponseAsync(messages, options, ct);
                usage = response.Usage;
                writer.TryWrite(ChatStreamEvent.TextChunk(response.Text));
            }

            stopwatch.Stop();
            writer.TryWrite(ChatStreamEvent.Done(usage?.TotalTokenCount, stopwatch.ElapsedMilliseconds, tools.CallsMade.ToList()));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            error = "Cancelled by user";
        }
        catch (Exception ex)
        {
            error = ex.Message;
            logger.LogError(ex, "Chat request failed");
            writer.TryWrite(ChatStreamEvent.Error(FriendlyError(ex)));
        }
        finally
        {
            writer.TryComplete();
            await WriteAuditAsync(question, ai, usage, stopwatch.ElapsedMilliseconds, error);
        }
    }

    public async Task<IReadOnlyList<AuditLogRow>> GetAuditLogAsync(int top, CancellationToken ct)
    {
        if (top is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(top), top, "top must be between 1 and 200.");
        return await appDb.AuditLog
            .AsNoTracking()
            .OrderByDescending(a => a.Id)
            .Take(top)
            .Select(a => new AuditLogRow(a.Id, a.CreatedAtUtc, a.Question, a.ToolsUsed, a.Model,
                a.InputTokens, a.OutputTokens, a.DurationMs, a.Succeeded, a.ErrorMessage))
            .ToListAsync(ct);
    }

    // ---------- helpers ----------

    private static string Validate(ChatRequest request)
    {
        if (request.Messages is null || request.Messages.Count == 0)
            throw new ArgumentException("Send at least one message.");
        var last = request.Messages[^1];
        if (!string.Equals(last.Role, "user", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The last message must come from the user.");
        if (string.IsNullOrWhiteSpace(last.Content) || last.Content.Length > MaxMessageLength)
            throw new ArgumentException($"A message must be 1 to {MaxMessageLength} characters.");
        return last.Content.Trim();
    }

    private static List<ChatMessage> BuildMessages(ChatRequest request, DateOnly today)
    {
        var messages = new List<ChatMessage> { new(ChatRole.System, SystemPrompt(today)) };
        foreach (var turn in request.Messages.TakeLast(MaxTurns))
        {
            var role = string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? ChatRole.Assistant : ChatRole.User;
            var text = turn.Content.Length > MaxMessageLength ? turn.Content[..MaxMessageLength] : turn.Content;
            messages.Add(new ChatMessage(role, text));
        }
        return messages;
    }

    // The system prompt sets the assistant's job and guard-rails. Kept short and specific.
    private static string SystemPrompt(DateOnly today) => $"""
        You are OrderPilot, an assistant for the order team of Wide World Importers, a wholesale distributor.
        Today's business date is {today:yyyy-MM-dd} ({today:dddd}). Interpret "today", "last quarter", "this month" etc. relative to this date.

        Rules:
        - Use the tools for every question about customers, orders, stock or sales. Never invent numbers, names or order ids.
        - For questions about policies, rules, returns, shipping, credit terms or suppliers, call search_policies and base the answer
          only on the passages it returns. Cite each fact with its source in square brackets, e.g. [Returns Policy.pdf p.2].
          If the passages don't answer the question, say the documents don't cover it.
        - Some questions need both: e.g. "can customer X return order Y?" needs the order (get_order_details) AND the policy.
        - If a tool returns an "error", explain it in plain words or fix the arguments and try again.
        - You can only READ data, with ONE exception: you may PREPARE a new sales order with draft_order.
          When the user pastes an order (for example a customer email) or asks to create one:
          find the customer with search_customers and each product with search_stock_items, then call draft_order.
          Pick the closest matching names; if a customer or product is ambiguous or missing, ask instead of guessing.
          The draft is NOT saved: tell the user to review it and press Confirm. Mention any stock or credit warnings.
        - To CHANGE an order that already exists (required-by date, PO, quantities, removing or adding items), call
          draft_order_change with its order number. Orders the user confirmed in this chat are marked in the conversation
          as "saved as sales order #N". NEVER call draft_order again for an order that exists: that creates a duplicate.
          A change is NOT saved either: tell the user to review it and press Confirm.
          Only orders saved by OrderPilot (numbers 73650 and up) can be changed.
        - You cannot delete orders or change any other data (customers, items, stock). If asked, say you can't do that here.
        - Copy dates, numbers and names exactly as the tools return them.
        - Money is in USD. Format amounts like $12,345.
        - Be concise: a one-sentence answer first, then a small markdown table when listing several rows (max 10 rows).
        - Mention the period you used (e.g. "2016-Q1, Jan 1 - Mar 31").
        - If the question has nothing to do with orders, customers, stock, sales or company policies, say briefly what you can help with.
        """;

    // Some providers report usage in several chunks while streaming; add them up.
    private static UsageDetails Add(UsageDetails? a, UsageDetails b) => new()
    {
        InputTokenCount = (a?.InputTokenCount ?? 0) + (b.InputTokenCount ?? 0),
        OutputTokenCount = (a?.OutputTokenCount ?? 0) + (b.OutputTokenCount ?? 0),
        TotalTokenCount = (a?.TotalTokenCount ?? 0) + (b.TotalTokenCount ?? 0),
    };

    private string FriendlyError(Exception ex)
    {
        if (ex.Message.Contains("429"))
            return "The free AI quota is busy right now. Wait a minute and try again.";
        // In Development show the real reason (first 300 chars) to speed up debugging.
        return env.IsDevelopment()
            ? $"The AI service failed: {(ex.Message.Length > 300 ? ex.Message[..300] + "..." : ex.Message)}"
            : "The AI service failed to answer. Please try again.";
    }

    private async Task WriteAuditAsync(string question, AiSettings ai, UsageDetails? usage, long ms, string? error)
    {
        try
        {
            appDb.AuditLog.Add(new AuditLogEntry
            {
                Question = question.Length > 2000 ? question[..2000] : question,
                ToolsUsed = tools.CallsMade.Count == 0 ? null : string.Join(", ", tools.CallsMade),
                Provider = ai.Provider,
                Model = ai.Model,
                InputTokens = (int?)usage?.InputTokenCount,
                OutputTokens = (int?)usage?.OutputTokenCount,
                DurationMs = (int)ms,
                Succeeded = error is null,
                ErrorMessage = error is null ? null : (error.Length > 2000 ? error[..2000] : error),
            });
            // CancellationToken.None: still record the request even if the user pressed Stop.
            await appDb.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Auditing must never break the chat itself.
            logger.LogError(ex, "Could not write AI audit log");
        }
    }
}
