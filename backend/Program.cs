using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Data;
using UnderCover.Backend.Endpoints;
using UnderCover.Backend.Models;
using UnderCover.Shared;

EnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins("http://localhost:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()));
builder.Services.AddDbContext<UnderCoverDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await DatabaseSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<UnderCoverDbContext>());
}

app.MapOpenApi();
app.UseCors();

// A claim changed by two requests at once: the second one loses, so nothing is decided or paid twice.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (DbUpdateException ex) when (!context.Response.HasStarted)
    {
        app.Logger.LogWarning(ex, "A change was refused by the database.");
        await Refusals.Conflict("The record was changed by another request.").ExecuteAsync(context);
    }
});

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithSummary("Returns the health status of the backend API.");

app.MapClaimEndpoints();
app.MapClaimWorkEndpoints();
app.MapPaymentEndpoints();
app.MapRunEndpoints();
app.MapTodoEndpoints();
app.MapReferenceEndpoints();
app.MapDocumentEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapPost("/api/reseed", async (UnderCoverDbContext db) =>
    {
        await DatabaseSeeder.ReseedAsync(db);
        return Results.Ok(new ReseedDto(await db.Claims.CountAsync(c => c.Status == ClaimStatus.Waiting)));
    })
        .WithName("ReseedClaims")
        .WithSummary("Puts every claim back to waiting and clears the agent's work, keeping the log of model runs.");
}

app.Run();

public partial class Program;
