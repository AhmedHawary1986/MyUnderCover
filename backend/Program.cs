using Microsoft.EntityFrameworkCore;
using UnderCover.Backend;
using UnderCover.Backend.Data;

EnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=UnderCover;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<UnderCoverDbContext>(options =>
    options.UseSqlServer(connectionString));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithSummary("Returns the health status of the backend API.");

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
