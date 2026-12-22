using System.Diagnostics;

namespace UnderCover.Agent.Harness;

// One run in Langfuse: a span that holds the run's conversations and log lines, and ends with how the run ended.
public sealed class RunTrace : IDisposable
{
    private readonly Activity? _activity;

    public RunTrace(int runId, string input)
    {
        _activity = AgentHarness.Telemetry.StartActivity("agent_run")
            ?.SetTag("langfuse.session.id", SessionId(runId))
            .SetTag("langfuse.observation.input", input);
    }

    public static string SessionId(int runId) => $"run-{runId}";

    // Adds the line as an event inside the span that is running.
    public static void Log(string line) =>
        AgentHarness.Telemetry.StartActivity("log")
            ?.SetTag("langfuse.observation.type", "event")
            .SetTag("langfuse.observation.output", line)
            .Dispose();

    // A run that stops before its work is done shows as a warning.
    public void Finish(bool completed, string summary)
    {
        _activity?.SetTag("langfuse.observation.output", summary);
        if (!completed)
        {
            _activity?.SetTag("langfuse.observation.level", "WARNING")
                .SetTag("langfuse.observation.status_message", summary);
        }
    }

    public void Dispose() => _activity?.Dispose();
}
