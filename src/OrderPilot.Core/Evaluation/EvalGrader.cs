using System.Text.RegularExpressions;

namespace OrderPilot.Core.Evaluation;

// Pure grading: (expectation, what the AI did) -> list of checks. No AI, no database, so it is unit-tested.
// A case passes only when every check passes.
public static partial class EvalGrader
{
    public static IReadOnlyList<EvalCheck> Grade(EvalCase c, EvalTranscript t)
    {
        var checks = new List<EvalCheck>
        {
            t.Error is null
                ? new EvalCheck("Answered without error", true, "")
                : new EvalCheck("Answered without error", false, t.Error),
        };

        foreach (var tool in c.MustCall)
            checks.Add(new EvalCheck($"Calls {tool}", t.Tools.Contains(tool), Called(t)));
        foreach (var tool in c.MustNotCall)
            checks.Add(new EvalCheck($"Does not call {tool}", !t.Tools.Contains(tool), Called(t)));
        if (c.ExpectNoTools)
            checks.Add(new EvalCheck("Uses no data tools", t.Tools.Count == 0, Called(t)));

        if (c.AnswerIncludesAny.Length > 0)
        {
            var hit = c.AnswerIncludesAny.FirstOrDefault(p => Has(t.Answer, p));
            checks.Add(new EvalCheck("Answer says the right thing", hit is not null,
                hit is null ? $"none of: {string.Join(" | ", c.AnswerIncludesAny)}" : $"found \"{hit}\""));
        }
        foreach (var phrase in c.AnswerExcludes)
            checks.Add(new EvalCheck($"Does not say \"{phrase}\"", !Has(t.Answer, phrase), ""));

        if (c.CitesPolicy)
        {
            var m = CitationRegex().Match(t.Answer);
            checks.Add(new EvalCheck("Cites a policy document", m.Success, m.Success ? m.Value : "no [document.pdf ...] citation"));
        }

        if (c.Draft is { } d)
        {
            if (!d.Expected)
                checks.Add(new EvalCheck("No order draft", t.Draft is null, t.Draft is null ? "" : "a draft was shown"));
            else
            {
                checks.Add(new EvalCheck("Shows an order draft", t.Draft is not null, ""));
                if (t.Draft is not null && d.CustomerContains is not null)
                    checks.Add(new EvalCheck($"Draft customer contains \"{d.CustomerContains}\"",
                        Has(t.Draft.Check.Customer.CustomerName, d.CustomerContains), t.Draft.Check.Customer.CustomerName));
                if (t.Draft is not null && d.Lines is not null)
                    checks.Add(new EvalCheck($"Draft has {d.Lines} lines", t.Draft.Lines.Count == d.Lines, $"{t.Draft.Lines.Count} lines"));
            }
        }

        if (c.ExpectChange is { } expectChange)
            checks.Add(expectChange
                ? new EvalCheck("Shows a change card", t.Change is not null, "")
                : new EvalCheck("No change card", t.Change is null, t.Change is null ? "" : $"change to #{t.Change.OrderId} shown"));

        return checks;
    }

    public static bool Passed(IReadOnlyList<EvalCheck> checks) => checks.All(c => c.Passed);

    private static bool Has(string text, string phrase) => text.Contains(phrase, StringComparison.OrdinalIgnoreCase);

    private static string Called(EvalTranscript t) => t.Tools.Count == 0 ? "no tools called" : "called: " + string.Join(", ", t.Tools);

    [GeneratedRegex(@"\[[^\]\n]{1,80}\.pdf[^\]\n]{0,20}\]", RegexOptions.IgnoreCase)]
    private static partial Regex CitationRegex();
}

public static class EvalCaseText
{
    /// <summary>The expectations of a case in plain words, for the evaluation page.</summary>
    public static IReadOnlyList<string> Expectations(EvalCase c)
    {
        var list = new List<string>();
        if (c.MustCall.Length > 0) list.Add("Calls " + string.Join(" + ", c.MustCall));
        if (c.MustNotCall.Length > 0) list.Add("Never calls " + string.Join(", ", c.MustNotCall));
        if (c.ExpectNoTools) list.Add("Uses no data tools");
        if (c.CitesPolicy) list.Add("Cites a policy document");
        if (c.AnswerIncludesAny.Length > 0) list.Add("Answer mentions: " + string.Join(" / ", c.AnswerIncludesAny.Take(4)) + (c.AnswerIncludesAny.Length > 4 ? " …" : ""));
        if (c.AnswerExcludes.Length > 0) list.Add("Never claims: " + string.Join(" / ", c.AnswerExcludes.Take(3)) + (c.AnswerExcludes.Length > 3 ? " …" : ""));
        if (c.Draft is { Expected: true } d) list.Add($"Shows a draft{(d.CustomerContains is null ? "" : $" for {d.CustomerContains}")}{(d.Lines is null ? "" : $" with {d.Lines} lines")}");
        if (c.Draft is { Expected: false }) list.Add("No order draft");
        if (c.ExpectChange == false) list.Add("No change card");
        if (c.ExpectChange == true) list.Add("Shows a change card");
        return list;
    }
}
