using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OpenAI;
using Xunit;

namespace UnderCover.Agent.Tests;

public class ClaimAgentTests
{
    [Fact]
    public async Task RunAsync_StartsClaimSendsPromptRecordsStepsDecisionAndPays()
    {
        var requests = new List<(string Method, string Path, string Body)>();
        var handler = new ScriptedHttpHandler(async (method, path, body) =>
        {
            requests.Add((method, path, body));
            return (method, path) switch
            {
                ("POST", "/api/model-runs") => (HttpStatusCode.Created, """{"modelRunId":7}"""),
                ("POST", "/api/model-runs/7/todos") => (HttpStatusCode.Created, "[]"),
                ("POST", "/api/claims/CLM-1001/start") => (HttpStatusCode.OK, """{"claimId":"CLM-1001","status":"in_progress"}"""),
                ("GET", "/api/agent/instructions") => (HttpStatusCode.OK, "Follow the policy wording."),
                ("GET", "/api/policy-wording") => (HttpStatusCode.OK, "Section 4.2 Trip Delay."),
                ("GET", "/api/claims/CLM-1001") => (HttpStatusCode.OK, """{"claimId":"CLM-1001","status":"decided","decision":{"decision":"approve","payout":420.00}}"""),
                ("GET", "/api/policies/POL-2001") => (HttpStatusCode.OK, """{"policyId":"POL-2001"}"""),
                ("GET", "/api/customers/CUS-3001/claim-history") => (HttpStatusCode.OK, """{"customerId":"CUS-3001","previousClaims":[]}"""),
                ("POST", "/api/claims/CLM-1001/steps") => (HttpStatusCode.Created, """{"id":1}"""),
                ("POST", "/api/claims/CLM-1001/decision") => (HttpStatusCode.Created, """{"decision":"approve","payout":420.00}"""),
                ("POST", "/api/claims/CLM-1001/payments") => (HttpStatusCode.Created, """{"amount":420.00}"""),
                _ => (HttpStatusCode.NotFound, "{}"),
            };
        });

        var chatClient = new ScriptedChatClient(
        [
            new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [
                new FunctionCallContent("c1", "get_claim", new Dictionary<string, object?> { ["id"] = "CLM-1001" }),
                new FunctionCallContent("c2", "get_policy", new Dictionary<string, object?> { ["policyId"] = "POL-2001" }),
                new FunctionCallContent("c3", "get_claim_history", new Dictionary<string, object?> { ["customerId"] = "CUS-3001" }),
            ])),
            new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [
                new FunctionCallContent("c4", "record_decision", new Dictionary<string, object?>
                {
                    ["decision"] = "approve",
                    ["payout"] = 420.00m,
                    ["calculation"] = "245 + 95 + 80 = 420",
                    ["reason"] = "Covered trip delay.",
                    ["policySection"] = "Section 4.2",
                }),
                new FunctionCallContent("c5", "pay_claim", new Dictionary<string, object?> { ["amount"] = 420.00m }),
            ])),
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")),
        ]);

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000") };
        var agent = new ClaimAgent(httpClient, chatClient, "test/model");

        var result = await agent.RunAsync("CLM-1001", "thread-1");

        Assert.Equal("CLM-1001 | approve | $420.00 | decided", result.FormatLine());
        Assert.Contains(requests, r => r.Method == "POST" && r.Path == "/api/model-runs" && r.Body.Contains("\"model\":\"test/model\""));
        Assert.Contains(requests, r => r.Method == "POST" && r.Path == "/api/claims/CLM-1001/start" && r.Body.Contains("\"modelRunId\":7"));
        Assert.Contains(requests, r => r.Method == "POST" && r.Path == "/api/claims/CLM-1001/decision" && r.Body.Contains("\"decision\":\"approve\""));
        Assert.Contains(requests, r => r.Method == "POST" && r.Path == "/api/claims/CLM-1001/payments");
        Assert.Equal(10, requests.Count(r => r.Path == "/api/claims/CLM-1001/steps"));
        Assert.Contains("Follow the policy wording.", chatClient.CapturedSystemPrompt);
        Assert.Contains("Section 4.2 Trip Delay.", chatClient.CapturedSystemPrompt);
        Assert.Equal(ReasoningEffort.Low, chatClient.CapturedOptions?.Reasoning?.Effort);
    }

    [Fact]
    public async Task RunAsync_Passes409PaymentRefusalBackToModelWithoutThrowing()
    {
        var handler = new ScriptedHttpHandler(async (method, path, _) =>
            (method, path) switch
            {
                ("POST", "/api/model-runs") => (HttpStatusCode.Created, """{"modelRunId":7}"""),
                ("POST", "/api/model-runs/7/todos") => (HttpStatusCode.Created, "[]"),
                ("POST", "/api/claims/CLM-1003/start") => (HttpStatusCode.OK, "{}"),
                ("GET", "/api/agent/instructions") => (HttpStatusCode.OK, "Instructions"),
                ("GET", "/api/policy-wording") => (HttpStatusCode.OK, "Wording"),
                ("POST", "/api/claims/CLM-1003/steps") => (HttpStatusCode.Created, "{}"),
                ("POST", "/api/claims/CLM-1003/payments") => (HttpStatusCode.Conflict, """{"reason":"Payment of $1,450.00 needs a handler's sign-off."}"""),
                ("GET", "/api/claims/CLM-1003") => (HttpStatusCode.OK, """{"claimId":"CLM-1003","status":"awaiting_sign_off","decision":{"decision":"approve","payout":1450.00}}"""),
                _ => (HttpStatusCode.NotFound, "{}"),
            });

        var chatClient = new ScriptedChatClient(
        [
            new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [
                new FunctionCallContent("c1", "pay_claim", new Dictionary<string, object?> { ["amount"] = 1450.00m }),
            ])),
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "Acknowledged sign-off needed.")),
        ]);

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000") };
        var agent = new ClaimAgent(httpClient, chatClient, "test/model");

        var result = await agent.RunAsync("CLM-1003", "thread-3");

        Assert.Equal("awaiting_sign_off", result.Status);
        Assert.Contains("needs a handler's sign-off", chatClient.LastToolResultText);
    }

    [Fact]
    public async Task RunQueueAsync_WorksOnlyWaitingClaimsInOrderInOneModelRunWithUniqueThreadIds()
    {
        var started = new List<(string ClaimId, string ThreadId, int ModelRunId)>();
        var runsStarted = 0;
        var handler = new ScriptedHttpHandler(async (method, path, body) =>
        {
            if (method == "GET" && path == "/api/claims")
            {
                return (HttpStatusCode.OK, """
                [
                  {"claimId":"CLM-1001","customerName":"A","claimType":"trip_delay","amountClaimed":100,"status":"decided"},
                  {"claimId":"CLM-1002","customerName":"B","claimType":"baggage","amountClaimed":200,"status":"waiting"},
                  {"claimId":"CLM-1003","customerName":"C","claimType":"baggage","amountClaimed":300,"status":"waiting"}
                ]
                """);
            }

            if (path == "/api/model-runs")
            {
                return (HttpStatusCode.Created, $$"""{"modelRunId":{{++runsStarted}}}""");
            }

            if (method == "POST" && path.EndsWith("/start"))
            {
                var claimId = path.Split('/')[3];
                using var doc = JsonDocument.Parse(body);
                started.Add((
                    claimId,
                    doc.RootElement.GetProperty("threadId").GetString()!,
                    doc.RootElement.GetProperty("modelRunId").GetInt32()));
                return (HttpStatusCode.OK, "{}");
            }

            if (method == "GET" && path.StartsWith("/api/claims/"))
            {
                return (HttpStatusCode.OK, """{"status":"decided","decision":{"decision":"decline","payout":0}}""");
            }

            return (HttpStatusCode.OK, "text");
        });

        var chatClient = new ScriptedChatClient(
        [
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done 1")),
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done 2")),
        ]);

        var threadCounter = 0;
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000") };
        var agent = new ClaimAgent(httpClient, chatClient, "test/model");

        var results = await agent.RunQueueAsync(() => $"thread-{++threadCounter}");

        Assert.Equal(2, results.Count);
        Assert.Equal(["CLM-1002", "CLM-1003"], started.Select(s => s.ClaimId).ToList());
        Assert.Equal(["thread-1", "thread-2"], started.Select(s => s.ThreadId).ToList());
        Assert.Equal([1, 1], started.Select(s => s.ModelRunId).ToList());
        Assert.Equal(1, runsStarted);
    }

    [Fact]
    public async Task RunQueueAsync_LogsNoModelRunWhenNothingIsWaiting()
    {
        var paths = new List<string>();
        var handler = new ScriptedHttpHandler(async (_, path, _) =>
        {
            paths.Add(path);
            return (HttpStatusCode.OK, "[]");
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000") };

        Assert.Empty(await new ClaimAgent(httpClient, new ScriptedChatClient([]), "test/model").RunQueueAsync());

        Assert.Equal(["/api/claims"], paths);
    }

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

            return (HttpStatusCode.OK, "{}");
        });

        var replies = new Queue<string>(
        [
            """{"id":"1","object":"chat.completion","created":1,"model":"openai/gpt-6-luna","provider":"OpenAI","choices":[{"index":0,"finish_reason":"tool_calls","message":{"role":"assistant","content":null,"tool_calls":[{"id":"c1","type":"function","function":{"name":"get_claim","arguments":"{\"id\":\"CLM-1001\"}"}}]}}],"usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15,"cost":0.0012}}""",
            """{"id":"2","object":"chat.completion","created":1,"model":"openai/gpt-6-luna","provider":"OpenAI","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"Done."}}],"usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15,"cost":3.4e-05}}""",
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

        await new ClaimAgent(httpClient, chatClient, "test/model").RunAsync("CLM-1001", "thread-1");

        Assert.Equal([("openai/gpt-6-luna", "OpenAI", 0.0012m), ("openai/gpt-6-luna", "OpenAI", 0.000034m)], calls);
        Assert.All(durations, d => Assert.InRange(d, 40, 30_000));

        using var sent = JsonDocument.Parse(modelRequest);
        Assert.True(sent.RootElement.GetProperty("provider").GetProperty("require_parameters").GetBoolean());
        var tools = sent.RootElement.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("function")).ToList();
        Assert.Equal(5, tools.Count);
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
    public async Task Tools_CannotReachOtherEndpointsThroughAnId()
    {
        var paths = new List<string>();
        var handler = new ScriptedHttpHandler(async (_, path, _) =>
        {
            paths.Add(path);
            return (HttpStatusCode.OK, "{}");
        });
        var chatClient = new ScriptedChatClient(
        [
            new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [
                new FunctionCallContent("c1", "get_claim", new Dictionary<string, object?> { ["id"] = "../evaluations" }),
            ])),
            new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")),
        ]);
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000") };

        await new ClaimAgent(httpClient, chatClient, "test/model").RunAsync("CLM-1001", "thread-1");

        Assert.DoesNotContain("/api/evaluations", paths);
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

    private sealed class ScriptedChatClient(IReadOnlyList<ChatResponse> responses) : IChatClient
    {
        private int _index;

        public string CapturedSystemPrompt { get; private set; } = string.Empty;
        public ChatOptions? CapturedOptions { get; private set; }
        public string LastToolResultText { get; private set; } = string.Empty;

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            CapturedOptions ??= options;
            if (string.IsNullOrEmpty(CapturedSystemPrompt))
            {
                CapturedSystemPrompt = list.FirstOrDefault(m => m.Role == ChatRole.System)?.Text ?? string.Empty;
            }

            foreach (var toolResult in list.SelectMany(m => m.Contents).OfType<FunctionResultContent>())
            {
                LastToolResultText = toolResult.Result?.ToString() ?? string.Empty;
            }

            return Task.FromResult(responses[_index++]);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
