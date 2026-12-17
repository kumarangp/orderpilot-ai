using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Controllers;

// Thin controller: no logic, just HTTP in and out. The service does the work.
// CancellationToken is filled by ASP.NET Core and fires if the browser disconnects.
[ApiController]
[Route("api/system")]
public sealed class SystemController(ISystemStatusService status) : ControllerBase
{
    [HttpGet("db")]
    public async Task<ActionResult<DbStatus>> Database(CancellationToken ct)
        => Ok(await status.CheckDatabaseAsync(ct));

    [HttpGet("ai")]
    public async Task<ActionResult<AiStatus>> Ai(CancellationToken ct)
        => Ok(await status.CheckAiAsync(ct));
}
