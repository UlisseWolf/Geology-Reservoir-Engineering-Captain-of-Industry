using System;

namespace GeologyReservoirEngineering.Logic;

/// <summary>
/// The monthly balance of one deposit, as shown in the deposit panels of the injection pumps and
/// the natural gas well: how much its wells take out, how much the injection pumps put back, and
/// when it runs out at that pace.
///
/// All rates are per game month. Extraction is nominal: the well's recipe output at its recipe
/// duration, without boost, maintenance or power shortages. Recharge is the deposit's maximum,
/// reached by one injection pump that works continuously (see <see cref="RechargeRates"/>).
/// </summary>
public static class DepositBalance {

    /// <summary>Below this many months the depletion estimate is shown in months, else in years.</summary>
    public const int MONTHS_SHOWN_BELOW = 24;

    private const int MONTHS_PER_YEAR = 12;

    /// <summary>
    /// Days in one weather period: the game plans each year's weather in 24 periods of 15 days
    /// (<c>WeatherManager.onNewDay</c>, IL of Mafi.Core 0.8.8: day of year minus one, divided by 15).
    /// </summary>
    public const int DAYS_PER_FORTNIGHT = 15;

    /// <summary>Units per month of a recipe that makes <paramref name="quantity"/> every <paramref name="durationTicks"/>.</summary>
    public static double PerMonth(int quantity, int durationTicks, int ticksPerMonth) {
        if (durationTicks <= 0) {
            throw new ArgumentOutOfRangeException(nameof(durationTicks), durationTicks, "must be positive");
        }
        return (double)quantity * ticksPerMonth / durationTicks;
    }

    /// <summary>The deposit's maximum recharge per month.</summary>
    public static double RechargePerMonth(RechargeRate rate, int ticksPerMonth)
        => (double)rate.UnitsPerWindow * ticksPerMonth / rate.TicksPerWindow;

    /// <summary>
    /// The rain that refills a groundwater deposit in an average month of this year.
    /// <paramref name="dailyAtFullRain"/> is what one day of 100 % rain adds to the deposit, and
    /// <paramref name="sumOfFortnightIntensities"/> the rain intensity of each of the year's weather
    /// periods added up, as a fraction (1.0 for one fully rainy period). Each period lasts
    /// <see cref="DAYS_PER_FORTNIGHT"/> days, and the game adds the day's share every day.
    /// </summary>
    public static double AverageRainPerMonth(double dailyAtFullRain, double sumOfFortnightIntensities) {
        if (sumOfFortnightIntensities < 0) {
            throw new ArgumentOutOfRangeException(nameof(sumOfFortnightIntensities), sumOfFortnightIntensities, "must not be negative");
        }
        return dailyAtFullRain * sumOfFortnightIntensities * DAYS_PER_FORTNIGHT / MONTHS_PER_YEAR;
    }

    /// <summary>
    /// The balance of a deposit holding <paramref name="reserve"/> of <paramref name="capacity"/>.
    /// A full deposit cannot take more than its wells remove, so its recharge is capped there.
    /// </summary>
    public static DepositBalanceResult Compute(long reserve, long capacity, double extractionPerMonth, double rechargePerMonth) {
        if (reserve < 0) {
            throw new ArgumentOutOfRangeException(nameof(reserve), reserve, "must not be negative");
        }
        if (extractionPerMonth < 0) {
            throw new ArgumentOutOfRangeException(nameof(extractionPerMonth), extractionPerMonth, "must not be negative");
        }
        if (rechargePerMonth < 0) {
            throw new ArgumentOutOfRangeException(nameof(rechargePerMonth), rechargePerMonth, "must not be negative");
        }

        bool isFull = reserve >= capacity;
        double effectiveRecharge = isFull ? Math.Min(rechargePerMonth, extractionPerMonth) : rechargePerMonth;
        double net = effectiveRecharge - extractionPerMonth;
        double? monthsToDepletion = net < 0 ? reserve / -net : (double?)null;
        return new DepositBalanceResult(effectiveRecharge, net, monthsToDepletion);
    }

    /// <summary>
    /// A depletion estimate rounded down for display: whole months below
    /// <see cref="MONTHS_SHOWN_BELOW"/> (at least one, since "0 months" reads as already empty),
    /// whole years from there on.
    /// </summary>
    public static (int Value, bool IsYears) MonthsOrYears(double months) {
        if (months < MONTHS_SHOWN_BELOW) {
            return (Math.Max(1, (int)months), false);
        }
        return ((int)(months / MONTHS_PER_YEAR), true);
    }
}

/// <summary>The result of <see cref="DepositBalance.Compute"/>, per game month.</summary>
public readonly struct DepositBalanceResult {

    /// <summary>Recharge after the cap of a full deposit.</summary>
    public readonly double EffectiveRechargePerMonth;

    /// <summary>Recharge minus extraction: negative while the deposit shrinks.</summary>
    public readonly double NetPerMonth;

    /// <summary>Months until the deposit is empty at this pace; null if it is not shrinking.</summary>
    public readonly double? MonthsToDepletion;

    public DepositBalanceResult(double effectiveRechargePerMonth, double netPerMonth, double? monthsToDepletion) {
        EffectiveRechargePerMonth = effectiveRechargePerMonth;
        NetPerMonth = netPerMonth;
        MonthsToDepletion = monthsToDepletion;
    }
}
