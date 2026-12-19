using System.Net.Http.Json;
using Microsoft.Extensions.AI;

namespace UnderCover.Agent;

public sealed record RunOutcome(bool Completed, string Summary);

public sealed class AgentRunner(HttpClient httpClient, IChatClient chatClient, string modelName, Action<string> log)
{
    public async Task<RunOutcome> RunClaimAsync(string claimId)
    {
        var claim = (await ListClaimsAsync()).FirstOrDefault(c => c.ClaimId == claimId);
        if (claim is not { Status: "waiting" or "in_progress" })
        {
            return new RunOutcome(false, claim is null ? $"There is no claim {claimId}." : $"{claimId} is not waiting. Its status is {claim.Status}.");
        }

        var runId = await StartRunAsync(cap: 1);
        await AddClaimTodoAsync(runId, claimId);
        var result = await WorkClaimAsync(runId, claimId);
        if (result.Status == "waiting")
        {
            result = await WorkClaimAsync(runId, claimId);
        }

        return await FinishAsync(runId, result.Status is not null, result.FormatLine());
    }

    // Replaced by the queue agent in the next phase of docs/PLAN_HARNESS.md.
    public async Task<RunOutcome> RunQueueAsync()
    {
        var waiting = (await ListClaimsAsync()).Where(c => c.Status is "waiting" or "in_progress").ToList();
        var runId = await StartRunAsync(cap: null);
        foreach (var claim in waiting)
        {
            await AddClaimTodoAsync(runId, claim.ClaimId);
            await WorkClaimAsync(runId, claim.ClaimId);
        }

        return await FinishAsync(runId, true, $"{waiting.Count} claims worked.");
    }

    private async Task AddClaimTodoAsync(int runId, string claimId)
    {
        var items = new[] { new { text = $"Work claim {claimId}", claimId } };
        (await httpClient.PostAsJsonAsync($"/api/model-runs/{runId}/todos", new { items })).EnsureSuccessStatusCode();
    }

    private async Task<ClaimRunResult> WorkClaimAsync(int runId, string claimId)
    {
        var result = await new ClaimAgent(httpClient, chatClient, runId).RunAsync(claimId, Guid.NewGuid().ToString("N"));
        log(result.FormatLine());
        return result;
    }

    private async Task<List<ClaimQueueItem>> ListClaimsAsync() =>
        await httpClient.GetFromJsonAsync<List<ClaimQueueItem>>("/api/claims") ?? [];

    private async Task<int> StartRunAsync(int? cap)
    {
        var response = await httpClient.PostAsJsonAsync("/api/model-runs", new { model = modelName, cap });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StartedRun>())!.ModelRunId;
    }

    private async Task<RunOutcome> FinishAsync(int runId, bool completed, string summary)
    {
        var status = completed ? "finished" : "stopped";
        (await httpClient.PostAsJsonAsync($"/api/model-runs/{runId}/finish", new { status, summary })).EnsureSuccessStatusCode();
        return new RunOutcome(completed, summary);
    }

    private sealed record ClaimQueueItem(string ClaimId, string Status);

    private sealed record StartedRun(int ModelRunId);
}
