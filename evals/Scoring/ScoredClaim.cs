using UnderCover.Agent.Api;

namespace UnderCover.Evals.Scoring;

// The agent's answer on one claim beside the handler's.
public sealed record ScoredClaim(HandlerDecision Expected, AgentAnswer Answer)
{
    // Agree these figures with the business before relying on the cost of mistakes.
    private const decimal WrongfulDecline = 1500;
    private const decimal NeedlessReferral = 50;

    public bool DecisionMatches => Answer.Decision == Expected.Decision;

    public bool IsRight => DecisionMatches && PayoutDifference <= 1;

    // A wrongful payment costs the amount paid, and a wrong amount on a correct approval costs the difference.
    public decimal MistakeCost => Answer.Decision switch
    {
        ClaimOutcome.Approve => DecisionMatches ? PayoutDifference : Answer.Payout,
        _ when DecisionMatches => 0,
        ClaimOutcome.Decline => WrongfulDecline,
        _ => NeedlessReferral,
    };

    private decimal PayoutDifference => Math.Abs(Answer.Payout - Expected.Payout);
}
