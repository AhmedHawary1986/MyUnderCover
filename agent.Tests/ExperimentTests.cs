using System.Net;
using System.Text.Json;
using Microsoft.Extensions.AI;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Evals;
using UnderCover.Evals.Langfuse;
using Xunit;
using static UnderCover.Agent.Tests.StubModel;

namespace UnderCover.Agent.Tests;

public class ExperimentTests
{
    private static readonly List<EvalCase> Cases = EvalData.LoadHarderClaims().Where(c => c.Expected.Tiny).ToList();

    [Fact]
    public async Task TheAgentRecordsThePayoutTheToolWorksOut()
    {
        var model = new StubModel(request => request.Replies switch
        {
            0 => Call(("calculate_payout", new
            {
                benefit = "passport",
                lines = new[] { new { description = "New passport", amount = 90m, quantity = 1, kind = "expense", nights = 0, hours = 0m } },
                paidByOthers = 0m,
            })),
            1 => Call(Record("approve", 90)),
            _ => Say("Done."),
        });

        var answer = await Agent(model, withPayoutTool: true).DecideAsync(Cases[0], "test");

        Assert.Equal(new AgentAnswer(ClaimOutcome.Approve, 90, "Why.", 0), answer);
        Assert.Contains(model.Requests[1].ToolResults, r => r.Contains("\"payout\":90"));
    }

    [Fact]
    public async Task OnlyThePayoutToolExperimentHasTheTool()
    {
        var model = new StubModel(_ => Say("Done."));

        await Agent(model, withPayoutTool: false).DecideAsync(Cases[0], "test");
        await Agent(model, withPayoutTool: true).DecideAsync(Cases[0], "test");

        Assert.Equal(["record_decision"], model.Requests[0].Options.Tools!.Select(t => t.Name));
        Assert.Equal(["record_decision", "calculate_payout"], model.Requests[1].Options.Tools!.Select(t => t.Name));
        Assert.DoesNotContain("payout tool", model.Requests[0].SystemPrompt);
        Assert.Contains("payout tool", model.Requests[1].SystemPrompt);
    }

    [Fact]
    public async Task TheAgentSeesTheClaimAndThePolicyButNotTheHandlersDecision()
    {
        var model = new StubModel(_ => Say("Done."));

        foreach (var evalCase in Cases)
        {
            await Agent(model).DecideAsync(evalCase, "test");
            var text = model.Requests[^1].AllText;
            Assert.Contains(evalCase.Claim.GetProperty("policy_id").GetString()!, text);
            Assert.Contains("trip_cost", text);
            Assert.DoesNotContain(evalCase.Expected.Reason, text);
        }
    }

    [Fact]
    public async Task DecisionsAreFinalAndAnApprovalNeedsAPayout()
    {
        var model = new StubModel(request => request.Replies switch
        {
            0 => Call(Record("approve", 0)),
            1 => Call(Record("decline", 0)),
            2 => Call(Record("approve", 50)),
            _ => Say("Done."),
        });

        var answer = await Agent(model).DecideAsync(Cases[0], "test");

        Assert.Equal(ClaimOutcome.Decline, answer.Decision);
        Assert.Equal(
            ["An approval needs a payout above zero", "Recorded decline", "A decision is already recorded on this claim, and decisions are final"],
            model.Requests[^1].ToolResults);
    }

    [Fact]
    public async Task NoDecisionCountsAsAReferral()
    {
        var answer = await Agent(new StubModel(_ => Say("Not sure."))).DecideAsync(Cases[0], "test");

        Assert.Equal(new AgentAnswer(ClaimOutcome.Refer, 0, "Nothing recorded", 0), answer);
    }

    [Fact]
    public async Task AClaimThatFailsIsReportedAndLeftOutOfTheScores()
    {
        var log = new List<string>();
        var model = new StubModel(request => request.UserPrompt.Contains(Cases[1].ClaimId)
            ? throw new InvalidOperationException("The model is down.")
            : Say("Done."));

        var scored = await new ExperimentRunner(null, null, log.Add).RunAsync(new("Test", "A test", Agent(model)), Cases);

        Assert.Equal(Cases.Count - 1, scored.Count);
        Assert.Contains($"{Cases[1].ClaimId}: failed, not scored: The model is down.", log);
    }

