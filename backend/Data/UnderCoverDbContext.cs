using Microsoft.EntityFrameworkCore;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Data;

public class UnderCoverDbContext(DbContextOptions<UnderCoverDbContext> options) : DbContext(options)
{
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<AddOn> AddOns => Set<AddOn>();
    public DbSet<Handler> Handlers => Set<Handler>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ModelRun> ModelRuns => Set<ModelRun>();
    public DbSet<TodoItem> TodoItems => Set<TodoItem>();
    public DbSet<ClaimStep> ClaimSteps => Set<ClaimStep>();
    public DbSet<ClaimDecision> ClaimDecisions => Set<ClaimDecision>();
    public DbSet<ClaimPayment> ClaimPayments => Set<ClaimPayment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CompanySettings>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.PayoutApprovalLimit).HasPrecision(18, 2);
            e.Property(x => x.DeductibleAppliesTo).HasJsonConversion();
        });

        modelBuilder.Entity<Plan>(e =>
        {
            e.HasKey(x => x.PlanId);
            e.Property(x => x.TripCancellationMax).HasPrecision(18, 2);
            e.Property(x => x.TripDelayMax).HasPrecision(18, 2);
            e.Property(x => x.BaggageDelayMax).HasPrecision(18, 2);
            e.Property(x => x.BaggageMax).HasPrecision(18, 2);
            e.Property(x => x.PerItemLimit).HasPrecision(18, 2);
            e.Property(x => x.PassportMax).HasPrecision(18, 2);
            e.Property(x => x.EmergencyMedicalMax).HasPrecision(18, 2);
            e.Property(x => x.Deductible).HasPrecision(18, 2);
        });

        modelBuilder.Entity<AddOn>(e =>
        {
            e.HasKey(x => x.AddOnId);
            e.Property(x => x.ElectronicsPerItemLimit).HasPrecision(18, 2);
        });

        modelBuilder.Entity<Handler>(e =>
        {
            e.HasKey(x => x.HandlerId);
        });

        modelBuilder.Entity<Customer>(e =>
        {
            e.HasKey(x => x.CustomerId);
            e.Property(x => x.Address).HasJsonConversion();
            e.Property(x => x.PreviousClaims).HasJsonConversion();
        });

        modelBuilder.Entity<Policy>(e =>
        {
            e.HasKey(x => x.PolicyId);
            e.Property(x => x.AddOns).HasJsonConversion();
            e.Property(x => x.Trip).HasJsonConversion();
            e.Property(x => x.Travelers).HasJsonConversion();
            e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Claim>(e =>
        {
            e.HasKey(x => x.ClaimId);
            e.Property(x => x.AmountClaimed).HasPrecision(18, 2);
            e.Property(x => x.Status).IsConcurrencyToken();
            e.Property(x => x.CurrentThreadId).IsConcurrencyToken();
            e.Property(x => x.ModelCost).HasPrecision(18, 10);
            e.Property(x => x.ModelsUsed).HasJsonConversion();
            e.Property(x => x.Items).HasJsonConversion();
            e.Property(x => x.Documents).HasJsonConversion();
            e.HasOne(x => x.Policy).WithMany().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ModelRun).WithMany().HasForeignKey(x => x.ModelRunId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Decision).WithOne().HasForeignKey<ClaimDecision>(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Payment).WithOne().HasForeignKey<ClaimPayment>(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Steps).WithOne().HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ModelRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TotalCost).HasPrecision(18, 10);
            e.HasMany(x => x.TodoItems).WithOne().HasForeignKey(x => x.ModelRunId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TodoItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ModelRunId, x.ClaimId }).IsUnique();
            e.HasOne<Claim>().WithMany().HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ClaimStep>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ClaimId);
        });

        modelBuilder.Entity<ClaimDecision>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ClaimId).IsUnique();
            e.Property(x => x.Payout).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ClaimPayment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ClaimId).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18, 2);
        });
    }
}
