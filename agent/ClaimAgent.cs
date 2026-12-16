using System.Net.Http.Json;

namespace UnderCover.Agent;

public sealed record HealthResult(string Status);

public class ClaimAgent(HttpClient httpClient)
{
    public async Task<string> CheckBackendHealthAsync(CancellationToken cancellationToken = default)
    {
        var result = await httpClient.GetFromJsonAsync<HealthResult>("/api/health", cancellationToken);
        return result?.Status ?? "unknown";
    }

    public async Task<string> RunAsync(string claimId, string threadId, CancellationToken cancellationToken = default)
    {
        var health = await CheckBackendHealthAsync(cancellationToken);
        return $"Agent ready for claim {claimId} (thread {threadId}); backend health: {health}";
    }
}
