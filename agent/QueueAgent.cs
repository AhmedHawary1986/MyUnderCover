using System.ComponentModel;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace UnderCover.Agent;

[JsonConverter(typeof(JsonStringEnumConverter<TodoStatus>))]
public enum TodoStatus
{
    [JsonStringEnumMemberName("to_do")]
    ToDo,
    [JsonStringEnumMemberName("in_progress")]
    InProgress,
    [JsonStringEnumMemberName("done")]
    Done,
    [JsonStringEnumMemberName("left_for_handler")]
    LeftForHandler,
}

public sealed record NewTodo(
    [property: Description("Short text for the item")] string Text,
    [property: Description("The claim the item is for, or null for other work")] string? ClaimId);

// Plans and runs the queue. It hands each claim to a ClaimAgent and sees one line back, never the claim itself.
public sealed class QueueAgent(HttpClient httpClient, IChatClient chatClient, int modelRunId, Action<string> log)
{
    private const int BaseToolRounds = 40;
    private const int ToolRoundsPerClaim = 4;

    private readonly ClaimAgent _claimAgent = new(httpClient, chatClient, modelRunId);

    public int ClaimsAttempted { get; private set; }

    // One pass is one conversation. Returns the agent's closing summary.
    public async Task<string> RunPassAsync(int claimsRemaining)
    {
        var instructions = await httpClient.GetStringAsync("/api/agent/instructions/queue");
        using var client = AgentChat.Create(
            chatClient,
            (call, ct) => httpClient.PostAsJsonAsync($"/api/model-runs/{modelRunId}/model-calls", new { call.Cost, call.DurationMs }, ct),
            configure => configure.MaximumIterationsPerRequest = BaseToolRounds + (claimsRemaining * ToolRoundsPerClaim));

        var response = await client.GetResponseAsync(
            [
                new(ChatRole.System, instructions),
                new(ChatRole.User, $"Work the queue now. This run can still work {claimsRemaining} claims."),
            ],
            AgentChat.CreateOptions(CreateTools()));
        return response.Messages[^1].Text;
    }

    private List<AITool> CreateTools()
    {
        [Description("Lists the claims waiting in the queue.")]
        async Task<List<WaitingClaim>> ListWaitingClaimsAsync()
        {
            var claims = await httpClient.GetFromJsonAsync<List<WaitingClaim>>("/api/claims") ?? [];
            return claims.Where(c => c.Status == "waiting").ToList();
        }

        [Description("Shows the run, the number of claims it can still work, and its to-do list.")]
        async Task<string> GetTodoListAsync() =>
            await (await httpClient.GetAsync("/api/model-runs/current")).ReadForModelAsync();

        [Description("Adds items to the end of the to-do list, in the order given.")]
        async Task<string> AddTodoItemsAsync([Description("The items to add")] List<NewTodo> items) =>
            await (await httpClient.PostAsJsonAsync($"/api/model-runs/{modelRunId}/todos", new { items })).ReadForModelAsync();

        [Description("Sets the status of a to-do item that is not a claim.")]
        async Task<string> UpdateTodoItemAsync(
            [Description("The item's todoId")] int todoId,
            [Description("The new status")] TodoStatus status) =>
            await (await httpClient.PutAsJsonAsync($"/api/model-runs/{modelRunId}/todos/{todoId}", new { status })).ReadForModelAsync();

        [Description("Hands one claim to a helper, waits for it to finish, and reports the result in one line.")]
        async Task<string> WorkClaimAsync([Description("The claim ID, e.g. CLM-1001.")] string claimId)
        {
            var result = await _claimAgent.RunAsync(claimId, Guid.NewGuid().ToString("N"));
            if (result.Status is not null)
            {
                ClaimsAttempted++;
            }

            log(result.FormatLine());
            return result.FormatLine();
        }

        return
        [
            AgentChat.CreateStrictTool(ListWaitingClaimsAsync, "list_waiting_claims"),
            AgentChat.CreateStrictTool(GetTodoListAsync, "get_todo_list"),
            AgentChat.CreateStrictTool(AddTodoItemsAsync, "add_todo_items"),
            AgentChat.CreateStrictTool(UpdateTodoItemAsync, "update_todo_item"),
            AgentChat.CreateStrictTool(WorkClaimAsync, "work_claim"),
        ];
    }

    private sealed record WaitingClaim(
        string ClaimId,
        string CustomerId,
        string ClaimType,
        string SubmittedOn,
        decimal AmountClaimed,
        string Status);
}
