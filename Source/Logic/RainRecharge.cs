using System;
using System.Collections.Generic;

namespace GeologyReservoirEngineering.Logic;

/// <summary>The three geothermal deposit types, from the hottest and deepest to the shallowest.</summary>
public enum GeothermalTier {
    High,
    Medium,
    Low,
}

/// <summary>
/// Rain refilling the geothermal deposits, as a share of what the game gives groundwater.
///
/// The game refills every groundwater deposit once a day by its configured capacity times
/// 0.185 % times the day's rain intensity (<c>GroundWaterManager.onNewDay</c> and
/// <c>CAPACITY_REPLENISH_PER_DAY</c>, IL of Mafi.Core 0.8.8). Geothermal reservoirs get a share
/// of that, by depth: rain water seeps down to a shallow, low-enthalpy reservoir far more than
/// to a deep, hot one, and a share well below groundwater's keeps the injection pumps the main
/// way to sustain a geothermal field (balance decision, README "Design notes").
///
/// Amounts are kept exactly, in units of 1 / <see cref="DENOMINATOR"/>, and
/// <see cref="RainLedger{TKey}"/> carries each deposit's fraction of a unit to the next day.
/// </summary>
public static class RainRecharge {

    /// <summary>Groundwater's daily refill at full rain, per 100,000 of capacity: 0.185 % (IL, see above).</summary>
    public const long GROUNDWATER_REFILL_PER_100000 = 185;

    /// <summary>The raw value of 100 % rain intensity (<c>Mafi.Percent.RawValue</c>; <c>ToDouble</c> divides by it).</summary>
    public const long FULL_RAIN_RAW = 100_000;

    private const long PERCENT = 100;

    /// <summary>One unit of product: capacity × refill × rain × share, divided by these three scales.</summary>
    public const long DENOMINATOR = 100_000 * FULL_RAIN_RAW * PERCENT;

    /// <summary>The share of groundwater's rain refill each tier gets, in percent (balance decision).</summary>
    public static int SharePercent(GeothermalTier tier) {
        switch (tier) {
            case GeothermalTier.Low: return 10;
            case GeothermalTier.Medium: return 5;
            case GeothermalTier.High: return 1;
            default: throw new ArgumentOutOfRangeException(nameof(tier), tier, null);
        }
    }

    /// <summary>One day of rain on a deposit, in units of 1 / <see cref="DENOMINATOR"/>.</summary>
    public static long DailyNumerator(long configuredCapacity, int rainIntensityRaw, GeothermalTier tier) {
        if (configuredCapacity < 0) {
            throw new ArgumentOutOfRangeException(nameof(configuredCapacity), configuredCapacity, "must not be negative");
        }
        if (rainIntensityRaw < 0) {
            throw new ArgumentOutOfRangeException(nameof(rainIntensityRaw), rainIntensityRaw, "must not be negative");
        }
        return configuredCapacity * GROUNDWATER_REFILL_PER_100000 * rainIntensityRaw * SharePercent(tier);
    }

    /// <summary>One day of rain on a deposit, in units of product.</summary>
    public static double DailyUnits(long configuredCapacity, int rainIntensityRaw, GeothermalTier tier)
        => (double)DailyNumerator(configuredCapacity, rainIntensityRaw, tier) / DENOMINATOR;

    /// <summary>
    /// The rain on a deposit in an average month of a year whose weather periods add up to
    /// <paramref name="sumOfFortnightIntensities"/> (1.0 for one fully rainy period).
    /// </summary>
    public static double AverageMonthlyUnits(long configuredCapacity, double sumOfFortnightIntensities, GeothermalTier tier)
        => DepositBalance.AverageRainPerMonth(DailyUnits(configuredCapacity, (int)FULL_RAIN_RAW, tier), sumOfFortnightIntensities);
}

/// <summary>
/// Each deposit's rain not yet credited, below one unit, so that small daily amounts add up
/// instead of being rounded away. Not saved: a reload loses at most one unit per deposit.
/// </summary>
public sealed class RainLedger<TKey> where TKey : notnull {

    private readonly Dictionary<TKey, long> m_pending = new();

    /// <summary>Adds one day of rain (from <see cref="RainRecharge.DailyNumerator"/>) and returns the whole units now due.</summary>
    public int Credit(TKey key, long numerator) {
        if (numerator < 0) {
            throw new ArgumentOutOfRangeException(nameof(numerator), numerator, "must not be negative");
        }
        m_pending.TryGetValue(key, out long pending);
        pending += numerator;
        long whole = pending / RainRecharge.DENOMINATOR;
        m_pending[key] = pending - whole * RainRecharge.DENOMINATOR;
        return (int)whole;
    }

    /// <summary>Forgets a deposit that no longer exists.</summary>
    public void Forget(TKey key) => m_pending.Remove(key);
}
