using System.Globalization;
using UnderCover.Agent.Api;

namespace UnderCover.Agent;

// Status is the claim's status after the attempt, or null when the backend refused to start it.
public sealed record ClaimRunResult(string ClaimId, ClaimStatus? Status, ClaimDecision? Decision, string? Problem)
{
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public string FormatLine()
    {
        if (Status is not { } status)
        {
            return $"{ClaimId} | not started: {Problem}";
        }

        if (Decision is null)
        {
            var next = status switch
            {
                ClaimStatus.Waiting => "back in the queue",
                ClaimStatus.NeedsHandler => "left for a handler",
                _ => status.ToWireName(),
            };
            return $"{ClaimId} | failed: {Problem} | {next}";
        }

        var line = $"{ClaimId} | {Decision.Decision.ToWireName()} | {Decision.Payout.ToString("C2", UsCulture)} | {status.ToWireName()}";
        return Problem is null ? line : $"{line} | {Problem}";
    }
}
