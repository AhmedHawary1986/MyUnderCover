using UnderCover.Agent;

if (AgentCommand.Parse(args) is not { } command)
{
    Console.Error.WriteLine(AgentCommand.Usage);
    return 1;
}

EnvLoader.Load();

var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")
    ?? throw new InvalidOperationException("OPENROUTER_API_KEY is not set.");
var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL") ?? "http://localhost:5000";
var modelName = AgentConfig.GetModelName();

using var httpClient = new HttpClient { BaseAddress = new Uri(backendUrl) };
using var chatClient = AgentConfig.CreateOpenRouterClient(apiKey, modelName);
var runner = new AgentRunner(httpClient, chatClient, modelName, Console.WriteLine);

var outcome = command.ClaimId is { } claimId ? await runner.RunClaimAsync(claimId) : await runner.RunQueueAsync(command.Cap);
Console.WriteLine(outcome.Summary);
return outcome.Completed ? 0 : 1;
