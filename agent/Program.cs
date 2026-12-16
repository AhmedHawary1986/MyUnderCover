using UnderCover.Agent;

EnvLoader.Load();

var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL") ?? "http://localhost:5000";
using var httpClient = new HttpClient { BaseAddress = new Uri(backendUrl) };
var agent = new ClaimAgent(httpClient);

var claimId = args.Length > 0 ? args[0] : "ALL";
var threadId = Guid.NewGuid().ToString("N");

var output = await agent.RunAsync(claimId, threadId);
Console.WriteLine(output);
