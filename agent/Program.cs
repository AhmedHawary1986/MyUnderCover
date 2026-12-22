using UnderCover.Agent;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Shared;

if (AgentCommand.Parse(args) is not { } command)
{
    Console.Error.WriteLine(AgentCommand.Usage);
    return 1;
}

EnvLoader.Load();

var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")
    ?? throw new InvalidOperationException("OPENROUTER_API_KEY is not set.");
var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL") ?? UnderCoverApiClient.DefaultBaseUrl;
var modelName = AgentConfig.GetModelName(Environment.GetEnvironmentVariable);
using var tracing = Langfuse.StartTracing(Environment.GetEnvironmentVariable);

using var httpClient = new HttpClient { BaseAddress = new Uri(backendUrl) };
using var chatClient = OpenRouter.CreateClient(apiKey, modelName);
var runner = new AgentRunner(
    new UnderCoverApiClient(httpClient),
    new AgentHarness(chatClient),
    modelName,
    Console.WriteLine);

var outcome = command.ClaimId is { } claimId ? await runner.RunClaimAsync(claimId) : await runner.RunQueueAsync(command.Cap);
Console.WriteLine(outcome.Summary);
return outcome.Completed ? 0 : 1;
