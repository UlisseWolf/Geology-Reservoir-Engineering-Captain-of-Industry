using System.Collections.Generic;

namespace GeologyReservoirEngineering.Logic;

/// <summary>
/// Decides where associated Natural Gas deposits go: one at the position of every crude oil
/// deposit that has none yet, holding 40% of that oil deposit's configured capacity. Real oil
/// fields usually hold associated gas; 40% is a balance choice with no recorded reason (see docs/natural-gas.md), not a
/// physical ratio.
///
/// The same rule is applied in three places (built-in maps, generated maps and the retrofit of
/// existing saves, see <c>NaturalGasMapPatch</c>), so it lives here once. It is idempotent:
/// running it again on a map that already has its gas plans nothing, which protects against a
/// patched method running twice for the same map.
/// </summary>
public static class AssociatedGasPlanner {

    /// <summary>Share of the oil deposit's configured capacity given to its gas deposit.</summary>
    public const float GAS_CAPACITY_FRACTION = 0.4f;

    /// <summary>A deposit on the map, reduced to what the rule needs.</summary>
    public readonly struct Deposit<TPosition> {
        public readonly TPosition Position;
        public readonly bool IsCrudeOil;
        public readonly bool IsNaturalGas;
        public readonly int ConfiguredCapacity;

        public Deposit(TPosition position, bool isCrudeOil, bool isNaturalGas, int configuredCapacity) {
            Position = position;
            IsCrudeOil = isCrudeOil;
            IsNaturalGas = isNaturalGas;
            ConfiguredCapacity = configuredCapacity;
        }
    }

    /// <summary>A gas deposit to add.</summary>
    public readonly struct PlannedGas<TPosition> {
        public readonly TPosition Position;
        public readonly int GasCapacity;
        /// <summary>Index, in the input, of the oil deposit this gas belongs to.</summary>
        public readonly int OilDepositIndex;

        public PlannedGas(TPosition position, int gasCapacity, int oilDepositIndex) {
            Position = position;
            GasCapacity = gasCapacity;
            OilDepositIndex = oilDepositIndex;
        }
    }

    /// <summary>
    /// The gas deposits to add, in the order of the oil deposits they belong to. When several
    /// oil deposits share a position, the first one sets the gas capacity.
    /// </summary>
    public static List<PlannedGas<TPosition>> Plan<TPosition>(IReadOnlyList<Deposit<TPosition>> deposits) {
        var occupied = new HashSet<TPosition>();
        foreach (Deposit<TPosition> deposit in deposits) {
            if (deposit.IsNaturalGas) {
                occupied.Add(deposit.Position);
            }
        }

        var plan = new List<PlannedGas<TPosition>>();
        for (int i = 0; i < deposits.Count; i++) {
            Deposit<TPosition> oil = deposits[i];
            if (!oil.IsCrudeOil || !occupied.Add(oil.Position)) {
                continue;
            }
            plan.Add(new PlannedGas<TPosition>(oil.Position, GasCapacityFor(oil.ConfiguredCapacity), i));
        }
        return plan;
    }

    /// <summary>
    /// Gas capacity for an oil deposit, rounded down. Computed in <c>float</c>, exactly as in 1.5.x
    /// and earlier, so existing maps get the same quantities.
    /// </summary>
    public static int GasCapacityFor(int oilConfiguredCapacity) => (int)(oilConfiguredCapacity * GAS_CAPACITY_FRACTION);
}
