using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

public static class TodoEndpoints
{
    public static void MapTodoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/model-runs/{runId}/todos", AddTodoItemsAsync)
            .WithName("AddTodoItems")
            .WithSummary("Adds items to the end of a run's to-do list.");

        app.MapPut("/api/model-runs/{runId}/todos/{todoId}", UpdateTodoItemAsync)
            .WithName("UpdateTodoItem")
            .WithSummary("Sets the status of a to-do item that is not a claim.");
    }

    private static async Task<IResult> AddTodoItemsAsync(int runId, AddTodoItemsRequest request, UnderCoverDbContext db)
    {
        var run = await db.ModelRuns.Include(r => r.TodoItems).FirstOrDefaultAsync(r => r.Id == runId);
        if (run is null)
        {
            return Refusals.UnknownRun(runId);
        }

        if (run.Status != RunStatus.Running)
        {
            return Refusals.Conflict($"Run {runId} is {run.Status}.");
        }

        if (request.Items.Count == 0 || request.Items.Any(i => string.IsNullOrWhiteSpace(i.Text)))
        {
            return Refusals.BadRequest("At least one item is required, and every item needs text.");
        }

        var claimIds = request.Items.Select(i => i.ClaimId).OfType<string>().ToList();
        var waiting = await db.Claims
            .Where(c => claimIds.Contains(c.ClaimId) && c.Status == ClaimStatus.Waiting)
            .Select(c => c.ClaimId)
            .ToListAsync();
        var notWaiting = claimIds.Except(waiting).ToList();
        if (notWaiting.Count > 0)
        {
            return Refusals.BadRequest($"Not waiting in the queue: {string.Join(", ", notWaiting)}. Nothing was added.");
        }

        var repeated = run.TodoItems.Select(t => t.ClaimId).OfType<string>().Concat(claimIds)
            .GroupBy(id => id)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (repeated.Count > 0)
        {
            return Refusals.Conflict($"A claim can be on the list once: {string.Join(", ", repeated)}. Nothing was added.");
        }

        var position = run.TodoItems.Count;
        var added = request.Items
            .Select(i => new TodoItem { Position = ++position, Text = i.Text, ClaimId = i.ClaimId })
            .ToList();
        run.TodoItems.AddRange(added);
        await db.SaveChangesAsync();
        return Results.Created((string?)null, added.Select(t => t.ToDto()));
    }

    private static async Task<IResult> UpdateTodoItemAsync(int runId, int todoId, UpdateTodoItemRequest request, UnderCoverDbContext db)
    {
        if (request.Status is not (TodoStatus.ToDo or TodoStatus.InProgress or TodoStatus.Done or TodoStatus.LeftForHandler))
        {
            return Refusals.BadRequest("Status must be to_do, in_progress, done, or left_for_handler.");
        }

        var item = await db.TodoItems.FirstOrDefaultAsync(t => t.Id == todoId && t.ModelRunId == runId);
        if (item is null)
        {
            return Refusals.NotFound($"There is no to-do item {todoId} on run {runId}.");
        }

        if (item.ClaimId is not null)
        {
            return Refusals.Conflict($"Item {todoId} follows claim {item.ClaimId} and updates on its own.");
        }

        item.Status = request.Status;
        await db.SaveChangesAsync();
        return Results.Ok(item.ToDto());
    }
}
