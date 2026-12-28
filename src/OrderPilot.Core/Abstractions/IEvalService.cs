using OrderPilot.Core.Evaluation;

namespace OrderPilot.Core.Abstractions;

public interface IEvalService
{
    IReadOnlyList<EvalCase> Cases { get; }
    /// <summary>Starts a run in the background. Throws ConflictException if one is already running.</summary>
    Task<EvalRunSummary> StartAsync(CancellationToken ct);
    Task<IReadOnlyList<EvalRunSummary>> ListRunsAsync(CancellationToken ct);
    Task<EvalRunDetails?> GetRunAsync(int runId, CancellationToken ct);
}
