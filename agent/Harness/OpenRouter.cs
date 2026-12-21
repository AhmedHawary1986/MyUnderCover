using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;

namespace UnderCover.Agent.Harness;

// What OpenRouter adds to the OpenAI API. The OpenAI SDK has no typed properties for it.
public static class OpenRouter
{
    private static readonly Uri Endpoint = new("https://openrouter.ai/api/v1");

    public static IChatClient CreateClient(string apiKey, string modelName) =>
        new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions { Endpoint = Endpoint })
            .GetChatClient(modelName)
            .AsIChatClient();

    // Uses only providers that support every parameter we send.
    public static ChatCompletionOptions CreateStrictRoutingOptions()
    {
        var options = new ChatCompletionOptions();
#pragma warning disable SCME0001 // JsonPatch is the SDK's only way to send OpenRouter's own fields.
        options.Patch.Set("$.provider"u8, BinaryData.FromString("""{"require_parameters":true}"""));
#pragma warning restore SCME0001
        return options;
    }

    public static ModelCall? ReadModelCall(ChatResponse response, long durationMs)
    {
        if (response.RawRepresentation is not ChatCompletion completion)
        {
            return null;
        }

        var raw = JsonSerializer.Deserialize<RawCompletion>(ModelReaderWriter.Write(completion), JsonSerializerOptions.Web);
        return raw?.Usage?.Cost is { } cost
            ? new ModelCall(raw.Model, raw.Provider ?? "Unknown", cost, durationMs)
            : null;
    }

    private sealed record RawCompletion(string Model, string? Provider, RawUsage? Usage);

    private sealed record RawUsage(decimal? Cost);
}
