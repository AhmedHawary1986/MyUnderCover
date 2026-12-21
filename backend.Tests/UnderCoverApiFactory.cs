using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

public sealed class UnderCoverApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string DatabaseName { get; } = $"UnderCover_Test_{Guid.NewGuid():N}";

    private string ConnectionString =>
        $"Server=(localdb)\\mssqllocaldb;Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<UnderCoverDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<UnderCoverDbContext>(options =>
                options.UseSqlServer(ConnectionString));
        });
    }

    public async Task<ModelRun> ReadRunAsync(int runId)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UnderCoverDbContext>().ModelRuns.SingleAsync(r => r.Id == runId);
    }

    public Task InitializeAsync()
    {
        _ = Services;
        return Task.CompletedTask;
    }

    public new async Task DisposeAsync()
    {
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UnderCoverDbContext>();
            await db.Database.EnsureDeletedAsync();
        }

        await base.DisposeAsync();
    }
}
