using System.ComponentModel;
using System.Text.Json.Serialization;

namespace UnderCover.Evals.Payout;

[JsonConverter(typeof(JsonStringEnumConverter<Benefit>))]
public enum Benefit
{
    [JsonStringEnumMemberName("trip_cancellation")]
    TripCancellation,
    [JsonStringEnumMemberName("trip_interruption")]
    TripInterruption,
    [JsonStringEnumMemberName("trip_delay")]
    TripDelay,
    [JsonStringEnumMemberName("baggage_delay")]
    BaggageDelay,
    [JsonStringEnumMemberName("baggage")]
    Baggage,
    [JsonStringEnumMemberName("passport")]
    Passport,
    [JsonStringEnumMemberName("emergency_medical")]
    EmergencyMedical,
}

[JsonConverter(typeof(JsonStringEnumConverter<LineKind>))]
public enum LineKind
{
    [JsonStringEnumMemberName("item")]
    Item,
    [JsonStringEnumMemberName("electronics")]
    Electronics,
    [JsonStringEnumMemberName("cash")]
    Cash,
    [JsonStringEnumMemberName("expense")]
    Expense,
    [JsonStringEnumMemberName("hotel")]
    Hotel,
    [JsonStringEnumMemberName("meals_without_receipts")]
    MealsWithoutReceipts,
}

public sealed record PayoutLine(
    [property: Description("What the item or expense is")] string Description,
    [property: Description("The total claimed for the line in US dollars, before any limits. For several items, the total for all of them")] decimal Amount,
    [property: Description("How many separate items the line holds, such as 3 for three shirts. A pair or a set is one item. Use 1 for anything that is not an item")] int Quantity,
    [property: Description(
        "item: a belonging, or a pair or set that counts as one item. "
        + "electronics: only a phone, tablet, laptop, camera or its lens, e-reader or smartwatch; any other device is an item. "
        + "cash: cash that was lost or stolen. "
        + "expense: any other cost with a receipt, such as a medical bill, a meal, a taxi, a fee or a prepaid trip cost. "
        + "hotel: a hotel during a trip delay. "
        + "meals_without_receipts: meals during a trip delay with no receipts.")] LineKind Kind,
    [property: Description("For a hotel, the number of nights. Otherwise 0")] int Nights,
    [property: Description("For meals without receipts, the length of the delay in hours. Otherwise 0")] decimal Hours);

public sealed record PayoutStep(string Step, decimal Amount);

public sealed record PayoutResult(IReadOnlyList<PayoutStep> Calculation, decimal Payout, bool NeedsSignOff);

// The parts of a policy record that decide a payout.
public sealed record PolicyTerms(string Plan, List<string> AddOns, TripTerms Trip, List<string> Travelers);

public sealed record TripTerms(decimal TripCost);

// data/plans.json
public sealed record PlanBook(List<PlanLimits> Plans, List<Benefit> DeductibleAppliesTo, List<AddOnTerms> AddOns);

public sealed record PlanLimits(
    string Plan,
    decimal TripCancellationMax,
    decimal TripDelayMax,
    decimal BaggageDelayMax,
    decimal BaggageMax,
    decimal PerItemLimit,
    decimal PassportMax,
    decimal EmergencyMedicalMax,
    decimal Deductible);

public sealed record AddOnTerms(string AddOn, decimal? ElectronicsPerItemLimit);

// data/company.json
public sealed record CompanyLimits(decimal PayoutApprovalLimit, MealAllowance MealAllowanceWithoutReceipts);

public sealed record MealAllowance(decimal Amount);
