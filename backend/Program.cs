using Microsoft.EntityFrameworkCore;
using UnderCover.Backend;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

EnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=UnderCover;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<UnderCoverDbContext>(options =>
    options.UseSqlServer(connectionString));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UnderCoverDbContext>();
    await DatabaseSeeder.SeedAsync(db);
}

app.MapOpenApi();
app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithSummary("Returns the health status of the backend API.");

app.MapGet("/api/claims", async (UnderCoverDbContext db) =>
{
    var claims = await db.Claims
        .Include(c => c.Customer)
        .OrderBy(c => c.QueuePosition)
        .Select(c => new ClaimQueueItemDto(
            c.ClaimId,
            c.Customer!.Name,
            c.ClaimType,
            c.AmountClaimed,
            c.Status))
        .ToListAsync();
    return Results.Ok(claims);
})
    .WithName("ListClaims")
    .WithSummary("Lists all claims in queue order.");

app.MapGet("/api/claims/{claimId}", async (string claimId, UnderCoverDbContext db) =>
{
    var claim = await db.Claims
        .Include(c => c.Customer)
        .Include(c => c.Decision)
        .Include(c => c.Payment)
        .Include(c => c.Steps)
        .FirstOrDefaultAsync(c => c.ClaimId == claimId);

    if (claim is null)
    {
        return Results.NotFound();
    }

    var dto = new ClaimDetailDto(
        claim.ClaimId,
        claim.PolicyId,
        claim.CustomerId,
        claim.Customer!.Name,
        claim.ClaimType,
        claim.SubmittedOn,
        claim.IncidentDate,
        claim.IncidentLocation,
        claim.Summary,
        claim.Story,
        claim.Items,
        claim.AmountClaimed,
        claim.Documents,
        claim.Status,
        claim.QueuePosition,
        claim.Decision is null
            ? null
            : new ClaimDecisionDto(
                claim.Decision.Decision,
                claim.Decision.Payout,
                claim.Decision.Calculation,
                claim.Decision.Reason,
                claim.Decision.PolicySection,
                claim.Decision.ThreadId,
                claim.Decision.DecidedAt,
                claim.Decision.SignedOffByHandlerId,
                claim.Decision.SignedOffAt),
        claim.Payment is null
            ? null
            : new ClaimPaymentDto(
                claim.Payment.Amount,
                claim.Payment.PaidBy,
                claim.Payment.PaidAt),
        claim.Steps
            .OrderBy(s => s.Id)
            .Select(s => new ClaimStepDto(s.Id, s.ThreadId, s.Kind, s.Text, s.RecordedAt))
            .ToList());

    return Results.Ok(dto);
})
    .WithName("GetClaim")
    .WithSummary("Returns a single claim in full, including its decision, payment, and steps.");

app.MapGet("/api/policies/{policyId}", async (string policyId, UnderCoverDbContext db) =>
{
    var policy = await db.Policies
        .Include(p => p.Plan)
        .FirstOrDefaultAsync(p => p.PolicyId == policyId);

    if (policy is null || policy.Plan is null)
    {
        return Results.NotFound();
    }

    var company = await db.CompanySettings.FirstAsync();
    var addOns = await db.AddOns
        .Where(a => policy.AddOns.Contains(a.AddOnId))
        .Select(a => new AddOnDto(a.AddOnId, a.Name, a.Effect, a.ElectronicsPerItemLimit))
        .ToListAsync();

    var planDto = new PlanDto(
        policy.Plan.PlanId,
        policy.Plan.Name,
        policy.Plan.TripCancellationMax,
        policy.Plan.TripDelayWaitingHours,
        policy.Plan.TripDelayMax,
        policy.Plan.BaggageDelayWaitingHours,
        policy.Plan.BaggageDelayMax,
        policy.Plan.BaggageMax,
        policy.Plan.PerItemLimit,
        policy.Plan.PassportMax,
        policy.Plan.EmergencyMedicalMax,
        policy.Plan.Deductible,
        company.DeductibleAppliesTo);

    var dto = new PolicyDetailDto(
        policy.PolicyId,
        policy.CustomerId,
        policy.PurchasedOn,
        policy.SoldThrough,
        policy.Trip,
        policy.Travelers,
        policy.Status,
        planDto,
        addOns);

    return Results.Ok(dto);
})
    .WithName("GetPolicy")
    .WithSummary("Returns a policy with its plan limits and add-ons.");

app.MapGet("/api/customers/{customerId}/claim-history", async (string customerId, UnderCoverDbContext db) =>
{
    var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == customerId);
    if (customer is null)
    {
        return Results.NotFound();
    }

    return Results.Ok(new ClaimHistoryDto(
        customer.CustomerId,
        customer.Name,
        customer.CustomerSince,
        customer.PreviousClaims));
})
    .WithName("GetClaimHistory")
    .WithSummary("Returns a customer's name and previous claims without contact details.");

app.MapGet("/api/policy-wording", () =>
{
    var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", "policy_wording.md"));
    return Results.Text(text, "text/markdown");
})
    .WithName("GetPolicyWording")
    .WithSummary("Returns the policy wording as Markdown.");

app.MapGet("/api/agent/instructions", () =>
{
    var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", "agent_instructions.md"));
    return Results.Text(text, "text/markdown");
})
    .WithName("GetAgentInstructions")
    .WithSummary("Returns the agent's instructions as Markdown.");

app.MapGet("/api/handlers", async (UnderCoverDbContext db) =>
{
    var handlers = await db.Handlers
        .OrderBy(h => h.HandlerId)
        .Select(h => new HandlerDto(h.HandlerId, h.Name, h.Role, h.CanApproveOverLimit))
        .ToListAsync();
    return Results.Ok(handlers);
})
    .WithName("ListHandlers")
    .WithSummary("Lists the claims handlers.");

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
