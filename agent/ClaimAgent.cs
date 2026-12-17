using System.ClientModel;
using System.ClientModel.Primitives;
using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OpenAI;
using ChatCompletion = OpenAI.Chat.ChatCompletion;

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

public static class AgentConfig
{
    public const string DefaultModel = "openai/gpt-6-luna";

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

public class ClaimAgent(HttpClient httpClient, IChatClient chatClient)
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    public async Task<ClaimRunResult> RunAsync(
        string claimId,
        string threadId,
        CancellationToken cancellationToken = default)
    {
        var startResponse = await httpClient.PostAsJsonAsync(
            $"/api/claims/{claimId}/start",
            new { threadId },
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
                    var response = await inner.GetResponseAsync(callMessages, callOptions, ct);
                    if (ReadCost(response) is { } amount)
                    {
                        await httpClient.PostAsJsonAsync($"/api/claims/{claimId}/model-costs", new { amount }, ct);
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

        var results = new List<ClaimRunResult>();
        foreach (var item in queue.Where(c => c.Status == "waiting"))
        {
            var result = await RunAsync(item.ClaimId, nextThreadId(), cancellationToken);
            results.Add(result);
        }

        return results;
    }

    // OpenRouter reports what it charged as usage.cost, which the OpenAI SDK has no typed property for.
    private static decimal? ReadCost(ChatResponse response)
    {
        if (response.RawRepresentation is not ChatCompletion completion)
        {
            return null;
        }

        using var json = JsonDocument.Parse(ModelReaderWriter.Write(completion));
        return json.RootElement.TryGetProperty("usage", out var usage)
            && usage.TryGetProperty("cost", out var cost)
            && cost.ValueKind == JsonValueKind.Number
            ? cost.GetDecimal()
            : null;
    }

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
            [Description("approve, decline, or refer")] string decision,
            [Description("Approved payout in USD, or 0 for decline/refer")] decimal payout,
            [Description("Step-by-step payout calculation")] string calculation,
            [Description("Two or three sentences explaining the decision")] string reason,
            [Description("Relevant policy wording section")] string policySection) =>
            InvokeAsync("record_decision", $"{decision}, ${payout:F2}", async () =>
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
            AIFunctionFactory.Create(GetClaimAsync, "get_claim"),
            AIFunctionFactory.Create(GetPolicyAsync, "get_policy"),
            AIFunctionFactory.Create(GetClaimHistoryAsync, "get_claim_history"),
            AIFunctionFactory.Create(RecordDecisionAsync, "record_decision"),
            AIFunctionFactory.Create(PayClaimAsync, "pay_claim"),
        ];
    }

    private sealed record ClaimSnapshot(string Status, DecisionSnapshot? Decision);

    private sealed record DecisionSnapshot(string Decision, decimal Payout);

    private sealed record ErrorPayload(string Reason);
}
