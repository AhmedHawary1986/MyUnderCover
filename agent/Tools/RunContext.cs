using UnderCover.Agent.Api;

namespace UnderCover.Agent.Tools;

// What the queue tools share for the length of one run.
public sealed class RunContext(UnderCoverApiClient api, ClaimAgent claimAgent, int modelRunId, Action<string> log)
{
    public UnderCoverApiClient Api { get; } = api;

    public int ModelRunId { get; } = modelRunId;

    public int ClaimsAttempted { get; private set; }

    public async Task<ClaimRunResult> WorkClaimAsync(string claimId, CancellationToken ct = default)
    {
        var result = await claimAgent.RunAsync(claimId, Guid.NewGuid().ToString("N"), ct);
        if (result.Status is not null)
        {
            ClaimsAttempted++;
        }

        log(result.FormatLine());
        return result;
    }
}
