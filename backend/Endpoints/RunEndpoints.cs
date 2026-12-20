using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

public static class RunEndpoints
{
    public static void MapRunEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/model-runs", StartModelRunAsync)
            .WithName("StartModelRun")
            .WithSummary("Starts an agent run, stops any earlier one, and puts its stranded claims back in the queue.");

        app.MapGet("/api/model-runs/current", GetCurrentRunAsync)
            .WithName("GetCurrentRun")
            .WithSummary("Returns the latest run with its to-do list and the number of claims it can still work.");

        app.MapPost("/api/model-runs/{runId}/model-calls", RecordRunModelCallAsync)
            .WithName("RecordRunModelCall")
            .WithSummary("Adds the cost and duration of the queue agent's own model call to a run.");

        app.MapPost("/api/model-runs/{runId}/finish", FinishModelRunAsync)
            .WithName("FinishModelRun")
            .WithSummary("Closes a run with its status and summary.");
    }

    private static async Task<IResult> StartModelRunAsync(StartModelRunRequest request, UnderCoverDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.Model))
        {
            return Refusals.BadRequest("Model is required.");
        }

        if (request.Cap < 1)
        {
            return Refusals.BadRequest("The cap must be at least 1, or blank for the whole queue.");
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var earlier in await db.ModelRuns.Where(r => r.Status == RunStatus.Running).ToListAsync())
        {
            earlier.Status = RunStatus.Stopped;
            earlier.FinishedAt = now;
        }

        await db.PutBackStrandedClaimsAsync();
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
            return Refusals.NotFound("No run has been started yet.");
        }

        return Results.Ok(new CurrentRunDto(
            run.Id,
            run.Model,
            run.Cap,
            run.Status,
            run.StartedAt,
            run.FinishedAt,
            run.Summary,
            await db.CountRemainingClaimsAsync(run),
            run.TodoItems.OrderBy(t => t.Position).Select(t => t.ToDto()).ToList()));
    }

    private static async Task<IResult> RecordRunModelCallAsync(int runId, RecordRunModelCallRequest request, UnderCoverDbContext db)
    {
        if (request.Cost < 0 || request.DurationMs < 0)
        {
            return Refusals.BadRequest("A cost and duration of zero or more are required.");
        }

        var run = await db.ModelRuns.FindAsync(runId);
        if (run is null)
        {
            return Refusals.UnknownRun(runId);
        }

        run.TotalCost += request.Cost;
        run.TotalDurationMs += request.DurationMs;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> FinishModelRunAsync(int runId, FinishModelRunRequest request, UnderCoverDbContext db)
    {
        if (request.Status is not (RunStatus.Finished or RunStatus.Stopped) || string.IsNullOrWhiteSpace(request.Summary))
        {
            return Refusals.BadRequest("A status of finished or stopped and a summary are required.");
        }

        var run = await db.ModelRuns.FindAsync(runId);
        if (run is null)
        {
            return Refusals.UnknownRun(runId);
        }

        if (run.Status != RunStatus.Running)
        {
            return Refusals.Conflict($"Run {runId} is already {run.Status}.");
        }

        run.Status = request.Status;
        run.Summary = request.Summary;
        run.FinishedAt = DateTimeOffset.UtcNow;
        await db.PutBackStrandedClaimsAsync();
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
}
