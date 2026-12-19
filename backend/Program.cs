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
    ?? "Server=EG-CXZ4ML3\\SQLEXPRESS;Database=UnderCover;Trusted_Connection=True;TrustServerCertificate=True;";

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
        .Include(c => c.Decision)
        .OrderBy(c => c.QueuePosition)
        .Select(c => new ClaimQueueItemDto(
            c.ClaimId,
            c.Customer!.Name,
            c.ClaimType,
            c.AmountClaimed,
            c.Status,
            c.Decision != null ? c.Decision.Decision : null,
            c.Decision != null ? c.Decision.Payout : null,
            c.ModelCost,
            c.ModelDurationMs,
            c.ModelsUsed))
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
            .ToList(),
        claim.ModelCost,
        claim.ModelDurationMs,
        claim.ModelsUsed);

    return Results.Ok(dto);
})
    .WithName("GetClaim")
    .WithSummary("Returns a single claim in full, including its decision, payment, and steps.");

app.MapGet("/api/claims/{claimId}/file", async (string claimId, UnderCoverDbContext db) =>
{
    var claim = await db.Claims
        .Include(c => c.Customer)
        .FirstOrDefaultAsync(c => c.ClaimId == claimId);

    if (claim is null)
    {
        return Results.NotFound();
    }

    return Results.Ok(new ClaimFileDto(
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
        claim.Documents));
})
    .WithName("GetClaimFile")
    .WithSummary("Returns what the customer sent: the claim, its items, and its documents.");

app.MapGet("/api/evaluations", async (UnderCoverDbContext db) =>
{
    var answers = await AnswerKey.LoadAsync();
    var decisions = await db.ClaimDecisions.ToDictionaryAsync(d => d.ClaimId);
    var evaluations = answers.Values
        .OrderBy(a => a.ClaimId)
        .Select(a => new ClaimEvaluationDto(
            a.ClaimId,
            decisions.TryGetValue(a.ClaimId, out var d) ? a.Matches(d.Decision, d.Payout) : null,
            a.Decision,
            a.Payout))
        .ToList();
    return Results.Ok(evaluations);
})
    .WithName("ListEvaluations")
    .WithSummary("Returns the handlers' own decision and payout on each claim, and whether the agent's decision matches.");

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
})
    .WithName("GetClaimHistory")
    .WithSummary("Returns a customer's earlier claims and their claims on our platform, without contact details.");

app.MapGet("/api/documents/sections", () =>
    Results.Ok(DocumentLibrary.Sections.Select(s => new DocumentSectionDto(s.SectionId, s.Document, s.Title))))
    .WithName("ListDocumentSections")
    .WithSummary("Lists the sections and topics of the claims manual and the policy wording.");

app.MapGet("/api/documents/sections/{sectionId}", (string sectionId) =>
{
    var section = DocumentLibrary.Sections.FirstOrDefault(s => s.SectionId == sectionId);
    return section is null
        ? Results.NotFound(new ErrorResponse($"There is no section {sectionId}."))
        : Results.Text(section.Text, "text/markdown");
})
    .WithName("GetDocumentSection")
    .WithSummary("Returns one section or topic of the claims manual or the policy wording as Markdown.");

app.MapGet("/api/policy-wording", () =>
{
    var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", "policy_wording_short.md"));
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

var usCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
string FormatUsd(decimal amount) => amount.ToString("C2", usCulture);

app.MapPost("/api/model-runs", async (StartModelRunRequest request, UnderCoverDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.Model))
    {
        return Results.BadRequest(new ErrorResponse("Model is required."));
    }

    var run = new ModelRun { Model = request.Model, StartedAt = DateTimeOffset.UtcNow };
    db.ModelRuns.Add(run);
    await db.SaveChangesAsync();
    return Results.Created((string?)null, new ModelRunDto(run.Id));
})
    .WithName("StartModelRun")
    .WithSummary("Starts the log of one agent run. Its claims add their cost, time and results to it.");

app.MapPost("/api/claims/{claimId}/start", async (string claimId, StartClaimRequest request, UnderCoverDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.ThreadId))
    {
        return Results.BadRequest(new ErrorResponse("ThreadId is required."));
    }

    var claim = await db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId);
    if (claim is null)
    {
        return Results.NotFound();
    }

    if (claim.Status is not ("waiting" or "in_progress"))
    {
        return Results.Conflict(new ErrorResponse($"Claim {claimId} cannot be started from status {claim.Status}."));
    }

    if (request.ModelRunId is { } runId && !await db.ModelRuns.AnyAsync(r => r.Id == runId))
    {
        return Results.BadRequest(new ErrorResponse($"Unknown model run {runId}."));
    }

    claim.Status = "in_progress";
    claim.ModelRunId = request.ModelRunId;
    claim.CurrentThreadId = request.ThreadId;
    await db.SaveChangesAsync();

    return Results.Ok(new { claim.ClaimId, claim.Status, ThreadId = claim.CurrentThreadId });
})
    .WithName("StartClaim")
    .WithSummary("Moves a waiting or in-progress claim to in_progress.");

