using System.Diagnostics;
using UnderCover.Agent.Harness;

namespace UnderCover.Agent.Tests;

// Keeps every span the harness ends while it is alive.
public sealed class TraceRecorder : IDisposable
{
    private readonly List<Activity> _stopped = [];
    private readonly ActivityListener _listener;

    public TraceRecorder()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AgentHarness.TelemetrySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_stopped)
                {
                    _stopped.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public List<Activity> Spans
    {
        get
        {
            lock (_stopped)
            {
                return [.. _stopped];
            }
        }
    }

    public Activity Agent(string name) => Spans.Single(a => a.DisplayName == $"invoke_agent {name}");

    public List<Activity> Inside(Activity root) => Spans.Where(a => a.TraceId == root.TraceId && a != root).ToList();

    public void Dispose() => _listener.Dispose();
}
