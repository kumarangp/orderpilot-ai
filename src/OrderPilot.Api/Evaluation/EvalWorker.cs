using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderPilot.Api.Data.App;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Evaluation;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Evaluation;

// BackgroundService: runs an evaluation without keeping the HTTP request open (a run takes minutes).
// For each case it asks the REAL chat service (same prompt, tools and model as the app), collects what the
// AI did from the event stream, grades it with the pure EvalGrader, and saves the result straight away,
// so the page shows progress while the run is going.
public sealed class EvalWorker(
    EvalQueue queue,
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<EvalWorker> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await MarkInterruptedAsync(stoppingToken);
        await foreach (var runId in queue.ReadAllAsync(stoppingToken))
            await RunAsync(runId, stoppingToken);
    }

    private async Task RunAsync(int runId, CancellationToken ct)
    {
        // The free AI tier allows only a few requests per minute, and one question can take several (tool loop).
        var pause = TimeSpan.FromSeconds(config.GetValue("Eval:SecondsBetweenQuestions", 8));
        var status = "Completed";
        try
        {
            foreach (var c in EvalCases.All)
            {
                var transcript = await AskAsync(c.Question, ct);
                if (IsQuotaError(transcript.Error))
                {
                    logger.LogInformation("Eval {CaseId}: AI quota busy, retrying in 40 s", c.Id);
                    await Task.Delay(TimeSpan.FromSeconds(40), ct);
                    transcript = await AskAsync(c.Question, ct);
                }

                var checks = EvalGrader.Grade(c, transcript);
                await SaveResultAsync(runId, c, transcript, checks, ct);
                await Task.Delay(pause, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            status = "Interrupted";
        }
        catch (Exception ex)
        {
            status = "Interrupted";
            logger.LogError(ex, "Evaluation run {RunId} failed", runId);
        }
        finally
        {
            await FinishAsync(runId, status);
        }
    }

    private async Task<EvalTranscript> AskAsync(string question, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();                       // fresh DbContext + tools per question
        var chat = scope.ServiceProvider.GetRequiredService<IChatService>();
        var tools = new List<string>();
        var answer = new StringBuilder();
        OrderDraft? draft = null;
        OrderUpdatePreview? change = null;
        string? error = null;
        long? tokens = null;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await foreach (var e in chat.StreamAsync(new ChatRequest([new ChatTurn("user", question)]), ct))
            {
                switch (e.Type)
                {
                    case "tool": tools.Add(e.Tool ?? "?"); break;
                    case "text": answer.Append(e.Text); break;
                    case "draft": draft = e.Draft; break;
                    case "orderChange": change = e.Change; break;
                    case "done": tokens = e.Tokens; break;
                    case "error": error = e.Message; break;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            error = ex.Message;
        }

        return new EvalTranscript(tools, answer.ToString(), draft, change, error, tokens, stopwatch.ElapsedMilliseconds);
    }

    private async Task SaveResultAsync(int runId, EvalCase c, EvalTranscript t, IReadOnlyList<EvalCheck> checks, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderPilotDbContext>();
        db.EvalResults.Add(new EvalResultRow
        {
            RunId = runId,
            CaseId = c.Id,
            Category = c.Category,
            Question = c.Question.Length > 1000 ? c.Question[..1000] : c.Question,
            Passed = EvalGrader.Passed(checks),
            ChecksJson = JsonSerializer.Serialize(checks, Json),
            ToolsUsed = t.Tools.Count == 0 ? null : string.Join(", ", t.Tools),
            Answer = t.Answer,
            Tokens = (int?)t.Tokens,
            DurationMs = (int)t.DurationMs,
            Error = t.Error is { Length: > 2000 } ? t.Error[..2000] : t.Error,
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task FinishAsync(int runId, string status)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<OrderPilotDbContext>();
            await db.EvalRuns.Where(r => r.Id == runId).ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, status)
                .SetProperty(r => r.FinishedAtUtc, DateTime.UtcNow), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not finish evaluation run {RunId}", runId);
        }
    }

    // A run that was "Running" when the app stopped will never finish: mark it, so a new run can start.
    private async Task MarkInterruptedAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<OrderPilotDbContext>();
            await db.EvalRuns.Where(r => r.Status == "Running").ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, "Interrupted")
                .SetProperty(r => r.FinishedAtUtc, DateTime.UtcNow), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Could not tidy up old evaluation runs (has 06_day9_evaluation.sql been run?)");
        }
    }

    private static bool IsQuotaError(string? error) =>
        error is not null && (error.Contains("quota", StringComparison.OrdinalIgnoreCase) || error.Contains("429"));
}
