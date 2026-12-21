using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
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
        var activities = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AgentHarness.TelemetrySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (activities)
                {
                    activities.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        var model = new StubModel(request => request.Replies == 0 ? Call(("ping", new { })) : Say("All done."));
        await using var services = new ServiceCollection().BuildServiceProvider();
        var name = $"TraceTest{Guid.NewGuid():N}";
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
        });

        List<Activity> trace;
        lock (activities)
        {
            var root = activities.Single(a => a.DisplayName == $"invoke_agent {name}");
            Assert.Equal("run-7", root.GetTagItem("langfuse.session.id"));
            Assert.Equal("Ping once.", root.GetTagItem("langfuse.observation.input"));
            Assert.Equal("All done.", root.GetTagItem("langfuse.observation.output"));
            trace = activities.Where(a => a.TraceId == root.TraceId && a != root).ToList();
        }

        Assert.Equal(2, trace.Count(a => a.GetTagItem("gen_ai.operation.name") as string == "chat"));
        Assert.Single(trace, a => a.DisplayName == "execute_tool ping");
    }
}
