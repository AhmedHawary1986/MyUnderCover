using System.Net;
using Microsoft.Extensions.DependencyInjection;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Agent.Tools;

namespace UnderCover.Agent;

// Works one claim in a conversation of its own. Every attempt ends in a decision or a recorded failure.
public sealed class ClaimAgent(UnderCoverApiClient api, AgentHarness harness, int modelRunId, TimeSpan? timeLimit = null)
{
    private readonly TimeSpan _timeLimit = timeLimit ?? TimeSpan.FromMinutes(5);

    public async Task<ClaimRunResult> RunAsync(string claimId, string threadId, CancellationToken ct = default)
    {
        try
        {
            await api.StartClaimAsync(claimId, new(threadId, modelRunId), ct);
        }
        catch (ApiException ex)
        {
            return new ClaimRunResult(claimId, null, null, ex.Message);
        }

        var problem = "The agent finished without recording a decision.";
        try
        {
            await WorkAsync(claimId, threadId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            problem = StepText.Shorten(ex.Message);
        }

        return await SettleAsync(claimId, threadId, problem, ct);
    }

    private async Task WorkAsync(string claimId, string threadId, CancellationToken ct)
    {
        var instructions = await api.GetClaimInstructionsAsync(ct);
        var claim = new ClaimContext(api, claimId, threadId, await api.ListSectionsAsync(ct));
        await using var services = new ServiceCollection().AddSingleton(claim).BuildServiceProvider();

        await harness.RunAsync(
            new AgentTask
            {
                Name = nameof(ClaimAgent),
                SessionId = RunTrace.SessionId(modelRunId),
                Instructions = $"{instructions}\n\n{FormatSections(claim.Sections)}",
                Prompt = $"Work claim {claimId} now.",
                Tools = ClaimTools.All,
                Services = services,
                InvokeTool = new ClaimStepRecorder(claim).InvokeAsync,
                RecordModelCall = (call, token) =>
                    api.RecordModelCallAsync(claimId, new(call.Model, call.Provider, call.Cost, call.DurationMs), token),
                TimeLimit = _timeLimit,
            },
            ct);
    }

    // Whatever the agent did, the claim ends decided and paid, or failed with the problem recorded.
    private async Task<ClaimRunResult> SettleAsync(string claimId, string threadId, string problem, CancellationToken ct)
    {
        var claim = await api.GetClaimProgressAsync(claimId, ct);
        if (claim.Decision is null)
        {
            claim = await FailAsync(claimId, threadId, problem, ct);
        }

        return claim switch
        {
            { Decision: null } => new ClaimRunResult(claimId, claim.Status, null, problem),
            { Status: ClaimStatus.Decided, Decision: { Decision: ClaimOutcome.Approve } decision, Payment: null } =>
                new ClaimRunResult(claimId, claim.Status, decision, await PayAsync(claimId, threadId, decision.Payout, ct)),
            _ => new ClaimRunResult(claimId, claim.Status, claim.Decision, null),
        };
    }

    private async Task<ClaimProgress> FailAsync(string claimId, string threadId, string problem, CancellationToken ct)
    {
        try
        {
            await api.FailClaimAsync(claimId, new(threadId, problem), ct);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            // The decision arrived just as the attempt was given up, so it stands.
        }

        return await api.GetClaimProgressAsync(claimId, ct);
    }

    // Returns the problem when the payment fails.
    private async Task<string?> PayAsync(string claimId, string threadId, decimal payout, CancellationToken ct)
    {
        string? problem = null;
        try
        {
            await api.PayClaimAsync(claimId, new(payout), ct);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            // The agent's own payment arrived just as the attempt was given up.
            return null;
        }
        catch (ApiException ex)
        {
            problem = $"payment failed: {ex.Message}";
        }

        var note = problem ?? "The agent stopped before paying, so the approved payout was paid automatically.";
        await api.RecordStepAsync(claimId, new(threadId, StepKind.Note, note), ct);
        return problem;
    }

    private static string FormatSections(IEnumerable<DocumentSection> sections)
    {
        var lists = sections
            .GroupBy(s => s.Document)
            .Select(g => $"### {g.Key}\n\n{string.Join('\n', g.Select(s => $"- `{s.SectionId}`: {s.Title}"))}");
        return $"## Sections you can read\n\n{string.Join("\n\n", lists)}";
    }
}
