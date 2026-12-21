using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace UnderCover.Agent.Harness;

// Runs an agent: the model calls tools until it is done. It knows nothing about claims.
public sealed class AgentHarness(IChatClient chatClient)
{
    public const string TelemetrySourceName = "UnderCover.Agent.Harness";

    internal static readonly ActivitySource Telemetry = new(TelemetrySourceName);

    // Returns the agent's closing message.
    public async Task<string> RunAsync(AgentTask task, CancellationToken cancellationToken = default)
    {
        using var activity = StartActivity(task);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(task.TimeLimit);
        try
        {
            var response = await BuildClient(task).GetResponseAsync(
                [new(ChatRole.System, task.Instructions), new(ChatRole.User, task.Prompt)],
                CreateOptions(task),
                limit.Token);
            activity?.SetTag("langfuse.observation.output", response.Messages[^1].Text);
            return response.Messages[^1].Text;
        }
        catch (OperationCanceledException ex) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            var timeout = new TimeoutException($"The attempt took longer than {task.TimeLimit.TotalMinutes:0.##} minutes.", ex);
            activity?.SetStatus(ActivityStatusCode.Error, timeout.Message);
            throw timeout;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
    }

    // The model and tool calls of the conversation are traced inside this activity.
    private static Activity? StartActivity(AgentTask task) =>
        Telemetry.StartActivity($"invoke_agent {task.Name}")
            ?.SetTag("gen_ai.operation.name", "invoke_agent")
            .SetTag("gen_ai.agent.name", task.Name)
            .SetTag("langfuse.session.id", task.SessionId)
            .SetTag("langfuse.observation.input", task.Prompt);

    private IChatClient BuildClient(AgentTask task) =>
        new ChatClientBuilder(chatClient)
            .UseFunctionInvocation(configure: client =>
            {
                client.IncludeDetailedErrors = true;
                client.MaximumIterationsPerRequest = task.MaxToolRounds;
                client.FunctionInvoker = task.InvokeTool;
            })
            .UseOpenTelemetry(sourceName: TelemetrySourceName, configure: client => client.EnableSensitiveData = true)
            .Use(
                async (messages, options, inner, ct) =>
                {
                    var stopwatch = Stopwatch.StartNew();
                    var response = await inner.GetResponseAsync(messages, options, ct);
                    if (OpenRouter.ReadModelCall(response, stopwatch.ElapsedMilliseconds) is { } call)
                    {
                        // The current span is the model call's.
                        Activity.Current?.SetTag("langfuse.observation.cost_details", JsonSerializer.Serialize(new { total = call.Cost }));
                        await task.RecordModelCall(call, ct);
                    }

                    return response;
                },
                null)
            .Build(task.Services);

    private static ChatOptions CreateOptions(AgentTask task) => new()
    {
        Tools = [.. task.Tools],
        Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low },
        RawRepresentationFactory = _ => OpenRouter.CreateStrictRoutingOptions(),
    };
}
