using System.Net.Http.Json;
using Microsoft.Extensions.AI;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Backend.Models;
using UnderCover.Backend.Tests;
using Xunit;
using static UnderCover.Agent.Tests.StubModel;

namespace UnderCover.Agent.Tests;

public class AgentRunnerTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>, IAsyncLifetime
{
    private readonly HttpClient _backend = factory.CreateClient();
    private readonly List<string> _log = [];
    private readonly HashSet<string> _failing = [];
    private readonly HashSet<string> _failingOnce = [];

    public async Task InitializeAsync() => (await _backend.PostAsync("/api/reseed", null)).EnsureSuccessStatusCode();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PlansAListAndWorksTheClaimsInTheOrderTheModelChose()
    {
        var model = CreateModel(request => request.Replies switch
        {
            0 => Call(("list_waiting_claims", new { })),
            1 => Plan("CLM-1003", "CLM-1001", "CLM-1002"),
            2 => Work("CLM-1003", "CLM-1001", "CLM-1002"),
            _ => Say("Three claims declined."),
        });

        var outcome = await RunAsync(model, cap: 3);

        Assert.Equal(new RunOutcome(true, "Three claims declined."), outcome);
        Assert.Equal(
            ["CLM-1003 | decline | $0.00 | decided", "CLM-1001 | decline | $0.00 | decided", "CLM-1002 | decline | $0.00 | decided"],
            _log);
        var run = await CurrentRunAsync();
        Assert.Equal(("finished", "Three claims declined.", 3), (run.Status, run.Summary, run.Cap));
        Assert.Equal(
            [("CLM-1003", "done"), ("CLM-1001", "done"), ("CLM-1002", "done"), (null, "to_do")],
            run.TodoItems.Select(t => (t.ClaimId, t.Status)));
    }

    [Fact]
    public async Task ACappedRunLeavesTheRestWaitingEvenWhenTheModelAsksForMore()
    {
        var model = CreateModel(request => request.Replies switch
        {
            0 => Plan("CLM-1001", "CLM-1002", "CLM-1003"),
            1 => Work("CLM-1001", "CLM-1002", "CLM-1003"),
            _ => Say("Done."),
        });

        var outcome = await RunAsync(model, cap: 2);

        Assert.True(outcome.Completed);
        Assert.Equal("CLM-1003 | not started: The run has reached its cap of 2. Claim CLM-1003 stays waiting.", _log[^1]);
        Assert.Equal(23, (await ClaimsAsync("waiting")).Count);
        Assert.Equal(["CLM-1001", "CLM-1002"], await ClaimsAsync("decided"));
    }

    [Fact]
    public async Task AFailedClaimDoesNotStopTheRunAndIsDecidedOnItsSecondTry()
    {
        _failingOnce.Add("CLM-1001");
        var model = CreateModel(request => request.Replies switch
        {
            0 => Plan("CLM-1001", "CLM-1002"),
            1 => Work("CLM-1001", "CLM-1002"),
            2 => Work("CLM-1001"),
            _ => Say("Done."),
        });

        var outcome = await RunAsync(model, cap: 2);

        Assert.True(outcome.Completed);
        Assert.Equal(
            ["CLM-1001 | failed: Provider down. | back in the queue", "CLM-1002 | decline | $0.00 | decided", "CLM-1001 | decline | $0.00 | decided"],
            _log);
    }

