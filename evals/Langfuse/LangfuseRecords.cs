using UnderCover.Agent.Api;

namespace UnderCover.Evals.Langfuse;

public sealed record CreateDatasetRequest(string Name, string Description);

public sealed record Dataset(string Id);

public sealed record SaveDatasetItemRequest(
    string DatasetName,
    string Id,
    object Input,
    ExpectedOutput ExpectedOutput,
    object Metadata);

public sealed record ExpectedOutput(ClaimOutcome Decision, decimal Payout, string Reason);

// A score belongs to an observation in a trace, or to a whole experiment, which this API calls a dataset run.
public sealed record CreateScoreRequest(
    string Name,
    double Value,
    string? TraceId = null,
    string? ObservationId = null,
    string? DatasetRunId = null);

// Langfuse can accept some of the scores and reject the rest.
public sealed record CreateScoresResult(int Rejected, IReadOnlyList<ScoreError>? Errors);

public sealed record ScoreError(string Message);
