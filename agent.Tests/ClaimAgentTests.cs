using System.Net.Http.Json;
using Microsoft.Extensions.AI;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Backend.Models;
using UnderCover.Backend.Tests;
using Xunit;
using static UnderCover.Agent.Tests.StubModel;

namespace UnderCover.Agent.Tests;

public class ClaimAgentTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>, IAsyncLifetime
{
    private readonly HttpClient _backend = factory.CreateClient();
    private int _runId;

    public async Task InitializeAsync()
    {
        (await _backend.PostAsync("/api/reseed", null)).EnsureSuccessStatusCode();
        var api = new UnderCoverApiClient(_backend);
        _runId = (await api.StartRunAsync(new("test/model", null))).ModelRunId;
        await api.AddTodoItemsAsync(_runId, new([new("Work claim CLM-1001", "CLM-1001")]));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task WorksAClaimAndRecordsEveryStep()
    {
        var model = new StubModel(request => request.Replies switch
        {
            0 => Call(
                ("get_claim", new { id = "CLM-1001" }),
                ("get_policy", new { policyId = "POL-2001" }),
                ("get_claim_history", new { customerId = "CUS-3001" }),
                ("read_section", new { sectionId = "manual-7-wild-animals" })),
            1 => Call(Decide("approve", 420m), ("pay_claim", new { amount = 420m })),
            _ => Say("Done."),
        });

        var result = await RunAsync(model, "t-1");

        Assert.Equal("CLM-1001 | approve | $420.00 | decided", result.FormatLine());
        var claim = await ClaimAsync();
        Assert.Equal(420m, claim.Payment!.Amount);
        Assert.Equal(
            ["tool_call", "tool_result", "tool_call", "tool_result", "tool_call", "tool_result", "tool_call", "section_read", "tool_call", "tool_result", "tool_call", "tool_result"],
            claim.Steps.Select(s => s.Kind));
        Assert.Equal("Claims manual: Wild animals", claim.Steps.Single(s => s.Kind == "section_read").Text);
        Assert.StartsWith("get_claim: {\"claimId\":\"CLM-1001\",", claim.Steps[1].Text);
        Assert.All(claim.Steps, s => Assert.Equal("t-1", s.ThreadId));
        Assert.Equal(ReasoningEffort.Low, model.Requests[0].Options.Reasoning?.Effort);
    }

    [Fact]
    public async Task PromptListsTheSectionsWithoutTheirText()
    {
        var model = new StubModel(_ => Say("Done."));

        await RunAsync(model, "t-1");

        var prompt = model.Requests[0].SystemPrompt;
        Assert.StartsWith("# Working a Claim", prompt);
        Assert.Contains("- `manual-9`: 9. Repeat claims", prompt);
        Assert.Contains("- `manual-7-wild-animals`: Wild animals", prompt);
        Assert.Contains("- `wording-3`: 3. Trip Delay", prompt);
        foreach (var id in new[] { "manual-9", "manual-7-wild-animals", "wording-3" })
        {
            var section = await _backend.GetStringAsync($"/api/documents/sections/{id}");
            var lastParagraph = section.Split("\n\n")[^1];
            Assert.DoesNotContain(lastParagraph, prompt);
        }
    }

    [Fact]
    public async Task AModelErrorFailsTheAttemptWithItsReason()
    {
        var result = await RunAsync(new StubModel(_ => throw new InvalidOperationException("Provider returned 502.\nTry later.")), "t-1");

        Assert.Equal("CLM-1001 | failed: Provider returned 502. Try later. | back in the queue", result.FormatLine());
        await AssertFailedAsync("Provider returned 502. Try later.");
    }

    [Fact]
    public async Task ATimeoutFailsTheAttempt()
    {
        var model = new StubModel(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Say("Never.");
        });

        var result = await RunAsync(model, "t-1", TimeSpan.FromSeconds(1.2));

        Assert.Equal(Api.ClaimStatus.Waiting, result.Status);
        await AssertFailedAsync("The attempt took longer than 0.02 minutes.");
    }

    [Fact]
    public async Task FinishingWithNoDecisionFailsTheAttempt()
    {
        await RunAsync(new StubModel(_ => Say("All good.")), "t-1");

        await AssertFailedAsync("The agent finished without recording a decision.");
    }

