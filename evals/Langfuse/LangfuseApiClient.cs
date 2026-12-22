using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnderCover.Agent.Harness;

namespace UnderCover.Evals.Langfuse;

// Every call the evaluation makes to Langfuse's API. Traces go separately, over OpenTelemetry.
public sealed class LangfuseApiClient(HttpClient http)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static HttpClient CreateHttpClient(LangfuseSettings settings) => new()
    {
        BaseAddress = settings.BaseUrl,
        DefaultRequestHeaders = { Authorization = new AuthenticationHeaderValue("Basic", settings.Credentials) },
    };

    // Creates the dataset, or updates the one with the same name.
    public Task<Dataset> SaveDatasetAsync(CreateDatasetRequest request) =>
        PostAsync<Dataset>("api/public/v2/datasets", request);

    // Creates the item, or updates the one with the same id.
    public Task SaveDatasetItemAsync(SaveDatasetItemRequest request) =>
        PostAsync<JsonElement>("api/public/dataset-items", request);

    public async Task CreateScoresAsync(IReadOnlyList<CreateScoreRequest> scores)
    {
        var result = await PostAsync<CreateScoresResult>("api/public/scores", scores);
        if (result.Rejected > 0)
        {
            var reasons = string.Join("; ", (result.Errors ?? []).Select(e => e.Message).Distinct());
            throw new HttpRequestException($"Langfuse rejected {result.Rejected} of {scores.Count} scores: {reasons}");
        }
    }

    private async Task<T> PostAsync<T>(string path, object body)
    {
        using var response = await http.PostAsync(path, JsonContent.Create(body, body.GetType(), options: Json));
        if (!response.IsSuccessStatusCode)
        {
            var reason = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"Langfuse refused {path} with {(int)response.StatusCode}: {reason}");
        }

        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
}
