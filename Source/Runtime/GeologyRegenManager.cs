using System;
using System.Collections.Generic;
using Mafi;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core.Entities;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Prototypes;
using Mafi.Core.Simulation;
using Mafi.Core.Terrain;
using Mafi.Core.Terrain.Generation;
using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Runtime;

/// <summary>
/// Recharges deposits that this mod's injection pumps are connected to.
///
/// Three pumps are involved - water (geothermal/groundwater), oil (crude oil), and natural gas
/// - each entity-level restricted to its own fixed set of deposit types via
/// <c>InjectionPumpProto.AllowedResourceIds</c> (see <c>MachinesData.cs</c>). Because each pump
/// can only ever recognize the deposit type(s) it was registered for, no runtime recipe
/// restriction is needed here: whichever recipe(s) research has unlocked on a given pump are
/// simply usable, since building that pump anywhere its recipe wouldn't apply just means it
/// recharges nothing.
///
/// This manager must check <c>AllowedResourceIds</c> itself, explicitly, for each machine before
/// recharging anything at its tile - it is not enforced automatically just because
/// <c>InjectionPump</c> (the entity class) already restricts its own reserve-panel display to
/// the same set. Without this check, a pump could recharge a deposit type it isn't restricted
/// to whenever a different, allowed deposit happens to share the same tile - for example, a
/// natural gas injection pump built on a co-located crude oil + Natural Gas site (see
/// <c>NaturalGasMapPatch</c>) recharging the crude oil deposit there too, despite being
/// restricted to Natural Gas everywhere else. The explicit <c>allowedIds.Contains(...)</c>
/// check below, applied per machine before its resources are considered for recharge, is what
/// prevents this.
///
/// Recharge is accumulated every simulation tick, not sampled at infrequent periodic checks.
/// <see cref="Machine.WorkedThisTick"/> reflects only the current tick, not "worked at some
/// point recently" - a pump that is genuinely productive most of the time, but happens to be
/// momentarily blocked waiting for input at the exact tick a periodic check fires, would lose
/// that entire cycle's recharge under a sampling design, even though it was actively working
/// almost the whole interval. A single pump's normal, intermittent logistics (brief gaps while
/// waiting for CO2/Seawater/Steam/Acid deliveries, for example) make this common. Checking every
/// tick instead - crediting a small fraction of a tier's per-tick rate to a deposit whenever any
/// qualifying pump on it is working that tick, and flushing whole units to
/// <see cref="IVirtualTerrainResource.AddAsMuchAs"/> once the accumulated fraction reaches at
/// least 1 - means a pump that works, say, a third of the time is credited a third of the
/// maximum rate, rather than being at the mercy of whether it happened to be active at one
/// arbitrarily-timed sample. Many pumps on the same deposit no longer need to "get lucky" to
/// reach the maximum rate either - one pump working continuously already achieves it.
///
/// <see cref="Machine.IsEnabled"/> alone is not sufficient to decide whether a pump is
/// contributing: a machine stays enabled while blocked waiting for input ("waiting for
/// products" in the UI). <c>WorkedThisTick</c> (backed by the public <c>CurrentState</c>
/// property) reflects whether the machine actually completed a production step this tick, and
/// is checked here alongside <c>IsEnabled</c> so accumulation only happens when the pump is
/// genuinely running, not merely powered on.
///
/// Checking every tick means this manager runs far more often than it used to, which in turn
/// means <see cref="IEntitiesManager.GetAllEntitiesOfType{T}"/> - previously called fresh on
/// every check - cannot be called every tick too: it returns a live view over the engine's own
/// mutable-during-iteration entity collection, and querying it at very high frequency from the
/// simulation background thread surfaced a crash in that collection's enumerator bookkeeping
/// that calling it only once every 30 ticks, as an earlier
/// version of this manager did, did not. Instead, this manager maintains its own plain
/// <see cref="List{Machine}"/> of the three pump types, seeded once at construction via a single
/// <c>GetAllEntitiesOfType</c> call and kept up to date incrementally afterward through
/// <see cref="IEntitiesManager.EntityAdded"/>/<see cref="IEntitiesManager.EntityRemoved"/>,
/// rather than re-querying the engine's entity collection on every tick.
///
/// Every event subscription in this class uses the <c>NonSaveable</c> variants
/// (<c>AddNonSaveable</c>/<c>RemoveNonSaveable</c>), including the two entity events. The plain
/// <c>Add</c>/<c>Remove</c> overloads on an <c>IEvent&lt;T&gt;</c> register the callback in the
/// save game, which requires serializing the subscribing object itself - fine for the engine's
/// own saved managers, but this class is a plain unsaved service, so a saveable subscription
/// makes every save fail with "Failed to create generic serializer for 'GeologyRegenManager'".
///
/// Three separate recharge rates are used, one per <see cref="RechargeTier"/>, defined with
/// their reasons in <see cref="RechargeRates"/>: geothermal (1200 units per game month),
/// Groundwater (133.3 per month) and crude oil / Natural Gas (30 per month). These are maximum
/// rates per deposit, reached by one pump that works continuously.
///
/// Recipe duration is still not part of any of this pacing, despite its name suggesting
/// otherwise: a machine is in <c>State.Working</c> - and therefore <c>WorkedThisTick</c> is true
/// - on every simulation tick a recipe is actively in progress, not only on the tick it
/// completes. A pump running a 240-second recipe is "working" just as continuously as one
/// running a 10-second recipe, provided its input supply never runs out. Recipe duration governs
/// how much input a pump consumes per unit of real time (its logistics cost), not how often this
/// manager finds it actively working.
///
/// Accumulation is still capped once per deposit per tick, not once per pump: a deposit's radius
/// means multiple pumps can be built at different positions and all resolve to the same
/// underlying deposit. Without this cap, each working pump targeting that deposit would credit
/// its own fraction in the same tick, so accumulation would scale linearly, and uncapped, with
/// the number of pumps built around a single deposit. <see cref="RechargeLedger{TKey}"/> tracks
/// which deposits have already been credited this tick and skips any further pump targeting the
/// same one, so building more pumps around a deposit improves the odds that at least one of them
/// is working on any given tick, without letting several simultaneously-working pumps compound
/// each other's contribution on the same tick. The same holds for recipes: every recipe of a
/// pump recharges at its deposit's tier rate, so switching or mixing recipes never raises it.
///
/// A deposit is identified by its position <b>and</b> its resource type. Up to 1.5.x it was
/// identified by position alone, and since every associated Natural Gas deposit sits at the same
/// position as its crude oil deposit (see <c>NaturalGasMapPatch</c>), an oil injection pump and
/// a natural gas injection pump working in the same tick competed for one credit: whichever the
/// loop reached first was recharged, and the other was not. The fractional progress was shared
/// in the same way. Both now have their own key.
///
/// The manager also periodically calls <see cref="Entity.UpdateIsEnabled"/> on each pump, since
/// the engine only re-evaluates a machine's enabled state at discrete trigger points
/// (construction, pause toggling, maintenance events), not on every simulation tick. This check
/// stays on the coarser <see cref="TICKS_BETWEEN_ENABLED_CHECKS"/> cadence, since the auto-stop-when-full
/// behavior it supports (implemented in <c>InjectionPump.IsEnabledNow</c>) doesn't need
/// per-tick precision the way accumulation does.
///
/// This class is wired through <see cref="GeologyReservoirEngineeringMod.Initialize"/> using
/// standard dependency injection and public engine interfaces. No Harmony patching is involved.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026). The
/// engine events, <c>Machine.WorkedThisTick</c> and <c>IVirtualTerrainResource.AddAsMuchAs</c> were
/// read from the IL of Mafi.Core 0.8.8; the recharge rules are also tested in
/// <c>tests/LogicTests</c>.
/// </summary>
public sealed class GeologyRegenManager : IDisposable {

