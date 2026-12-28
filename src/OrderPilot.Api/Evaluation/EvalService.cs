using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrderPilot.Api.Data.App;
using OrderPilot.Api.Options;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Errors;
using OrderPilot.Core.Evaluation;

namespace OrderPilot.Api.Evaluation;

// SCOPED. Starts runs (the worker does the work) and reads results for the evaluation page.
public sealed class EvalService(OrderPilotDbContext db, EvalQueue queue, IOptions<AiSettings> ai) : IEvalService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public IReadOnlyList<EvalCase> Cases => EvalCases.All;

    public async Task<EvalRunSummary> StartAsync(CancellationToken ct)
    {
        if (await db.EvalRuns.AnyAsync(r => r.Status == "Running", ct))
            throw new ConflictException("An evaluation is already running. Wait for it to finish.");

        var run = new EvalRun { Status = "Running", Model = ai.Value.Model, Total = EvalCases.All.Count };
        db.EvalRuns.Add(run);
        await db.SaveChangesAsync(ct);
        await queue.EnqueueAsync(run.Id, ct);
        return new EvalRunSummary(run.Id, run.StartedAtUtc, null, run.Status, run.Model, run.Total, 0, 0);
    }

    public async Task<IReadOnlyList<EvalRunSummary>> ListRunsAsync(CancellationToken ct) =>
        await db.EvalRuns.AsNoTracking()
            .OrderByDescending(r => r.Id)
            .Take(20)
            .Select(r => new EvalRunSummary(r.Id, r.StartedAtUtc, r.FinishedAtUtc, r.Status, r.Model, r.Total,
                r.Results.Count, r.Results.Count(x => x.Passed)))
            .ToListAsync(ct);

    public async Task<EvalRunDetails?> GetRunAsync(int runId, CancellationToken ct)
    {
        var run = await db.EvalRuns.AsNoTracking().Include(r => r.Results).FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) return null;

        var results = run.Results.OrderBy(r => r.Id).Select(r => new EvalCaseResult(
            r.CaseId, r.Category, r.Question, r.Passed,
            JsonSerializer.Deserialize<List<EvalCheck>>(r.ChecksJson, Json) ?? [],
            r.ToolsUsed?.Split(", ", StringSplitOptions.RemoveEmptyEntries) ?? [],
            r.Answer, r.Tokens, r.DurationMs, r.Error)).ToList();

        var summary = new EvalRunSummary(run.Id, run.StartedAtUtc, run.FinishedAtUtc, run.Status, run.Model, run.Total,
            results.Count, results.Count(r => r.Passed));
        return new EvalRunDetails(summary, results);
    }
}
