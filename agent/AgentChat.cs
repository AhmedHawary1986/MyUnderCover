using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ChatCompletion = OpenAI.Chat.ChatCompletion;
using ChatCompletionOptions = OpenAI.Chat.ChatCompletionOptions;

namespace UnderCover.Agent;

public sealed record ModelCall(string Model, string Provider, decimal Cost, long DurationMs);

// What the queue agent and the claim agent share: the tool loop, strict tools and the cost of each model call.
public static class AgentChat
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    public static IChatClient Create(
        IChatClient chatClient,
        Func<ModelCall, CancellationToken, Task> recordModelCall,
        Action<FunctionInvokingChatClient> configure) =>
        new ChatClientBuilder(chatClient)
            .UseFunctionInvocation(configure: client =>
            {
                client.IncludeDetailedErrors = true;
                configure(client);
            })
            .Use(
                async (messages, options, inner, ct) =>
                {
                    var stopwatch = Stopwatch.StartNew();
                    var response = await inner.GetResponseAsync(messages, options, ct);
                    if (ReadModelCall(response, stopwatch.ElapsedMilliseconds) is { } call)
                    {
                        await recordModelCall(call, ct);
                    }

                    return response;
                },
                null)
            .Build();

    public static ChatOptions CreateOptions(IList<AITool> tools) => new()
    {
        Tools = tools,
        Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low },
        RawRepresentationFactory = _ => CreateStrictRoutingOptions(),
    };

    public static AIFunction CreateStrictTool(Delegate method, string name) =>
        AIFunctionFactory.Create(method, new AIFunctionFactoryOptions
        {
            Name = name,
            AdditionalProperties = new Dictionary<string, object?> { ["strict"] = true },
        });

    // OpenRouter adds the provider and what it charged to each response. The OpenAI SDK has no typed properties for them.
    private static ModelCall? ReadModelCall(ChatResponse response, long durationMs)
    {
        if (response.RawRepresentation is not ChatCompletion completion)
        {
            return null;
        }

        var raw = JsonSerializer.Deserialize<RawCompletion>(ModelReaderWriter.Write(completion), WebJson);
        return raw?.Usage?.Cost is { } cost
            ? new ModelCall(raw.Model, raw.Provider ?? "Unknown", cost, durationMs)
            : null;
    }

    private static ChatCompletionOptions CreateStrictRoutingOptions()
    {
        var options = new ChatCompletionOptions();
#pragma warning disable SCME0001 // JsonPatch is the SDK's only way to send OpenRouter's own fields.
        options.Patch.Set("$.provider"u8, BinaryData.FromString("""{"require_parameters":true}"""));
#pragma warning restore SCME0001
        return options;
    }

    private sealed record RawCompletion(string Model, string? Provider, RawUsage? Usage);

    private sealed record RawUsage(decimal? Cost);
}
