using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend;

public static class RunEndpoints
{
    private const int MaxAttempts = 2;

    public static void MapRunEndpoints(this WebApplication app)
    {
        app.MapPost("/api/model-runs", StartModelRunAsync)
            .WithName("StartModelRun")
            .WithSummary("Starts an agent run, stops any earlier one, and puts its stranded claims back in the queue.");

        app.MapGet("/api/model-runs/current", GetCurrentRunAsync)
            .WithName("GetCurrentRun")
            .WithSummary("Returns the latest run with its to-do list and the number of claims it can still work.");

        app.MapPost("/api/model-runs/{runId}/todos", AddTodoItemsAsync)
            .WithName("AddTodoItems")
            .WithSummary("Adds items to the end of a run's to-do list.");

        app.MapPut("/api/model-runs/{runId}/todos/{todoId}", UpdateTodoItemAsync)
            .WithName("UpdateTodoItem")
            .WithSummary("Sets the status of a to-do item that is not a claim.");

        app.MapPost("/api/model-runs/{runId}/model-calls", RecordRunModelCallAsync)
            .WithName("RecordRunModelCall")
            .WithSummary("Adds the cost and duration of the queue agent's own model call to a run.");

        app.MapPost("/api/model-runs/{runId}/finish", FinishModelRunAsync)
            .WithName("FinishModelRun")
            .WithSummary("Closes a run with its status and summary.");

        app.MapPost("/api/claims/{claimId}/start", StartClaimAsync)
            .WithName("StartClaim")
            .WithSummary("Starts an attempt on a waiting claim that is on the run's to-do list and within its cap.");

        app.MapPost("/api/claims/{claimId}/fail", FailClaimAsync)
            .WithName("FailClaim")
            .WithSummary("Records why an attempt failed and puts the claim back in the queue, or leaves it for a handler.");
    }

    // The to-do item of a claim always follows the claim, so the list cannot disagree with the queue.
    public static async Task SetClaimTodoStatusAsync(UnderCoverDbContext db, Claim claim, string status)
    {
        var item = await db.TodoItems.FirstOrDefaultAsync(
            t => t.ModelRunId == claim.ModelRunId && t.ClaimId == claim.ClaimId);
        if (item is not null)
        {
            item.Status = status;
        }
    }

