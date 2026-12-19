using System.Net.Http.Json;
using Microsoft.Extensions.AI;

namespace UnderCover.Agent;

public sealed record RunOutcome(bool Completed, string Summary);

public sealed class AgentRunner(HttpClient httpClient, IChatClient chatClient, string modelName, Action<string> log)
{
    private const int MaxPassesWithoutProgress = 3;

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

    // The queue agent plans and works the queue. This loop makes sure it misses nothing and recovers when it fails.
    public async Task<RunOutcome> RunQueueAsync(int? cap)
    {
        if (!(await ListClaimsAsync()).Any(c => c.Status is "waiting" or "in_progress"))
        {
            return new RunOutcome(true, "No claims are waiting.");
        }

        var runId = await StartRunAsync(cap);
        var queueAgent = new QueueAgent(httpClient, chatClient, runId, log);
        var run = await GetRunAsync();
        var summary = string.Empty;
        var passesWithoutProgress = 0;
        while (run.ClaimsRemaining > 0 && passesWithoutProgress < MaxPassesWithoutProgress)
        {
            var attemptedBefore = queueAgent.ClaimsAttempted;
            try
            {
                summary = await queueAgent.RunPassAsync(run.ClaimsRemaining);
            }
            catch (Exception ex)
            {
                summary = string.Empty;
                log($"The queue agent failed: {ex.Message}");
            }

            passesWithoutProgress = queueAgent.ClaimsAttempted > attemptedBefore ? 0 : passesWithoutProgress + 1;
            run = await GetRunAsync();
        }

        var completed = run.ClaimsRemaining == 0;
        if (!completed || string.IsNullOrWhiteSpace(summary))
        {
            summary = Summarize(run, completed);
        }

        return await FinishAsync(runId, completed, summary);
    }

    private static string Summarize(CurrentRun run, bool completed)
    {
        var claims = run.TodoItems.Where(t => t.ClaimId is not null).ToList();
        var leftForHandler = claims.Where(t => t.Status == "left_for_handler").Select(t => t.ClaimId).ToList();
        var summary = $"{claims.Count(t => t.Status == "done")} claims decided. Left for a handler: {(leftForHandler.Count == 0 ? "none" : string.Join(", ", leftForHandler))}.";
        return completed
            ? summary
            : $"The run stopped after {MaxPassesWithoutProgress} passes with no progress. {summary} {run.ClaimsRemaining} claims it could have worked are still waiting.";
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

    private async Task<CurrentRun> GetRunAsync() =>
        (await httpClient.GetFromJsonAsync<CurrentRun>("/api/model-runs/current"))!;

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

    private sealed record CurrentRun(int ClaimsRemaining, List<TodoEntry> TodoItems);

    private sealed record TodoEntry(string? ClaimId, string Status);
}
