namespace UnderCover.Agent.Api;

public sealed record ClaimQueueItem(
    string ClaimId,
    string CustomerId,
    string ClaimType,
    string SubmittedOn,
    decimal AmountClaimed,
    ClaimStatus Status);

public sealed record ClaimProgress(ClaimStatus Status, ClaimDecision? Decision, ClaimPayment? Payment);

public sealed record ClaimDecision(ClaimOutcome Decision, decimal Payout);

public sealed record ClaimPayment(decimal Amount, string PaidBy);

public sealed record ClaimFile(
    string ClaimId,
    string PolicyId,
    string CustomerId,
    string CustomerName,
    string ClaimType,
    string SubmittedOn,
    string IncidentDate,
    string IncidentLocation,
    string Summary,
    string Story,
    List<ClaimItem> Items,
    decimal AmountClaimed,
    List<ClaimDocument> Documents);

public sealed record ClaimItem(string Description, string Category, decimal Amount);

public sealed record ClaimDocument(string Name, string Type, string Content);

public sealed record Policy(
    string PolicyId,
    string CustomerId,
    string PurchasedOn,
    string SoldThrough,
    PolicyTrip Trip,
    List<string> Travelers,
    string Status,
    Plan Plan,
    List<AddOn> AddOns);

public sealed record PolicyTrip(string Destination, string DepartsOn, string ReturnsOn, decimal TripCost);

public sealed record Plan(
    string PlanId,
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
    decimal Deductible,
    List<string> DeductibleAppliesTo);

public sealed record AddOn(string AddOnId, string Name, string Effect, decimal? ElectronicsPerItemLimit);

public sealed record ClaimHistory(
    string CustomerId,
    string Name,
    string CustomerSince,
    List<PreviousClaim> PreviousClaims,
    List<PlatformClaim> ClaimsOnPlatform);

public sealed record PreviousClaim(
    string ClaimId,
    string FiledOn,
    string IncidentDate,
    string ClaimType,
    string Summary,
    string Outcome,
    decimal AmountPaid);

public sealed record PlatformClaim(
    string ClaimId,
    string FiledOn,
    string IncidentDate,
    string ClaimType,
    string Summary,
    string Outcome);

public sealed record DocumentSection(string SectionId, string Document, string Title);

public sealed record StartedRun(int ModelRunId);

public sealed record CurrentRun(
    int ModelRunId,
    int? Cap,
    RunStatus Status,
    int ClaimsRemaining,
    List<TodoItem> TodoItems);

public sealed record TodoItem(int TodoId, int Position, string Text, string? ClaimId, TodoStatus Status);

public sealed record ErrorResponse(string? Reason);