app.MapPost("/api/claims/{claimId}/steps", async (string claimId, RecordStepRequest request, UnderCoverDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.ThreadId) ||
        string.IsNullOrWhiteSpace(request.Text) ||
        request.Kind is not ("tool_call" or "tool_result" or "note"))
    {
        return Results.BadRequest(new ErrorResponse("Valid threadId, kind (tool_call, tool_result, note), and text are required."));
    }

    var claimExists = await db.Claims.AnyAsync(c => c.ClaimId == claimId);
    if (!claimExists)
    {
        return Results.NotFound();
    }

    var step = new ClaimStep
    {
        ClaimId = claimId,
        ThreadId = request.ThreadId,
        Kind = request.Kind,
        Text = request.Text,
        RecordedAt = DateTimeOffset.UtcNow,
    };

    db.ClaimSteps.Add(step);
    await db.SaveChangesAsync();

    var dto = new ClaimStepDto(step.Id, step.ThreadId, step.Kind, step.Text, step.RecordedAt);
    return Results.Created($"/api/claims/{claimId}", dto);
})
    .WithName("RecordStep")
    .WithSummary("Records an agent step on a claim.");

app.MapPost("/api/claims/{claimId}/model-calls", async (string claimId, RecordModelCallRequest request, UnderCoverDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.Model) || string.IsNullOrWhiteSpace(request.Provider) ||
        request.Cost < 0 || request.DurationMs < 0)
    {
        return Results.BadRequest(new ErrorResponse("Model, provider, and a cost and duration of zero or more are required."));
    }

    var claim = await db.Claims.Include(c => c.ModelRun).FirstOrDefaultAsync(c => c.ClaimId == claimId);
    if (claim is null)
    {
        return Results.NotFound();
    }

    claim.ModelCost = (claim.ModelCost ?? 0m) + request.Cost;
    claim.ModelDurationMs = (claim.ModelDurationMs ?? 0) + request.DurationMs;
    if (claim.ModelRun is { } run)
    {
        run.TotalCost += request.Cost;
        run.TotalDurationMs += request.DurationMs;
    }

    var use = new ModelUse(request.Model, request.Provider);
    if (!claim.ModelsUsed.Contains(use))
    {
        claim.ModelsUsed.Add(use);
    }

    await db.SaveChangesAsync();
    return Results.NoContent();
})
    .WithName("RecordModelCall")
    .WithSummary("Records the model, provider, cost, and duration of a model call on a claim and its model run.");

app.MapPost("/api/claims/{claimId}/decision", async (string claimId, RecordDecisionRequest request, UnderCoverDbContext db) =>
{
    if (request.Decision is not ("approve" or "decline" or "refer"))
    {
        return Results.BadRequest(new ErrorResponse("Decision must be approve, decline, or refer."));
    }

    if (request.Payout < 0)
    {
        return Results.BadRequest(new ErrorResponse("Payout cannot be negative."));
    }

    if (request.Decision == "approve" && request.Payout <= 0)
    {
        return Results.BadRequest(new ErrorResponse("An approved claim must have a payout greater than $0.00."));
    }

    if (request.Decision is ("decline" or "refer") && request.Payout != 0)
    {
        return Results.BadRequest(new ErrorResponse("A declined or referred claim must have a payout of $0.00."));
    }

    if (string.IsNullOrWhiteSpace(request.Reason) ||
        string.IsNullOrWhiteSpace(request.PolicySection) ||
        string.IsNullOrWhiteSpace(request.ThreadId))
    {
        return Results.BadRequest(new ErrorResponse("Reason, policySection, and threadId are required."));
    }

    var claim = await db.Claims
        .Include(c => c.Decision)
        .Include(c => c.ModelRun)
        .FirstOrDefaultAsync(c => c.ClaimId == claimId);
    if (claim is null)
    {
        return Results.NotFound();
    }

    if (claim.Status != "in_progress" || claim.Decision is not null)
    {
        return Results.Conflict(new ErrorResponse($"Claim {claimId} cannot be decided from status {claim.Status}."));
    }

    var company = await db.CompanySettings.FirstAsync();
    var needsSignOff = request.Decision == "approve" && request.Payout > company.PayoutApprovalLimit;

    var decision = new ClaimDecision
    {
        ClaimId = claimId,
        ThreadId = request.ThreadId,
        Decision = request.Decision,
        Payout = request.Payout,
        Calculation = request.Calculation,
        Reason = request.Reason,
        PolicySection = request.PolicySection,
        DecidedAt = DateTimeOffset.UtcNow,
    };

    claim.Decision = decision;
    claim.Status = needsSignOff ? "awaiting_sign_off" : "decided";
    if (claim.ModelRun is { } run)
    {
        var answers = await AnswerKey.LoadAsync();
        run.DecidedClaims++;
        if (answers.TryGetValue(claimId, out var answer) && answer.Matches(request.Decision, request.Payout))
        {
            run.CorrectClaims++;
        }
    }

    await db.SaveChangesAsync();

    var dto = new ClaimDecisionDto(
        decision.Decision,
        decision.Payout,
        decision.Calculation,
        decision.Reason,
        decision.PolicySection,
        decision.ThreadId,
        decision.DecidedAt,
        decision.SignedOffByHandlerId,
        decision.SignedOffAt);
    return Results.Created($"/api/claims/{claimId}", dto);
})
    .WithName("RecordDecision")
    .WithSummary("Records the agent's decision on an in-progress claim.");

