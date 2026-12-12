using System;

namespace GeologyReservoirEngineering.Logic;

/// <summary>
/// Which recharge pace a deposit follows. Each injection pump recharges a deposit at the rate of
/// that deposit's tier, whatever recipe the pump runs: recipes differ in what they consume, not
/// in how fast they recharge.
/// </summary>
public enum RechargeTier {
    /// <summary>The three geothermal enthalpy tiers: reinjection is fast and intentional.</summary>
    Geothermal,
    /// <summary>The vanilla Groundwater deposit: aquifers recharge slowly.</summary>
    Groundwater,
    /// <summary>Vanilla crude oil and this mod's Natural Gas: a modest, bounded improvement.</summary>
    OilAndGas,
}

/// <summary>
/// A recharge rate as an exact fraction: <see cref="UnitsPerWindow"/> units over
/// <see cref="TicksPerWindow"/> simulation ticks of continuous work. Kept as a fraction so the
/// long-run total is exact; the game's <c>Fix32</c>, used before 1.6.0, rounded 20/90 and
/// 6/120 to the nearest 1/1024 and drifted from the documented totals (1603 instead of 1600
/// groundwater units and 358 instead of 360 oil/gas units per game year).
/// </summary>
public readonly struct RechargeRate : IEquatable<RechargeRate> {

    public readonly int UnitsPerWindow;
    public readonly int TicksPerWindow;

    public RechargeRate(int unitsPerWindow, int ticksPerWindow) {
        if (unitsPerWindow <= 0) {
            throw new ArgumentOutOfRangeException(nameof(unitsPerWindow), unitsPerWindow, "must be positive");
        }
        if (ticksPerWindow <= 0) {
            throw new ArgumentOutOfRangeException(nameof(ticksPerWindow), ticksPerWindow, "must be positive");
        }
        UnitsPerWindow = unitsPerWindow;
        TicksPerWindow = ticksPerWindow;
    }

    /// <summary>Whole units restored by <paramref name="ticks"/> ticks of continuous work, rounded down.</summary>
    public long WholeUnitsPer(int ticks) => (long)UnitsPerWindow * ticks / TicksPerWindow;

    public bool Equals(RechargeRate other) => UnitsPerWindow == other.UnitsPerWindow && TicksPerWindow == other.TicksPerWindow;
    public override bool Equals(object? obj) => obj is RechargeRate other && Equals(other);
    public override int GetHashCode() => UnitsPerWindow * 397 ^ TicksPerWindow;
    public override string ToString() => $"{UnitsPerWindow}/{TicksPerWindow} ticks";
}

/// <summary>
/// The maximum recharge rate of one deposit for each tier. These are the values the mod has
/// used since 1.4 (60 units per 30 ticks, 20 per 90, 6 per 120). At the game's 600 ticks per
/// month (<c>Calendar.TICKS_PER_MONTH</c>) they are 1200, 133.3 and 30 units per month.
///
/// The limit is per deposit, not per pump: several pumps on the same deposit, or different
/// recipes, never add up beyond it (see <see cref="RechargeLedger{TKey}"/>).
/// </summary>
public static class RechargeRates {

    /// <summary>Reference window, in ticks, that the geothermal rate is expressed over.</summary>
    private const int BASE_WINDOW_TICKS = 30;

    /// <summary>The groundwater window is three base windows.</summary>
    private const int GROUNDWATER_WINDOW_MULTIPLIER = 3;

    /// <summary>The oil and gas window is four base windows.</summary>
    private const int OIL_AND_GAS_WINDOW_MULTIPLIER = 4;

    private const int GEOTHERMAL_UNITS_PER_WINDOW = 60;
    private const int GROUNDWATER_UNITS_PER_WINDOW = 20;
    private const int OIL_AND_GAS_UNITS_PER_WINDOW = 6;

    public static readonly RechargeRate Geothermal = new(GEOTHERMAL_UNITS_PER_WINDOW, BASE_WINDOW_TICKS);
    public static readonly RechargeRate Groundwater = new(GROUNDWATER_UNITS_PER_WINDOW, BASE_WINDOW_TICKS * GROUNDWATER_WINDOW_MULTIPLIER);
    public static readonly RechargeRate OilAndGas = new(OIL_AND_GAS_UNITS_PER_WINDOW, BASE_WINDOW_TICKS * OIL_AND_GAS_WINDOW_MULTIPLIER);

    public static RechargeRate ForTier(RechargeTier tier) => tier switch {
        RechargeTier.Geothermal => Geothermal,
        RechargeTier.Groundwater => Groundwater,
        RechargeTier.OilAndGas => OilAndGas,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, null),
    };
}
