using System.ComponentModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;

namespace UnderCover.Agent.Tools;

public static class ClaimTools
{
    public const string ReadSection = "read_section";

    public static IReadOnlyList<AITool> All { get; } =
    [
        StrictTool.Create(GetClaimAsync, "get_claim"),
        StrictTool.Create(GetPolicyAsync, "get_policy"),
        StrictTool.Create(GetClaimHistoryAsync, "get_claim_history"),
        StrictTool.Create(ReadSectionAsync, ReadSection),
        StrictTool.Create(RecordDecisionAsync, "record_decision"),
        StrictTool.Create(PayClaimAsync, "pay_claim"),
    ];

    [Description("Reads a claim in full, including story, items, and supporting documents.")]
    private static Task<ClaimFile> GetClaimAsync(
        [Description("The claim ID, e.g. CLM-1001.")] string id,
        IServiceProvider services,
        CancellationToken ct) =>
        Claim(services).Api.GetClaimFileAsync(id, ct);

    [Description("Reads a policy with its plan limits and add-ons.")]
    private static Task<Policy> GetPolicyAsync(
        [Description("The policy ID, e.g. POL-2001.")] string policyId,
        IServiceProvider services,
        CancellationToken ct) =>
        Claim(services).Api.GetPolicyAsync(policyId, ct);

    [Description("Reads a customer's earlier claims and their claims on our platform, including this one, with filing dates.")]
    private static Task<ClaimHistory> GetClaimHistoryAsync(
        [Description("The customer ID, e.g. CUS-3001.")] string customerId,
        IServiceProvider services,
        CancellationToken ct) =>
        Claim(services).Api.GetClaimHistoryAsync(customerId, ct);

    [Description("Reads one section or topic of the claims manual or the policy wording.")]
    private static Task<string> ReadSectionAsync(
        [Description("The section id from the list, e.g. manual-9 or wording-3.")] string sectionId,
        IServiceProvider services,
        CancellationToken ct) =>
        Claim(services).Api.ReadSectionAsync(sectionId, ct);

    [Description("Records the final decision on the claim.")]
    private static Task<ClaimDecision> RecordDecisionAsync(
        [Description("approve, decline, or refer")] ClaimOutcome decision,
        [Description("Approved payout in USD, or 0 for decline/refer")] decimal payout,
        [Description("Step-by-step payout calculation")] string calculation,
        [Description("Two or three plain sentences explaining the decision, which a customer could follow")] string reason,
        [Description("The section of the policy wording relied on, by number and title, such as Section 3, Trip Delay. Add the manual section if it settled the question")] string policySection,
        IServiceProvider services,
        CancellationToken ct)
    {
        var claim = Claim(services);
        return claim.Api.RecordDecisionAsync(
            claim.ClaimId,
            new(decision, payout, calculation, reason, policySection, claim.ThreadId),
            ct);
    }

    [Description("Pays an approved claim with the exact approved payout amount. Refused while a handler's sign-off is needed.")]
    private static Task<ClaimPayment> PayClaimAsync(
        [Description("Exact approved payout in USD")] decimal amount,
        IServiceProvider services,
        CancellationToken ct)
    {
        var claim = Claim(services);
        return claim.Api.PayClaimAsync(claim.ClaimId, new(amount), ct);
    }

    private static ClaimContext Claim(IServiceProvider services) => services.GetRequiredService<ClaimContext>();
}
