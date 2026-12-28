using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Evaluation;

namespace OrderPilot.Api.Controllers;

// Day 9: AI evaluation. Start a run, watch it, read the results.
[ApiController]
[Route("api/eval")]
[Produces("application/json")]
public sealed class EvalController(IEvalService eval) : ControllerBase
{
    /// <summary>The evaluation questions and what each one checks.</summary>
    [HttpGet("cases")]
    public ActionResult Cases() =>
        Ok(eval.Cases.Select(c => new { c.Id, c.Category, c.Question, Expectations = EvalCaseText.Expectations(c) }));

    /// <summary>Start a run in the background (202 Accepted). 409 if one is already running.</summary>
    [HttpPost("runs")]
    public async Task<ActionResult<EvalRunSummary>> Start(CancellationToken ct) =>
        Accepted(await eval.StartAsync(ct));

    /// <summary>The 20 most recent runs with their scores.</summary>
    [HttpGet("runs")]
    public async Task<ActionResult<IReadOnlyList<EvalRunSummary>>> Runs(CancellationToken ct) => Ok(await eval.ListRunsAsync(ct));

    /// <summary>One run with every question's checks, tools, answer, time and tokens.</summary>
    [HttpGet("runs/{runId:int}")]
    public async Task<ActionResult<EvalRunDetails>> Run(int runId, CancellationToken ct) =>
        await eval.GetRunAsync(runId, ct) is { } run
            ? Ok(run)
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "Run not found");
}
