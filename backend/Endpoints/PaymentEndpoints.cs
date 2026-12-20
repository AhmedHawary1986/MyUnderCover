using System.Globalization;
using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

public static class PaymentEndpoints
{
    private const string PaidByAgent = "agent";

    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/claims/{claimId}/payments", PayClaimAsync)
            .WithName("PayClaim")
            .WithSummary("Pays an approved claim when no handler sign-off is pending.");

        app.MapPost("/api/claims/{claimId}/sign-off", SignOffClaimAsync)
            .WithName("SignOffClaim")
            .WithSummary("Signs off an over-limit approval and records the payment.");
    }

    private static async Task<IResult> PayClaimAsync(string claimId, PayClaimRequest request, UnderCoverDbContext db)
    {
        if (request.Amount <= 0)
        {
            return Refusals.BadRequest("Payment amount must be greater than $0.00.");
        }

        var claim = await FindClaimAsync(db, claimId);
        if (claim is null)
        {
            return Refusals.UnknownClaim(claimId);
        }

        if (claim.Decision is not { Decision: ClaimOutcome.Approve } decision)
        {
            return Refusals.Conflict("Claim does not have an approved decision.");
        }

        if (claim.Status == ClaimStatus.AwaitingSignOff)
        {
            return Refusals.Conflict($"Payment of {FormatUsd(request.Amount)} needs a handler's sign-off.");
        }

        if (claim.Payment is not null)
        {
            return Refusals.Conflict("Claim has already been paid.");
        }

        if (request.Amount != decision.Payout)
        {
            return Refusals.Conflict(
                $"Payment amount {FormatUsd(request.Amount)} does not match approved payout {FormatUsd(decision.Payout)}.");
        }

        var payment = AddPayment(db, decision, PaidByAgent, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
        return Results.Created($"/api/claims/{claimId}", payment.ToDto());
    }

    private static async Task<IResult> SignOffClaimAsync(string claimId, SignOffClaimRequest request, UnderCoverDbContext db)
    {
        var handler = await db.Handlers.FirstOrDefaultAsync(h => h.HandlerId == request.HandlerId);
        if (handler is not { CanApproveOverLimit: true })
        {
            return Refusals.BadRequest($"Unknown or unauthorized handler {request.HandlerId}.");
        }

        var claim = await FindClaimAsync(db, claimId);
        if (claim is null)
        {
            return Refusals.UnknownClaim(claimId);
        }

        if (claim is not { Status: ClaimStatus.AwaitingSignOff, Decision: { } decision, Payment: null })
        {
            return Refusals.Conflict($"Claim {claimId} is not waiting for sign-off.");
        }

        var now = DateTimeOffset.UtcNow;
        decision.SignedOffByHandlerId = handler.HandlerId;
        decision.SignedOffAt = now;
        claim.Status = ClaimStatus.Decided;
        var payment = AddPayment(db, decision, handler.HandlerId, now);
        await db.SaveChangesAsync();
        return Results.Ok(payment.ToDto());
    }

    private static Task<Claim?> FindClaimAsync(UnderCoverDbContext db, string claimId) =>
        db.Claims
            .Include(c => c.Decision)
            .Include(c => c.Payment)
            .FirstOrDefaultAsync(c => c.ClaimId == claimId);

    // Only the approved payout is ever paid.
    private static ClaimPayment AddPayment(UnderCoverDbContext db, ClaimDecision decision, string paidBy, DateTimeOffset paidAt)
    {
        var payment = new ClaimPayment
        {
            ClaimId = decision.ClaimId,
            Amount = decision.Payout,
            PaidBy = paidBy,
            PaidAt = paidAt,
        };
        db.ClaimPayments.Add(payment);
        return payment;
    }

    private static string FormatUsd(decimal amount) => amount.ToString("C2", UsCulture);
}
