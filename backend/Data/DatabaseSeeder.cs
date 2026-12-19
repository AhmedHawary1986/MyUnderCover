using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Data;

public static class DatabaseSeeder
{
    public static readonly IReadOnlyList<string> SeedFiles =
    [
        "company.json",
        "plans.json",
        "handlers.json",
        "customers.json",
        "policies.json",
        "claims.json",
    ];

    private static readonly JsonSerializerOptions SnakeCaseOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static string FindDataDirectory(string? startDirectory = null)
    {
        var dir = new DirectoryInfo(startDirectory ?? Directory.GetCurrentDirectory());
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "data");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "claims.json")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the data/ directory.");
    }

    public static async Task SeedAsync(UnderCoverDbContext db, string? dataDirectory = null)
    {
        await db.Database.MigrateAsync();

        if (await db.Claims.AnyAsync())
        {
            return;
        }

        var dataDir = dataDirectory ?? FindDataDirectory();

        var company = Deserialize<CompanySeed>(Path.Combine(dataDir, "company.json"));
        var plansFile = Deserialize<PlansSeedFile>(Path.Combine(dataDir, "plans.json"));
        var handlers = Deserialize<List<HandlerSeed>>(Path.Combine(dataDir, "handlers.json"));
        var customers = Deserialize<List<CustomerSeed>>(Path.Combine(dataDir, "customers.json"));
        var policies = Deserialize<List<PolicySeed>>(Path.Combine(dataDir, "policies.json"));
        var claims = Deserialize<List<ClaimSeed>>(Path.Combine(dataDir, "claims.json"));

        db.CompanySettings.Add(new CompanySettings
        {
            Name = company.Name,
            Currency = company.Currency,
            PayoutApprovalLimit = company.PayoutApprovalLimit,
            ClaimFilingWindowDays = company.ClaimFilingWindowDays,
            PreExistingLookBackDays = company.PreExistingLookBackDays,
            PolicyWordingVersion = company.PolicyWordingVersion,
            DeductibleAppliesTo = plansFile.DeductibleAppliesTo,
        });

        db.Plans.AddRange(plansFile.Plans.Select(p => new Plan
        {
            PlanId = p.Plan,
            Name = p.Name,
            TripCancellationMax = p.TripCancellationMax,
            TripDelayWaitingHours = p.TripDelayWaitingHours,
            TripDelayMax = p.TripDelayMax,
            BaggageDelayWaitingHours = p.BaggageDelayWaitingHours,
            BaggageDelayMax = p.BaggageDelayMax,
            BaggageMax = p.BaggageMax,
            PerItemLimit = p.PerItemLimit,
            PassportMax = p.PassportMax,
            EmergencyMedicalMax = p.EmergencyMedicalMax,
            Deductible = p.Deductible,
        }));

        db.AddOns.AddRange(plansFile.AddOns.Select(a => new AddOn
        {
            AddOnId = a.AddOn,
            Name = a.Name,
            Effect = a.Effect,
            ElectronicsPerItemLimit = a.ElectronicsPerItemLimit,
        }));

        db.Handlers.AddRange(handlers.Select(h => new Handler
        {
            HandlerId = h.HandlerId,
            Name = h.Name,
            Role = h.Role,
            Email = h.Email,
            CanApproveOverLimit = h.CanApproveOverLimit,
        }));

        db.Customers.AddRange(customers.Select(c => new Customer
        {
            CustomerId = c.CustomerId,
            Name = c.Name,
            Email = c.Email,
            Phone = c.Phone,
            DateOfBirth = c.DateOfBirth,
            Address = new CustomerAddress
            {
                Street = c.Address.Street,
                City = c.Address.City,
                State = c.Address.State,
                Zip = c.Address.Zip,
            },
            CustomerSince = c.CustomerSince,
            PreviousClaims = c.PreviousClaims.Select(pc => new PreviousClaim
            {
                ClaimId = pc.ClaimId,
                FiledOn = pc.FiledOn,
                IncidentDate = pc.IncidentDate,
                ClaimType = pc.ClaimType,
                Summary = pc.Summary,
                Outcome = pc.Outcome,
                AmountPaid = pc.AmountPaid,
            }).ToList(),
        }));

        db.Policies.AddRange(policies.Select(p => new Policy
        {
            PolicyId = p.PolicyId,
            CustomerId = p.CustomerId,
            PlanId = p.Plan,
            AddOns = p.AddOns,
            PurchasedOn = p.PurchasedOn,
            SoldThrough = p.SoldThrough,
            Trip = new PolicyTrip
            {
                Destination = p.Trip.Destination,
                DepartsOn = p.Trip.DepartsOn,
                ReturnsOn = p.Trip.ReturnsOn,
                TripCost = p.Trip.TripCost,
            },
            Travelers = p.Travelers,
            Status = p.Status,
        }));

        for (var i = 0; i < claims.Count; i++)
        {
            var c = claims[i];
            db.Claims.Add(new Claim
            {
                ClaimId = c.ClaimId,
                PolicyId = c.PolicyId,
                CustomerId = c.CustomerId,
                ClaimType = c.ClaimType,
                SubmittedOn = c.SubmittedOn,
                IncidentDate = c.IncidentDate,
                IncidentLocation = c.IncidentLocation,
                Summary = c.Summary,
                Story = c.Story,
                Items = c.Items.Select(item => new ClaimItem
                {
                    Description = item.Description,
                    Category = item.Category,
                    Amount = item.Amount,
                }).ToList(),
                AmountClaimed = c.AmountClaimed,
                Documents = c.Documents.Select(doc => new ClaimDocument
                {
                    Name = doc.Name,
                    Type = doc.Type,
                    Content = doc.Content,
                }).ToList(),
                Status = "waiting",
                QueuePosition = i + 1,
            });
        }

        await db.SaveChangesAsync();
    }

    public static async Task ReseedAsync(UnderCoverDbContext db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.ModelRuns
            .Where(r => r.Status == "running")
            .ExecuteUpdateAsync(runs => runs
                .SetProperty(r => r.Status, "stopped")
                .SetProperty(r => r.FinishedAt, DateTimeOffset.UtcNow));
        await db.TodoItems.ExecuteDeleteAsync();
        await db.ClaimSteps.ExecuteDeleteAsync();
        await db.ClaimPayments.ExecuteDeleteAsync();
        await db.ClaimDecisions.ExecuteDeleteAsync();
        await db.Claims.ExecuteUpdateAsync(claims => claims
            .SetProperty(c => c.Status, "waiting")
            .SetProperty(c => c.CurrentThreadId, (string?)null)
            .SetProperty(c => c.FailedAttempts, 0)
            .SetProperty(c => c.ModelCost, (decimal?)null)
            .SetProperty(c => c.ModelDurationMs, (long?)null)
            .SetProperty(c => c.ModelsUsed, new List<ModelUse>())
            .SetProperty(c => c.ModelRunId, (int?)null));
        await transaction.CommitAsync();
    }

    private static T Deserialize<T>(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<T>(json, SnakeCaseOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize {path}");
    }

    private sealed record CompanySeed(
        string Name,
        string Currency,
        decimal PayoutApprovalLimit,
        int ClaimFilingWindowDays,
        int PreExistingLookBackDays,
        string PolicyWordingVersion);

    private sealed record PlansSeedFile(
        List<PlanSeed> Plans,
        List<string> DeductibleAppliesTo,
        List<AddOnSeed> AddOns);

    private sealed record PlanSeed(
        string Plan,
        string Name,
        decimal TripCancellationMax,
        int TripDelayWaitingHours,
        decimal TripDelayMax,
        int BaggageDelayWaitingHours,
        decimal BaggageDelayMax,
        decimal BaggageMax,
        decimal PerItemLimit,
        decimal PassportMax,
        decimal EmergencyMedicalMax,
        decimal Deductible);

    private sealed record AddOnSeed(
        string AddOn,
        string Name,
        string Effect,
        decimal? ElectronicsPerItemLimit);

    private sealed record HandlerSeed(
        string HandlerId,
        string Name,
        string Role,
        string Email,
        bool CanApproveOverLimit);

    private sealed record CustomerSeed(
        string CustomerId,
        string Name,
        string Email,
        string Phone,
        string DateOfBirth,
        AddressSeed Address,
        string CustomerSince,
        List<PreviousClaimSeed> PreviousClaims);

    private sealed record AddressSeed(string Street, string City, string State, string Zip);

    private sealed record PreviousClaimSeed(
        string ClaimId,
        string FiledOn,
        string IncidentDate,
        string ClaimType,
        string Summary,
        string Outcome,
        decimal AmountPaid);

    private sealed record PolicySeed(
        string PolicyId,
        string CustomerId,
        string Plan,
        List<string> AddOns,
        string PurchasedOn,
        string SoldThrough,
        TripSeed Trip,
        List<string> Travelers,
        string Status);

    private sealed record TripSeed(string Destination, string DepartsOn, string ReturnsOn, decimal TripCost);

    private sealed record ClaimSeed(
        string ClaimId,
        string PolicyId,
        string CustomerId,
        string ClaimType,
        string SubmittedOn,
        string IncidentDate,
        string IncidentLocation,
        string Summary,
        string Story,
        List<ClaimItemSeed> Items,
        decimal AmountClaimed,
        List<ClaimDocumentSeed> Documents);

    private sealed record ClaimItemSeed(string Description, string Category, decimal Amount);

    private sealed record ClaimDocumentSeed(string Name, string Type, string Content);
}
