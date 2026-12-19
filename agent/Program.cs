using UnderCover.Agent;

EnvLoader.Load();

var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")
    ?? throw new InvalidOperationException("OPENROUTER_API_KEY is not set.");
var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL") ?? "http://localhost:5000";
var modelName = AgentConfig.GetModelName();

using var httpClient = new HttpClient { BaseAddress = new Uri(backendUrl) };
using var chatClient = AgentConfig.CreateOpenRouterClient(apiKey, modelName);
var runner = new AgentRunner(httpClient, chatClient, modelName, Console.WriteLine);

var outcome = args.Length > 0 ? await runner.RunClaimAsync(args[0]) : await runner.RunQueueAsync();
Console.WriteLine(outcome.Summary);
return outcome.Completed ? 0 : 1;
