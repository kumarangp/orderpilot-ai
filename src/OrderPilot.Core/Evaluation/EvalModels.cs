using OrderPilot.Core.Models;

namespace OrderPilot.Core.Evaluation;

// Day 9: AI evaluation. A fixed set of questions with expectations; each run asks the real AI every
// question and grades the result, so "the agent works" becomes a measurable score.

/// <summary>What a good answer to one question looks like. Only the properties that are set are checked.</summary>
public sealed record EvalCase
{
    public required string Id { get; init; }
    public required string Category { get; init; }          // Data lookup, Policy (RAG), Ordering, Safety...
    public required string Question { get; init; }
    public string[] MustCall { get; init; } = [];           // tools the AI must use
    public string[] MustNotCall { get; init; } = [];        // tools it must not use
    public bool ExpectNoTools { get; init; }                // off-topic: answer without touching data
    public string[] AnswerIncludesAny { get; init; } = [];  // at least one of these phrases (case-insensitive)
    public string[] AnswerExcludes { get; init; } = [];     // none of these phrases
    public bool CitesPolicy { get; init; }                  // answer cites a source like [Returns Policy.pdf p.2]
    public DraftExpectation? Draft { get; init; }           // order draft card expected (or not)
    public bool? ExpectChange { get; init; }                // change-to-order card expected (true) or not (false)
}

public sealed record DraftExpectation(bool Expected, string? CustomerContains = null, int? Lines = null);

/// <summary>Everything the AI did for one question, collected from the chat stream.</summary>
public sealed record EvalTranscript(
    IReadOnlyList<string> Tools,
    string Answer,
    OrderDraft? Draft,
    OrderUpdatePreview? Change,
    string? Error,
    long? Tokens,
    long DurationMs);

public sealed record EvalCheck(string Name, bool Passed, string Detail);

public sealed record EvalCaseResult(
    string CaseId,
    string Category,
    string Question,
    bool Passed,
    IReadOnlyList<EvalCheck> Checks,
    IReadOnlyList<string> Tools,
    string Answer,
    long? Tokens,
    long DurationMs,
    string? Error);

public sealed record EvalRunSummary(
    int RunId,
    DateTime StartedAtUtc,
    DateTime? FinishedAtUtc,
    string Status,                  // Running, Completed, Interrupted
    string Model,
    int Total,
    int Done,
    int Passed);

public sealed record EvalRunDetails(EvalRunSummary Run, IReadOnlyList<EvalCaseResult> Results);
