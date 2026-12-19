using System.ClientModel;
using System.ClientModel.Primitives;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using OpenAI;
using ChatCompletion = OpenAI.Chat.ChatCompletion;
using ChatCompletionOptions = OpenAI.Chat.ChatCompletionOptions;

namespace UnderCover.Agent;

public sealed record ClaimQueueItem(
    string ClaimId,
    string CustomerName,
    string ClaimType,
    decimal AmountClaimed,
    string Status);

public sealed record ClaimRunResult(
    string ClaimId,
    string Decision,
    decimal Payout,
    string Status)
{
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public string FormatLine() =>
        $"{ClaimId} | {Decision} | {Payout.ToString("C2", UsCulture)} | {Status}";
}

[JsonConverter(typeof(JsonStringEnumConverter<ClaimOutcome>))]
public enum ClaimOutcome
{
    [JsonStringEnumMemberName("approve")]
    Approve,
    [JsonStringEnumMemberName("decline")]
    Decline,
    [JsonStringEnumMemberName("refer")]
    Refer,
}

public static class AgentConfig
{
    public const string DefaultModel = "deepseek/deepseek-v4.1-flash";

    public static string GetModelName(Func<string, string?>? getEnv = null)
    {
        var lookup = getEnv ?? Environment.GetEnvironmentVariable;
        var configured = lookup("MODEL_NAME");
        return string.IsNullOrWhiteSpace(configured) ? DefaultModel : configured.Trim();
    }

    public static IChatClient CreateOpenRouterClient(string apiKey, string modelName)
    {
        var options = new OpenAIClientOptions { Endpoint = new Uri("https://openrouter.ai/api/v1") };
        var client = new OpenAIClient(new ApiKeyCredential(apiKey), options);
        return client.GetChatClient(modelName).AsIChatClient();
    }
}

