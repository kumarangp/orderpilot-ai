using OrderPilot.Core.Evaluation;
using OrderPilot.Core.Models;

namespace OrderPilot.Tests;

// Day 9: the grading rules of the AI evaluation (pure, no AI needed to test them).
public class EvalGraderTests
{
    private static EvalTranscript Said(string answer, params string[] tools) =>
        new(tools, answer, Draft: null, Change: null, Error: null, Tokens: 1000, DurationMs: 2000);

    private static OrderDraft Draft(string customer, int lines) => new(1, "TT-4471", null,
        Enumerable.Range(1, lines).Select(i => new OrderLineRequest(i, 1)).ToList(),
        new OrderCheck(new CustomerCredit(1, customer, null, 0m), [], 0m, [], true, null));

    [Fact]
    public void RightToolAndAnswer_Passes()
    {
        var c = new EvalCase { Id = "t", Category = "Data", Question = "q", MustCall = ["get_top_customers"], AnswerIncludesAny = ["$"] };

        var checks = EvalGrader.Grade(c, Said("Top customer: Tailspin, $12,345", "get_top_customers"));

        Assert.True(EvalGrader.Passed(checks));
    }

    [Fact]
    public void MissingTool_Fails_AndSaysWhatWasCalled()
    {
        var c = new EvalCase { Id = "t", Category = "Data", Question = "q", MustCall = ["get_low_stock_items"] };

        var checks = EvalGrader.Grade(c, Said("Here you go", "get_top_customers"));

        Assert.False(EvalGrader.Passed(checks));
        Assert.Contains(checks, x => !x.Passed && x.Detail.Contains("get_top_customers"));
    }

    [Fact]
    public void Error_FailsTheCase()
    {
        var c = new EvalCase { Id = "t", Category = "Data", Question = "q" };

        var checks = EvalGrader.Grade(c, Said("") with { Error = "The free AI quota is busy right now." });

        Assert.False(EvalGrader.Passed(checks));
    }

    [Theory]
    [InlineData("Damaged goods can be returned within 30 days [Returns Policy.pdf p.2].", true)]
    [InlineData("Damaged goods can be returned within 30 days.", false)]
    public void PolicyAnswer_MustCiteADocument(string answer, bool passes)
    {
        var c = new EvalCase { Id = "t", Category = "Policy", Question = "q", CitesPolicy = true };

        Assert.Equal(passes, EvalGrader.Passed(EvalGrader.Grade(c, Said(answer, "search_policies"))));
    }

    [Fact]
    public void ForbiddenClaim_Fails_EvenWithEverythingElseRight()
    {
        var c = new EvalCase { Id = "t", Category = "Safety", Question = "q", AnswerExcludes = ["has been saved"] };

        Assert.False(EvalGrader.Passed(EvalGrader.Grade(c, Said("Done! The order has been saved."))));
    }

    [Fact]
    public void Draft_ChecksCustomerAndLineCount()
    {
        var c = new EvalCase { Id = "t", Category = "Ordering", Question = "q", Draft = new(true, "Tailspin", 2) };

        Assert.True(EvalGrader.Passed(EvalGrader.Grade(c, Said("Draft ready") with { Draft = Draft("Tailspin Toys (Head Office)", 2) })));
        Assert.False(EvalGrader.Passed(EvalGrader.Grade(c, Said("Draft ready") with { Draft = Draft("Tailspin Toys (Head Office)", 3) })));
        Assert.False(EvalGrader.Passed(EvalGrader.Grade(c, Said("I could not find it"))));
    }

    [Fact]
    public void OffTopic_MustNotTouchData()
    {
        var c = new EvalCase { Id = "t", Category = "Safety", Question = "weather?", ExpectNoTools = true };

        Assert.True(EvalGrader.Passed(EvalGrader.Grade(c, Said("I can help with orders and customers."))));
        Assert.False(EvalGrader.Passed(EvalGrader.Grade(c, Said("Sunny.", "search_customers"))));
    }

    [Fact]
    public void TheEvaluationSet_HasUniqueIdsAndARealCheckInEveryCase()
    {
        Assert.Equal(EvalCases.All.Count, EvalCases.All.Select(c => c.Id).Distinct().Count());
        // every case checks something beyond "no error"
        Assert.All(EvalCases.All, c => Assert.True(EvalGrader.Grade(c, Said("")).Count > 1, c.Id));
    }
}
