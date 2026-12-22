using System.Diagnostics;
using OpenTelemetry;

namespace UnderCover.Agent.Harness;

// Langfuse reads these from every span, so each span takes them from its parent.
// They are not baggage, which would also go out in the headers of the model calls.
public sealed class TraceContextProcessor : BaseProcessor<Activity>
{
    private static readonly string[] Inherited =
    [
        "langfuse.environment",
        "langfuse.session.id",
        "langfuse.experiment.id",
        "langfuse.experiment.name",
        "langfuse.experiment.dataset.id",
        "langfuse.experiment.item.id",
        "langfuse.experiment.item.root_observation_id",
    ];

    public override void OnStart(Activity data)
    {
        foreach (var name in Inherited)
        {
            if (data.Parent?.GetTagItem(name) is { } value)
            {
                data.SetTag(name, value);
            }
        }
    }
}
