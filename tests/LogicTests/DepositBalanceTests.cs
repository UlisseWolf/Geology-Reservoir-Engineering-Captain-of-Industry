using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Tests;

/// <summary>
/// Tests for <see cref="DepositBalance"/>, the numbers shown in the deposit panels of the
/// injection pumps and the natural gas well.
/// </summary>
internal static class DepositBalanceTests {

    private const int TICKS_PER_MONTH = 600;  // Mafi.Core.Simulation.Calendar.TICKS_PER_MONTH
    private const int TEN_SECONDS = 100;      // 10 s at 10 ticks per second

    public static void Register(TestRunner runner) {
        runner.Add("well output per month from its recipe", wellOutputPerMonth);
        runner.Add("recharge per month of each tier", rechargePerMonthOfEachTier);
        runner.Add("net balance adds recharge and subtracts extraction", netBalance);
        runner.Add("a full deposit is recharged only as fast as it is emptied", fullDepositRechargeCapped);
        runner.Add("months to depletion when the balance is negative", monthsToDepletion);
        runner.Add("no depletion when the balance is zero or positive", noDepletion);
        runner.Add("an empty deposit is already depleted", emptyDeposit);
        runner.Add("depletion shown in months below two years, else in years", depletionUnits);
        runner.Add("average rain refill per month over the year's fortnights", averageRain);
        runner.Add("no rain, no refill", noRain);
        runner.Add("invalid inputs are rejected", invalidInputs);
    }

    private static void wellOutputPerMonth() {
        // Vanilla groundwater pump: 8 water every 10 s. Natural gas well: 6 every 10 s.
        Assert.Equal(48.0, DepositBalance.PerMonth(8, TEN_SECONDS, TICKS_PER_MONTH), "groundwater pump");
        Assert.Equal(36.0, DepositBalance.PerMonth(6, TEN_SECONDS, TICKS_PER_MONTH), "natural gas well");
    }

    private static void rechargePerMonthOfEachTier() {
        Assert.Equal(1200.0, DepositBalance.RechargePerMonth(RechargeRates.Geothermal, TICKS_PER_MONTH), "geothermal");
        Assert.Equal(30.0, DepositBalance.RechargePerMonth(RechargeRates.OilAndGas, TICKS_PER_MONTH), "oil and gas");
        double groundwater = DepositBalance.RechargePerMonth(RechargeRates.Groundwater, TICKS_PER_MONTH);
        Assert.Equal(true, groundwater > 133.33 && groundwater < 133.34, "groundwater is 133.3");
    }

    private static void netBalance() {
        DepositBalanceResult result = DepositBalance.Compute(reserve: 137_672, capacity: 140_000,
            extractionPerMonth: 36, rechargePerMonth: 30);
        Assert.Equal(-6.0, result.NetPerMonth, "36 out, 30 in");
        Assert.Equal(30.0, result.EffectiveRechargePerMonth, "recharge not capped while there is room");
    }

    private static void fullDepositRechargeCapped() {
        DepositBalanceResult idle = DepositBalance.Compute(reserve: 900_000, capacity: 900_000,
            extractionPerMonth: 0, rechargePerMonth: 133.3);
        Assert.Equal(0.0, idle.NetPerMonth, "full and untouched");
        Assert.Equal(0.0, idle.EffectiveRechargePerMonth, "nothing to recharge");

        DepositBalanceResult used = DepositBalance.Compute(reserve: 900_000, capacity: 900_000,
            extractionPerMonth: 48, rechargePerMonth: 133.3);
        Assert.Equal(0.0, used.NetPerMonth, "full: refilled as fast as emptied");
        Assert.Equal(48.0, used.EffectiveRechargePerMonth, "recharge limited to extraction");
    }

    private static void monthsToDepletion() {
        DepositBalanceResult result = DepositBalance.Compute(reserve: 137_672, capacity: 140_000,
            extractionPerMonth: 36, rechargePerMonth: 30);
        Assert.Equal(true, result.MonthsToDepletion.HasValue, "depleting");
        Assert.Equal(22_945, (int)result.MonthsToDepletion!.Value, "137672 / 6");
    }

    private static void noDepletion() {
        Assert.Equal(false, DepositBalance.Compute(1000, 2000, 30, 30).MonthsToDepletion.HasValue, "balanced");
        Assert.Equal(false, DepositBalance.Compute(1000, 2000, 0, 30).MonthsToDepletion.HasValue, "growing");
        Assert.Equal(false, DepositBalance.Compute(1000, 2000, 0, 0).MonthsToDepletion.HasValue, "untouched");
    }

    private static void emptyDeposit() {
        DepositBalanceResult result = DepositBalance.Compute(0, 2000, 36, 0);
        Assert.Equal(0.0, result.MonthsToDepletion!.Value, "nothing left");
    }

    private static void depletionUnits() {
        Assert.Equal((5, false), DepositBalance.MonthsOrYears(5.4), "5 months");
        Assert.Equal((23, false), DepositBalance.MonthsOrYears(23.4), "below two years");
        Assert.Equal((2, true), DepositBalance.MonthsOrYears(24), "two years");
        Assert.Equal((1912, true), DepositBalance.MonthsOrYears(22_945.3), "22945 months");
        Assert.Equal((1, false), DepositBalance.MonthsOrYears(0.2), "less than a month shows one");
    }

    private static void averageRain() {
        // A 900,000 groundwater deposit gets 0.185 % of its capacity a day at full rain: 1665.
        // A year whose 24 fortnights add up to 600 % of rain (six fully rainy fortnights) gives
        // 1665 x 15 days x 6 = 149,850 a year, 12,487.5 a month.
        Assert.Equal(12_487.5, DepositBalance.AverageRainPerMonth(1665, 6.0), "six rainy fortnights");
        Assert.Equal(1040.625, DepositBalance.AverageRainPerMonth(1665, 0.5), "one fortnight at half rain");
    }

    private static void noRain() {
        Assert.Equal(0.0, DepositBalance.AverageRainPerMonth(1665, 0), "dry year");
    }

    private static void invalidInputs() {
        Assert.Throws<System.ArgumentOutOfRangeException>(() => DepositBalance.PerMonth(6, 0, TICKS_PER_MONTH), "zero duration");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => DepositBalance.Compute(-1, 10, 0, 0), "negative reserve");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => DepositBalance.Compute(1, 10, -1, 0), "negative extraction");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => DepositBalance.Compute(1, 10, 0, -1), "negative recharge");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => DepositBalance.AverageRainPerMonth(1665, -1), "negative rain");
    }
}