app.MapPost("/api/claims/{claimId}/payments", async (string claimId, PayClaimRequest request, UnderCoverDbContext db) =>
{
    if (request.Amount <= 0)
    {
        return Results.BadRequest(new ErrorResponse("Payment amount must be greater than $0.00."));
    }

    var claim = await db.Claims
        .Include(c => c.Decision)
        .Include(c => c.Payment)
        .FirstOrDefaultAsync(c => c.ClaimId == claimId);
    if (claim is null)
    {
        return Results.NotFound();
    }

    if (claim.Decision is null || claim.Decision.Decision != "approve")
    {
        return Results.Conflict(new ErrorResponse("Claim does not have an approved decision."));
    }

    if (claim.Status == "awaiting_sign_off")
    {
        return Results.Conflict(new ErrorResponse($"Payment of {FormatUsd(request.Amount)} needs a handler's sign-off."));
    }

    if (claim.Payment is not null)
    {
        return Results.Conflict(new ErrorResponse("Claim has already been paid."));
    }

    if (request.Amount != claim.Decision.Payout)
    {
        return Results.Conflict(new ErrorResponse(
            $"Payment amount {FormatUsd(request.Amount)} does not match approved payout {FormatUsd(claim.Decision.Payout)}."));
    }

    var payment = new ClaimPayment
    {
        ClaimId = claimId,
        Amount = request.Amount,
        PaidBy = "agent",
        PaidAt = DateTimeOffset.UtcNow,
    };

    db.ClaimPayments.Add(payment);
    await db.SaveChangesAsync();

    return Results.Created($"/api/claims/{claimId}", new ClaimPaymentDto(payment.Amount, payment.PaidBy, payment.PaidAt));
})
    .WithName("PayClaim")
    .WithSummary("Pays an approved claim when no handler sign-off is pending.");

app.MapPost("/api/claims/{claimId}/sign-off", async (string claimId, SignOffClaimRequest request, UnderCoverDbContext db) =>
{
    var handler = await db.Handlers.FirstOrDefaultAsync(h => h.HandlerId == request.HandlerId);
    if (handler is null || !handler.CanApproveOverLimit)
    {
        return Results.BadRequest(new ErrorResponse($"Unknown or unauthorized handler {request.HandlerId}."));
    }

    var claim = await db.Claims
        .Include(c => c.Decision)
        .Include(c => c.Payment)
        .FirstOrDefaultAsync(c => c.ClaimId == claimId);
    if (claim is null)
    {
        return Results.NotFound();
    }

    if (claim.Status != "awaiting_sign_off" || claim.Decision is null || claim.Payment is not null)
    {
        return Results.Conflict(new ErrorResponse($"Claim {claimId} is not waiting for sign-off."));
    }

    var now = DateTimeOffset.UtcNow;
    claim.Decision.SignedOffByHandlerId = handler.HandlerId;
    claim.Decision.SignedOffAt = now;
    claim.Status = "decided";

    var payment = new ClaimPayment
    {
        ClaimId = claimId,
        Amount = claim.Decision.Payout,
        PaidBy = handler.HandlerId,
        PaidAt = now,
    };

    db.ClaimPayments.Add(payment);
    await db.SaveChangesAsync();

    return Results.Ok(new ClaimPaymentDto(payment.Amount, payment.PaidBy, payment.PaidAt));
})
    .WithName("SignOffClaim")
    .WithSummary("Signs off an over-limit approval and records the payment.");

if (app.Environment.IsDevelopment())
{
    app.MapPost("/api/reseed", async (UnderCoverDbContext db) =>
    {
        await DatabaseSeeder.ReseedAsync(db);
        return Results.Ok(new ReseedDto(await db.Claims.CountAsync(c => c.Status == "waiting")));
    })
        .WithName("ReseedClaims")
        .WithSummary("Puts every claim back to waiting and clears the agent's work, keeping the log of model runs.");
}

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
