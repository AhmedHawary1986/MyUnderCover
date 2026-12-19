using System.Text.Json;

namespace UnderCover.Agent;

public static class BackendReply
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    // A refusal goes back to the model as text, so it can read the reason and correct itself.
    public static async Task<string> ReadForModelAsync(this HttpResponseMessage response, CancellationToken ct = default) =>
        response.IsSuccessStatusCode
            ? await response.Content.ReadAsStringAsync(ct)
            : $"Refused: {await response.ReadReasonAsync(ct)}";

    public static async Task<string> ReadReasonAsync(this HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadAsStringAsync(ct);
        var reason = body.StartsWith('{') ? JsonSerializer.Deserialize<ErrorPayload>(body, WebJson)?.Reason : null;
        return reason ?? $"{(int)response.StatusCode} {response.ReasonPhrase}";
    }

    private sealed record ErrorPayload(string? Reason);
}