    /// <summary>
    /// How often, in ticks, each pump's enabled state is re-evaluated so the auto-stop when its
    /// deposits are full takes effect. Recharge itself is accumulated every tick.
    /// </summary>
    private const int TICKS_BETWEEN_ENABLED_CHECKS = 30;

    private readonly IEntitiesManager m_entitiesManager;
    private readonly IVirtualResourceManager m_virtualResourceManager;
    private readonly ISimLoopEvents m_simLoopEvents;

    private int m_ticksSinceLastEnabledCheck;

    /// <summary>
    /// This mod's three injection pump machines currently in the world, maintained incrementally
    /// via <see cref="onEntityAdded"/>/<see cref="onEntityRemoved"/> rather than re-queried from
    /// the engine's entity collection every tick - see the class-level remarks.
    /// </summary>
    private readonly List<Machine> m_pumps = new();

    /// <summary>
    /// Each pump's last computed <see cref="InjectionPumpStatus"/>, refreshed every
    /// <see cref="TICKS_BETWEEN_ENABLED_CHECKS"/> ticks - see <see cref="InjectionPump"/>.
    /// Not saved: rebuilt on load.
    /// </summary>
    private readonly Dictionary<InjectionPump, InjectionPumpStatus> m_statusByPump = new();

    /// <summary>
    /// Fractional recharge progress and the once-per-tick credit check, per deposit (position
    /// and resource type). Not saved: losing at most a few ticks' worth of partial progress on
    /// load is immaterial, and avoiding serialization keeps this manager a plain, unsaved
    /// service (see <see cref="GeologyReservoirEngineeringMod.Initialize"/>).
    /// </summary>
    private readonly RechargeLedger<(Tile3i Position, Proto.ID Resource)> m_ledger = new();

