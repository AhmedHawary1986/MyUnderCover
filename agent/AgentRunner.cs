using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Agent.Tools;

namespace UnderCover.Agent;

public sealed record RunOutcome(bool Completed, string Summary);

// Starts a run, sees it through and records how it ended.
public sealed class AgentRunner(UnderCoverApiClient api, AgentHarness harness, string modelName, Action<string> log)
{
    public async Task<RunOutcome> RunClaimAsync(string claimId)
    {
        var claim = (await api.ListClaimsAsync()).FirstOrDefault(c => c.ClaimId == claimId);
        if (claim is null)
        {
            return new RunOutcome(false, $"There is no claim {claimId}.");
        }

        if (!CanBeWorked(claim))
        {
            return new RunOutcome(false, $"{claimId} is not waiting. Its status is {claim.Status.ToWireName()}.");
        }

        var run = await StartRunAsync(cap: 1);
        using var trace = new RunTrace(run.ModelRunId, $"Work claim {claimId}");
        await api.AddTodoItemsAsync(run.ModelRunId, new([new($"Work claim {claimId}", claimId)]));
        var result = await run.WorkClaimAsync(claimId);
        if (result.Status == ClaimStatus.Waiting)
        {
            result = await run.WorkClaimAsync(claimId);
        }

        return await FinishAsync(trace, run.ModelRunId, result.Status is not null, result.FormatLine());
    }

    public async Task<RunOutcome> RunQueueAsync(int? cap)
    {
        if (!(await api.ListClaimsAsync()).Any(CanBeWorked))
        {
            return new RunOutcome(true, "No claims are waiting.");
        }

        var run = await StartRunAsync(cap);
        using var trace = new RunTrace(run.ModelRunId, cap is null ? "Work the queue" : $"Work the queue, at most {cap} claims");
        var queueAgent = new QueueAgent(api, harness, run);
        var passes = new PassLoop(ex => Log($"The queue agent failed: {ex.Message}"));
        var summary = await passes.RunAsync(
            countRemaining: async () => (await api.GetCurrentRunAsync()).ClaimsRemaining,
            runPass: queueAgent.RunPassAsync,
            countAttempts: () => run.ClaimsAttempted);

        var current = await api.GetCurrentRunAsync();
        var completed = current.ClaimsRemaining == 0;
        return await FinishAsync(
            trace,
            run.ModelRunId,
            completed,
            completed && !string.IsNullOrWhiteSpace(summary) ? summary : Summarize(current));
    }

    // Starting a run puts back a claim that an earlier run left in progress.
    private static bool CanBeWorked(ClaimQueueItem claim) =>
        claim.Status is ClaimStatus.Waiting or ClaimStatus.InProgress;

    private static string Summarize(CurrentRun run)
    {
        var decided = run.TodoItems.Count(t => t is { ClaimId: not null, Status: TodoStatus.Done });
        var leftForHandler = run.TodoItems.Where(t => t.Status == TodoStatus.LeftForHandler).Select(t => t.ClaimId).ToList();
        var summary = $"{decided} claims decided. Left for a handler: {(leftForHandler.Count == 0 ? "none" : string.Join(", ", leftForHandler))}.";
        return run.ClaimsRemaining == 0
            ? summary
            : $"The run stopped after {PassLoop.MaxPassesWithoutProgress} passes with no progress. {summary} {run.ClaimsRemaining} claims it could have worked are still waiting.";
    }

    private async Task<RunContext> StartRunAsync(int? cap)
    {
        var started = await api.StartRunAsync(new(modelName, cap));
        return new RunContext(api, new ClaimAgent(api, harness, started.ModelRunId), started.ModelRunId, Log);
    }

    private async Task<RunOutcome> FinishAsync(RunTrace trace, int runId, bool completed, string summary)
    {
        trace.Finish(completed, summary);
        await api.FinishRunAsync(runId, new(completed ? RunStatus.Finished : RunStatus.Stopped, summary));
        return new RunOutcome(completed, summary);
    }

    private void Log(string line)
    {
        log(line);
        RunTrace.Log(line);
    }
}
