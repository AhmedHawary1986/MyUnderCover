using UnderCover.Evals.Langfuse;
using UnderCover.Evals.Scoring;

namespace UnderCover.Evals;

public sealed record Experiment(string Name, string Description, EvalAgent Agent);

// Runs an experiment on every claim, one at a time. Without Langfuse the scores only go to the log.
public sealed class ExperimentRunner(LangfuseApiClient? langfuse, string? datasetId, Action<string> log)
{
    // Returns the claims scored. A claim whose attempt fails is logged and left out of the scores.
    public async Task<IReadOnlyList<ScoredClaim>> RunAsync(Experiment experiment, IReadOnlyList<EvalCase> cases)
    {
        var runName = $"{experiment.Name} - {DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ}";
        var recorder = langfuse is null ? null : new ExperimentRecorder(langfuse, datasetId!, runName, experiment.Description);
        log(runName);

        var claims = new List<ScoredClaim>();
        foreach (var evalCase in cases)
        {
            Task<AgentAnswer> Decide() => experiment.Agent.DecideAsync(evalCase, runName);
            try
            {
                var answer = await (recorder is null ? Decide() : recorder.TraceAsync(evalCase, Decide));
                claims.Add(new ScoredClaim(evalCase.Expected, answer));
                log($"{evalCase.ClaimId}: {ScoreReport.FormatAnswer(answer)}");
            }
            catch (Exception ex)
            {
                log($"{evalCase.ClaimId}: failed, not scored: {ex.Message}");
            }
        }

        log($"{claims.Count} of {cases.Count} claims scored\n");
        if (recorder is not null && claims.Count > 0)
        {
            await recorder.SaveScoresAsync(RunScores.For(claims));
        }

        return claims;
    }
}
