using System.Text.Json;
using Microsoft.Extensions.AI;

namespace UnderCover.Agent.Harness;

public static class StrictTool
{
    // The library indents results by default, which only costs tokens.
    private static readonly JsonSerializerOptions CompactJson = new(AIJsonUtilities.DefaultOptions) { WriteIndented = false };

    public static AIFunction Create(Delegate method, string name) =>
        AIFunctionFactory.Create(method, new AIFunctionFactoryOptions
        {
            Name = name,
            SerializerOptions = CompactJson,
            AdditionalProperties = new Dictionary<string, object?> { ["strict"] = true },
        });
}
