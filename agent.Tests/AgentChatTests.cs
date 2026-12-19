using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OpenAI;
using Xunit;

namespace UnderCover.Agent.Tests;

public class AgentChatTests
{
    [Fact]
    public async Task RunAsync_UsesStrictToolsAndRecordsEachModelCall()
    {
        var calls = new List<(string?, string?, decimal)>();
        var durations = new List<long>();
        var backend = new ScriptedHttpHandler(async (method, path, body) =>
        {
            if (path == "/api/claims/CLM-1001/model-calls")
            {
                using var doc = JsonDocument.Parse(body);
                var call = doc.RootElement;
                calls.Add((
                    call.GetProperty("model").GetString(),
                    call.GetProperty("provider").GetString(),
                    call.GetProperty("cost").GetDecimal()));
                durations.Add(call.GetProperty("durationMs").GetInt64());
            }

            return (HttpStatusCode.OK, path == "/api/documents/sections" ? "[]" : "{}");
        });

        var replies = new Queue<string>(
        [
            """{"id":"1","object":"chat.completion","created":1,"model":"deepseek/deepseek-v4.1-flash","provider":"DeepInfra","choices":[{"index":0,"finish_reason":"tool_calls","message":{"role":"assistant","content":null,"tool_calls":[{"id":"c1","type":"function","function":{"name":"get_claim","arguments":"{\"id\":\"CLM-1001\"}"}}]}}],"usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15,"cost":0.0012}}""",
            """{"id":"2","object":"chat.completion","created":1,"model":"deepseek/deepseek-v4.1-flash","provider":"DeepInfra","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"Done."}}],"usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15,"cost":3.4e-05}}""",
        ]);
        var modelRequest = string.Empty;
        var openRouter = new ScriptedHttpHandler(async (_, _, body) =>
        {
            modelRequest = body;
            await Task.Delay(50);
            return (HttpStatusCode.OK, replies.Dequeue());
        });

        using var modelHttp = new HttpClient(openRouter);
        var openAi = new OpenAIClient(new ApiKeyCredential("test"), new OpenAIClientOptions
        {
            Endpoint = new Uri("http://localhost/api/v1"),
            Transport = new HttpClientPipelineTransport(modelHttp),
        });
        using var httpClient = new HttpClient(backend) { BaseAddress = new Uri("http://localhost:5000") };
        using var chatClient = openAi.GetChatClient("m").AsIChatClient();

        await new ClaimAgent(httpClient, chatClient, 7).RunAsync("CLM-1001", "thread-1");

        Assert.Equal([("deepseek/deepseek-v4.1-flash", "DeepInfra", 0.0012m), ("deepseek/deepseek-v4.1-flash", "DeepInfra", 0.000034m)], calls);
        Assert.All(durations, d => Assert.InRange(d, 40, 30_000));

        using var sent = JsonDocument.Parse(modelRequest);
        Assert.True(sent.RootElement.GetProperty("provider").GetProperty("require_parameters").GetBoolean());
        var tools = sent.RootElement.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("function")).ToList();
        Assert.Equal(6, tools.Count);
        Assert.All(tools, t =>
        {
            Assert.True(t.GetProperty("strict").GetBoolean());
            var parameters = t.GetProperty("parameters");
            Assert.False(parameters.GetProperty("additionalProperties").GetBoolean());
            Assert.Equal(
                parameters.GetProperty("properties").EnumerateObject().Select(p => p.Name),
                parameters.GetProperty("required").EnumerateArray().Select(p => p.GetString()));
        });
        var decision = tools.Single(t => t.GetProperty("name").GetString() == "record_decision")
            .GetProperty("parameters").GetProperty("properties").GetProperty("decision");
        Assert.Equal(["approve", "decline", "refer"], decision.GetProperty("enum").EnumerateArray().Select(v => v.GetString()));
    }

    [Fact]
    public async Task QueueAgent_UsesStrictToolsAllTheWayDownAndRecordsItsCostOnTheRun()
    {
        var calls = new List<string>();
        var backend = new ScriptedHttpHandler(async (_, path, body) =>
        {
            if (path == "/api/model-runs/7/model-calls")
            {
                calls.Add(body);
            }

            return (HttpStatusCode.OK, "{}");
        });
        var modelRequest = string.Empty;
        var openRouter = new ScriptedHttpHandler(async (_, _, body) =>
        {
            modelRequest = body;
            return (HttpStatusCode.OK, """{"id":"1","object":"chat.completion","created":1,"model":"m","provider":"P","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"Summary."}}],"usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15,"cost":0.5}}""");
        });
        using var modelHttp = new HttpClient(openRouter);
        var openAi = new OpenAIClient(new ApiKeyCredential("test"), new OpenAIClientOptions
        {
            Endpoint = new Uri("http://localhost/api/v1"),
            Transport = new HttpClientPipelineTransport(modelHttp),
        });
        using var httpClient = new HttpClient(backend) { BaseAddress = new Uri("http://localhost:5000") };
        using var chatClient = openAi.GetChatClient("m").AsIChatClient();

        var summary = await new QueueAgent(httpClient, chatClient, 7, _ => { }).RunPassAsync(5);

        Assert.Equal("Summary.", summary);
        Assert.Contains("\"cost\":0.5", Assert.Single(calls));
        using var sent = JsonDocument.Parse(modelRequest);
        var tools = sent.RootElement.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("function")).ToList();
        Assert.Equal(
            ["list_waiting_claims", "get_todo_list", "add_todo_items", "update_todo_item", "work_claim"],
            tools.Select(t => t.GetProperty("name").GetString()));
        Assert.All(tools, t => Assert.True(t.GetProperty("strict").GetBoolean()));
        var item = tools[2].GetProperty("parameters").GetProperty("properties").GetProperty("items").GetProperty("items");
        Assert.False(item.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(["text", "claimId"], item.GetProperty("required").EnumerateArray().Select(p => p.GetString()));
        Assert.Equal(["string", "null"], item.GetProperty("properties").GetProperty("claimId").GetProperty("type").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public void AgentConfig_UsesModelNameOverrideOrDefault()
    {
        Assert.Equal("deepseek/deepseek-v4.1-flash", AgentConfig.GetModelName(_ => null));
        Assert.Equal("openrouter/free", AgentConfig.GetModelName(k => k == "MODEL_NAME" ? "openrouter/free" : null));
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

    private sealed class ScriptedHttpHandler(Func<string, string, string, Task<(HttpStatusCode, string)>> responder)
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var (status, responseBody) = await responder(
                request.Method.Method,
                request.RequestUri!.AbsolutePath,
                body);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
            };
        }
    }
}
