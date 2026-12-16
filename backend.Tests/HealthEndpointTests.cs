using System.Net;
using System.Net.Http.Json;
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

    [Fact]
    public void EnvLoader_LoadsKeyValuePairsFromFile()
    {
        var tempFile = Path.GetTempFileName();
        var key = $"UNDERCOVER_TEST_{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(tempFile, $"# comment\n\n{key}=\"hello\"\n");
            EnvLoader.LoadFile(tempFile);
            Assert.Equal("hello", Environment.GetEnvironmentVariable(key));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, null);
            File.Delete(tempFile);
        }
    }
}
