using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace UnderCover.Agent;

// Status is the claim's status after the attempt, or null when the backend refused to start it.
public sealed record ClaimRunResult(string ClaimId, string? Status, string? Decision, decimal Payout, string? Problem)
{
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public string FormatLine()
    {
        if (Status is null)
        {
            return $"{ClaimId} | not started: {Problem}";
        }

        if (Decision is null)
        {
            var next = Status switch
            {
                "waiting" => "back in the queue",
                "needs_handler" => "left for a handler",
                _ => Status,
            };
            return $"{ClaimId} | failed: {Problem} | {next}";
        }

        var line = $"{ClaimId} | {Decision} | {Payout.ToString("C2", UsCulture)} | {Status}";
        return Problem is null ? line : $"{line} | {Problem}";
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<ClaimOutcome>))]
public enum ClaimOutcome
{
    [JsonStringEnumMemberName("approve")]
    Approve,
    [JsonStringEnumMemberName("decline")]
    Decline,
    [JsonStringEnumMemberName("refer")]
    Refer,
}

// Works one claim in a conversation of its own. Every attempt ends in a decision or a recorded failure.
public sealed class ClaimAgent(HttpClient httpClient, IChatClient chatClient, int modelRunId, TimeSpan? timeLimit = null)
{
    private const int MaxReasonLength = 300;

    private readonly TimeSpan _timeLimit = timeLimit ?? TimeSpan.FromMinutes(5);

