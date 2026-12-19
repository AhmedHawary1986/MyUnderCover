using System.Text.Json;

namespace UnderCover.Backend.Data;

public sealed record HandlerAnswer(string ClaimId, string Decision, decimal Payout)
{
    public bool Matches(string decision, decimal payout) => Decision == decision && Payout == payout;
}

public static class AnswerKey
{
    private static readonly JsonSerializerOptions SnakeCaseOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static async Task<Dictionary<string, HandlerAnswer>> LoadAsync()
    {
        var path = Path.Combine(DatabaseSeeder.FindDataDirectory(), "evals", "decisions.json");
        await using var stream = File.OpenRead(path);
        var answers = await JsonSerializer.DeserializeAsync<List<HandlerAnswer>>(stream, SnakeCaseOptions) ?? [];
        return answers.ToDictionary(a => a.ClaimId);
    }
}
