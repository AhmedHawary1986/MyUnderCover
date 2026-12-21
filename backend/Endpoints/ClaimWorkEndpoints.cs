using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

// What an attempt does to a claim: start it, record the work, then decide it or fail.
public static class ClaimWorkEndpoints
{
    private const int MaxAttempts = 2;

    public static void MapClaimWorkEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/claims/{claimId}/start", StartClaimAsync)
            .WithName("StartClaim")
            .WithSummary("Starts an attempt on a waiting claim that is on the run's to-do list and within its cap.");

        app.MapPost("/api/claims/{claimId}/steps", RecordStepAsync)
            .WithName("RecordStep")
            .WithSummary("Records an agent step on a claim.");

        app.MapPost("/api/claims/{claimId}/model-calls", RecordModelCallAsync)
            .WithName("RecordModelCall")
            .WithSummary("Records the model, provider, cost, and duration of a model call on a claim and its model run.");

        app.MapPost("/api/claims/{claimId}/decision", RecordDecisionAsync)
            .WithName("RecordDecision")
            .WithSummary("Records the decision of the attempt that is working the claim.");

        app.MapPost("/api/claims/{claimId}/fail", FailClaimAsync)
            .WithName("FailClaim")
            .WithSummary("Records why an attempt failed and puts the claim back in the queue, or leaves it for a handler.");
    }

    private static async Task<IResult> StartClaimAsync(string claimId, StartClaimRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.ThreadId))
        {
            return Refusals.BadRequest("ThreadId is required.");
        }

        var claim = await db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId);
        if (claim is null)
        {
            return Refusals.UnknownClaim(claimId);
        }

        var run = await db.ModelRuns.Include(r => r.TodoItems).FirstOrDefaultAsync(r => r.Id == request.ModelRunId);
        if (run is null)
        {
            return Refusals.BadRequest($"Unknown model run {request.ModelRunId}.");
        }

        if (run.Status != RunStatus.Running)
        {
            return Refusals.Conflict($"Run {run.Id} is {run.Status} and can start no more claims.");
        }

        if (claim.Status != ClaimStatus.Waiting)
        {
            return Refusals.Conflict($"Claim {claimId} cannot be started from status {claim.Status}.");
        }

        var item = run.TodoItems.FirstOrDefault(t => t.ClaimId == claimId);
        if (item is null)
        {
            return Refusals.Conflict($"Claim {claimId} is not on the run's to-do list. Add it first.");
        }

        if (run.Cap is { } cap && claim.ModelRunId != run.Id && await db.CountStartedClaimsAsync(run) >= cap)
        {
            return Refusals.Conflict($"The run has reached its cap of {cap}. Claim {claimId} stays waiting.");
        }

        claim.Status = ClaimStatus.InProgress;
        claim.ModelRunId = run.Id;
        claim.CurrentThreadId = request.ThreadId;
        item.Status = TodoStatus.InProgress;
        await db.SaveChangesAsync();

        return Results.Ok(new StartedClaimDto(claim.ClaimId, claim.Status, claim.CurrentThreadId));
    }

    private static async Task<IResult> RecordStepAsync(string claimId, RecordStepRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.ThreadId) ||
            string.IsNullOrWhiteSpace(request.Text) ||
            request.Kind is not (StepKind.ToolCall or StepKind.ToolResult or StepKind.SectionRead or StepKind.Note))
        {
            return Refusals.BadRequest("Valid threadId, kind (tool_call, tool_result, section_read, note), and text are required.");
        }

        if (!await db.Claims.AnyAsync(c => c.ClaimId == claimId))
        {
            return Refusals.UnknownClaim(claimId);
        }

        var step = AddStep(db, claimId, request.ThreadId, request.Kind, request.Text);
        await db.SaveChangesAsync();
        return Results.Created($"/api/claims/{claimId}", step.ToDto());
    }

    private static async Task<IResult> RecordModelCallAsync(string claimId, RecordModelCallRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.Model) || string.IsNullOrWhiteSpace(request.Provider) ||
            request.Cost < 0 || request.DurationMs < 0)
        {
            return Refusals.BadRequest("Model, provider, and a cost and duration of zero or more are required.");
        }

        var claim = await db.Claims.Include(c => c.ModelRun).FirstOrDefaultAsync(c => c.ClaimId == claimId);
        if (claim is null)
        {
            return Refusals.UnknownClaim(claimId);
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
    }

    private static async Task<IResult> RecordDecisionAsync(string claimId, RecordDecisionRequest request, UnderCoverDbContext db)
    {
        if (FindProblem(request) is { } problem)
        {
            return Refusals.BadRequest(problem);
        }

        var claim = await db.Claims
            .Include(c => c.Decision)
            .Include(c => c.ModelRun)
            .FirstOrDefaultAsync(c => c.ClaimId == claimId);
        if (claim is null)
        {
            return Refusals.UnknownClaim(claimId);
        }

        if (claim.Status != ClaimStatus.InProgress || claim.Decision is not null)
        {
            return Refusals.Conflict($"Claim {claimId} cannot be decided from status {claim.Status}.");
        }

        if (claim.CurrentThreadId != request.ThreadId)
        {
            return Refusals.Conflict($"Claim {claimId} is being worked by a later attempt.");
        }

        // Only an approval has a payout, so only an approval can go over the limit.
        var company = await db.CompanySettings.FirstAsync();
        claim.Status = request.Payout > company.PayoutApprovalLimit ? ClaimStatus.AwaitingSignOff : ClaimStatus.Decided;
        claim.Decision = new ClaimDecision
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
        await db.SetClaimTodoStatusAsync(claim, TodoStatus.Done);
        if (claim.ModelRun is { } run)
        {
            await ScoreAsync(run, claim.Decision);
        }

        await db.SaveChangesAsync();
        return Results.Created($"/api/claims/{claimId}", claim.Decision.ToDto());
    }

    private static string? FindProblem(RecordDecisionRequest request) => request switch
    {
        { Decision: not (ClaimOutcome.Approve or ClaimOutcome.Decline or ClaimOutcome.Refer) } =>
            "Decision must be approve, decline, or refer.",
        { Payout: < 0 } => "Payout cannot be negative.",
        { Decision: ClaimOutcome.Approve, Payout: 0 } => "An approved claim must have a payout greater than $0.00.",
        { Decision: not ClaimOutcome.Approve, Payout: not 0 } => "A declined or referred claim must have a payout of $0.00.",
        _ when string.IsNullOrWhiteSpace(request.Reason) ||
            string.IsNullOrWhiteSpace(request.PolicySection) ||
            string.IsNullOrWhiteSpace(request.ThreadId) => "Reason, policySection, and threadId are required.",
        _ => null,
    };

    private static async Task ScoreAsync(ModelRun run, ClaimDecision decision)
    {
        var answers = await AnswerKey.LoadAsync();
        run.DecidedClaims++;
        if (answers.TryGetValue(decision.ClaimId, out var answer) && answer.Matches(decision.Decision, decision.Payout))
        {
            run.CorrectClaims++;
        }
    }

    private static async Task<IResult> FailClaimAsync(string claimId, FailClaimRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.ThreadId) || string.IsNullOrWhiteSpace(request.Reason))
        {
            return Refusals.BadRequest("ThreadId and reason are required.");
        }

        var claim = await db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId);
        if (claim is null)
        {
            return Refusals.UnknownClaim(claimId);
        }

        if (claim.Status != ClaimStatus.InProgress || claim.CurrentThreadId != request.ThreadId)
        {
            return Refusals.Conflict($"Claim {claimId} is not being worked by this attempt.");
        }

        claim.FailedAttempts++;
        claim.CurrentThreadId = null;
        var leftForHandler = claim.FailedAttempts >= MaxAttempts;
        claim.Status = leftForHandler ? ClaimStatus.NeedsHandler : ClaimStatus.Waiting;
        AddStep(db, claimId, request.ThreadId, StepKind.Failure, request.Reason);
        await db.SetClaimTodoStatusAsync(claim, leftForHandler ? TodoStatus.LeftForHandler : TodoStatus.ToDo);
        await db.SaveChangesAsync();
        return Results.Ok(new FailedClaimDto(claim.ClaimId, claim.Status, claim.FailedAttempts));
    }

    private static ClaimStep AddStep(UnderCoverDbContext db, string claimId, string threadId, string kind, string text)
    {
        var step = new ClaimStep
        {
            ClaimId = claimId,
            ThreadId = threadId,
            Kind = kind,
            Text = text,
            RecordedAt = DateTimeOffset.UtcNow,
        };
        db.ClaimSteps.Add(step);
        return step;
    }
}
