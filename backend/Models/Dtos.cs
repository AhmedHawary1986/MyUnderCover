namespace UnderCover.Backend.Models;

public sealed record ClaimQueueItemDto(
    string ClaimId,
    string CustomerId,
    string CustomerName,
    string ClaimType,
    string SubmittedOn,
    decimal AmountClaimed,
    string Status,
    string? Decision,
    decimal? Payout,
    decimal? ModelCost,
    long? ModelDurationMs,
    List<ModelUse> ModelsUsed);

public sealed record ClaimEvaluationDto(
    string ClaimId,
    bool? Correct,
    string ExpectedDecision,
    decimal ExpectedPayout);

public sealed record ClaimStepDto(
    int Id,
    string ThreadId,
    string Kind,
    string Text,
    DateTimeOffset RecordedAt);

public sealed record ClaimDecisionDto(
    string Decision,
    decimal Payout,
    string Calculation,
    string Reason,
    string PolicySection,
    string ThreadId,
    DateTimeOffset DecidedAt,
    string? SignedOffByHandlerId,
    DateTimeOffset? SignedOffAt);

public sealed record ClaimPaymentDto(
    decimal Amount,
    string PaidBy,
    DateTimeOffset PaidAt);

public sealed record ClaimDetailDto(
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
    List<ClaimDocument> Documents,
    string Status,
    int QueuePosition,
    ClaimDecisionDto? Decision,
    ClaimPaymentDto? Payment,
    List<ClaimStepDto> Steps,
    decimal? ModelCost,
    long? ModelDurationMs,
    List<ModelUse> ModelsUsed);

public sealed record ClaimFileDto(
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

public sealed record DocumentSectionDto(string SectionId, string Document, string Title);

public sealed record PlanDto(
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

public sealed record AddOnDto(
    string AddOnId,
    string Name,
    string Effect,
    decimal? ElectronicsPerItemLimit);

public sealed record PolicyDetailDto(
    string PolicyId,
    string CustomerId,
    string PurchasedOn,
    string SoldThrough,
    PolicyTrip Trip,
    List<string> Travelers,
    string Status,
    PlanDto Plan,
    List<AddOnDto> AddOns);

public sealed record ClaimHistoryDto(
    string CustomerId,
    string Name,
    string CustomerSince,
    List<PreviousClaim> PreviousClaims,
    List<PlatformClaimDto> ClaimsOnPlatform);

public sealed record PlatformClaimDto(
    string ClaimId,
    string FiledOn,
    string IncidentDate,
    string ClaimType,
    string Summary,
    string Outcome);

public sealed record HandlerDto(
    string HandlerId,
    string Name,
    string Role,
    bool CanApproveOverLimit);

public sealed record StartModelRunRequest(string Model, int? Cap);

public sealed record CurrentRunDto(
    int ModelRunId,
    string Model,
    int? Cap,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    string? Summary,
    int ClaimsRemaining,
    List<TodoItemDto> TodoItems);

public sealed record TodoItemDto(int TodoId, int Position, string Text, string? ClaimId, string Status);

public sealed record NewTodoItem(string Text, string? ClaimId);

public sealed record AddTodoItemsRequest(List<NewTodoItem> Items);

public sealed record UpdateTodoItemRequest(string Status);

public sealed record RecordRunModelCallRequest(decimal Cost, long DurationMs);

public sealed record FinishModelRunRequest(string Status, string Summary);

public sealed record FailClaimRequest(string ThreadId, string Reason);

public sealed record StartedClaimDto(string ClaimId, string Status, string ThreadId);

public sealed record FailedClaimDto(string ClaimId, string Status, int FailedAttempts);

public sealed record ModelRunDto(int ModelRunId);

public sealed record StartClaimRequest(string ThreadId, int ModelRunId);

public sealed record RecordStepRequest(string ThreadId, string Kind, string Text);

public sealed record RecordDecisionRequest(
    string Decision,
    decimal Payout,
    string Calculation,
    string Reason,
    string PolicySection,
    string ThreadId);

public sealed record RecordModelCallRequest(string Model, string Provider, decimal Cost, long DurationMs);

public sealed record PayClaimRequest(decimal Amount);

public sealed record SignOffClaimRequest(string HandlerId);

public sealed record ReseedDto(int WaitingClaims);

public sealed record ErrorResponse(string Reason);

public sealed record HealthResponse(string Status);