    public GeologyRegenManager(
        IEntitiesManager entitiesManager,
        IVirtualResourceManager virtualResourceManager,
        ISimLoopEvents simLoopEvents) {

        m_entitiesManager = entitiesManager;
        m_virtualResourceManager = virtualResourceManager;
        m_simLoopEvents = simLoopEvents;

        // One-time seed of whichever pumps already exist (e.g. a loaded save) - EntityAdded
        // only fires for entities added from this point onward.
        foreach (Machine machine in m_entitiesManager.GetAllEntitiesOfType<Machine>()) {
            if (isInjectionPump(machine)) {
                m_pumps.Add(machine);
            }
        }
        logPumpsWithoutDeposit();

        m_entitiesManager.EntityAdded.AddNonSaveable(this, onEntityAdded);
        m_entitiesManager.EntityRemoved.AddNonSaveable(this, onEntityRemoved);
        ((IEventNonSaveable)m_simLoopEvents.Update).AddNonSaveable<GeologyRegenManager>(this, OnSimUpdate);
    }

    public void Dispose() {
        m_entitiesManager.EntityAdded.RemoveNonSaveable(this, onEntityAdded);
        m_entitiesManager.EntityRemoved.RemoveNonSaveable(this, onEntityRemoved);
        ((IEventNonSaveable)m_simLoopEvents.Update).RemoveNonSaveable<GeologyRegenManager>(this, OnSimUpdate);
    }

    private void onEntityAdded(IEntity entity) {
        if (entity is Machine machine && isInjectionPump(machine)) {
            m_pumps.Add(machine);
        }
    }

    private void onEntityRemoved(IEntity entity) {
        if (entity is Machine machine && isInjectionPump(machine)) {
            m_pumps.Remove(machine);
            if (machine is InjectionPump pump) {
                m_statusByPump.Remove(pump);
            }
        }
    }

    private static bool isInjectionPump(Machine machine) {
        var machineId = (MachineProto.ID)machine.Prototype.Id;
        return machineId == ModIds.Machines.WaterInjectionPump
            || machineId == ModIds.Machines.OilInjectionPump
            || machineId == ModIds.Machines.NaturalGasInjectionPump;
    }

