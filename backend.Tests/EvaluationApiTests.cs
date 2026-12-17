using System.Net.Http.Json;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

public class EvaluationApiTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>
{
    [Fact]
    public async Task ListEvaluations_ComparesDecisionAndPayoutForDecidedClaimsOnly()
    {
        var client = factory.CreateClient();
        Assert.Empty((await client.GetFromJsonAsync<List<ClaimEvaluationDto>>("/api/evaluations"))!);

        await DecideAsync(client, "CLM-1001", "approve", 420m);
        await DecideAsync(client, "CLM-1002", "approve", 500m);
        await DecideAsync(client, "CLM-1010", "refer", 0m);

        var evaluations = await client.GetFromJsonAsync<List<ClaimEvaluationDto>>("/api/evaluations");

        Assert.Equal(
        [
            new ClaimEvaluationDto("CLM-1001", true, "approve", 420m),
            new ClaimEvaluationDto("CLM-1002", false, "approve", 580m),
            new ClaimEvaluationDto("CLM-1010", false, "decline", 0m),
        ], evaluations!);

        var claimJson = await client.GetStringAsync("/api/claims/CLM-1002");
        Assert.DoesNotContain("expected", claimJson, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task DecideAsync(HttpClient client, string claimId, string decision, decimal payout)
    {
        await client.PostAsJsonAsync($"/api/claims/{claimId}/start", new StartClaimRequest("t"));
        var response = await client.PostAsJsonAsync(
            $"/api/claims/{claimId}/decision",
            new RecordDecisionRequest(decision, payout, "calc", "Reason.", "Baggage", "t"));
        response.EnsureSuccessStatusCode();
    }
}
