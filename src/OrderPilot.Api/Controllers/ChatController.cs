using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Controllers;

[ApiController]
[Route("api/chat")]
public sealed class ChatController(IChatService chat) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Ask OrderPilot a question. The response is a stream of server-sent events (text/event-stream):
    /// tool calls as they happen, the answer text in small chunks, then a final "done" event.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting("chat")]               // protects the free AI quota: 10 questions per minute
    public async Task Post([FromBody] ChatRequest request, CancellationToken ct)
    {
        // Ask for the first event BEFORE writing anything. If the request is invalid, the
        // ArgumentException happens here, while we can still return a normal 400 ProblemDetails.
        await using var events = chat.StreamAsync(request, ct).GetAsyncEnumerator(ct);
        var hasEvent = await events.MoveNextAsync();

        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";   // tells nginx not to buffer the stream

        while (hasEvent)
        {
            await Response.WriteAsync($"data: {JsonSerializer.Serialize(events.Current, Json)}\n\n", ct);
            await Response.Body.FlushAsync(ct);          // push each event to the browser immediately
            hasEvent = await events.MoveNextAsync();
        }
    }

    /// <summary>Most recent AI requests (question, tools used, tokens, time), newest first.</summary>
    [HttpGet("audit")]
    public async Task<ActionResult<IReadOnlyList<AuditLogRow>>> Audit([FromQuery] int top = 50, CancellationToken ct = default)
        => Ok(await chat.GetAuditLogAsync(top, ct));
}
