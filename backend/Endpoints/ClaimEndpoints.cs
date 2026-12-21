using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

public static class ClaimEndpoints
{
    public static void MapClaimEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/claims", ListClaimsAsync)
            .WithName("ListClaims")
            .WithSummary("Lists all claims in queue order.");

        app.MapGet("/api/claims/{claimId}", GetClaimAsync)
            .WithName("GetClaim")
            .WithSummary("Returns a single claim in full, including its decision, payment, and steps.");

        app.MapGet("/api/claims/{claimId}/file", GetClaimFileAsync)
            .WithName("GetClaimFile")
            .WithSummary("Returns what the customer sent: the claim, its items, and its documents.");

        app.MapGet("/api/evaluations", ListEvaluationsAsync)
            .WithName("ListEvaluations")
            .WithSummary("Returns the handlers' own decision and payout on each claim, and whether the agent's decision matches.");
    }

    private static async Task<IResult> ListClaimsAsync(UnderCoverDbContext db)
    {
        var claims = await db.Claims
            .OrderBy(c => c.QueuePosition)
            .Select(c => new ClaimQueueItemDto(
                c.ClaimId,
                c.CustomerId,
                c.Customer!.Name,
                c.ClaimType,
                c.SubmittedOn,
                c.AmountClaimed,
                c.Status,
                c.Decision != null ? c.Decision.Decision : null,
                c.Decision != null ? c.Decision.Payout : null,
                c.ModelCost,
                c.ModelDurationMs,
                c.ModelsUsed))
            .ToListAsync();
        return Results.Ok(claims);
    }

    private static async Task<IResult> GetClaimAsync(string claimId, UnderCoverDbContext db)
    {
        var claim = await db.Claims
            .Include(c => c.Customer)
            .Include(c => c.Decision)
            .Include(c => c.Payment)
            .Include(c => c.Steps)
            .FirstOrDefaultAsync(c => c.ClaimId == claimId);
        return claim is null ? Refusals.UnknownClaim(claimId) : Results.Ok(claim.ToDetailDto());
    }

    private static async Task<IResult> GetClaimFileAsync(string claimId, UnderCoverDbContext db)
    {
        var claim = await db.Claims
            .Include(c => c.Customer)
            .FirstOrDefaultAsync(c => c.ClaimId == claimId);
        return claim is null ? Refusals.UnknownClaim(claimId) : Results.Ok(claim.ToFileDto());
    }

    private static async Task<IResult> ListEvaluationsAsync(UnderCoverDbContext db)
    {
        var answers = await AnswerKey.LoadAsync();
        var decisions = await db.ClaimDecisions.ToDictionaryAsync(d => d.ClaimId);
        var evaluations = answers.Values
            .OrderBy(a => a.ClaimId)
            .Select(a => new ClaimEvaluationDto(
                a.ClaimId,
                decisions.TryGetValue(a.ClaimId, out var d) ? a.Matches(d.Decision, d.Payout) : null,
                a.Decision,
                a.Payout));
        return Results.Ok(evaluations);
    }
}
