using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Controllers;

// Day 7: AI audit dashboard. Read-only view over ai.AuditLog (chat + MCP).
[ApiController]
[Route("api/audit")]
[Produces("application/json")]
public sealed class AuditController(IAuditService audit) : ControllerBase
{
    /// <summary>Totals, sources, tool usage and a daily series for the last N days.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<AuditSummary>> Summary([FromQuery] int days = 14, CancellationToken ct = default)
        => Ok(await audit.GetSummaryAsync(days, ct));

    /// <summary>Most recent AI requests, newest first. source = e.g. Gemini or MCP; failedOnly = errors only.</summary>
    [HttpGet("entries")]
    public async Task<ActionResult<IReadOnlyList<AuditEntry>>> Entries(
        [FromQuery] string? source, [FromQuery] bool failedOnly = false, [FromQuery] int top = 100, CancellationToken ct = default)
        => Ok(await audit.GetEntriesAsync(source, failedOnly, top, ct));
}
