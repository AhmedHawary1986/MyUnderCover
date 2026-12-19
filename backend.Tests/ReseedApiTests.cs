using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

public class ReseedApiTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>
{
    [Fact]
    public async Task ClaimFileLeavesOutEarlierWork_AndReseedClearsItButKeepsTheRunLog()
    {
        var client = factory.CreateClient();
        var runId = await client.StartRunAsync("CLM-1001");
        (await client.PostAsJsonAsync("/api/claims/CLM-1001/start", new StartClaimRequest("t-1", runId))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/claims/CLM-1001/steps", new RecordStepRequest("t-1", "note", "first-attempt-note"))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/claims/CLM-1001/model-calls", new RecordModelCallRequest("m", "p", 0.01m, 100))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/claims/CLM-1001/decision", new RecordDecisionRequest("approve", 420m, "c", "first-attempt-reason", "s", "t-1"))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/claims/CLM-1001/payments", new PayClaimRequest(420m))).EnsureSuccessStatusCode();

        var file = await client.GetStringAsync("/api/claims/CLM-1001/file");
        Assert.Contains("\"story\"", file);
        Assert.Contains("\"documents\"", file);
        Assert.DoesNotContain("first-attempt", file);
        Assert.DoesNotContain("\"steps\"", file);
        Assert.DoesNotContain("\"decision\"", file);
        Assert.DoesNotContain("modelCost", file);

        var response = await client.PostAsync("/api/reseed", null);
        Assert.Equal(new ReseedDto(25), await response.Content.ReadFromJsonAsync<ReseedDto>());

        var claim = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1001");
        Assert.Equal("waiting", claim!.Status);
        Assert.Null(claim.Decision);
        Assert.Null(claim.Payment);
        Assert.Null(claim.ModelCost);
        Assert.Empty(claim.ModelsUsed);
        Assert.Empty(claim.Steps);

        var current = await client.GetFromJsonAsync<CurrentRunDto>("/api/model-runs/current");
        Assert.Equal("stopped", current!.Status);
        Assert.Empty(current.TodoItems);

        using var scope = factory.Services.CreateScope();
        var runs = await scope.ServiceProvider.GetRequiredService<UnderCoverDbContext>().ModelRuns.ToListAsync();
        Assert.Equal(0.01m, Assert.Single(runs).TotalCost);
    }
}
