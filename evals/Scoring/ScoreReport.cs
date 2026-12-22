using System.Globalization;
using System.Text;
using UnderCover.Agent.Api;

namespace UnderCover.Evals.Scoring;

// The scores as text for the console.
public static class ScoreReport
{
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public static string FormatAnswer(AgentAnswer answer) => $"{answer.Decision.ToWireName()} {Dollars(answer.Payout)}";

    // The handler's decision on each row and the agent's in each column.
    public static string FormatConfusionMatrix(string title, IReadOnlyList<ScoredClaim> claims)
    {
        var outcomes = Enum.GetValues<ClaimOutcome>();
        var text = new StringBuilder($"{title}: confusion matrix\n{"handler \\ agent",-18}");
        text.AppendJoin(string.Empty, outcomes.Select(o => $"{o.ToWireName(),9}")).Append('\n');
        foreach (var handler in outcomes)
        {
            var counts = outcomes.Select(agent => claims.Count(c => c.Expected.Decision == handler && c.Answer.Decision == agent));
            text.Append($"{handler.ToWireName(),-18}").AppendJoin(string.Empty, counts.Select(n => $"{n,9}")).Append('\n');
        }

        return text.ToString();
    }

    public static string FormatMistakes(string title, IReadOnlyList<ScoredClaim> claims)
    {
        var mistakes = claims.Where(c => !c.IsRight).OrderBy(c => c.Expected.ClaimId).ToList();
        var lines = mistakes.Select(c =>
            $"{c.Expected.ClaimId}: {FormatAnswer(c.Answer)}, handler {c.Expected.Decision.ToWireName()} {Dollars(c.Expected.Payout)}\n  {c.Answer.Rationale}\n");
        return $"{title}: {mistakes.Count} of {claims.Count} with the wrong decision or amount\n{string.Concat(lines)}";
    }

    public static string FormatComparison(IReadOnlyList<(string Name, IReadOnlyList<Score> Scores)> experiments)
    {
        var text = new StringBuilder($"{"score",-18}").AppendJoin(string.Empty, experiments.Select(e => $"{e.Name,14}")).Append('\n');
        for (var i = 0; i < experiments[0].Scores.Count; i++)
        {
            text.Append($"{experiments[0].Scores[i].Name,-18}")
                .AppendJoin(string.Empty, experiments.Select(e => $"{FormatValue(e.Scores[i].Value),14}"))
                .Append('\n');
        }

        return text.ToString();
    }

    private static string FormatValue(double value) => double.IsNaN(value) ? "n/a" : value.ToString("0.000", UsCulture);

    private static string Dollars(decimal amount) => amount.ToString("C2", UsCulture);
}
