using System.Globalization;

namespace UnderCover.Evals.Payout;

// The payout on an approved claim: section 10 of the policy wording, the plan limits,
// and sections 6, 7 and 10 of the claims manual.
public sealed class PayoutRules(PlanBook book, CompanyLimits company)
{
    private const decimal CashLimit = 100;
    private const decimal HotelNightLimit = 350;
    private const int TravelersPerRoom = 2;

    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public PayoutResult WorkOut(PolicyTerms policy, Benefit benefit, IReadOnlyList<PayoutLine> lines, decimal paidByOthers)
    {
        var plan = book.Plans.Single(p => p.Plan == policy.Plan);
        var calculation = lines.Where(l => l.Kind != LineKind.Cash).Select(l => EligibleAmount(l, policy, plan)).ToList();
        var cash = lines.Where(l => l.Kind == LineKind.Cash).Sum(l => l.Amount);
        if (cash > 0)
        {
            calculation.Add(Step($"Cash, up to {Dollars(CashLimit)} in all", Math.Min(cash, CashLimit)));
        }

        var total = calculation.Sum(s => s.Amount);
        if (paidByOthers > 0)
        {
            Add("Less what others have paid or refunded", -paidByOthers);
        }

        if (book.DeductibleAppliesTo.Contains(benefit) && total > 0 && plan.Deductible > 0)
        {
            Add("Less the deductible", -Math.Min(plan.Deductible, total));
        }

        var maximum = BenefitMaximum(policy, plan, benefit);
        if (total > maximum)
        {
            Add($"Less the amount over the maximum of {Dollars(maximum)}", maximum - total);
        }

        if (total < 0)
        {
            Add("Nothing is left to pay", -total);
        }

        return new PayoutResult(calculation, total, total > company.PayoutApprovalLimit);

        void Add(string description, decimal amount)
        {
            var step = Step(description, amount);
            calculation.Add(step);
            total += step.Amount;
        }
    }

    private PayoutStep EligibleAmount(PayoutLine line, PolicyTerms policy, PlanLimits plan) =>
        LimitFor(line, policy, plan) is { } limit && line.Amount > limit
            ? Step($"{line.Description}, limited to {Dollars(limit)}", limit)
            : Step(line.Description, line.Amount);

    // Null when the line has no limit of its own.
    private decimal? LimitFor(PayoutLine line, PolicyTerms policy, PlanLimits plan)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(line.Quantity, 1);
        return line.Kind switch
        {
            LineKind.Item => plan.PerItemLimit * line.Quantity,
            LineKind.Electronics => ElectronicsLimit(policy, plan) * line.Quantity,
            LineKind.Hotel => HotelNightLimit * Math.Ceiling((decimal)policy.Travelers.Count / TravelersPerRoom) * line.Nights,
            LineKind.MealsWithoutReceipts =>
                company.MealAllowanceWithoutReceipts.Amount * policy.Travelers.Count * Math.Ceiling(line.Hours / 24),
            _ => null,
        };
    }

    private decimal ElectronicsLimit(PolicyTerms policy, PlanLimits plan) =>
        book.AddOns
            .Where(a => policy.AddOns.Contains(a.AddOn))
            .Select(a => a.ElectronicsPerItemLimit)
            .FirstOrDefault(limit => limit is not null) ?? plan.PerItemLimit;

    private static decimal BenefitMaximum(PolicyTerms policy, PlanLimits plan, Benefit benefit) => benefit switch
    {
        Benefit.TripCancellation or Benefit.TripInterruption => Math.Min(plan.TripCancellationMax, policy.Trip.TripCost),
        Benefit.TripDelay => plan.TripDelayMax,
        Benefit.BaggageDelay => plan.BaggageDelayMax,
        Benefit.Baggage => plan.BaggageMax,
        Benefit.Passport => plan.PassportMax,
        Benefit.EmergencyMedical => plan.EmergencyMedicalMax,
        _ => throw new ArgumentOutOfRangeException(nameof(benefit)),
    };

    private static PayoutStep Step(string description, decimal amount) =>
        new(description, Math.Round(amount, 2, MidpointRounding.AwayFromZero));

    private static string Dollars(decimal amount) => amount.ToString("C2", UsCulture);
}
