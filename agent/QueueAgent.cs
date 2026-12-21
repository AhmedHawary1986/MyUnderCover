using Microsoft.Extensions.DependencyInjection;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Agent.Tools;

namespace UnderCover.Agent;

// Plans and runs the queue. It hands each claim to a ClaimAgent and sees one line back, never the claim itself.
public sealed class QueueAgent(UnderCoverApiClient api, AgentHarness harness, RunContext run)
{
    private const int BaseToolRounds = 40;
    private const int ToolRoundsPerClaim = 4;

    // One pass is one conversation. Returns the agent's closing summary.
    public async Task<string> RunPassAsync(int claimsRemaining)
    {
        await using var services = new ServiceCollection().AddSingleton(run).BuildServiceProvider();
        return await harness.RunAsync(new AgentTask
        {
            Name = nameof(QueueAgent),
            SessionId = RunTrace.SessionId(run.ModelRunId),
            Instructions = await api.GetQueueInstructionsAsync(),
            Prompt = $"Work the queue now. This run can still work {claimsRemaining} claims.",
            Tools = QueueTools.All,
            Services = services,
            InvokeTool = ToolInvoker.InvokeAsync,
            RecordModelCall = (call, ct) =>
                api.RecordRunModelCallAsync(run.ModelRunId, new(call.Cost, call.DurationMs), ct),
            MaxToolRounds = BaseToolRounds + (claimsRemaining * ToolRoundsPerClaim),
        });
    }
}
