using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Data;

// How a run, its to-do list and the queue stay in step.
internal static class RunState
{
    // The to-do item of a claim always follows the claim, so the list cannot disagree with the queue.
    public static async Task SetClaimTodoStatusAsync(this UnderCoverDbContext db, Claim claim, string status)
    {
        var item = await db.TodoItems.FirstOrDefaultAsync(
            t => t.ModelRunId == claim.ModelRunId && t.ClaimId == claim.ClaimId);
        if (item is not null)
        {
            item.Status = status;
        }
    }

    // Only one run works at a time, so a claim in progress when a run starts or ends has nobody working on it.
    public static async Task PutBackStrandedClaimsAsync(this UnderCoverDbContext db)
    {
        foreach (var claim in await db.Claims.Where(c => c.Status == ClaimStatus.InProgress).ToListAsync())
        {
            claim.Status = ClaimStatus.Waiting;
            claim.CurrentThreadId = null;
            await db.SetClaimTodoStatusAsync(claim, TodoStatus.ToDo);
        }
    }

    public static Task<int> CountStartedClaimsAsync(this UnderCoverDbContext db, ModelRun run) =>
        db.Claims.CountAsync(c => c.ModelRunId == run.Id);

    // A retry does not use up the cap.
    public static async Task<int> CountRemainingClaimsAsync(this UnderCoverDbContext db, ModelRun run)
    {
        if (run.Status != RunStatus.Running)
        {
            return 0;
        }

        var retries = await db.Claims.CountAsync(c => c.Status == ClaimStatus.Waiting && c.ModelRunId == run.Id);
        var fresh = await db.Claims.CountAsync(c => c.Status == ClaimStatus.Waiting && c.ModelRunId != run.Id);
        return run.Cap is { } cap
            ? retries + Math.Min(fresh, Math.Max(0, cap - await db.CountStartedClaimsAsync(run)))
            : retries + fresh;
    }
}
