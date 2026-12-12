using System;
using System.Collections.Generic;
using Mafi;
using Mafi.Core.Entities;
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
/// A well's extraction rate is nominal: its recipe output of the mined product at the recipe's
/// duration, from <see cref="MachineProto.RecipeBindings"/>, without boost, maintenance or power
/// shortages, and only while the well is enabled. The game shows the same number in the
/// well's recipe (36 natural gas per 60 s for the natural gas well).
///
/// Confidence: probable. The members were read from the IL of Mafi.Core 0.8.8; not yet tested
/// in game.
/// </summary>
internal sealed class DepositSurvey : IDisposable {

    /// <summary>Ticks in one game month (<c>Mafi.Core.Simulation.Calendar.TICKS_PER_MONTH</c>).</summary>
    public const int TICKS_PER_MONTH = 600;

    /// <summary>The survey of the running game session, null between sessions.</summary>
    public static DepositSurvey? Current { get; private set; }

    private readonly IEntitiesManager m_entitiesManager;
    private readonly IVirtualResourceManager m_virtualResourceManager;
    private readonly List<WellPump> m_wells = new();
    private readonly List<InjectionPump> m_pumps = new();

    public DepositSurvey(IEntitiesManager entitiesManager, IVirtualResourceManager virtualResourceManager) {
        m_entitiesManager = entitiesManager;
        m_virtualResourceManager = virtualResourceManager;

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

    /// <summary>The well's nominal extraction per month; 0 while it is disabled (paused, unpowered, broken).</summary>
    public static double ExtractionPerMonth(WellPump well) {
        if (!well.IsEnabled) {
            return 0;
        }
        return NominalPerMonth(well);
    }

    /// <summary>The well's recipe output of its mined product per month, enabled or not.</summary>
    public static double NominalPerMonth(WellPump well) {
        Mafi.Core.Products.ProductProto mined = well.Prototype.MinedProduct.Product;
        foreach (MachineRecipeBinding binding in well.Prototype.RecipeBindings) {
            foreach (RecipeOutput output in binding.Recipe.AllOutputs) {
                if (output.Product == mined) {
                    return DepositBalance.PerMonth(output.Quantity.Value, binding.Duration.Ticks, TICKS_PER_MONTH);
                }
            }
        }
        return 0;
    }

    /// <summary>
    /// The deposit's maximum recharge per month while at least one enabled injection pump
    /// recharges it, else 0. The maximum is per deposit, however many pumps there are.
    /// </summary>
    public double RechargePerMonth(IVirtualTerrainResource deposit) {
        RechargeTier? tier = GeologyRegenManager.TierOf(deposit.Product.Id);
        if (!tier.HasValue) {
            return 0;
        }
        foreach (InjectionPump pump in PumpsOn(deposit)) {
            if (pump.IsEnabled) {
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

    /// <summary>The deposit's balance with every well on it and every pump recharging it.</summary>
    public DepositBalanceResult BalanceOf(IVirtualTerrainResource deposit) {
        double extraction = 0;
        foreach (WellPump well in WellsOn(deposit)) {
            extraction += ExtractionPerMonth(well);
        }
        return DepositBalance.Compute(deposit.Quantity.Value, deposit.Capacity.Value, extraction, RechargePerMonth(deposit));
    }
}
