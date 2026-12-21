using System.ComponentModel;

namespace UnderCover.Agent.Api;

public sealed record StartModelRunRequest(string Model, int? Cap);

public sealed record FinishModelRunRequest(RunStatus Status, string Summary);

public sealed record RecordRunModelCallRequest(decimal Cost, long DurationMs);

public sealed record AddTodoItemsRequest(IReadOnlyList<NewTodoItem> Items);

public sealed record NewTodoItem(
    [property: Description("Short text for the item")] string Text,
    [property: Description("The claim the item is for, or null for other work")] string? ClaimId);

public sealed record UpdateTodoItemRequest(TodoStatus Status);

public sealed record StartClaimRequest(string ThreadId, int ModelRunId);

public sealed record FailClaimRequest(string ThreadId, string Reason);

public sealed record RecordStepRequest(string ThreadId, StepKind Kind, string Text);

public sealed record RecordModelCallRequest(string Model, string Provider, decimal Cost, long DurationMs);

public sealed record RecordDecisionRequest(
    ClaimOutcome Decision,
    decimal Payout,
    string Calculation,
    string Reason,
    string PolicySection,
    string ThreadId);

public sealed record PayClaimRequest(decimal Amount);
