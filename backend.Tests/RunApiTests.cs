using System.Net;
using System.Net.Http.Json;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

public class RunApiTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    public async Task InitializeAsync() => (await _client.PostAsync("/api/reseed", null)).EnsureSuccessStatusCode();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task TodoList_IsKeptInOrderAndClaimItemsFollowTheirClaims()
    {
        var runId = await _client.StartRunAsync("CLM-1002", "CLM-1001");
        var added = await AddTodosAsync(runId, new NewTodoItem("Check for missed claims", null));
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);

        var run = await CurrentAsync();
        Assert.Equal("running", run.Status);
        Assert.Equal(25, run.ClaimsRemaining);
        Assert.Equal(
            [(1, "CLM-1002", "to_do"), (2, "CLM-1001", "to_do"), (3, null, "to_do")],
            run.TodoItems.Select(t => (t.Position, t.ClaimId, t.Status)));

        await StartAsync(runId, "CLM-1001", "t-1");
        Assert.Equal("in_progress", await TodoStatusAsync("CLM-1001"));
        await DecideAsync("CLM-1001", "t-1", HttpStatusCode.Created);
        Assert.Equal("done", await TodoStatusAsync("CLM-1001"));
        Assert.Equal("to_do", await TodoStatusAsync("CLM-1002"));

        var claimItem = run.TodoItems[0].TodoId;
        var finalCheck = run.TodoItems[2].TodoId;
        Assert.Equal(HttpStatusCode.Conflict, await UpdateTodoAsync(runId, claimItem, "done"));
        Assert.Equal(HttpStatusCode.BadRequest, await UpdateTodoAsync(runId, finalCheck, "finished"));
        Assert.Equal(HttpStatusCode.NotFound, await UpdateTodoAsync(runId, 99999, "done"));
        Assert.Equal(HttpStatusCode.OK, await UpdateTodoAsync(runId, finalCheck, "done"));
        Assert.Equal("done", (await CurrentAsync()).TodoItems[2].Status);
    }

    [Fact]
    public async Task AddTodoItems_RefusesRepeatedUnknownAndEmptyItems()
    {
        var runId = await _client.StartRunAsync("CLM-1001");

        Assert.Equal(HttpStatusCode.Conflict, (await AddTodosAsync(runId, new NewTodoItem("Again", "CLM-1001"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddTodosAsync(runId, new NewTodoItem("Unknown", "CLM-9999"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddTodosAsync(runId, new NewTodoItem("", null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddTodosAsync(runId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddTodosAsync(99999, new NewTodoItem("x", null))).StatusCode);
        Assert.Single((await CurrentAsync()).TodoItems);
    }

    [Fact]
    public async Task Cap_StopsAThirdClaimButNotARetry()
    {
        var runId = await _client.StartCappedRunAsync("test/model", 2, "CLM-1001", "CLM-1002", "CLM-1003");
        Assert.Equal(2, (await CurrentAsync()).ClaimsRemaining);

        await StartAsync(runId, "CLM-1001", "t-1");
        await FailAsync("CLM-1001", "t-1", HttpStatusCode.OK);
        Assert.Equal(2, (await CurrentAsync()).ClaimsRemaining);
        await StartAsync(runId, "CLM-1002", "t-2");
        await DecideAsync("CLM-1002", "t-2", HttpStatusCode.Created);

        await StartAsync(runId, "CLM-1003", "t-3", HttpStatusCode.Conflict);
        Assert.Equal("waiting", (await ClaimAsync("CLM-1003")).Status);
        Assert.Equal(1, (await CurrentAsync()).ClaimsRemaining);

        await StartAsync(runId, "CLM-1001", "t-4");
        Assert.Equal(0, (await CurrentAsync()).ClaimsRemaining);
    }

    [Fact]
    public async Task StartClaim_NeedsARunningRunWithTheClaimOnItsList()
    {
        var runId = await _client.StartRunAsync("CLM-1001");

        await StartAsync(runId, "CLM-1002", "t", HttpStatusCode.Conflict);
        await StartAsync(99999, "CLM-1001", "t", HttpStatusCode.BadRequest);
        await StartAsync(runId, "CLM-9999", "t", HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/model-runs", new StartModelRunRequest("m", 0))).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, await FinishAsync(runId, "done", "x"));
        Assert.Equal(HttpStatusCode.NotFound, await FinishAsync(99999, "finished", "x"));
        Assert.Equal(HttpStatusCode.NoContent, await FinishAsync(runId, "finished", "Nothing to do."));
        Assert.Equal(HttpStatusCode.Conflict, await FinishAsync(runId, "finished", "Again."));
        Assert.Equal(HttpStatusCode.Conflict, (await AddTodosAsync(runId, new NewTodoItem("Late", null))).StatusCode);
        await StartAsync(runId, "CLM-1001", "t", HttpStatusCode.Conflict);

        var run = await CurrentAsync();
        Assert.Equal(("finished", "Nothing to do.", 0), (run.Status, run.Summary, run.ClaimsRemaining));
        Assert.NotNull(run.FinishedAt);
    }

    [Fact]
    public async Task FirstFailureGoesBackInTheQueue_SecondIsLeftForAHandler()
    {
        var runId = await _client.StartRunAsync("CLM-1001");

        await StartAsync(runId, "CLM-1001", "t-1");
        await FailAsync("CLM-1001", "t-1", HttpStatusCode.OK, "The model timed out.");
        var claim = await ClaimAsync("CLM-1001");
        Assert.Equal("waiting", claim.Status);
        Assert.Equal("to_do", await TodoStatusAsync("CLM-1001"));
        Assert.Equal(("failure", "The model timed out.", "t-1"), claim.Steps.Select(s => (s.Kind, s.Text, s.ThreadId)).Single());

        await StartAsync(runId, "CLM-1001", "t-2");
        await FailAsync("CLM-1001", "t-2", HttpStatusCode.OK);
        Assert.Equal("needs_handler", (await ClaimAsync("CLM-1001")).Status);
        Assert.Equal("left_for_handler", await TodoStatusAsync("CLM-1001"));
        await StartAsync(runId, "CLM-1001", "t-3", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task FailClaim_ChangesNothingOnADecidedClaim()
    {
        var runId = await _client.StartRunAsync("CLM-1001");
        await StartAsync(runId, "CLM-1001", "t-1");
        await DecideAsync("CLM-1001", "t-1", HttpStatusCode.Created);

        await FailAsync("CLM-1001", "t-1", HttpStatusCode.Conflict);

        var claim = await ClaimAsync("CLM-1001");
        Assert.Equal("decided", claim.Status);
        Assert.Empty(claim.Steps);
        Assert.Equal("done", await TodoStatusAsync("CLM-1001"));
        await FailAsync("CLM-9999", "t-1", HttpStatusCode.NotFound);
        await FailAsync("CLM-1001", "", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ALateAnswerFromAnEarlierAttemptIsRefused()
    {
        var runId = await _client.StartRunAsync("CLM-1001");
        await StartAsync(runId, "CLM-1001", "t-1");
        await FailAsync("CLM-1001", "t-1", HttpStatusCode.OK);
        await StartAsync(runId, "CLM-1001", "t-2");

        await DecideAsync("CLM-1001", "t-1", HttpStatusCode.Conflict);
        await FailAsync("CLM-1001", "t-1", HttpStatusCode.Conflict);
        await DecideAsync("CLM-1001", "t-2", HttpStatusCode.Created);
    }

    [Fact]
    public async Task ANewRunTakesOverFromOneThatDied()
    {
        var first = await _client.StartRunAsync("CLM-1001", "CLM-1002");
        await StartAsync(first, "CLM-1001", "t-1");

        var second = await _client.StartRunAsync("CLM-1001");

        Assert.Equal("waiting", (await ClaimAsync("CLM-1001")).Status);
        await StartAsync(first, "CLM-1002", "t-2", HttpStatusCode.Conflict);
        await DecideAsync("CLM-1001", "t-1", HttpStatusCode.Conflict);

        await StartAsync(second, "CLM-1001", "t-3");
        var failed = await FailAsync("CLM-1001", "t-3", HttpStatusCode.OK);
        Assert.Equal(new FailedClaimDto("CLM-1001", "waiting", 1), await failed.Content.ReadFromJsonAsync<FailedClaimDto>());

        await StartAsync(second, "CLM-1001", "t-4");
        Assert.Equal(HttpStatusCode.NoContent, await FinishAsync(second, "stopped", "Stopped."));
        Assert.Equal("waiting", (await ClaimAsync("CLM-1001")).Status);
    }

    [Fact]
    public async Task SimultaneousRequests_StartAndPayAClaimOnce()
    {
        var runId = await _client.StartRunAsync("CLM-1001");

        var starts = await Task.WhenAll(Enumerable.Range(1, 6).Select(n =>
            _client.PostAsJsonAsync("/api/claims/CLM-1001/start", new StartClaimRequest($"t-{n}", runId))));
        Assert.Single(starts, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(5, starts.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var winner = Array.FindIndex(starts, r => r.StatusCode == HttpStatusCode.OK) + 1;
        await DecideAsync("CLM-1001", $"t-{winner}", HttpStatusCode.Created);
        var payments = await Task.WhenAll(Enumerable.Range(1, 6).Select(_ =>
            _client.PostAsJsonAsync("/api/claims/CLM-1001/payments", new PayClaimRequest(420m))));
        Assert.Single(payments, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, payments.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task RunModelCalls_AddToTheRun()
    {
        var runId = await _client.StartRunAsync();

        Assert.Equal(HttpStatusCode.NoContent, await RecordCallAsync(runId, 0.01m, 200));
        Assert.Equal(HttpStatusCode.NoContent, await RecordCallAsync(runId, 0.02m, 300));
        Assert.Equal(HttpStatusCode.BadRequest, await RecordCallAsync(runId, -1m, 300));
        Assert.Equal(HttpStatusCode.NotFound, await RecordCallAsync(99999, 1m, 300));

        var run = await factory.ReadRunAsync(runId);
        Assert.Equal((0.03m, 500L), (run.TotalCost, run.TotalDurationMs));
    }

    private async Task<CurrentRunDto> CurrentAsync() =>
        (await _client.GetFromJsonAsync<CurrentRunDto>("/api/model-runs/current"))!;

    private async Task<string> TodoStatusAsync(string claimId) =>
        (await CurrentAsync()).TodoItems.Single(t => t.ClaimId == claimId).Status;

    private async Task<ClaimDetailDto> ClaimAsync(string claimId) =>
        (await _client.GetFromJsonAsync<ClaimDetailDto>($"/api/claims/{claimId}"))!;

    private Task<HttpResponseMessage> AddTodosAsync(int runId, params NewTodoItem[] items) =>
        _client.PostAsJsonAsync($"/api/model-runs/{runId}/todos", new AddTodoItemsRequest([.. items]));

    private async Task<HttpStatusCode> UpdateTodoAsync(int runId, int todoId, string status) =>
        (await _client.PutAsJsonAsync($"/api/model-runs/{runId}/todos/{todoId}", new UpdateTodoItemRequest(status))).StatusCode;

    private async Task<HttpStatusCode> FinishAsync(int runId, string status, string summary) =>
        (await _client.PostAsJsonAsync($"/api/model-runs/{runId}/finish", new FinishModelRunRequest(status, summary))).StatusCode;

    private async Task<HttpStatusCode> RecordCallAsync(int runId, decimal cost, long durationMs) =>
        (await _client.PostAsJsonAsync($"/api/model-runs/{runId}/model-calls", new RecordRunModelCallRequest(cost, durationMs))).StatusCode;

    private async Task StartAsync(int runId, string claimId, string threadId, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await _client.PostAsJsonAsync($"/api/claims/{claimId}/start", new StartClaimRequest(threadId, runId));
        Assert.Equal(expected, response.StatusCode);
    }

    private async Task DecideAsync(string claimId, string threadId, HttpStatusCode expected)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/claims/{claimId}/decision",
            new RecordDecisionRequest("approve", 420m, "c", "r", "s", threadId));
        Assert.Equal(expected, response.StatusCode);
    }

    private async Task<HttpResponseMessage> FailAsync(string claimId, string threadId, HttpStatusCode expected, string reason = "Failed.")
    {
        var response = await _client.PostAsJsonAsync($"/api/claims/{claimId}/fail", new FailClaimRequest(threadId, reason));
        Assert.Equal(expected, response.StatusCode);
        return response;
    }
}
