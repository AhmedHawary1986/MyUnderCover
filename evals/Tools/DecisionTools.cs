using System.ComponentModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Evals.Payout;

namespace UnderCover.Evals.Tools;

public static class DecisionTools
{
    public static AITool RecordDecision { get; } = StrictTool.Create(RecordTheDecision, "record_decision");

    public static AITool CalculatePayout { get; } = StrictTool.Create(CalculateThePayout, "calculate_payout");

    // The rationale comes first, so the model writes its reasons before it decides.
    [Description("Records the decision on the claim in the claims system.")]
    private static string RecordTheDecision(
        [Description("2-3 sentences to explain the decision along with the relevant section of the policy")] string rationale,
        [Description("The decision on the claim")] ClaimOutcome decision,
        [Description("The amount to pay in US dollars, or 0 for a decline or a referral")] decimal payout,
        IServiceProvider services)
    {
        var context = Context(services);
        if (context.Decision is not null)
        {
            return "A decision is already recorded on this claim, and decisions are final";
        }

        if (decision == ClaimOutcome.Approve && payout <= 0)
        {
            return "An approval needs a payout above zero";
        }

        context.Decision = new RecordedDecision(decision, payout, rationale);
        return $"Recorded {decision.ToWireName()}";
    }

    [Description("Works out the payout on an approved claim with UnderCover's payout rules. Returns the calculation, the payout and whether it needs sign-off.")]
    private static PayoutResult CalculateThePayout(
        [Description("The benefit the claim is paid under")] Benefit benefit,
        [Description("The covered items and expenses, one for each line of the claim, with any excluded ones left out. A pair or a set counts as one item")] List<PayoutLine> lines,
        [Description("Anything a carrier, hotel or other party has paid or refunded for the same loss, or 0")] decimal paidByOthers,
        IServiceProvider services)
    {
        var context = Context(services);
        return context.Rules.WorkOut(context.Policy, benefit, lines, paidByOthers);
    }

    private static DecisionContext Context(IServiceProvider services) => services.GetRequiredService<DecisionContext>();
}
