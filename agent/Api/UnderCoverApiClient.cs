using System.Net.Http.Json;
using System.Text.Json;

namespace UnderCover.Agent.Api;

// Every call the agent makes to the backend. A refusal always throws an ApiException with the backend's reason.
public sealed class UnderCoverApiClient(HttpClient http)
{
    public const string DefaultBaseUrl = "http://localhost:5000";

    public Task<string> GetQueueInstructionsAsync(CancellationToken ct = default) =>
        GetTextAsync("/api/agent/instructions/queue", ct);

    public Task<string> GetClaimInstructionsAsync(CancellationToken ct = default) =>
        GetTextAsync("/api/agent/instructions/claim", ct);

    public Task<StartedRun> StartRunAsync(StartModelRunRequest request, CancellationToken ct = default) =>
        SendAsync<StartedRun>(HttpMethod.Post, "/api/model-runs", request, ct);

    public Task<CurrentRun> GetCurrentRunAsync(CancellationToken ct = default) =>
        GetAsync<CurrentRun>("/api/model-runs/current", ct);

    public Task FinishRunAsync(int runId, FinishModelRunRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/model-runs/{runId}/finish", request, ct);

    public Task RecordRunModelCallAsync(int runId, RecordRunModelCallRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/model-runs/{runId}/model-calls", request, ct);

    public Task<List<TodoItem>> AddTodoItemsAsync(int runId, AddTodoItemsRequest request, CancellationToken ct = default) =>
        SendAsync<List<TodoItem>>(HttpMethod.Post, $"/api/model-runs/{runId}/todos", request, ct);

    public Task<TodoItem> UpdateTodoItemAsync(int runId, int todoId, UpdateTodoItemRequest request, CancellationToken ct = default) =>
        SendAsync<TodoItem>(HttpMethod.Put, $"/api/model-runs/{runId}/todos/{todoId}", request, ct);

    public Task<List<ClaimQueueItem>> ListClaimsAsync(CancellationToken ct = default) =>
        GetAsync<List<ClaimQueueItem>>("/api/claims", ct);

    public Task<ClaimProgress> GetClaimProgressAsync(string claimId, CancellationToken ct = default) =>
        GetAsync<ClaimProgress>(ClaimPath(claimId), ct);

    public Task<ClaimFile> GetClaimFileAsync(string claimId, CancellationToken ct = default) =>
        GetAsync<ClaimFile>($"{ClaimPath(claimId)}/file", ct);

    public Task StartClaimAsync(string claimId, StartClaimRequest request, CancellationToken ct = default) =>
        PostAsync($"{ClaimPath(claimId)}/start", request, ct);

    public Task FailClaimAsync(string claimId, FailClaimRequest request, CancellationToken ct = default) =>
        PostAsync($"{ClaimPath(claimId)}/fail", request, ct);

    public Task RecordStepAsync(string claimId, RecordStepRequest request, CancellationToken ct = default) =>
        PostAsync($"{ClaimPath(claimId)}/steps", request, ct);

    public Task RecordModelCallAsync(string claimId, RecordModelCallRequest request, CancellationToken ct = default) =>
        PostAsync($"{ClaimPath(claimId)}/model-calls", request, ct);

    public Task<ClaimDecision> RecordDecisionAsync(string claimId, RecordDecisionRequest request, CancellationToken ct = default) =>
        SendAsync<ClaimDecision>(HttpMethod.Post, $"{ClaimPath(claimId)}/decision", request, ct);

    public Task<ClaimPayment> PayClaimAsync(string claimId, PayClaimRequest request, CancellationToken ct = default) =>
        SendAsync<ClaimPayment>(HttpMethod.Post, $"{ClaimPath(claimId)}/payments", request, ct);

    public Task<Policy> GetPolicyAsync(string policyId, CancellationToken ct = default) =>
        GetAsync<Policy>($"/api/policies/{Uri.EscapeDataString(policyId)}", ct);

    public Task<ClaimHistory> GetClaimHistoryAsync(string customerId, CancellationToken ct = default) =>
        GetAsync<ClaimHistory>($"/api/customers/{Uri.EscapeDataString(customerId)}/claim-history", ct);

    public Task<List<DocumentSection>> ListSectionsAsync(CancellationToken ct = default) =>
        GetAsync<List<DocumentSection>>("/api/documents/sections", ct);

    public Task<string> ReadSectionAsync(string sectionId, CancellationToken ct = default) =>
        GetTextAsync($"/api/documents/sections/{Uri.EscapeDataString(sectionId)}", ct);

    private static string ClaimPath(string claimId) => $"/api/claims/{Uri.EscapeDataString(claimId)}";

    private Task<T> GetAsync<T>(string path, CancellationToken ct) =>
        SendAsync<T>(HttpMethod.Get, path, body: null, ct);

    private async Task<string> GetTextAsync(string path, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Get, path, body: null, ct);
        return await response.Content.ReadAsStringAsync(ct);
    }

    private async Task PostAsync(string path, object body, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, path, body, ct);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var response = await SendAsync(method, path, body, ct);
        return (await response.Content.ReadFromJsonAsync<T>(ct))!;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        var response = await http.SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw new ApiException(response.StatusCode, await ReadReasonAsync(response, ct));
        }
    }

    private static async Task<string> ReadReasonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadAsStringAsync(ct);
        var reason = body.StartsWith('{')
            ? JsonSerializer.Deserialize<ErrorResponse>(body, JsonSerializerOptions.Web)?.Reason
            : null;
        return reason ?? $"{(int)response.StatusCode} {response.ReasonPhrase}";
    }
}
