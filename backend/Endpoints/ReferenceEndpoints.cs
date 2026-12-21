using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

public static class ReferenceEndpoints
{
    public static void MapReferenceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/policies/{policyId}", GetPolicyAsync)
            .WithName("GetPolicy")
            .WithSummary("Returns a policy with its plan limits and add-ons.");

        app.MapGet("/api/customers/{customerId}/claim-history", GetClaimHistoryAsync)
            .WithName("GetClaimHistory")
            .WithSummary("Returns a customer's earlier claims and their claims on our platform, without contact details.");

        app.MapGet("/api/handlers", ListHandlersAsync)
            .WithName("ListHandlers")
            .WithSummary("Lists the claims handlers.");
    }

    private static async Task<IResult> GetPolicyAsync(string policyId, UnderCoverDbContext db)
    {
        var policy = await db.Policies
            .Include(p => p.Plan)
            .FirstOrDefaultAsync(p => p.PolicyId == policyId);
        if (policy is null)
        {
            return Refusals.NotFound($"There is no policy {policyId}.");
        }

        var company = await db.CompanySettings.FirstAsync();
        var addOns = await db.AddOns
            .Where(a => policy.AddOns.Contains(a.AddOnId))
            .Select(a => new AddOnDto(a.AddOnId, a.Name, a.Effect, a.ElectronicsPerItemLimit))
            .ToListAsync();

        return Results.Ok(new PolicyDetailDto(
            policy.PolicyId,
            policy.CustomerId,
            policy.PurchasedOn,
            policy.SoldThrough,
            policy.Trip,
            policy.Travelers,
            policy.Status,
            policy.Plan!.ToDto(company.DeductibleAppliesTo),
            addOns));
    }

    private static async Task<IResult> GetClaimHistoryAsync(string customerId, UnderCoverDbContext db)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == customerId);
        if (customer is null)
        {
            return Refusals.NotFound($"There is no customer {customerId}.");
        }

        var claimsOnPlatform = await db.Claims
            .Where(c => c.CustomerId == customerId)
            .OrderBy(c => c.SubmittedOn)
            .Select(c => new PlatformClaimDto(
                c.ClaimId,
                c.SubmittedOn,
                c.IncidentDate,
                c.ClaimType,
                c.Summary,
                c.Decision != null ? c.Decision.Decision : "open"))
            .ToListAsync();

        return Results.Ok(new ClaimHistoryDto(
            customer.CustomerId,
            customer.Name,
            customer.CustomerSince,
            customer.PreviousClaims,
            claimsOnPlatform));
    }

    private static async Task<IResult> ListHandlersAsync(UnderCoverDbContext db) =>
        Results.Ok(await db.Handlers
            .OrderBy(h => h.HandlerId)
            .Select(h => new HandlerDto(h.HandlerId, h.Name, h.Role, h.CanApproveOverLimit))
            .ToListAsync());
}
