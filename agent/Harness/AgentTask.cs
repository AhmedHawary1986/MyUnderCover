using Microsoft.Extensions.AI;

namespace UnderCover.Agent.Harness;

public sealed record ModelCall(string Model, string Provider, decimal Cost, long DurationMs);

// One conversation: the goal, the tools, and the services the tools can ask for.
public sealed record AgentTask
{
    // Names the agent in traces.
    public required string Name { get; init; }

    // Groups the traces of one run, such as every pass and helper of a queue run.
    public required string SessionId { get; init; }

    public required string Instructions { get; init; }

    public required string Prompt { get; init; }

    public required IReadOnlyList<AITool> Tools { get; init; }

    public required IServiceProvider Services { get; init; }

    public required Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> InvokeTool { get; init; }

    public required Func<ModelCall, CancellationToken, Task> RecordModelCall { get; init; }

    public int MaxToolRounds { get; init; } = 40;

    public TimeSpan TimeLimit { get; init; } = Timeout.InfiniteTimeSpan;
}