    [Fact]
    public async Task AClaimThatFailsTwiceIsLeftForAHandlerAndNotStartedAgain()
    {
        _failing.Add("CLM-1001");
        var model = CreateModel(request => request.Replies switch
        {
            0 => Plan("CLM-1001", "CLM-1002"),
            1 => Work("CLM-1001", "CLM-1001", "CLM-1001", "CLM-1002"),
            _ => Say(string.Empty),
        });

        var outcome = await RunAsync(model, cap: 2);

        Assert.Equal(new RunOutcome(true, "1 claims decided. Left for a handler: CLM-1001."), outcome);
        Assert.Equal("CLM-1001 | failed: Provider down. | left for a handler", _log[1]);
        Assert.Equal("CLM-1001 | not started: Claim CLM-1001 cannot be started from status needs_handler.", _log[2]);
        Assert.Equal("left_for_handler", (await CurrentRunAsync()).TodoItems[0].Status);
        Assert.Equal(2, (await _backend.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1001"))!.Steps.Count(s => s.Kind == "failure"));
    }

    [Fact]
    public async Task AMissedClaimWithinTheCapIsWorkedInAnotherPass()
    {
        var pass = 0;
        var model = CreateModel(request => (request.Replies == 0 ? ++pass : pass, request.Replies) switch
        {
            (1, 0) => Plan("CLM-1001", "CLM-1002"),
            (1, 1) => Work("CLM-1001"),
            (1, _) => Say("All done."),
            (2, 0) => Work("CLM-1002"),
            _ => Say("Both done."),
        });

        var outcome = await RunAsync(model, cap: 2);

        Assert.Equal(new RunOutcome(true, "Both done."), outcome);
        Assert.Equal(2, _log.Count);
        Assert.Contains(model.Requests, r => IsQueue(r) && r.UserPrompt.Contains("can still work 1 claims"));
    }

    [Fact]
    public async Task AFailedPassCarriesOnWithoutRepeatingADecidedClaim()
    {
        var pass = 0;
        var model = CreateModel(request => (request.Replies == 0 ? ++pass : pass, request.Replies) switch
        {
            (1, 0) => Plan("CLM-1001", "CLM-1002"),
            (1, 1) => Work("CLM-1001"),
            (1, _) => throw new InvalidOperationException("Provider down."),
            (2, 0) => Work("CLM-1002"),
            _ => Say("Done."),
        });

        var outcome = await RunAsync(model, cap: 2);

        Assert.True(outcome.Completed);
        Assert.Equal(
            ["CLM-1001 | decline | $0.00 | decided", "The queue agent failed: Provider down.", "CLM-1002 | decline | $0.00 | decided"],
            _log);
    }

    [Fact]
    public async Task ThreePassesWithNoProgressStopTheRun()
    {
        var model = CreateModel(_ => throw new InvalidOperationException("Provider down."));

        var outcome = await RunAsync(model, cap: null);

        Assert.False(outcome.Completed);
        Assert.Equal("The run stopped after 3 passes with no progress. 0 claims decided. Left for a handler: none. 25 claims it could have worked are still waiting.", outcome.Summary);
        Assert.Equal(3, model.Requests.Count);
        Assert.Equal("stopped", (await CurrentRunAsync()).Status);
        Assert.Equal(25, (await ClaimsAsync("waiting")).Count);
    }

    [Fact]
    public async Task AFullQueueFinishesPastTheLibrarysDefaultNumberOfRounds()
    {
        var all = await ClaimsAsync("waiting");
        var model = CreateModel(request => request.Replies switch
        {
            0 => Plan([.. all]),
            var n when n <= 50 && n % 2 == 1 => Call(("get_todo_list", new { })),
            var n when n <= 50 => Work(all[(n / 2) - 1]),
            _ => Say("All 25 done."),
        });

        var outcome = await RunAsync(model, cap: null);

        Assert.Equal(new RunOutcome(true, "All 25 done."), outcome);
        Assert.Equal(52, model.Requests.Count(IsQueue));
        Assert.Equal(25, (await ClaimsAsync("decided")).Count);
    }

    [Fact]
    public async Task TheQueueAgentNeverSeesAStoryOrADocument()
    {
        var model = CreateModel(request => request.Replies switch
        {
            0 => Call(("list_waiting_claims", new { }), ("get_todo_list", new { })),
            1 => Plan("CLM-1001"),
            2 => Work("CLM-1001"),
            3 => Call(("get_todo_list", new { }), ("list_waiting_claims", new { })),
            _ => Say("Done."),
        });

        await RunAsync(model, cap: 1);

        var claim = await _backend.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1001");
        var seen = string.Join('\n', model.Requests.Where(IsQueue).Select(r => r.AllText));
        Assert.Contains("CLM-1001 | decline | $0.00 | decided", seen);
        Assert.DoesNotContain(claim!.Story[..40], seen);
        Assert.DoesNotContain(claim.CustomerName, seen);
        Assert.All(claim.Documents, d => Assert.DoesNotContain(d.Content[..Math.Min(40, d.Content.Length)], seen));
        Assert.Contains(claim.Story[..40], string.Join('\n', model.Requests.Where(r => !IsQueue(r)).Select(r => r.AllText)));
    }

    [Fact]
    public async Task TheFinalCheckCanBeTickedOff()
    {
        var model = CreateModel(request => request.Replies switch
        {
            0 => Plan("CLM-1001"),
            1 => Work("CLM-1001"),
            2 => Call(("update_todo_item", new { todoId = FinalCheckId(), status = "done" })),
            _ => Say("Done."),
        });

        await RunAsync(model, cap: 1);

        Assert.All((await CurrentRunAsync()).TodoItems, t => Assert.Equal("done", t.Status));
    }

    [Fact]
    public async Task OneClaimRunsWithoutAQueueAgentAndIsRetriedOnce()
    {
        _failingOnce.Add("CLM-1004");
        var model = CreateModel(_ => throw new InvalidOperationException("The queue agent was used."));

        var outcome = await Runner(model).RunClaimAsync("CLM-1004");

        Assert.Equal(new RunOutcome(true, "CLM-1004 | decline | $0.00 | decided"), outcome);
        Assert.Equal(2, _log.Count);
        var run = await CurrentRunAsync();
        Assert.Equal("finished", run.Status);
        Assert.Equal(("CLM-1004", "done"), run.TodoItems.Select(t => (t.ClaimId, t.Status)).Single());

        Assert.Equal(new RunOutcome(false, "CLM-1004 is not waiting. Its status is decided."), await Runner(model).RunClaimAsync("CLM-1004"));
        Assert.Equal(new RunOutcome(false, "There is no claim CLM-9999."), await Runner(model).RunClaimAsync("CLM-9999"));
        Assert.Equal(run.ModelRunId, (await CurrentRunAsync()).ModelRunId);
    }

    [Fact]
    public async Task AnEmptyQueueStartsNoRun()
    {
        var all = await ClaimsAsync("waiting");
        await RunAsync(CreateModel(request => request.Replies switch
        {
            0 => Plan([.. all]),
            1 => Work([.. all]),
            _ => Say("Done."),
        }), cap: null);
        var run = await CurrentRunAsync();

        var outcome = await RunAsync(CreateModel(_ => Say("Unused.")), cap: null);

        Assert.Equal(new RunOutcome(true, "No claims are waiting."), outcome);
        Assert.Equal(run.ModelRunId, (await CurrentRunAsync()).ModelRunId);
    }

    [Fact]
    public async Task ARunIsOneTraceWithItsLogLinesAndHowItEnded()
    {
        using var recorder = new TraceRecorder();
        var model = CreateModel(request => request.Replies switch
        {
            0 => Plan("CLM-1001", "CLM-1002"),
            1 => Work("CLM-1001", "CLM-1002"),
            _ => Say("Two claims declined."),
        });

        await RunAsync(model, cap: 2);

        var sessionId = RunTrace.SessionId((await CurrentRunAsync()).ModelRunId);
        var root = recorder.Spans.Single(a => a.DisplayName == "agent_run" && a.GetTagItem("langfuse.session.id") as string == sessionId);
        Assert.Equal("Work the queue, at most 2 claims", root.GetTagItem("langfuse.observation.input"));
        Assert.Equal("Two claims declined.", root.GetTagItem("langfuse.observation.output"));
        Assert.Null(root.GetTagItem("langfuse.observation.level"));
        var trace = recorder.Inside(root);
        Assert.Equal(3, trace.Count(a => a.DisplayName.StartsWith("invoke_agent ")));
        Assert.Equal(_log, trace.Where(a => a.DisplayName == "log").OrderBy(a => a.StartTimeUtc).Select(a => a.GetTagItem("langfuse.observation.output")));
    }

    [Fact]
    public async Task ARunThatStopsWithClaimsWaitingIsAWarningInTheTrace()
    {
        using var recorder = new TraceRecorder();
        var outcome = await RunAsync(CreateModel(_ => Say("Nothing to do.")), cap: 1);

        var sessionId = RunTrace.SessionId((await CurrentRunAsync()).ModelRunId);
        var root = recorder.Spans.Single(a => a.DisplayName == "agent_run" && a.GetTagItem("langfuse.session.id") as string == sessionId);
        Assert.False(outcome.Completed);
        Assert.Equal("WARNING", root.GetTagItem("langfuse.observation.level"));
        Assert.Equal(outcome.Summary, root.GetTagItem("langfuse.observation.status_message"));
    }

    private static bool IsQueue(ModelRequest request) => request.SystemPrompt.StartsWith("# Running the Queue");

    private static ChatResponse Plan(params string[] claimIds) =>
        Call(("add_todo_items", new
        {
            items = claimIds.Select(id => new { text = $"Work {id}", claimId = (string?)id })
                .Append(new { text = "Final check", claimId = (string?)null })
                .ToList(),
        }));

    private static ChatResponse Work(params string[] claimIds) =>
        Call([.. claimIds.Select(id => ("work_claim", (object)new { claimId = id }))]);

    // The claim helper reads its claim and declines it, unless the test makes that claim fail.
    private StubModel CreateModel(Func<ModelRequest, ChatResponse> queueAgent) => new(request =>
    {
        if (IsQueue(request))
        {
            return queueAgent(request);
        }

        var claimId = request.UserPrompt.Split(' ')[2];
        if (_failing.Contains(claimId) || _failingOnce.Remove(claimId))
        {
            throw new InvalidOperationException("Provider down.");
        }

        return request.Replies switch
        {
            0 => Call(("get_claim", new { id = claimId })),
            1 => Call(Decide("decline", 0m)),
            _ => Say("Done."),
        };
    });

    private AgentRunner Runner(StubModel model) => new(new UnderCoverApiClient(_backend), new AgentHarness(model), "test/model", _log.Add);

    private Task<RunOutcome> RunAsync(StubModel model, int? cap) => Runner(model).RunQueueAsync(cap);

    private int FinalCheckId() =>
        Task.Run(CurrentRunAsync).Result.TodoItems.Single(t => t.ClaimId is null).TodoId;

    private async Task<CurrentRunDto> CurrentRunAsync() =>
        (await _backend.GetFromJsonAsync<CurrentRunDto>("/api/model-runs/current"))!;

    private async Task<List<string>> ClaimsAsync(string status) =>
        (await _backend.GetFromJsonAsync<List<ClaimQueueItemDto>>("/api/claims"))!
            .Where(c => c.Status == status)
            .Select(c => c.ClaimId)
            .ToList();
}
