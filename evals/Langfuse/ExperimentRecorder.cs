using System.Diagnostics;
using System.Text.Json;
using UnderCover.Agent.Harness;
using UnderCover.Evals.Scoring;

namespace UnderCover.Evals.Langfuse;

// Keeps one run of an experiment in Langfuse: each claim's trace and the scores.
// Langfuse builds the experiment from the attributes on the traces.
public sealed class ExperimentRecorder(LangfuseApiClient api, string datasetId, string runName, string description)
{
    private readonly string _experimentId = Guid.NewGuid().ToString();
    private readonly List<CreateScoreRequest> _claimScores = [];

    // Decides the claim inside a trace of its own.
    public async Task<AgentAnswer> TraceAsync(EvalCase evalCase, Func<Task<AgentAnswer>> decide)
    {
        using var span = AgentHarness.Telemetry.StartActivity("experiment-item-task")!;
        span.SetTag("langfuse.environment", "sdk-experiment")
            .SetTag("langfuse.session.id", runName)
            .SetTag("langfuse.observation.input", evalCase.Claim.GetRawText())
            .SetTag("langfuse.experiment.id", _experimentId)
            .SetTag("langfuse.experiment.name", runName)
            .SetTag("langfuse.experiment.description", description)
            .SetTag("langfuse.experiment.dataset.id", datasetId)
            .SetTag("langfuse.experiment.item.id", evalCase.ClaimId)
            .SetTag("langfuse.experiment.item.root_observation_id", span.SpanId.ToHexString())
            .SetTag("langfuse.experiment.item.expected_output", JsonSerializer.Serialize(HarderClaimsDataset.ExpectedOutputOf(evalCase), LangfuseApiClient.Json));

        AgentAnswer answer;
        try
        {
            answer = await decide();
        }
        catch (Exception ex)
        {
            span.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }

        span.SetTag("langfuse.observation.output", JsonSerializer.Serialize(answer, LangfuseApiClient.Json));
        KeepScores(new ScoredClaim(evalCase.Expected, answer), span);
        return answer;
    }

    // Sent once the run is over, so a failure here loses none of the agent's answers.
    public async Task SaveScoresAsync(IEnumerable<Score> runScores)
    {
        var scores = runScores
            .Where(s => !double.IsNaN(s.Value))
            .Select(s => new CreateScoreRequest(s.Name, s.Value, DatasetRunId: _experimentId));
        await api.CreateScoresAsync([.. _claimScores, .. scores]);
    }

    private void KeepScores(ScoredClaim claim, Activity span)
    {
        var (traceId, spanId) = (span.TraceId.ToHexString(), span.SpanId.ToHexString());
        _claimScores.Add(new("right", claim.IsRight ? 1 : 0, traceId, spanId));
        _claimScores.Add(new("mistake_cost", (double)claim.MistakeCost, traceId, spanId));
    }
}