    private static async Task<IResult> StartModelRunAsync(StartModelRunRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.Model))
        {
            return Results.BadRequest(new ErrorResponse("Model is required."));
        }

        if (request.Cap < 1)
        {
            return Results.BadRequest(new ErrorResponse("The cap must be at least 1, or blank for the whole queue."));
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var earlier in await db.ModelRuns.Where(r => r.Status == "running").ToListAsync())
        {
            earlier.Status = "stopped";
            earlier.FinishedAt = now;
        }

        await PutBackStrandedClaimsAsync(db);
        var run = new ModelRun { Model = request.Model, Cap = request.Cap, StartedAt = now };
        db.ModelRuns.Add(run);
        await db.SaveChangesAsync();
        return Results.Created((string?)null, new ModelRunDto(run.Id));
    }

    private static async Task<IResult> GetCurrentRunAsync(UnderCoverDbContext db)
    {
        var run = await db.ModelRuns
            .Include(r => r.TodoItems)
            .OrderByDescending(r => r.Id)
            .FirstOrDefaultAsync();
        if (run is null)
        {
            return Results.NotFound(new ErrorResponse("No run has been started yet."));
        }

        return Results.Ok(new CurrentRunDto(
            run.Id,
            run.Model,
            run.Cap,
            run.Status,
            run.StartedAt,
            run.FinishedAt,
            run.Summary,
            await CountRemainingClaimsAsync(db, run),
            run.TodoItems.OrderBy(t => t.Position).Select(ToDto).ToList()));
    }

    private static async Task<IResult> AddTodoItemsAsync(int runId, AddTodoItemsRequest request, UnderCoverDbContext db)
    {
        var run = await db.ModelRuns.Include(r => r.TodoItems).FirstOrDefaultAsync(r => r.Id == runId);
        if (run is null)
        {
            return Results.NotFound(new ErrorResponse($"There is no run {runId}."));
        }

        if (run.Status != "running")
        {
            return Results.Conflict(new ErrorResponse($"Run {runId} is {run.Status}."));
        }

        if (request.Items.Count == 0 || request.Items.Any(i => string.IsNullOrWhiteSpace(i.Text)))
        {
            return Results.BadRequest(new ErrorResponse("At least one item is required, and every item needs text."));
        }

        var claimIds = request.Items.Select(i => i.ClaimId).OfType<string>().ToList();
        var waiting = await db.Claims
            .Where(c => claimIds.Contains(c.ClaimId) && c.Status == "waiting")
            .Select(c => c.ClaimId)
            .ToListAsync();
        var notWaiting = claimIds.Except(waiting).ToList();
        if (notWaiting.Count > 0)
        {
            return Results.BadRequest(new ErrorResponse($"Not waiting in the queue: {string.Join(", ", notWaiting)}. Nothing was added."));
        }

        var repeated = run.TodoItems.Select(t => t.ClaimId).OfType<string>().Concat(claimIds)
            .GroupBy(id => id)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (repeated.Count > 0)
        {
            return Results.Conflict(new ErrorResponse($"A claim can be on the list once: {string.Join(", ", repeated)}. Nothing was added."));
        }

        var position = run.TodoItems.Count;
        var added = request.Items
            .Select(i => new TodoItem { Position = ++position, Text = i.Text, ClaimId = i.ClaimId })
            .ToList();
        run.TodoItems.AddRange(added);
        await db.SaveChangesAsync();
        return Results.Created((string?)null, added.Select(ToDto));
    }

    private static async Task<IResult> UpdateTodoItemAsync(int runId, int todoId, UpdateTodoItemRequest request, UnderCoverDbContext db)
    {
        if (request.Status is not ("to_do" or "in_progress" or "done" or "left_for_handler"))
        {
            return Results.BadRequest(new ErrorResponse("Status must be to_do, in_progress, done, or left_for_handler."));
        }

        var item = await db.TodoItems.FirstOrDefaultAsync(t => t.Id == todoId && t.ModelRunId == runId);
        if (item is null)
        {
            return Results.NotFound(new ErrorResponse($"There is no to-do item {todoId} on run {runId}."));
        }

        if (item.ClaimId is not null)
        {
            return Results.Conflict(new ErrorResponse($"Item {todoId} follows claim {item.ClaimId} and updates on its own."));
        }

        item.Status = request.Status;
        await db.SaveChangesAsync();
        return Results.Ok(ToDto(item));
    }

    private static async Task<IResult> RecordRunModelCallAsync(int runId, RecordRunModelCallRequest request, UnderCoverDbContext db)
    {
        if (request.Cost < 0 || request.DurationMs < 0)
        {
            return Results.BadRequest(new ErrorResponse("A cost and duration of zero or more are required."));
        }

        var run = await db.ModelRuns.FindAsync(runId);
        if (run is null)
        {
            return Results.NotFound(new ErrorResponse($"There is no run {runId}."));
        }

        run.TotalCost += request.Cost;
        run.TotalDurationMs += request.DurationMs;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> FinishModelRunAsync(int runId, FinishModelRunRequest request, UnderCoverDbContext db)
    {
        if (request.Status is not ("finished" or "stopped") || string.IsNullOrWhiteSpace(request.Summary))
        {
            return Results.BadRequest(new ErrorResponse("A status of finished or stopped and a summary are required."));
        }

        var run = await db.ModelRuns.FindAsync(runId);
        if (run is null)
        {
            return Results.NotFound(new ErrorResponse($"There is no run {runId}."));
        }

        if (run.Status != "running")
        {
            return Results.Conflict(new ErrorResponse($"Run {runId} is already {run.Status}."));
        }

        run.Status = request.Status;
        run.Summary = request.Summary;
        run.FinishedAt = DateTimeOffset.UtcNow;
        await PutBackStrandedClaimsAsync(db);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> StartClaimAsync(string claimId, StartClaimRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.ThreadId))
        {
            return Results.BadRequest(new ErrorResponse("ThreadId is required."));
        }

        var claim = await db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId);
        if (claim is null)
        {
            return Results.NotFound(new ErrorResponse($"There is no claim {claimId}."));
        }

        var run = await db.ModelRuns.Include(r => r.TodoItems).FirstOrDefaultAsync(r => r.Id == request.ModelRunId);
        if (run is null)
        {
            return Results.BadRequest(new ErrorResponse($"Unknown model run {request.ModelRunId}."));
        }

        if (run.Status != "running")
        {
            return Results.Conflict(new ErrorResponse($"Run {run.Id} is {run.Status} and can start no more claims."));
        }

        if (claim.Status != "waiting")
        {
            return Results.Conflict(new ErrorResponse($"Claim {claimId} cannot be started from status {claim.Status}."));
        }

        var item = run.TodoItems.FirstOrDefault(t => t.ClaimId == claimId);
        if (item is null)
        {
            return Results.Conflict(new ErrorResponse($"Claim {claimId} is not on the run's to-do list. Add it first."));
        }

        if (run.Cap is { } cap && claim.ModelRunId != run.Id && await CountStartedClaimsAsync(db, run) >= cap)
        {
            return Results.Conflict(new ErrorResponse($"The run has reached its cap of {cap}. Claim {claimId} stays waiting."));
        }

        claim.Status = "in_progress";
        claim.ModelRunId = run.Id;
        claim.CurrentThreadId = request.ThreadId;
        item.Status = "in_progress";
        await db.SaveChangesAsync();

        return Results.Ok(new { claim.ClaimId, claim.Status, ThreadId = claim.CurrentThreadId });
    }

    private static async Task<IResult> FailClaimAsync(string claimId, FailClaimRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.ThreadId) || string.IsNullOrWhiteSpace(request.Reason))
        {
            return Results.BadRequest(new ErrorResponse("ThreadId and reason are required."));
        }

        var claim = await db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId);
        if (claim is null)
        {
            return Results.NotFound(new ErrorResponse($"There is no claim {claimId}."));
        }

        if (claim.Status != "in_progress" || claim.CurrentThreadId != request.ThreadId)
        {
            return Results.Conflict(new ErrorResponse($"Claim {claimId} is not being worked by this attempt."));
        }

        claim.FailedAttempts++;
        claim.CurrentThreadId = null;
        var leftForHandler = claim.FailedAttempts >= MaxAttempts;
        claim.Status = leftForHandler ? "needs_handler" : "waiting";
        db.ClaimSteps.Add(new ClaimStep
        {
            ClaimId = claimId,
            ThreadId = request.ThreadId,
            Kind = "failure",
            Text = request.Reason,
            RecordedAt = DateTimeOffset.UtcNow,
        });
        await SetClaimTodoStatusAsync(db, claim, leftForHandler ? "left_for_handler" : "to_do");
        await db.SaveChangesAsync();
        return Results.Ok(new FailedClaimDto(claim.ClaimId, claim.Status, claim.FailedAttempts));
    }

    // Only one run works at a time, so a claim in progress when a run starts or ends has nobody working on it.
    private static async Task PutBackStrandedClaimsAsync(UnderCoverDbContext db)
    {
        foreach (var claim in await db.Claims.Where(c => c.Status == "in_progress").ToListAsync())
        {
            claim.Status = "waiting";
            claim.CurrentThreadId = null;
            await SetClaimTodoStatusAsync(db, claim, "to_do");
        }
    }

    private static Task<int> CountStartedClaimsAsync(UnderCoverDbContext db, ModelRun run) =>
        db.Claims.CountAsync(c => c.ModelRunId == run.Id);

    private static async Task<int> CountRemainingClaimsAsync(UnderCoverDbContext db, ModelRun run)
    {
        if (run.Status != "running")
        {
            return 0;
        }

        var retries = await db.Claims.CountAsync(c => c.Status == "waiting" && c.ModelRunId == run.Id);
        var fresh = await db.Claims.CountAsync(c => c.Status == "waiting" && c.ModelRunId != run.Id);
        return run.Cap is { } cap
            ? retries + Math.Min(fresh, Math.Max(0, cap - await CountStartedClaimsAsync(db, run)))
            : retries + fresh;
    }

    private static TodoItemDto ToDto(TodoItem item) =>
        new(item.Id, item.Position, item.Text, item.ClaimId, item.Status);
}
