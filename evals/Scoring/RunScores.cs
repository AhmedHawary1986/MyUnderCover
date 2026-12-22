using UnderCover.Agent.Api;

namespace UnderCover.Evals.Scoring;

// Value is NaN when the score has no meaning for the run, such as precision when nothing was approved.
public sealed record Score(string Name, double Value);

public static class RunScores
{
    public static IReadOnlyList<Score> For(IReadOnlyList<ScoredClaim> claims) =>
    [
        new("decision_accuracy", Share(claims, c => c.DecisionMatches)),
        new("accuracy", Share(claims, c => c.IsRight)),
        new("precision", Share(claims.Where(AgentApproved), HandlerApproved)),
        new("recall", Share(claims.Where(HandlerApproved), AgentApproved)),
        new("kappa", Kappa(claims)),
        new("cost_of_mistakes", (double)claims.Sum(c => c.MistakeCost)),
        new("straight_through", Share(claims, c => c.Answer.Decision != ClaimOutcome.Refer)),
        new("llm_cost", (double)claims.Sum(c => c.Answer.Cost)),
    ];

    // Each score averaged over the runs where it has a meaning.
    public static IReadOnlyList<Score> Average(IEnumerable<IReadOnlyList<ScoredClaim>> runs) =>
        runs.SelectMany(For)
            .GroupBy(s => s.Name, s => s.Value)
            .Select(g => new Score(g.Key, g.Where(v => !double.IsNaN(v)).DefaultIfEmpty(double.NaN).Average()))
            .ToList();

    // Cohen's kappa: how much more often the agent agrees with the handlers than it would by chance.
    private static double Kappa(IReadOnlyList<ScoredClaim> claims)
    {
        var observed = Share(claims, c => c.DecisionMatches);
        var byChance = Enum.GetValues<ClaimOutcome>().Sum(outcome =>
            Share(claims, c => c.Answer.Decision == outcome) * Share(claims, c => c.Expected.Decision == outcome));
        return (observed - byChance) / (1 - byChance);
    }

    private static bool AgentApproved(ScoredClaim claim) => claim.Answer.Decision == ClaimOutcome.Approve;

    private static bool HandlerApproved(ScoredClaim claim) => claim.Expected.Decision == ClaimOutcome.Approve;

    private static double Share(IEnumerable<ScoredClaim> claims, Func<ScoredClaim, bool> matches) =>
        claims.Select(c => matches(c) ? 1.0 : 0.0).DefaultIfEmpty(double.NaN).Average();
}