    public async Task<ClaimRunResult> RunAsync(
        string claimId,
        string threadId,
        CancellationToken cancellationToken = default)
    {
        var start = await httpClient.PostAsJsonAsync(
            $"/api/claims/{Uri.EscapeDataString(claimId)}/start",
            new { threadId, modelRunId },
            cancellationToken);
        if (!start.IsSuccessStatusCode)
        {
            return new ClaimRunResult(claimId, null, null, 0m, await start.ReadReasonAsync(cancellationToken));
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_timeLimit);
        var problem = "The agent finished without recording a decision.";
        try
        {
            await WorkAsync(claimId, threadId, limit.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            problem = limit.IsCancellationRequested
                ? $"The attempt took longer than {_timeLimit.TotalMinutes:0.##} minutes."
                : Shorten(ex.Message);
        }

        return await SettleAsync(claimId, threadId, problem, cancellationToken);
    }

    private async Task WorkAsync(string claimId, string threadId, CancellationToken ct)
    {
        var instructions = await httpClient.GetStringAsync("/api/agent/instructions/claim", ct);
        var sections = await httpClient.GetFromJsonAsync<List<SectionInfo>>("/api/documents/sections", ct) ?? [];

        using var client = AgentChat.Create(
            chatClient,
            (call, callToken) => httpClient.PostAsJsonAsync($"/api/claims/{claimId}/model-calls", call, callToken),
            configure => configure.FunctionInvoker = async (context, toolToken) =>
            {
                try
                {
                    return await context.Function.InvokeAsync(context.Arguments, toolToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await RecordStepAsync(claimId, threadId, "tool_result", $"{context.Function.Name} failed: {Shorten(ex.Message)}", ct);
                    throw;
                }
            });

        await client.GetResponseAsync(
            [
                new(ChatRole.System, $"{instructions}\n\n{ListSections(sections)}"),
                new(ChatRole.User, $"Work claim {claimId} now."),
            ],
            AgentChat.CreateOptions(CreateTools(claimId, threadId, sections, ct)),
            ct);
    }

    private async Task<ClaimRunResult> SettleAsync(string claimId, string threadId, string problem, CancellationToken ct)
    {
        var claim = await ReadClaimAsync(claimId, ct);
        if (claim.Decision is null)
        {
            var failure = await httpClient.PostAsJsonAsync($"/api/claims/{claimId}/fail", new { threadId, reason = problem }, ct);

            // A refusal here means the decision arrived just as the attempt was given up, so it stands.
            claim = await ReadClaimAsync(claimId, ct);
            if (failure.IsSuccessStatusCode || claim.Decision is null)
            {
                return new ClaimRunResult(claimId, claim.Status, null, 0m, problem);
            }
        }

        string? paymentProblem = null;
        if (claim is { Status: "decided", Decision.Decision: "approve", Payment: null })
        {
            var payment = await httpClient.PostAsJsonAsync($"/api/claims/{claimId}/payments", new { amount = claim.Decision.Payout }, ct);
            paymentProblem = payment.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict
                ? null
                : $"payment failed: {await payment.ReadReasonAsync(ct)}";
            await RecordStepAsync(
                claimId,
                threadId,
                "note",
                paymentProblem ?? "The agent stopped before paying, so the approved payout was paid automatically.",
                ct);
        }

        return new ClaimRunResult(claimId, claim.Status, claim.Decision.Decision, claim.Decision.Payout, paymentProblem);
    }

    private async Task<ClaimSnapshot> ReadClaimAsync(string claimId, CancellationToken ct) =>
        (await httpClient.GetFromJsonAsync<ClaimSnapshot>($"/api/claims/{claimId}", ct))!;

    private Task RecordStepAsync(string claimId, string threadId, string kind, string text, CancellationToken ct) =>
        httpClient.PostAsJsonAsync($"/api/claims/{claimId}/steps", new { threadId, kind, text }, ct);

    private static string Shorten(string text)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length > MaxReasonLength ? line[..MaxReasonLength] + "..." : line;
    }

    private static string ListSections(List<SectionInfo> sections)
    {
        var lists = sections
            .GroupBy(s => s.Document)
            .Select(g => $"### {g.Key}\n\n{string.Join('\n', g.Select(s => $"- `{s.SectionId}`: {s.Title}"))}");
        return $"## Sections you can read\n\n{string.Join("\n\n", lists)}";
    }

    private List<AITool> CreateTools(string claimId, string threadId, List<SectionInfo> sections, CancellationToken ct)
    {
        Task RecordAsync(string kind, string text) => RecordStepAsync(claimId, threadId, kind, text, ct);

        async Task<string> InvokeAsync(string name, string argsSummary, Func<Task<HttpResponseMessage>> action)
        {
            await RecordAsync("tool_call", $"{name}({argsSummary})");
            var output = await (await action()).ReadForModelAsync(ct);
            await RecordAsync("tool_result", $"{name}: {Shorten(output)}");
            return output;
        }

        [Description("Reads a claim in full, including story, items, and supporting documents.")]
        Task<string> GetClaimAsync([Description("The claim ID, e.g. CLM-1001.")] string id) =>
            InvokeAsync("get_claim", id, () => httpClient.GetAsync($"/api/claims/{Uri.EscapeDataString(id)}/file", ct));

        [Description("Reads a policy with its plan limits and add-ons.")]
        Task<string> GetPolicyAsync([Description("The policy ID, e.g. POL-2001.")] string policyId) =>
            InvokeAsync("get_policy", policyId, () => httpClient.GetAsync($"/api/policies/{Uri.EscapeDataString(policyId)}", ct));

        [Description("Reads a customer's earlier claims and their claims on our platform, with filing dates.")]
        Task<string> GetClaimHistoryAsync([Description("The customer ID, e.g. CUS-3001.")] string customerId) =>
            InvokeAsync("get_claim_history", customerId, () => httpClient.GetAsync($"/api/customers/{Uri.EscapeDataString(customerId)}/claim-history", ct));

        [Description("Reads one section or topic of the claims manual or the policy wording.")]
        async Task<string> ReadSectionAsync([Description("The section id from the list, e.g. manual-9 or wording-3.")] string sectionId)
        {
            await RecordAsync("tool_call", $"read_section({sectionId})");
            var response = await httpClient.GetAsync($"/api/documents/sections/{Uri.EscapeDataString(sectionId)}", ct);
            var output = await response.ReadForModelAsync(ct);
            var section = sections.FirstOrDefault(s => s.SectionId == sectionId);
            await (response.IsSuccessStatusCode && section is not null
                ? RecordAsync("section_read", $"{section.Document}: {section.Title}")
                : RecordAsync("tool_result", $"read_section: {output}"));
            return output;
        }

        [Description("Records the final decision on the claim.")]
        Task<string> RecordDecisionAsync(
            [Description("approve, decline, or refer")] ClaimOutcome decision,
            [Description("Approved payout in USD, or 0 for decline/refer")] decimal payout,
            [Description("Step-by-step payout calculation")] string calculation,
            [Description("Two or three sentences explaining the decision")] string reason,
            [Description("The section of the policy wording relied on, and the manual section if it settled the question")] string policySection) =>
            InvokeAsync("record_decision", $"{decision.ToString().ToLowerInvariant()}, ${payout:F2}", () => httpClient.PostAsJsonAsync(
                $"/api/claims/{claimId}/decision",
                new { decision, payout, calculation, reason, policySection, threadId },
                ct));

        [Description("Pays an approved claim with the exact approved payout amount.")]
        Task<string> PayClaimAsync([Description("Exact approved payout in USD")] decimal amount) =>
            InvokeAsync("pay_claim", $"${amount:F2}", () => httpClient.PostAsJsonAsync($"/api/claims/{claimId}/payments", new { amount }, ct));

        return
        [
            AgentChat.CreateStrictTool(GetClaimAsync, "get_claim"),
            AgentChat.CreateStrictTool(GetPolicyAsync, "get_policy"),
            AgentChat.CreateStrictTool(GetClaimHistoryAsync, "get_claim_history"),
            AgentChat.CreateStrictTool(ReadSectionAsync, "read_section"),
            AgentChat.CreateStrictTool(RecordDecisionAsync, "record_decision"),
            AgentChat.CreateStrictTool(PayClaimAsync, "pay_claim"),
        ];
    }

    private sealed record SectionInfo(string SectionId, string Document, string Title);

    private sealed record ClaimSnapshot(string Status, DecisionSnapshot? Decision, PaymentSnapshot? Payment);

    private sealed record DecisionSnapshot(string Decision, decimal Payout);

    private sealed record PaymentSnapshot(decimal Amount);
}
