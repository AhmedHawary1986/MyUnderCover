namespace UnderCover.Backend.Models;

public sealed class CompanySettings
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    public decimal PayoutApprovalLimit { get; set; }
    public int ClaimFilingWindowDays { get; set; }
    public int PreExistingLookBackDays { get; set; }
    public string PolicyWordingVersion { get; set; } = string.Empty;
    public List<string> DeductibleAppliesTo { get; set; } = [];
}

public sealed class Plan
{
    public string PlanId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal TripCancellationMax { get; set; }
    public int TripDelayWaitingHours { get; set; }
    public decimal TripDelayMax { get; set; }
    public int BaggageDelayWaitingHours { get; set; }
    public decimal BaggageDelayMax { get; set; }
    public decimal BaggageMax { get; set; }
    public decimal PerItemLimit { get; set; }
    public decimal PassportMax { get; set; }
    public decimal EmergencyMedicalMax { get; set; }
    public decimal Deductible { get; set; }
}

public sealed class AddOn
{
    public string AddOnId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Effect { get; set; } = string.Empty;
    public decimal? ElectronicsPerItemLimit { get; set; }
}

public sealed class Handler
{
    public string HandlerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool CanApproveOverLimit { get; set; }
}

public sealed class Customer
{
    public string CustomerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string DateOfBirth { get; set; } = string.Empty;
    public CustomerAddress Address { get; set; } = new();
    public string CustomerSince { get; set; } = string.Empty;
    public List<PreviousClaim> PreviousClaims { get; set; } = [];
}

public sealed class CustomerAddress
{
    public string Street { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Zip { get; set; } = string.Empty;
}

public sealed class PreviousClaim
{
    public string ClaimId { get; set; } = string.Empty;
    public string FiledOn { get; set; } = string.Empty;
    public string IncidentDate { get; set; } = string.Empty;
    public string ClaimType { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public decimal AmountPaid { get; set; }
}

public sealed class Policy
{
    public string PolicyId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string PlanId { get; set; } = string.Empty;
    public List<string> AddOns { get; set; } = [];
    public string PurchasedOn { get; set; } = string.Empty;
    public string SoldThrough { get; set; } = string.Empty;
    public PolicyTrip Trip { get; set; } = new();
    public List<string> Travelers { get; set; } = [];
    public string Status { get; set; } = string.Empty;

    public Plan? Plan { get; set; }
    public Customer? Customer { get; set; }
}

public sealed class PolicyTrip
{
    public string Destination { get; set; } = string.Empty;
    public string DepartsOn { get; set; } = string.Empty;
    public string ReturnsOn { get; set; } = string.Empty;
    public decimal TripCost { get; set; }
}

public sealed class Claim
{
    public string ClaimId { get; set; } = string.Empty;
    public string PolicyId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string ClaimType { get; set; } = string.Empty;
    public string SubmittedOn { get; set; } = string.Empty;
    public string IncidentDate { get; set; } = string.Empty;
    public string IncidentLocation { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Story { get; set; } = string.Empty;
    public List<ClaimItem> Items { get; set; } = [];
    public decimal AmountClaimed { get; set; }
    public List<ClaimDocument> Documents { get; set; } = [];
    public string Status { get; set; } = ClaimStatus.Waiting;
    public int QueuePosition { get; set; }
    public string? CurrentThreadId { get; set; }
    public int FailedAttempts { get; set; }
    public decimal? ModelCost { get; set; }
    public long? ModelDurationMs { get; set; }
    public List<ModelUse> ModelsUsed { get; set; } = [];
    public int? ModelRunId { get; set; }

    public ModelRun? ModelRun { get; set; }
    public Policy? Policy { get; set; }
    public Customer? Customer { get; set; }
    public ClaimDecision? Decision { get; set; }
    public ClaimPayment? Payment { get; set; }
    public List<ClaimStep> Steps { get; set; } = [];
}

public sealed record ModelUse(string Model, string Provider);

public sealed class ModelRun
{
    public int Id { get; set; }
    public string Model { get; set; } = string.Empty;
    public DateTimeOffset StartedAt { get; set; }
    public decimal TotalCost { get; set; }
    public long TotalDurationMs { get; set; }
    public int DecidedClaims { get; set; }
    public int CorrectClaims { get; set; }
    public int? Cap { get; set; }
    public string Status { get; set; } = RunStatus.Running;
    public DateTimeOffset? FinishedAt { get; set; }
    public string? Summary { get; set; }

    public List<TodoItem> TodoItems { get; set; } = [];
}

public sealed class TodoItem
{
    public int Id { get; set; }
    public int ModelRunId { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? ClaimId { get; set; }
    public string Status { get; set; } = TodoStatus.ToDo;
}

public sealed class ClaimItem
{
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public sealed class ClaimDocument
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}

public sealed class ClaimStep
{
    public int Id { get; set; }
    public string ClaimId { get; set; } = string.Empty;
    public string ThreadId { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset RecordedAt { get; set; }
}

public sealed class ClaimDecision
{
    public int Id { get; set; }
    public string ClaimId { get; set; } = string.Empty;
    public string ThreadId { get; set; } = string.Empty;
    public string Decision { get; set; } = string.Empty;
    public decimal Payout { get; set; }
    public string Calculation { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string PolicySection { get; set; } = string.Empty;
    public DateTimeOffset DecidedAt { get; set; }
    public string? SignedOffByHandlerId { get; set; }
    public DateTimeOffset? SignedOffAt { get; set; }
}

public sealed class ClaimPayment
{
    public int Id { get; set; }
    public string ClaimId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string PaidBy { get; set; } = string.Empty;
    public DateTimeOffset PaidAt { get; set; }
}