    [Fact]
    public async Task ARunIsKeptInLangfuseWithItsTracesAndScores()
    {
        using var recorder = new TraceRecorder();
        var server = new StubLangfuse();
        using var http = new HttpClient(server) { BaseAddress = new Uri("https://langfuse.test/") };
        var api = new LangfuseApiClient(http);

        var datasetId = await HarderClaimsDataset.UploadAsync(api, Cases);
        await new ExperimentRunner(api, datasetId, _ => { })
            .RunAsync(new("Test", "A test", Agent(new StubModel(_ => Say("Done.")))), Cases);

        var items = server.Bodies("api/public/dataset-items");
        Assert.Equal(Cases.Select(c => c.ClaimId), items.Select(i => i.GetProperty("id").GetString()));
        Assert.Equal("approve", items[0].GetProperty("expectedOutput").GetProperty("decision").GetString());

        var roots = recorder.Spans.Where(s => s.DisplayName == "experiment-item-task").ToList();
        Assert.Equal(Cases.Select(c => c.ClaimId), roots.Select(s => s.GetTagItem("langfuse.experiment.item.id")));
        Assert.Equal(Cases.Count, roots.Select(s => s.TraceId).Distinct().Count());
        Assert.All(roots, s => Assert.Equal("dataset-1", s.GetTagItem("langfuse.experiment.dataset.id")));
        Assert.Contains(recorder.Inside(roots[0]), s => s.DisplayName == "invoke_agent EvalAgent");
        var experimentId = Assert.Single(roots.Select(s => s.GetTagItem("langfuse.experiment.id")).Distinct());

        var scores = Assert.Single(server.Bodies("api/public/scores")).EnumerateArray().ToList();
        var claimScores = scores.Where(s => s.TryGetProperty("observationId", out _)).ToList();
        Assert.Equal(Cases.Count * 2, claimScores.Count);
        Assert.Equal(roots[0].SpanId.ToHexString(), claimScores[0].GetProperty("observationId").GetString());
        Assert.Equal(roots[0].TraceId.ToHexString(), claimScores[0].GetProperty("traceId").GetString());
        var ofTheRun = scores.Where(s => s.TryGetProperty("datasetRunId", out _)).ToList();
        Assert.All(ofTheRun, s => Assert.Equal(experimentId, s.GetProperty("datasetRunId").GetString()));
        var runScores = ofTheRun.Select(s => s.GetProperty("name").GetString()).ToList();
        Assert.Contains("kappa", runScores);
        Assert.DoesNotContain("precision", runScores);
    }

    [Fact]
    public async Task ARefusalFromLangfuseThrowsWithItsReason()
    {
        using var http = new HttpClient(new StubLangfuse(HttpStatusCode.Unauthorized)) { BaseAddress = new Uri("https://langfuse.test/") };

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => HarderClaimsDataset.UploadAsync(new LangfuseApiClient(http), Cases));

        Assert.Contains("401", ex.Message);
    }

    [Fact]
    public async Task ScoresThatLangfuseRejectsThrowWithTheReason()
    {
        var server = new StubLangfuse(HttpStatusCode.MultiStatus, """{"accepted":0,"rejected":1,"errors":[{"message":"Bad value"}]}""");
        using var http = new HttpClient(server) { BaseAddress = new Uri("https://langfuse.test/") };

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => new LangfuseApiClient(http).CreateScoresAsync([new("right", 1)]));

        Assert.Equal("Langfuse rejected 1 of 1 scores: Bad value", ex.Message);
    }

    [Fact]
    public void TheCommandReadsItsOptions()
    {
        Assert.Equal(new EvalCommand(false, 1), EvalCommand.Parse([]));
        Assert.Equal(new EvalCommand(true, 3), EvalCommand.Parse(["--times", "3", "--tiny"]));
        Assert.Null(EvalCommand.Parse(["--times", "0"]));
        Assert.Null(EvalCommand.Parse(["CLM-1201"]));
    }

    private static (string, object) Record(string decision, decimal payout) =>
        ("record_decision", new { rationale = "Why.", decision, payout });

    private static EvalAgent Agent(IChatClient model, bool withPayoutTool = false) =>
        new(new AgentHarness(model), EvalData.LoadPayoutRules(), EvalData.ReadPolicyWording(), withPayoutTool);

    private sealed class StubLangfuse(HttpStatusCode status = HttpStatusCode.OK, string reply = """{"id":"dataset-1"}""") : HttpMessageHandler
    {
        private readonly List<(string Path, JsonElement Body)> _requests = [];

        public List<JsonElement> Bodies(string path) =>
            _requests.Where(r => r.Path == $"/{path}").Select(r => r.Body).ToList();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement;
            _requests.Add((request.RequestUri!.AbsolutePath, body));
            return new HttpResponseMessage(status) { Content = new StringContent(reply) };
        }
    }
}
