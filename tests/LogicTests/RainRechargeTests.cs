using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Tests;

/// <summary>Tests for <see cref="RainRecharge"/>: rain refilling the geothermal deposits.</summary>
internal static class RainRechargeTests {

    private const int FULL_RAIN = 100_000;  // Mafi.Percent raw value of 100 %
    private const int HALF_RAIN = 50_000;

    public static void Register(TestRunner runner) {
        runner.Add("rain share of each geothermal tier", tierShares);
        runner.Add("daily rain of a geothermal deposit", dailyRain);
        runner.Add("fractions of a unit carry over to the next day", fractionsCarryOver);
        runner.Add("deposits keep separate fractions", separateDeposits);
        runner.Add("no rain, no refill", noRain);
        runner.Add("large deposits do not overflow", largeDeposit);
        runner.Add("monthly average for the panels", monthlyAverage);
        runner.Add("invalid inputs are rejected", invalidInputs);
    }

    private static void tierShares() {
        Assert.Equal(10, RainRecharge.SharePercent(GeothermalTier.Low), "low enthalpy");
        Assert.Equal(5, RainRecharge.SharePercent(GeothermalTier.Medium), "medium enthalpy");
        Assert.Equal(1, RainRecharge.SharePercent(GeothermalTier.High), "high enthalpy");
    }

    private static void dailyRain() {
        // Groundwater of 100,000 gets 185 a day at full rain; low enthalpy gets 10 % of that.
        Assert.Equal(18.5, RainRecharge.DailyUnits(100_000, FULL_RAIN, GeothermalTier.Low), "low, full rain");
        Assert.Equal(4.625, RainRecharge.DailyUnits(100_000, HALF_RAIN, GeothermalTier.Medium), "medium, half rain");
        Assert.Equal(1.85, RainRecharge.DailyUnits(100_000, FULL_RAIN, GeothermalTier.High), "high, full rain");
    }

    private static void fractionsCarryOver() {
        var ledger = new RainLedger<string>();
        long day = RainRecharge.DailyNumerator(100_000, FULL_RAIN, GeothermalTier.High);  // 1.85 a day
        Assert.Equal(1, ledger.Credit("deposit", day), "day 1: 1.85");
        Assert.Equal(2, ledger.Credit("deposit", day), "day 2: 3.70 in all");
        Assert.Equal(2, ledger.Credit("deposit", day), "day 3: 5.55 in all");
        int total = 5;
        for (int i = 4; i <= 100; i++) {
            total += ledger.Credit("deposit", day);
        }
        Assert.Equal(185, total, "100 days of 1.85");
    }

    private static void separateDeposits() {
        var ledger = new RainLedger<string>();
        long half = RainRecharge.DENOMINATOR / 2;
        Assert.Equal(0, ledger.Credit("a", half), "a: 0.5");
        Assert.Equal(0, ledger.Credit("b", half), "b: 0.5, not a's half");
        Assert.Equal(1, ledger.Credit("a", half), "a: 1.0");
    }

    private static void noRain() {
        Assert.Equal(0L, RainRecharge.DailyNumerator(100_000, 0, GeothermalTier.Low), "dry day");
        Assert.Equal(0, new RainLedger<string>().Credit("deposit", 0), "nothing to credit");
    }

    private static void largeDeposit() {
        Assert.Equal(18_500.0, RainRecharge.DailyUnits(100_000_000, FULL_RAIN, GeothermalTier.Low), "100 million capacity");
    }

    private static void monthlyAverage() {
        // A year whose fortnights add up to 600 % of rain: 15 days x 6 x 18.5 / 12 months.
        Assert.Equal(138.75, RainRecharge.AverageMonthlyUnits(100_000, 6.0, GeothermalTier.Low), "low enthalpy");
    }

    private static void invalidInputs() {
        Assert.Throws<System.ArgumentOutOfRangeException>(() => RainRecharge.DailyNumerator(-1, FULL_RAIN, GeothermalTier.Low), "negative capacity");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => RainRecharge.DailyNumerator(1, -1, GeothermalTier.Low), "negative rain");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new RainLedger<string>().Credit("deposit", -1), "negative credit");
    }
}
