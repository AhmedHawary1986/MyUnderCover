using System.Net;
using System.Text;
using Xunit;

namespace UnderCover.Agent.Tests;

public class ClaimAgentTests
{
    [Fact]
    public async Task RunAsync_CallsHealthEndpointAndReturnsStatus()
    {
        var handler = new StubHttpMessageHandler("""{"status":"ok"}""");
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000") };
        var agent = new ClaimAgent(client);

        var result = await agent.RunAsync("CLM-1001", "thread-1");

        Assert.Contains("CLM-1001", result);
        Assert.Contains("thread-1", result);
        Assert.Contains("ok", result);
    }

    [Fact]
    public void EnvLoader_LoadsKeyValuePairsFromFile()
    {
        var tempDir = Directory.CreateTempSubdirectory("undercover-env-");
        var subDir = tempDir.CreateSubdirectory("nested");
        var envFile = Path.Combine(tempDir.FullName, ".env");
        var key = $"UNDERCOVER_AGENT_TEST_{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(envFile, $"# comment\n\ninvalidline\n{key}=\"world\"\n");
            EnvLoader.Load(subDir.FullName);
            Assert.Equal("world", Environment.GetEnvironmentVariable(key));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, null);
            tempDir.Delete(true);
        }
    }

    private sealed class StubHttpMessageHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }
}