public class ClaimAgent(HttpClient httpClient, IChatClient chatClient, string modelName)
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    public async Task<ClaimRunResult> RunAsync(
        string claimId,
        string threadId,
        CancellationToken cancellationToken = default) =>
        await WorkClaimAsync(claimId, threadId, await StartModelRunAsync([claimId], cancellationToken), cancellationToken);

    private async Task<int> StartModelRunAsync(IEnumerable<string> claimIds, CancellationToken cancellationToken)
    {
        var response = await httpClient.PostAsJsonAsync("/api/model-runs", new { model = modelName, cap = (int?)null }, cancellationToken);
        response.EnsureSuccessStatusCode();
        var run = await response.Content.ReadFromJsonAsync<ModelRun>(WebJson, cancellationToken);
        var items = claimIds.Select(id => new { text = $"Work claim {id}", claimId = id });
        var todos = await httpClient.PostAsJsonAsync($"/api/model-runs/{run!.ModelRunId}/todos", new { items }, cancellationToken);
        todos.EnsureSuccessStatusCode();
        return run.ModelRunId;
    }

    private async Task<ClaimRunResult> WorkClaimAsync(
        string claimId,
        string threadId,
        int modelRunId,
        CancellationToken cancellationToken)
    {
        var startResponse = await httpClient.PostAsJsonAsync(
            $"/api/claims/{claimId}/start",
            new { threadId, modelRunId },
            cancellationToken);
        startResponse.EnsureSuccessStatusCode();

        var instructions = await httpClient.GetStringAsync("/api/agent/instructions", cancellationToken);
        var policyWording = await httpClient.GetStringAsync("/api/policy-wording", cancellationToken);

        var tools = CreateTools(claimId, threadId, cancellationToken);
        var invokingClient = new ChatClientBuilder(chatClient)
            .UseFunctionInvocation()
            .Use(
                async (callMessages, callOptions, inner, ct) =>
                {
                    var stopwatch = Stopwatch.StartNew();
                    var response = await inner.GetResponseAsync(callMessages, callOptions, ct);
                    if (ReadModelCall(response, stopwatch.ElapsedMilliseconds) is { } call)
                    {
                        await httpClient.PostAsJsonAsync($"/api/claims/{claimId}/model-calls", call, ct);
                    }

                    return response;
                },
                null)
            .Build();

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, $"{instructions}\n\n## Policy Wording\n\n{policyWording}"),
            new(ChatRole.User, $"Work claim {claimId} now."),
        };

        var options = new ChatOptions
        {
            Tools = tools,
            Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low },
            RawRepresentationFactory = _ => CreateStrictRoutingOptions(),
        };

        await invokingClient.GetResponseAsync(messages, options, cancellationToken);

        var updatedClaim = await httpClient.GetFromJsonAsync<ClaimSnapshot>(
            $"/api/claims/{claimId}",
            WebJson,
            cancellationToken);

        return new ClaimRunResult(
            claimId,
            updatedClaim?.Decision?.Decision ?? "none",
            updatedClaim?.Decision?.Payout ?? 0m,
            updatedClaim?.Status ?? "unknown");
    }

    public async Task<List<ClaimRunResult>> RunQueueAsync(
        Func<string>? createThreadId = null,
        CancellationToken cancellationToken = default)
    {
        var nextThreadId = createThreadId ?? (() => Guid.NewGuid().ToString("N"));
        var queue = await httpClient.GetFromJsonAsync<List<ClaimQueueItem>>(
            "/api/claims",
            WebJson,
            cancellationToken) ?? [];

        var waiting = queue.Where(c => c.Status == "waiting").ToList();
        if (waiting.Count == 0)
        {
            return [];
        }

        var modelRunId = await StartModelRunAsync(waiting.Select(c => c.ClaimId), cancellationToken);
        var results = new List<ClaimRunResult>();
        foreach (var item in waiting)
        {
            var result = await WorkClaimAsync(item.ClaimId, nextThreadId(), modelRunId, cancellationToken);
            results.Add(result);
        }

        return results;
    }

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

    private static AIFunction CreateStrictTool(Delegate method, string name) =>
        AIFunctionFactory.Create(method, new AIFunctionFactoryOptions
        {
            Name = name,
            AdditionalProperties = new Dictionary<string, object?> { ["strict"] = true },
        });

    private List<AITool> CreateTools(string claimId, string threadId, CancellationToken ct)
    {
        async Task RecordStepAsync(string kind, string text)
        {
            await httpClient.PostAsJsonAsync(
                $"/api/claims/{claimId}/steps",
                new { threadId, kind, text },
                ct);
        }

        async Task<string> InvokeAsync(string name, string argsSummary, Func<Task<string>> action)
        {
            await RecordStepAsync("tool_call", $"{name}({argsSummary})");
            var output = await action();
            var preview = output.Length > 300 ? output[..300] + "..." : output;
            await RecordStepAsync("tool_result", $"{name}: {preview}");
            return output;
        }

        [Description("Reads a claim in full, including story, items, and supporting documents.")]
        Task<string> GetClaimAsync([Description("The claim ID, e.g. CLM-1001.")] string id) =>
            InvokeAsync("get_claim", id, () => httpClient.GetStringAsync($"/api/claims/{Uri.EscapeDataString(id)}", ct));

        [Description("Reads a policy with its plan limits and add-ons.")]
        Task<string> GetPolicyAsync([Description("The policy ID, e.g. POL-2001.")] string policyId) =>
            InvokeAsync("get_policy", policyId, () => httpClient.GetStringAsync($"/api/policies/{Uri.EscapeDataString(policyId)}", ct));

        [Description("Reads a customer's name and previous claim history.")]
        Task<string> GetClaimHistoryAsync([Description("The customer ID, e.g. CUS-3001.")] string customerId) =>
            InvokeAsync("get_claim_history", customerId, () => httpClient.GetStringAsync($"/api/customers/{Uri.EscapeDataString(customerId)}/claim-history", ct));

        [Description("Records the final decision on the claim.")]
        Task<string> RecordDecisionAsync(
            [Description("approve, decline, or refer")] ClaimOutcome decision,
            [Description("Approved payout in USD, or 0 for decline/refer")] decimal payout,
            [Description("Step-by-step payout calculation")] string calculation,
            [Description("Two or three sentences explaining the decision")] string reason,
            [Description("Relevant policy wording section")] string policySection) =>
            InvokeAsync("record_decision", $"{decision.ToString().ToLowerInvariant()}, ${payout:F2}", async () =>
            {
                var response = await httpClient.PostAsJsonAsync(
                    $"/api/claims/{claimId}/decision",
                    new { decision, payout, calculation, reason, policySection, threadId },
                    ct);
                return await response.Content.ReadAsStringAsync(ct);
            });

        [Description("Pays an approved claim with the exact approved payout amount.")]
        Task<string> PayClaimAsync([Description("Exact approved payout in USD")] decimal amount) =>
            InvokeAsync("pay_claim", $"${amount:F2}", async () =>
            {
                var response = await httpClient.PostAsJsonAsync(
                    $"/api/claims/{claimId}/payments",
                    new { amount },
                    ct);
                var body = await response.Content.ReadAsStringAsync(ct);
                if (response.StatusCode == HttpStatusCode.Conflict)
                {
                    var err = JsonSerializer.Deserialize<ErrorPayload>(body, WebJson);
                    return $"Payment refused: {err?.Reason ?? body}";
                }

                return body;
            });

        return
        [
            CreateStrictTool(GetClaimAsync, "get_claim"),
            CreateStrictTool(GetPolicyAsync, "get_policy"),
            CreateStrictTool(GetClaimHistoryAsync, "get_claim_history"),
            CreateStrictTool(RecordDecisionAsync, "record_decision"),
            CreateStrictTool(PayClaimAsync, "pay_claim"),
        ];
    }

    private sealed record ClaimSnapshot(string Status, DecisionSnapshot? Decision);

    private sealed record DecisionSnapshot(string Decision, decimal Payout);

    private sealed record ErrorPayload(string Reason);

    private sealed record ModelRun(int ModelRunId);

    private sealed record ModelCall(string Model, string Provider, decimal Cost, long DurationMs);

    private sealed record RawCompletion(string Model, string? Provider, RawUsage? Usage);

    private sealed record RawUsage(decimal? Cost);
}
