using System;
using System.Collections.Generic;
using Mafi;
using Mafi.Core.Entities;
using Mafi.Core.Environment;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.Recipes;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Terrain;
using Mafi.Core.Terrain.Generation;
using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Runtime;

/// <summary>
/// Answers the questions the deposit panels ask (see <c>Ui/DepositPanels</c>): which wells
/// extract from a deposit, which injection pumps recharge it, and at what monthly rates.
///
/// A deposit is an <see cref="IVirtualTerrainResource"/>, compared by reference. A well finds
/// its deposit the way the game does in the <see cref="WellPump"/> constructor (IL, Mafi.Core
/// 0.8.8): the first resource returned by
/// <see cref="IVirtualResourceManager.RetrieveResourcesAt(Mafi.Core.Products.ProductProto, Tile2i)"/>
/// for <c>WellPumpProto.MinedProduct.Product</c> at <c>Transform.Position.Tile2i</c>. An
/// injection pump's deposits are the ones it recharges, from
/// <see cref="InjectionPump.FindAllRechargeableResources"/>.
///
/// Wells and pumps are tracked through the entity events, like
/// <see cref="GeologyRegenManager"/>, instead of querying every entity on each UI update. The
/// lists are read only by the UI's observers, which the game runs at its synchronization point
/// with the simulation (<c>Observe(...).DoOnSync</c> in Mafi.Unity), so they are never read
/// while the simulation changes them. Nothing here is saved.
///
/// Rates are the planned ones: every well and pump counts once it is built and while it is not
/// paused (<see cref="Counts"/>), whether or not
/// it is working at this moment (waiting for power, output space or input), so the balance does
/// not flicker. A well's rate is its recipe output of the mined product, times the recipe's
/// multiplier, at the recipe's duration (<see cref="MachineProto.RecipeBindings"/>, as
/// <c>RecipeWrapper</c> scales them in the IL), without boost or maintenance: the number the game
/// shows in the well's recipe (36 natural gas per 60 s for the natural gas well). An injection
/// pump on a full deposit counts too, though the game disables it until there is room again
/// (<see cref="InjectionPump"/>); <see cref="DepositBalance.Compute"/> then caps its recharge at
/// what the wells take out.
///
/// Groundwater is also refilled by rain, and so, by this mod, are the geothermal deposits
/// (<see cref="GeothermalRainRecharge"/>). The game adds, every day, the deposit's configured
/// capacity times 0.185 % times the day's rain intensity (<c>GroundWaterManager.onNewDay</c>,
/// public <see cref="GroundWaterManager.GetDailyReplenishQuantity"/>), and plans each year's
/// weather in advance, in 24 periods of 15 days (<c>WeatherManager</c>, public
/// <see cref="WeatherManager.GetSumOfRainyFortnights"/>). <see cref="RainPerMonth"/> is the
/// average month of this year's plan, so it changes on the first day of each year. A weather
/// forced by a cheat, and the small emergency refill of an empty deposit on dry days, are not
/// counted.
///
/// A well's deposit is looked up again rather than read from the well's private field, which
/// the constructor fills from the same lookup.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026). The
/// members were read from the IL of Mafi.Core 0.8.8.
/// </summary>
internal sealed class DepositSurvey : IDisposable {

    /// <summary>Ticks in one game month (<c>Mafi.Core.Simulation.Calendar.TICKS_PER_MONTH</c>).</summary>
    public const int TICKS_PER_MONTH = 600;

    /// <summary>The survey of the running game session, null between sessions.</summary>
    public static DepositSurvey? Current { get; private set; }

    private readonly IEntitiesManager m_entitiesManager;
    private readonly IVirtualResourceManager m_virtualResourceManager;
    private readonly WeatherManager? m_weatherManager;
    private readonly List<WellPump> m_wells = new();
    private readonly List<InjectionPump> m_pumps = new();

    public DepositSurvey(IEntitiesManager entitiesManager, IVirtualResourceManager virtualResourceManager, IWeatherManager weatherManager) {
        m_entitiesManager = entitiesManager;
        m_virtualResourceManager = virtualResourceManager;
        // GetSumOfRainyFortnights is on the game's WeatherManager only; another implementation
        // (none exists in 0.8.8) would leave rain out.
        m_weatherManager = weatherManager as WeatherManager;

        foreach (Machine machine in entitiesManager.GetAllEntitiesOfType<Machine>()) {
            track(machine);
        }
        entitiesManager.EntityAdded.AddNonSaveable(this, onEntityAdded);
        entitiesManager.EntityRemoved.AddNonSaveable(this, onEntityRemoved);
        Current = this;
    }

    public void Dispose() {
        m_entitiesManager.EntityAdded.RemoveNonSaveable(this, onEntityAdded);
        m_entitiesManager.EntityRemoved.RemoveNonSaveable(this, onEntityRemoved);
        if (Current == this) {
            Current = null;
        }
    }

    private void onEntityAdded(IEntity entity) => track(entity);

    private void onEntityRemoved(IEntity entity) {
        if (entity is WellPump well) {
            m_wells.Remove(well);
        }
        else if (entity is InjectionPump pump) {
            m_pumps.Remove(pump);
        }
    }

    private void track(IEntity entity) {
        if (entity is WellPump well) {
            m_wells.Add(well);
        }
        else if (entity is InjectionPump pump) {
            m_pumps.Add(pump);
        }
    }

    /// <summary>The deposit a well extracts from, or null if there is none under it.</summary>
    public IVirtualTerrainResource? DepositOf(WellPump well) {
        foreach (IVirtualTerrainResource resource in m_virtualResourceManager.RetrieveResourcesAt(
            well.Prototype.MinedProduct.Product, well.Transform.Position.Tile2i)) {
            return resource;
        }
        return null;
    }

