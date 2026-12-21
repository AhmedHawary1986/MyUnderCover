using System.Net;
using UnderCover.Agent.Api;
using UnderCover.Backend.Tests;
using Xunit;

namespace UnderCover.Agent.Tests;

public class UnderCoverApiClientTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>
{
    private readonly UnderCoverApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task ReadsWhatAClaimNeeds()
    {
        var claim = await _api.GetClaimFileAsync("CLM-1001");
        var policy = await _api.GetPolicyAsync(claim.PolicyId);
        var history = await _api.GetClaimHistoryAsync(claim.CustomerId);

        Assert.Equal(420m, claim.Items.Sum(i => i.Amount));
        Assert.Equal(4, claim.Documents.Count);
        Assert.Equal(("premium", 300m), (policy.Plan.PlanId, policy.Plan.PerItemLimit));
        Assert.Contains("baggage", string.Join(' ', policy.Plan.DeductibleAppliesTo));
        Assert.Contains(history.ClaimsOnPlatform, c => c.ClaimId == "CLM-1001");
        Assert.Single(history.PreviousClaims);
    }

    [Fact]
    public async Task ARefusalThrowsWithTheStatusAndTheReason()
    {
        var refusal = await Assert.ThrowsAsync<ApiException>(() => _api.GetClaimFileAsync("CLM-9999"));
        Assert.Equal((HttpStatusCode.NotFound, "There is no claim CLM-9999."), (refusal.StatusCode, refusal.Message));

        var recorded = await Assert.ThrowsAsync<ApiException>(
            () => _api.RecordModelCallAsync("CLM-1001", new("m", "p", Cost: -1m, DurationMs: 1)));
        Assert.Equal(HttpStatusCode.BadRequest, recorded.StatusCode);
    }

    [Fact]
    public async Task ARefusalWithNoReasonGivesTheStatus()
    {
        var api = new UnderCoverApiClient(new HttpClient(new EmptyServerError()) { BaseAddress = new Uri("http://localhost") });

        var refusal = await Assert.ThrowsAsync<ApiException>(() => api.ListClaimsAsync());

        Assert.Equal("500 Internal Server Error", refusal.Message);
    }

    private sealed class EmptyServerError : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
    }
}
