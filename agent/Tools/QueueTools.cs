using System.ComponentModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;

namespace UnderCover.Agent.Tools;

public static class QueueTools
{
    public static IReadOnlyList<AITool> All { get; } =
    [
        StrictTool.Create(ListWaitingClaimsAsync, "list_waiting_claims"),
        StrictTool.Create(GetTodoListAsync, "get_todo_list"),
        StrictTool.Create(AddTodoItemsAsync, "add_todo_items"),
        StrictTool.Create(UpdateTodoItemAsync, "update_todo_item"),
        StrictTool.Create(WorkClaimAsync, "work_claim"),
    ];

    [Description("Lists the claims waiting in the queue.")]
    private static async Task<List<ClaimQueueItem>> ListWaitingClaimsAsync(IServiceProvider services, CancellationToken ct)
    {
        var claims = await Run(services).Api.ListClaimsAsync(ct);
        return claims.Where(c => c.Status == ClaimStatus.Waiting).ToList();
    }

    [Description("Shows the run, the number of claims it can still work, and its to-do list.")]
    private static Task<CurrentRun> GetTodoListAsync(IServiceProvider services, CancellationToken ct) =>
        Run(services).Api.GetCurrentRunAsync(ct);

    [Description("Adds items to the end of the to-do list, in the order given.")]
    private static Task<List<TodoItem>> AddTodoItemsAsync(
        [Description("The items to add")] List<NewTodoItem> items,
        IServiceProvider services,
        CancellationToken ct)
    {
        var run = Run(services);
        return run.Api.AddTodoItemsAsync(run.ModelRunId, new(items), ct);
    }

    [Description("Sets the status of a to-do item that is not a claim. Claim items follow their claim on their own.")]
    private static Task<TodoItem> UpdateTodoItemAsync(
        [Description("The item's todoId")] int todoId,
        [Description("The new status")] TodoStatus status,
        IServiceProvider services,
        CancellationToken ct)
    {
        var run = Run(services);
        return run.Api.UpdateTodoItemAsync(run.ModelRunId, todoId, new(status), ct);
    }

    [Description("Hands one claim on the to-do list to a helper, waits for it to finish, and reports the result in one line.")]
    private static async Task<string> WorkClaimAsync(
        [Description("The claim ID, e.g. CLM-1001.")] string claimId,
        IServiceProvider services,
        CancellationToken ct)
    {
        var result = await Run(services).WorkClaimAsync(claimId, ct);
        return result.FormatLine();
    }

    private static RunContext Run(IServiceProvider services) => services.GetRequiredService<RunContext>();
}
