using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;
using ChatCompletion = OpenAI.Chat.ChatCompletion;
using UnderCover.Agent.Harness;
using Xunit;
using static UnderCover.Agent.Tests.StubModel;

namespace UnderCover.Agent.Tests;

public class LangfuseTests
{
    private static readonly Dictionary<string, string> Configured = new()
    {
        ["LANGFUSE_ENABLED"] = "true",
        ["LANGFUSE_BASE_URL"] = "https://cloud.langfuse.com/",
        ["LANGFUSE_PUBLIC_KEY"] = "pk-lf-1",
        ["LANGFUSE_SECRET_KEY"] = "sk-lf-2",
    };

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("no")]
    public void IsOffUnlessEnabled(string? enabled)
    {
        var env = new Dictionary<string, string>(Configured);
        env.Remove("LANGFUSE_ENABLED");
        if (enabled is not null)
        {
            env["LANGFUSE_ENABLED"] = enabled;
        }

        Assert.Null(Langfuse.ReadSettings(env.GetValueOrDefault));
        Assert.Null(Langfuse.StartTracing(env.GetValueOrDefault));
    }

    [Fact]
    public void SendsTracesToTheOtelEndpointWithTheKeys()
    {
        var settings = Langfuse.ReadSettings(Configured.GetValueOrDefault);

        Assert.NotNull(settings);
        Assert.Equal("https://cloud.langfuse.com/api/public/otel/v1/traces", settings.TracesEndpoint.ToString());
        var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes("pk-lf-1:sk-lf-2"));
        Assert.Equal($"Authorization=Basic {expected}", settings.AuthorizationHeader);

        using var tracing = Langfuse.StartTracing(Configured.GetValueOrDefault);
        Assert.NotNull(tracing);
    }

    [Fact]
    public void EnabledWithoutAKeyFailsAndNamesIt()
    {
        var env = new Dictionary<string, string>(Configured) { ["LANGFUSE_SECRET_KEY"] = " " };

        var ex = Assert.Throws<InvalidOperationException>(() => Langfuse.ReadSettings(env.GetValueOrDefault));
        Assert.Contains("LANGFUSE_SECRET_KEY", ex.Message);
    }

    [Fact]
    public async Task TheHarnessTracesTheConversationWithItsModelAndToolCalls()
    {
        using var recorder = new TraceRecorder();
        var model = new StubModel(request => request.Replies == 0 ? Call(("ping", new { })) : Say("All done."));
        var name = await RunAsync(model);

        var root = recorder.Agent(name);
        Assert.Equal("run-7", root.GetTagItem("langfuse.session.id"));
        Assert.Equal("Ping once.", root.GetTagItem("langfuse.observation.input"));
        Assert.Equal("All done.", root.GetTagItem("langfuse.observation.output"));
        Assert.Equal(ActivityStatusCode.Unset, root.Status);
        var trace = recorder.Inside(root);
        Assert.Equal(2, trace.Count(a => a.GetTagItem("gen_ai.operation.name") as string == "chat"));
        Assert.Single(trace, a => a.DisplayName == "execute_tool ping");
    }

    [Fact]
    public async Task AConversationThatFailsIsAnErrorInTheTrace()
    {
        using var recorder = new TraceRecorder();
        var model = new StubModel((_, _) => throw new InvalidOperationException("The model is down."));
        var name = $"FailTest{Guid.NewGuid():N}";

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(model, name));

        var root = recorder.Agent(name);
        Assert.Equal((ActivityStatusCode.Error, "The model is down."), (root.Status, root.StatusDescription));
    }

    [Fact]
    public async Task AConversationThatTimesOutIsAnErrorInTheTrace()
    {
        using var recorder = new TraceRecorder();
        var model = new StubModel(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Say("Never.");
        });
        var name = $"TimeoutTest{Guid.NewGuid():N}";

        var ex = await Assert.ThrowsAsync<TimeoutException>(() => RunAsync(model, name, TimeSpan.FromMilliseconds(50)));

        var root = recorder.Agent(name);
        Assert.Equal((ActivityStatusCode.Error, ex.Message), (root.Status, root.StatusDescription));
    }

    [Fact]
    public async Task EachModelCallCarriesItsCost()
    {
        using var recorder = new TraceRecorder();
        var completion = ModelReaderWriter.Read<ChatCompletion>(BinaryData.FromString(
            """{"id":"1","object":"chat.completion","created":1,"model":"m","provider":"P","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"Done."}}],"usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15,"cost":0.0012}}"""));
        var model = new StubModel(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")) { RawRepresentation = completion });
        var name = await RunAsync(model);

        var chat = Assert.Single(recorder.Inside(recorder.Agent(name)), a => a.GetTagItem("gen_ai.operation.name") as string == "chat");
        Assert.Equal("""{"total":0.0012}""", chat.GetTagItem("langfuse.observation.cost_details"));
    }

    [Fact]
    public async Task EverySpanTakesTheExperimentFromItsParent()
    {
        using var recorder = new TraceRecorder();
        using var tracing = Sdk.CreateTracerProviderBuilder()
            .AddSource(AgentHarness.TelemetrySourceName)
            .AddProcessor(new TraceContextProcessor())
            .Build();
        using var root = AgentHarness.Telemetry.StartActivity("root")!;
        root.SetTag("langfuse.experiment.id", "experiment-1").SetTag("langfuse.experiment.description", "Only on the root");

        await RunAsync(new StubModel(request => request.Replies == 0 ? Call(("ping", new { })) : Say("Done.")));

        var inside = recorder.Inside(root);
        Assert.Contains(inside, s => s.DisplayName == "execute_tool ping");
        Assert.All(inside, s => Assert.Equal("experiment-1", s.GetTagItem("langfuse.experiment.id")));
        Assert.All(inside, s => Assert.Equal("run-7", s.GetTagItem("langfuse.session.id")));
        Assert.All(inside, s => Assert.Null(s.GetTagItem("langfuse.experiment.description")));
    }

    private static async Task<string> RunAsync(StubModel model, string? name = null, TimeSpan? timeLimit = null)
    {
        name ??= $"TraceTest{Guid.NewGuid():N}";
        await using var services = new ServiceCollection().BuildServiceProvider();
        await new AgentHarness(model).RunAsync(new AgentTask
        {
            Name = name,
            SessionId = "run-7",
            Instructions = "Be brief.",
            Prompt = "Ping once.",
            Tools = [AIFunctionFactory.Create(() => "pong", "ping")],
            Services = services,
            InvokeTool = (context, ct) => context.Function.InvokeAsync(context.Arguments, ct),
            RecordModelCall = (_, _) => Task.CompletedTask,
            TimeLimit = timeLimit ?? Timeout.InfiniteTimeSpan,
        });
        return name;
    }
}