    private void OnSimUpdate() {
        m_ticksSinceLastEnabledCheck++;
        bool refreshEnabledStateThisTick = m_ticksSinceLastEnabledCheck >= TICKS_BETWEEN_ENABLED_CHECKS;
        if (refreshEnabledStateThisTick) {
            m_ticksSinceLastEnabledCheck = 0;
        }

        m_ledger.BeginTick();

        foreach (Machine machine in m_pumps) {
            if (refreshEnabledStateThisTick) {
                // UpdateIsEnabled reads IsEnabledNow, which refreshes the cached status.
                machine.UpdateIsEnabled();
            }

            if (!machine.IsEnabled || !machine.WorkedThisTick) {
                continue;
            }

            ImmutableArray<Proto.ID> allowedIds = ((InjectionPumpProto)machine.Prototype).AllowedResourceIds;

            Tile2i tile = machine.Position2f.Tile2i;
            foreach (IVirtualTerrainResource resource in m_virtualResourceManager.RetrieveAllResourcesAt(tile)) {
                if (!allowedIds.Contains(allowedId => allowedId == resource.Product.Id)) {
                    continue;
                }

                RechargeTier? tier = TierOf(resource.Product.Id);
                if (!tier.HasValue) {
                    continue;
                }

                int wholeUnits = m_ledger.Credit((resource.Position, resource.Product.Id), RechargeRates.ForTier(tier.Value));
                if (wholeUnits > 0) {
                    resource.AddAsMuchAs(new Quantity(wholeUnits));
                }
            }
        }
    }

    /// <summary>The pump's cached status, computed now if it has none yet (a new pump).</summary>
    internal static InjectionPumpStatus StatusOf(InjectionPump pump) {
        GeologyRegenManager? manager = GeologyReservoirEngineeringMod.RegenManager;
        if (manager == null) {
            return pump.ComputeStatus();
        }
        return manager.m_statusByPump.TryGetValue(pump, out InjectionPumpStatus status) ? status : RefreshStatus(pump);
    }

    /// <summary>Recomputes the pump's status and caches it.</summary>
    internal static InjectionPumpStatus RefreshStatus(InjectionPump pump) {
        InjectionPumpStatus status = pump.ComputeStatus();
        GeologyRegenManager? manager = GeologyReservoirEngineeringMod.RegenManager;
        if (manager != null) {
            manager.m_statusByPump[pump] = status;
        }
        return status;
    }

    /// <summary>
    /// Pumps built before 2.0.0 may stand where they have nothing to recharge; they now show
    /// "Invalid placement". Logged once on load, so a player's log explains it.
    /// </summary>
    private void logPumpsWithoutDeposit() {
        foreach (Machine machine in m_pumps) {
            if (machine is InjectionPump pump && pump.ComputeStatus() == InjectionPumpStatus.NoCompatibleDeposit) {
                Log.Warning($"[Geology & Reservoir Engineering] {pump.Prototype.Id} at {pump.Position2f.Tile2i} has no deposit it can " +
                    "recharge under it; it will not run until moved over one.");
            }
        }
    }

    /// <summary>
    /// The recharge tier of a deposit type, or null if this mod does not recharge it. Crude oil,
    /// Natural Gas, and Groundwater each use a distinctly different rate from geothermal - see
    /// the class-level remarks and <see cref="RechargeRates"/>.
    /// </summary>
    internal static RechargeTier? TierOf(Proto.ID depositId) {
        if (depositId == Mafi.Core.IdsCore.Products.VirtualCrudeOil || depositId == ModIds.VirtualResources.NaturalGas) {
            return RechargeTier.OilAndGas;
        }
        if (depositId == Mafi.Core.IdsCore.Products.Groundwater) {
            return RechargeTier.Groundwater;
        }
        if (depositId == ModIds.VirtualResources.GeothermalHighEnthalpy
            || depositId == ModIds.VirtualResources.GeothermalMediumEnthalpy
            || depositId == ModIds.VirtualResources.GeothermalLowEnthalpy) {
            return RechargeTier.Geothermal;
        }
        return null;
    }
}
