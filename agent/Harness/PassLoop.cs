namespace UnderCover.Agent.Harness;

// Starts an agent again when it fails or stops early, until nothing remains or it stops making progress.
public sealed class PassLoop(Action<Exception> reportFailure)
{
    public const int MaxPassesWithoutProgress = 3;

    // Returns the summary of the last pass, or null when that pass failed.
    public async Task<string?> RunAsync(
        Func<Task<int>> countRemaining,
        Func<int, Task<string>> runPass,
        Func<int> countAttempts)
    {
        string? summary = null;
        var passesWithoutProgress = 0;
        var remaining = await countRemaining();
        while (remaining > 0 && passesWithoutProgress < MaxPassesWithoutProgress)
        {
            var attemptsBefore = countAttempts();
            try
            {
                summary = await runPass(remaining);
            }
            catch (Exception ex)
            {
                summary = null;
                reportFailure(ex);
            }

            passesWithoutProgress = countAttempts() > attemptsBefore ? 0 : passesWithoutProgress + 1;
            remaining = await countRemaining();
        }

        return summary;
    }
}
