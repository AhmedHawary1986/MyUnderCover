using UnderCover.Agent.Api;
using UnderCover.Evals;
using UnderCover.Evals.Scoring;
using Xunit;

namespace UnderCover.Agent.Tests;

public class EvalScoringTests
{
    [Theory]
    [InlineData(ClaimOutcome.Approve, 101, ClaimOutcome.Approve, 100, true, 1)]
    [InlineData(ClaimOutcome.Approve, 130, ClaimOutcome.Approve, 100, false, 30)]
    [InlineData(ClaimOutcome.Decline, 0, ClaimOutcome.Decline, 0, true, 0)]
    [InlineData(ClaimOutcome.Decline, 0, ClaimOutcome.Approve, 100, false, 1500)]
    [InlineData(ClaimOutcome.Decline, 0, ClaimOutcome.Refer, 0, false, 1500)]
    [InlineData(ClaimOutcome.Approve, 420, ClaimOutcome.Refer, 0, false, 420)]
    [InlineData(ClaimOutcome.Refer, 0, ClaimOutcome.Approve, 100, false, 50)]
    public void EachMistakeHasItsCost(
        ClaimOutcome agent, decimal agentPayout, ClaimOutcome handler, decimal handlerPayout, bool right, decimal cost)
    {
        var claim = Scored(agent, agentPayout, handler, handlerPayout);

        Assert.Equal((right, cost), (claim.IsRight, claim.MistakeCost));
    }

    [Fact]
    public void ApprovingEverythingIsNoBetterThanChance()
    {
        var scores = Named(RunScores.For(AnswerAll(ClaimOutcome.Approve)));

        Assert.Equal(0.56, scores["decision_accuracy"], 6);
        Assert.Equal(0, scores["kappa"], 6);
        Assert.Equal((1.0, 1.0), (scores["recall"], scores["straight_through"]));
        Assert.Equal(0.56, scores["precision"], 6);
    }

    [Fact]
    public void ReferringEverythingCostsAHandlersTime()
    {
        var scores = Named(RunScores.For(AnswerAll(ClaimOutcome.Refer)));

        Assert.Equal((0.0, 950.0), (scores["straight_through"], scores["cost_of_mistakes"]));
        Assert.Equal(double.NaN, scores["precision"]);
    }

    [Fact]
    public void AveragesLeaveOutRunsWhereAScoreHasNoMeaning()
    {
        List<ScoredClaim> approved = [Scored(ClaimOutcome.Approve, 100, ClaimOutcome.Approve, 100)];
        List<ScoredClaim> referred = [Scored(ClaimOutcome.Refer, 0, ClaimOutcome.Approve, 100)];

        var scores = Named(RunScores.Average([approved, referred]));

        Assert.Equal((1.0, 0.5), (scores["precision"], scores["accuracy"]));
    }

    [Fact]
    public void TheReportShowsTheMatrixTheMistakesAndTheComparison()
    {
        List<ScoredClaim> claims =
        [
            Scored(ClaimOutcome.Approve, 100, ClaimOutcome.Approve, 100),
            Scored(ClaimOutcome.Refer, 0, ClaimOutcome.Approve, 1234.5m),
        ];

        Assert.Contains("approve                   1        0        1", ScoreReport.FormatConfusionMatrix("Test", claims));
        var mistakes = ScoreReport.FormatMistakes("Test", claims);
        Assert.Contains("1 of 2 with the wrong decision or amount", mistakes);
        Assert.Contains("refer $0.00, handler approve $1,234.50\n  Because.", mistakes);
        var comparison = ScoreReport.FormatComparison([("One", RunScores.For(claims)), ("Two", RunScores.For([]))]);
        Assert.Matches(@"accuracy +0\.500 +n/a", comparison);
    }

    private static List<ScoredClaim> AnswerAll(ClaimOutcome decision) =>
        EvalData.LoadHarderClaims().Select(c => new ScoredClaim(c.Expected, new AgentAnswer(decision, 0, "Same for all.", 0))).ToList();

    private static Dictionary<string, double> Named(IEnumerable<Score> scores) => scores.ToDictionary(s => s.Name, s => s.Value);

    private static ScoredClaim Scored(ClaimOutcome agent, decimal agentPayout, ClaimOutcome handler, decimal handlerPayout) =>
        new(new HandlerDecision("CLM-1", handler, handlerPayout, "Handler's reason.", false), new AgentAnswer(agent, agentPayout, "Because.", 0));
}
