namespace UnderCover.Backend.Models;

internal static class Mappings
{
    public static ClaimDetailDto ToDetailDto(this Claim claim) => new(
        claim.ClaimId,
        claim.PolicyId,
        claim.CustomerId,
        claim.Customer!.Name,
        claim.ClaimType,
        claim.SubmittedOn,
        claim.IncidentDate,
        claim.IncidentLocation,
        claim.Summary,
        claim.Story,
        claim.Items,
        claim.AmountClaimed,
        claim.Documents,
        claim.Status,
        claim.QueuePosition,
        claim.Decision?.ToDto(),
        claim.Payment?.ToDto(),
        claim.Steps.OrderBy(s => s.Id).Select(s => s.ToDto()).ToList(),
        claim.ModelCost,
        claim.ModelDurationMs,
        claim.ModelsUsed);

    public static ClaimFileDto ToFileDto(this Claim claim) => new(
        claim.ClaimId,
        claim.PolicyId,
        claim.CustomerId,
        claim.Customer!.Name,
        claim.ClaimType,
        claim.SubmittedOn,
        claim.IncidentDate,
        claim.IncidentLocation,
        claim.Summary,
        claim.Story,
        claim.Items,
        claim.AmountClaimed,
        claim.Documents);

    public static ClaimDecisionDto ToDto(this ClaimDecision decision) => new(
        decision.Decision,
        decision.Payout,
        decision.Calculation,
        decision.Reason,
        decision.PolicySection,
        decision.ThreadId,
        decision.DecidedAt,
        decision.SignedOffByHandlerId,
        decision.SignedOffAt);

    public static ClaimPaymentDto ToDto(this ClaimPayment payment) =>
        new(payment.Amount, payment.PaidBy, payment.PaidAt);

    public static ClaimStepDto ToDto(this ClaimStep step) =>
        new(step.Id, step.ThreadId, step.Kind, step.Text, step.RecordedAt);

    public static TodoItemDto ToDto(this TodoItem item) =>
        new(item.Id, item.Position, item.Text, item.ClaimId, item.Status);

    public static PlanDto ToDto(this Plan plan, List<string> deductibleAppliesTo) => new(
        plan.PlanId,
        plan.Name,
        plan.TripCancellationMax,
        plan.TripDelayWaitingHours,
        plan.TripDelayMax,
        plan.BaggageDelayWaitingHours,
        plan.BaggageDelayMax,
        plan.BaggageMax,
        plan.PerItemLimit,
        plan.PassportMax,
        plan.EmergencyMedicalMax,
        plan.Deductible,
        deductibleAppliesTo);
}
