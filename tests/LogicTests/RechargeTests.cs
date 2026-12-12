using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Tests;

/// <summary>
/// Tests for the game-independent recharge logic in <c>Source/Logic</c>. They run without
/// Captain of Industry: see <c>tests/LogicTests/README.md</c>.
/// </summary>
internal static class RechargeTests {

    private const int TICKS_PER_MONTH = 600;  // Mafi.Core.Simulation.Calendar.TICKS_PER_MONTH
    private const int TICKS_PER_YEAR = 7200;  // Mafi.Core.Simulation.Calendar.TICKS_PER_YEAR

    public static void Register(TestRunner runner) {
        runner.Add("rates match the documented per-month values", ratesMatchDocumentedValues);
        runner.Add("one continuous pump reaches the exact yearly maximum", continuousPumpReachesYearlyMaximum);
        runner.Add("a deposit is credited once per tick however many pumps work on it", depositCreditedOncePerTick);
        runner.Add("oil and gas at the same position are credited independently", sharedPositionDifferentResources);
        runner.Add("fractional progress is kept per deposit between ticks", fractionalProgressPerDeposit);
        runner.Add("a pump working a third of the time earns a third of the rate", partialWorkEarnsPartialRate);
        runner.Add("credit is refused before the first tick", creditBeforeFirstTickIsRefused);
        runner.Add("pump status: no compatible deposit", statusNoDeposit);
        runner.Add("pump status: every compatible deposit full", statusAllFull);
        runner.Add("pump status: at least one deposit has room", statusHasRoom);
        runner.Add("pump status rejects impossible counts", statusRejectsImpossibleCounts);
        runner.Add("rate of each tier", rateOfEachTier);
    }

    private static void ratesMatchDocumentedValues() {
        Assert.Equal(1200, RechargeRates.Geothermal.WholeUnitsPer(TICKS_PER_MONTH), "geothermal per month");
        Assert.Equal(133, RechargeRates.Groundwater.WholeUnitsPer(TICKS_PER_MONTH), "groundwater per month (133.3)");
        Assert.Equal(30, RechargeRates.OilAndGas.WholeUnitsPer(TICKS_PER_MONTH), "oil and gas per month");
    }

    private static void continuousPumpReachesYearlyMaximum() {
        foreach ((RechargeRate rate, long expected) in new[] {
            (RechargeRates.Geothermal, 14400L), (RechargeRates.Groundwater, 1600L), (RechargeRates.OilAndGas, 360L) }) {
            var ledger = new RechargeLedger<string>();
            long total = 0;
            for (int tick = 0; tick < TICKS_PER_YEAR; tick++) {
                ledger.BeginTick();
                total += ledger.Credit("deposit", rate);
            }
            Assert.Equal(expected, total, $"yearly total for {rate}");
        }
    }

    private static void depositCreditedOncePerTick() {
        var ledger = new RechargeLedger<string>();
        long total = 0;
        for (int tick = 0; tick < TICKS_PER_MONTH; tick++) {
            ledger.BeginTick();
            for (int pump = 0; pump < 5; pump++) {
                total += ledger.Credit("oil field", RechargeRates.OilAndGas);
            }
        }
        Assert.Equal(30L, total, "five pumps on one deposit still give 30 per month");
    }

    private static void sharedPositionDifferentResources() {
        // The feedback case: crude oil and its associated Natural Gas deposit share the same
        // position. Both pumps work every tick; each deposit must get its full rate.
        var ledger = new RechargeLedger<(int x, int y, int z, string resource)>();
        long oil = 0, gas = 0;
        for (int tick = 0; tick < TICKS_PER_MONTH; tick++) {
            ledger.BeginTick();
            oil += ledger.Credit((10, 20, 3, "VirtualCrudeOil"), RechargeRates.OilAndGas);
            gas += ledger.Credit((10, 20, 3, "NaturalGasDeposit"), RechargeRates.OilAndGas);
        }
        Assert.Equal(30L, oil, "crude oil per month");
        Assert.Equal(30L, gas, "natural gas per month");
    }

    private static void fractionalProgressPerDeposit() {
        var ledger = new RechargeLedger<string>();
        // 1/20 per tick: the first whole unit arrives on tick 20, not before.
        for (int tick = 1; tick <= 19; tick++) {
            ledger.BeginTick();
            Assert.Equal(0, ledger.Credit("a", RechargeRates.OilAndGas), $"tick {tick} of a");
            if (tick % 2 == 0) {
                ledger.Credit("b", RechargeRates.OilAndGas);
            }
        }
        ledger.BeginTick();
        Assert.Equal(1, ledger.Credit("a", RechargeRates.OilAndGas), "tick 20 of a");
        Assert.Equal(0, ledger.Credit("b", RechargeRates.OilAndGas), "b only has 10 ticks of progress");
    }

    private static void partialWorkEarnsPartialRate() {
        var ledger = new RechargeLedger<string>();
        long total = 0;
        for (int tick = 0; tick < 3 * TICKS_PER_MONTH; tick++) {
            ledger.BeginTick();
            if (tick % 3 == 0) {
                total += ledger.Credit("well", RechargeRates.Geothermal);
            }
        }
        Assert.Equal(1200L, total, "a third of three months at 1200 per month");
    }

    private static void creditBeforeFirstTickIsRefused() {
        var ledger = new RechargeLedger<string>();
        Assert.Throws<System.InvalidOperationException>(() => ledger.Credit("x", RechargeRates.Geothermal), "Credit before BeginTick");
    }

    private static void statusNoDeposit() {
        Assert.Equal(InjectionPumpStatus.NoCompatibleDeposit, InjectionPumpStatusLogic.Evaluate(compatibleDeposits: 0, depositsWithRoom: 0), "no deposit");
    }

    private static void statusAllFull() {
        Assert.Equal(InjectionPumpStatus.AllDepositsFull, InjectionPumpStatusLogic.Evaluate(compatibleDeposits: 2, depositsWithRoom: 0), "two deposits, both full");
    }

    private static void statusHasRoom() {
        Assert.Equal(InjectionPumpStatus.CanRecharge, InjectionPumpStatusLogic.Evaluate(compatibleDeposits: 2, depositsWithRoom: 1), "one of two has room");
        Assert.Equal(InjectionPumpStatus.CanRecharge, InjectionPumpStatusLogic.Evaluate(compatibleDeposits: 1, depositsWithRoom: 1), "single deposit with room");
    }

    private static void statusRejectsImpossibleCounts() {
        Assert.Throws<System.ArgumentOutOfRangeException>(() => InjectionPumpStatusLogic.Evaluate(1, 2), "more with room than found");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => InjectionPumpStatusLogic.Evaluate(-1, 0), "negative count");
    }

    private static void rateOfEachTier() {
        Assert.Equal(RechargeRates.OilAndGas, RechargeRates.ForTier(RechargeTier.OilAndGas), "oil and gas tier");
        Assert.Equal(RechargeRates.Groundwater, RechargeRates.ForTier(RechargeTier.Groundwater), "groundwater tier");
        Assert.Equal(RechargeRates.Geothermal, RechargeRates.ForTier(RechargeTier.Geothermal), "geothermal tier");
    }
}
