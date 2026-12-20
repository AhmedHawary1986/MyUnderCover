using System.Net;
using System.Net.Http.Json;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

public class HealthEndpointTests(UnderCoverApiFactory factory)
    : IClassFixture<UnderCoverApiFactory>
{
    [Fact]
    public async Task GetHealth_ReturnsOkStatus()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.NotNull(body);
        Assert.Equal("ok", body.Status);
    }
}