    [Fact]
    public async Task AnErrorAfterAnApprovalStillPaysOnce()
    {
        var model = new StubModel(request => request.Replies == 0
            ? Call(Decide("approve", 420m))
            : throw new InvalidOperationException("Provider down."));

        var result = await RunAsync(model, "t-1");

        Assert.Equal("CLM-1001 | approve | $420.00 | decided", result.FormatLine());
        var claim = await ClaimAsync();
        Assert.Equal(420m, claim.Payment!.Amount);
        Assert.Equal("note", claim.Steps[^1].Kind);
        Assert.DoesNotContain(claim.Steps, s => s.Kind == "failure");
    }

    [Fact]
    public async Task AnErrorAfterALargeApprovalLeavesThePaymentForSignOff()
    {
        var model = new StubModel(request => request.Replies switch
        {
            0 => Call(Decide("approve", 1450m)),
            1 => Call(("pay_claim", new { amount = 1450m })),
            _ => throw new InvalidOperationException("Provider down."),
        });

        var result = await RunAsync(model, "t-1");

        Assert.Equal("CLM-1001 | approve | $1,450.00 | awaiting_sign_off", result.FormatLine());
        Assert.Null((await ClaimAsync()).Payment);
        Assert.Contains("needs a handler's sign-off", model.Requests[^1].ToolResults.Last());
    }

    [Fact]
    public async Task ASecondAttemptStartsCleanAndTheClaimIsLeftForAHandlerAfterIt()
    {
        var model = new StubModel(request => request.Replies switch
        {
            0 => Call(("get_claim", new { id = "CLM-1001" })),
            1 => Call(("get_policy", new { policyId = "first-attempt-mark" })),
            _ => throw new InvalidOperationException("first-attempt-error"),
        });
        await RunAsync(model, "t-1");
        var firstAttempt = model.Requests.Count;

        var result = await RunAsync(model, "t-2");

        Assert.Equal("CLM-1001 | failed: first-attempt-error | left for a handler", result.FormatLine());
        Assert.Equal(2, model.Requests[firstAttempt].Messages.Count);
        Assert.Equal(model.Requests[0].AllText, model.Requests[firstAttempt].AllText);
        Assert.DoesNotContain("first-attempt", model.Requests[firstAttempt + 1].AllText);
        Assert.Equal(["t-1", "t-2"], (await ClaimAsync()).Steps.Select(s => s.ThreadId).Distinct());
    }

    [Fact]
    public async Task BadInputGoesBackToTheModelWithTheReason()
    {
        var model = new StubModel(request => request.Replies switch
        {
            0 => Call(Decide("decline", 50m)),
            1 => Call(("read_section", new { sectionId = "manual-99" }), ("get_policy", new { policyId = "../evaluations" })),
            2 => Call(("pay_claim", new { amount = "lots" })),
            3 => Call(Decide("decline", 0m)),
            _ => Say("Done."),
        });

        var result = await RunAsync(model, "t-1");

        Assert.Equal("CLM-1001 | decline | $0.00 | decided", result.FormatLine());
        var answers = model.Requests[^1].ToolResults.ToList();
        Assert.Equal("Refused: A declined or referred claim must have a payout of $0.00.", answers[0]);
        Assert.Equal("Refused: There is no section manual-99.", answers[1]);
        Assert.Equal("Refused: There is no policy ..%2Fevaluations.", answers[2]);
        Assert.Contains((await ClaimAsync()).Steps, s => s.Text.StartsWith("pay_claim failed:"));
    }

    [Fact]
    public async Task AClaimTheBackendWillNotStartIsReportedAndUntouched()
    {
        var model = new StubModel(_ => Say("Done."));

        var result = await CreateAgent(model).RunAsync("CLM-1002", "t-1");

        Assert.Equal("CLM-1002 | not started: Claim CLM-1002 is not on the run's to-do list. Add it first.", result.FormatLine());
        Assert.Empty(model.Requests);
    }

    private Task<ClaimRunResult> RunAsync(StubModel model, string threadId, TimeSpan? timeLimit = null) =>
        CreateAgent(model, timeLimit).RunAsync("CLM-1001", threadId);

    private ClaimAgent CreateAgent(StubModel model, TimeSpan? timeLimit = null) =>
        new(new UnderCoverApiClient(_backend), new AgentHarness(model), _runId, timeLimit);

    private async Task<ClaimDetailDto> ClaimAsync() =>
        (await _backend.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1001"))!;

    private async Task AssertFailedAsync(string reason)
    {
        var claim = await ClaimAsync();
        Assert.Equal("waiting", claim.Status);
        Assert.Equal(("failure", reason), claim.Steps.Select(s => (s.Kind, s.Text)).Last());
    }
}
