namespace UnderCover.Evals.Langfuse;

// The harder claims as a Langfuse dataset, with the handlers' decisions as the expected output.
public static class HarderClaimsDataset
{
    private const string Name = "harder-claims";

    // Returns the dataset's id. Each item's id is the claim id, so uploading again updates the items in place.
    public static async Task<string> UploadAsync(LangfuseApiClient api, IEnumerable<EvalCase> cases)
    {
        var dataset = await api.SaveDatasetAsync(new(Name, "UnderCover's harder claims with the handlers' decisions"));
        foreach (var evalCase in cases)
        {
            await api.SaveDatasetItemAsync(new(
                Name,
                evalCase.ClaimId,
                evalCase.Claim,
                ExpectedOutputOf(evalCase),
                new { evalCase.Expected.Tiny }));
        }

        return dataset.Id;
    }

    public static ExpectedOutput ExpectedOutputOf(EvalCase evalCase) =>
        new(evalCase.Expected.Decision, evalCase.Expected.Payout, evalCase.Expected.Reason);
}
