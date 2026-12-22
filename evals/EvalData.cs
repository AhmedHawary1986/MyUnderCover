using System.Text.Json;
using UnderCover.Agent.Api;
using UnderCover.Evals.Payout;

namespace UnderCover.Evals;

public sealed record HandlerDecision(string ClaimId, ClaimOutcome Decision, decimal Payout, string Reason, bool Tiny);

// One claim with its policy record, as the agent reads them, and the handler's decision, which it never sees.
public sealed record EvalCase(JsonElement Claim, JsonElement PolicyRecord, HandlerDecision Expected)
{
    public string ClaimId => Expected.ClaimId;

    public PolicyTerms Policy => PolicyRecord.Deserialize<PolicyTerms>(EvalData.SnakeCase)!;
}

// The files the evaluation reads, copied beside the program from data/.
public static class EvalData
{
    public static readonly JsonSerializerOptions SnakeCase = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "EvalData");

    public static List<EvalCase> LoadHarderClaims()
    {
        var decisions = Load<List<HandlerDecision>>("harder/decisions.json").ToDictionary(d => d.ClaimId);
        var policies = Load<List<JsonElement>>("harder/policies.json").ToDictionary(p => Text(p, "policy_id"));
        return Load<List<JsonElement>>("harder/claims.json")
            .Select(claim => new EvalCase(claim, policies[Text(claim, "policy_id")], decisions[Text(claim, "claim_id")]))
            .ToList();
    }

    public static PayoutRules LoadPayoutRules() =>
        new(Load<PlanBook>("plans.json"), Load<CompanyLimits>("company.json"));

    public static string ReadPolicyWording() => File.ReadAllText(Path.Combine(Folder, "policy_wording.md"));

    private static T Load<T>(string name) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Folder, name)), SnakeCase)!;

    private static string Text(JsonElement record, string property) => record.GetProperty(property).GetString()!;
}
