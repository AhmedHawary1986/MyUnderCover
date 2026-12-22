using UnderCover.Agent.Api;
using UnderCover.Evals.Payout;

namespace UnderCover.Evals.Tools;

public sealed record RecordedDecision(ClaimOutcome Decision, decimal Payout, string Rationale);

// What the tools share while the agent decides one claim.
public sealed class DecisionContext(PolicyTerms policy, PayoutRules rules)
{
    public PolicyTerms Policy { get; } = policy;

    public PayoutRules Rules { get; } = rules;

    public RecordedDecision? Decision { get; set; }
}
