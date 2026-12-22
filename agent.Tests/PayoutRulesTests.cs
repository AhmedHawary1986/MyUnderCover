using UnderCover.Evals;
using UnderCover.Evals.Payout;
using Xunit;

namespace UnderCover.Agent.Tests;

public class PayoutRulesTests
{
    private static readonly PayoutRules Rules = EvalData.LoadPayoutRules();

    [Fact]
    public void TakesOffTheAirlinesPaymentAndTheDeductible()
    {
        var result = WorkOut(
            Policy("economy"),
            Benefit.Baggage,
            paidByOthers: 100,
            Line("Hard-shell suitcase", 239.99m),
            Line("Three T-shirts", 74.97m, quantity: 3));

        Assert.Equal(
            [
                new("Hard-shell suitcase, limited to $150.00", 150),
                new("Three T-shirts", 74.97m),
                new("Less what others have paid or refunded", -100),
                new("Less the deductible", -100),
            ],
            result.Calculation);
        Assert.Equal((24.97m, false), (result.Payout, result.NeedsSignOff));
    }

    [Fact]
    public void WorksOutTheRomeBurglaryAsTheHandlerDid()
    {
        var rome = EvalData.LoadHarderClaims().Single(c => c.ClaimId == "CLM-1203");

        var result = WorkOut(
            rome.Policy,
            Benefit.Baggage,
            paidByOthers: 2250,
            Line("Laptop", 1899, LineKind.Electronics),
            Line("Tablet", 649, LineKind.Electronics),
            Line("Smartwatch", 399, LineKind.Electronics),
            Line("E-reader", 159.99m, LineKind.Electronics),
            Line("Headphones", 549),
            Line("Game console", 599.99m),
            Line("VR headset", 649),
            Line("Speaker", 189.95m),
            Line("Leather jacket", 389),
            Line("Two pairs of sneakers", 258, quantity: 2),
            Line("Sunglasses", 219),
            Line("Perfume", 96.5m),
            Line("Cash in the drawer", 90, LineKind.Cash),
            Line("Cash in the jacket", 60, LineKind.Cash));

        Assert.Equal(rome.Expected.Payout, result.Payout);
        Assert.True(result.NeedsSignOff);
    }

    [Theory]
    [InlineData(1, 1, 350)]
    [InlineData(2, 2, 700)]
    [InlineData(3, 1, 700)]
    public void LimitsHotelsByRoomAndNight(int travelers, int nights, decimal expected) =>
        Assert.Equal(expected, WorkOut(Policy("first", travelers), Benefit.TripDelay, 0, Line("Hotel", 5000, LineKind.Hotel, nights: nights)).Payout);

    [Theory]
    [InlineData(20, 70)]
    [InlineData(24, 70)]
    [InlineData(25, 140)]
    public void LimitsMealsWithoutReceiptsByTravelerAndDay(int hours, decimal expected) =>
        Assert.Equal(expected, WorkOut(Policy("first", 2), Benefit.TripDelay, 0, Line("Meals", 500, LineKind.MealsWithoutReceipts, hours: hours)).Payout);

    [Theory]
    [InlineData(Benefit.TripCancellation, 1200)]
    [InlineData(Benefit.TripInterruption, 1200)]
    [InlineData(Benefit.TripDelay, 300)]
    [InlineData(Benefit.BaggageDelay, 100)]
    [InlineData(Benefit.Baggage, 750)]
    [InlineData(Benefit.Passport, 150)]
    [InlineData(Benefit.EmergencyMedical, 25000)]
    public void PaysUpToTheMaximumAndNoMoreThanTheTripCost(Benefit benefit, decimal expected) =>
        Assert.Equal(expected, WorkOut(Policy("economy"), benefit, 0, Line("Costs", 90000, LineKind.Expense)).Payout);

    [Fact]
    public void PaysNothingWhenOthersHavePaidMore()
    {
        var result = WorkOut(Policy("economy"), Benefit.Baggage, 500, Line("Hat", 40));

        Assert.Equal(0, result.Payout);
        Assert.Equal(new PayoutStep("Nothing is left to pay", 460), result.Calculation[^1]);
    }

    [Fact]
    public void RefusesALineWithNoItems() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WorkOut(Policy("economy"), Benefit.Baggage, 0, Line("Hat", 40, quantity: 0)));

    private static PayoutResult WorkOut(PolicyTerms policy, Benefit benefit, decimal paidByOthers, params PayoutLine[] lines) =>
        Rules.WorkOut(policy, benefit, lines, paidByOthers);

    private static PolicyTerms Policy(string plan, int travelers = 1) =>
        new(plan, [], new TripTerms(1200), [.. Enumerable.Repeat("Traveler", travelers)]);

    private static PayoutLine Line(
        string description, decimal amount, LineKind kind = LineKind.Item, int quantity = 1, int nights = 0, decimal hours = 0) =>
        new(description, amount, quantity, kind, nights, hours);
}
