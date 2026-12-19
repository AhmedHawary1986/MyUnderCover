using UnderCover.Agent;

EnvLoader.Load();

var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")
    ?? throw new InvalidOperationException("OPENROUTER_API_KEY is not set.");
var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL") ?? "http://localhost:5000";
var modelName = AgentConfig.GetModelName();

using var httpClient = new HttpClient { BaseAddress = new Uri(backendUrl) };
using var chatClient = AgentConfig.CreateOpenRouterClient(apiKey, modelName);
var agent = new ClaimAgent(httpClient, chatClient, modelName);

if (args.Length > 0)
{
    var result = await agent.RunAsync(args[0], Guid.NewGuid().ToString("N"));
    Console.WriteLine(result.FormatLine());
}
else
{
    var results = await agent.RunQueueAsync();
    foreach (var result in results)
    {
        Console.WriteLine(result.FormatLine());
    }
}