    /// <summary>Every well extracting from <paramref name="deposit"/>.</summary>
    public List<WellPump> WellsOn(IVirtualTerrainResource deposit) {
        var wells = new List<WellPump>();
        foreach (WellPump well in m_wells) {
            if (ReferenceEquals(DepositOf(well), deposit)) {
                wells.Add(well);
            }
        }
        return wells;
    }

    /// <summary>Every injection pump that recharges <paramref name="deposit"/>.</summary>
    public List<InjectionPump> PumpsOn(IVirtualTerrainResource deposit) {
        var pumps = new List<InjectionPump>();
        foreach (InjectionPump pump in m_pumps) {
            foreach (IVirtualTerrainResource resource in pump.FindAllRechargeableResources()) {
                if (ReferenceEquals(resource, deposit)) {
                    pumps.Add(pump);
                    break;
                }
            }
        }
        return pumps;
    }

    /// <summary>
    /// Whether a well or pump enters the balance: built (not just placed, being built or being
    /// torn down) and not paused by the player. Unlike <c>IsEnabled</c>, it stays true for a pump
    /// the game disabled because its deposits are full.
    /// </summary>
    public static bool Counts(Machine machine) => machine.IsConstructed && !machine.IsPaused;

    /// <summary>The well's planned extraction per month; 0 until it counts (<see cref="Counts"/>).</summary>
    public static double ExtractionPerMonth(WellPump well) => Counts(well) ? NominalPerMonth(well) : 0;

    /// <summary>The planned extraction per month of all these wells.</summary>
    public static double ExtractionPerMonth(List<WellPump> wells) {
        double total = 0;
        foreach (WellPump well in wells) {
            total += ExtractionPerMonth(well);
        }
        return total;
    }

    /// <summary>The well's recipe output of its mined product per month, enabled or not.</summary>
    public static double NominalPerMonth(WellPump well) {
        Mafi.Core.Products.ProductProto mined = well.Prototype.MinedProduct.Product;
        foreach (MachineRecipeBinding binding in well.Prototype.RecipeBindings) {
            foreach (RecipeOutput output in binding.Recipe.AllOutputs) {
                if (output.Product == mined) {
                    return DepositBalance.PerMonth(output.Quantity.Value * binding.Multiplier, binding.Duration.Ticks, TICKS_PER_MONTH);
                }
            }
        }
        return 0;
    }

    /// <summary>
    /// The deposit's maximum recharge per month while at least one injection pump that counts
    /// (<see cref="Counts"/>) stands on it, else 0. The maximum is per deposit, however many pumps there are.
    /// </summary>
    public double RechargePerMonth(IVirtualTerrainResource deposit) {
        RechargeTier? tier = GeologyRegenManager.TierOf(deposit.Product.Id);
        if (!tier.HasValue) {
            return 0;
        }
        foreach (InjectionPump pump in PumpsOn(deposit)) {
            if (Counts(pump)) {
                return DepositBalance.RechargePerMonth(RechargeRates.ForTier(tier.Value), TICKS_PER_MONTH);
            }
        }
        return 0;
    }

    /// <summary>The maximum recharge per month of a deposit of this type, pumps or not.</summary>
    public static double MaxRechargePerMonth(IVirtualTerrainResource deposit) {
        RechargeTier? tier = GeologyRegenManager.TierOf(deposit.Product.Id);
        return tier.HasValue ? DepositBalance.RechargePerMonth(RechargeRates.ForTier(tier.Value), TICKS_PER_MONTH) : 0;
    }

    /// <summary>Whether rain refills this deposit: groundwater (the game) and the geothermal deposits (this mod).</summary>
    public static bool HasRain(IVirtualTerrainResource deposit)
        => deposit.Product.Id == Mafi.Core.IdsCore.Products.Groundwater || GeothermalRainRecharge.TierOf(deposit.Product.Id).HasValue;

    /// <summary>
    /// The rain refill of a deposit in an average month of this year's weather: the game's for
    /// groundwater, this mod's share for a geothermal deposit (<see cref="GeothermalRainRecharge"/>);
    /// 0 for other deposits.
    /// </summary>
    public double RainPerMonth(IVirtualTerrainResource deposit) {
        if (m_weatherManager == null) {
            return 0;
        }
        double sumOfFortnights = m_weatherManager.GetSumOfRainyFortnights().ToDouble();
        if (deposit.Product.Id == Mafi.Core.IdsCore.Products.Groundwater) {
            Quantity dailyAtFullRain = GroundWaterManager.GetDailyReplenishQuantity(deposit.ConfiguredCapacity, Percent.FromPercentVal(100));
            return DepositBalance.AverageRainPerMonth(dailyAtFullRain.Value, sumOfFortnights);
        }
        GeothermalTier? tier = GeothermalRainRecharge.TierOf(deposit.Product.Id);
        return tier.HasValue ? RainRecharge.AverageMonthlyUnits(deposit.ConfiguredCapacity.Value, sumOfFortnights, tier.Value) : 0;
    }

    /// <summary>The deposit's balance with <paramref name="wells"/> (from <see cref="WellsOn"/>), every pump recharging it, and rain.</summary>
    public DepositBalanceResult BalanceOf(IVirtualTerrainResource deposit, List<WellPump> wells)
        => DepositBalance.Compute(deposit.Quantity.Value, deposit.Capacity.Value, ExtractionPerMonth(wells),
            RechargePerMonth(deposit) + RainPerMonth(deposit));
}
