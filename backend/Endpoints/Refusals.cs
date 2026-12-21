using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

// Every refusal carries a reason, because the agent reads it to correct itself.
internal static class Refusals
{
    public static IResult BadRequest(string reason) => Results.BadRequest(new ErrorResponse(reason));

    public static IResult Conflict(string reason) => Results.Conflict(new ErrorResponse(reason));

    public static IResult NotFound(string reason) => Results.NotFound(new ErrorResponse(reason));

    public static IResult UnknownClaim(string claimId) => NotFound($"There is no claim {claimId}.");

    public static IResult UnknownRun(int runId) => NotFound($"There is no run {runId}.");
}
