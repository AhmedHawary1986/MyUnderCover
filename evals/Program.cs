using UnderCover.Agent;
using UnderCover.Agent.Harness;
using UnderCover.Evals;
using UnderCover.Evals.Langfuse;
using UnderCover.Evals.Scoring;
using UnderCover.Shared;

if (EvalCommand.Parse(args) is not { } command)
{
    Console.Error.WriteLine(EvalCommand.Usage);
    return 1;
}

EnvLoader.Load();

var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")
    ?? throw new InvalidOperationException("OPENROUTER_API_KEY is not set.");
var modelName = AgentConfig.GetModelName(Environment.GetEnvironmentVariable);
var allCases = EvalData.LoadHarderClaims();
var cases = command.Tiny ? allCases.Where(c => c.Expected.Tiny).ToList() : allCases;

using var tracing = Langfuse.StartTracing(Environment.GetEnvironmentVariable);
using var langfuseHttp = Langfuse.ReadSettings(Environment.GetEnvironmentVariable) is { } settings
    ? LangfuseApiClient.CreateHttpClient(settings)
    : null;
var langfuse = langfuseHttp is null ? null : new LangfuseApiClient(langfuseHttp);
var datasetId = langfuse is null ? null : await HarderClaimsDataset.UploadAsync(langfuse, allCases);

using var chatClient = OpenRouter.CreateClient(apiKey, modelName);
var harness = new AgentHarness(chatClient);
var rules = EvalData.LoadPayoutRules();
var wording = EvalData.ReadPolicyWording();
Experiment[] experiments =
[
    new("Baseline", "The agent works out each payout itself", new EvalAgent(harness, rules, wording, withPayoutTool: false)),
    new("Payout tool", "The agent works out each payout with the payout tool", new EvalAgent(harness, rules, wording, withPayoutTool: true)),
];

Console.WriteLine($"Running {cases.Count} of the {allCases.Count} harder claims on {modelName}{(langfuse is null ? ", without Langfuse" : string.Empty)}\n");
var runner = new ExperimentRunner(langfuse, datasetId, Console.WriteLine);
var comparison = new List<(string Name, IReadOnlyList<Score> Scores)>();
var everyClaimScored = true;
foreach (var experiment in experiments)
{
    var runs = new List<IReadOnlyList<ScoredClaim>>();
    for (var run = 0; run < command.Times; run++)
    {
        runs.Add(await runner.RunAsync(experiment, cases));
    }

    var claims = runs.SelectMany(r => r).ToList();
    everyClaimScored &= claims.Count == cases.Count * command.Times;
    Console.WriteLine(ScoreReport.FormatConfusionMatrix(experiment.Name, claims));
    Console.WriteLine(ScoreReport.FormatMistakes(experiment.Name, claims));
    comparison.Add((experiment.Name, RunScores.Average(runs)));
}

Console.WriteLine(ScoreReport.FormatComparison(comparison));
return everyClaimScored ? 0 : 1;
