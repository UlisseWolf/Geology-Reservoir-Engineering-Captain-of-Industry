using System;
using System.Collections.Generic;
using Mafi;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Animations;
using Mafi.Core.Entities.Static;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Maintenance;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Core.Terrain;
using Mafi.Core.Terrain.Generation;
using Mafi.Core.Vehicles;
using Mafi.Localization;
using Mafi.Serialization;
using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Runtime;

/// <summary>
/// Runtime entity for the injection pump.
///
/// Implements <see cref="IVirtualResourceMiningEntity"/>, the interface the vanilla
/// <c>WellPump</c> uses, so the game's entity inspector displays the reserve-status panel for
/// whichever deposit — geothermal, Groundwater, crude oil, or Natural Gas — is present at the
/// pump's location, even though this machine injects rather than extracts.
///
/// <see cref="FindAllRechargeableResources"/> collects every recognized resource at the tile,
/// not just the first one found. This matters for a pump whose <c>AllowedResourceIds</c> spans
/// more than one deposit type at once (in practice, only the water injection pump, whose
/// allowed set covers all three geothermal tiers and Groundwater together - the oil and natural
/// gas injection pumps each only ever recognize a single deposit type, so this situation cannot
/// arise for them). <see cref="CapacityOfMine"/> and <see cref="QuantityLeftToMine"/> report the
/// sum across every resource found, so the panel reflects the pump's full recharge
/// responsibility rather than an arbitrary single pick; <see cref="ProductToMine"/> reports
/// whichever resource has the lowest fill percentage, surfacing the one most in need of
/// attention for its icon/name. None of this affects which deposits actually get recharged -
/// <c>GeologyRegenManager</c> already iterates every resource at a pump's tile independently of
/// what this class reports for display.
///
/// What the pump may do is decided by <see cref="InjectionPumpStatusLogic.Evaluate"/>:
/// <list type="bullet">
/// <item>No compatible deposit under the pump: <see cref="TryGetNewWork"/> returns
/// <c>State.InvalidPlacement</c> before the base class starts a recipe, so the pump consumes
/// nothing and the game shows "Invalid placement". Up to 1.5.x such a pump kept running its
/// recipe and consuming its input while recharging nothing. New pumps cannot be placed there at
/// all (see <see cref="InjectionPumpAdditionValidator"/>); this covers pumps built before 2.0.0
/// and deposits that disappear.</item>
/// <item>Every compatible deposit full: <see cref="IsEnabledNow"/> returns false, which disables
/// the pump until a deposit has room again (unchanged from earlier versions).
/// <see cref="TryGetNewWork"/> also returns <c>State.OutputFull</c> in this case, so a pump does
/// not start one more recipe in the up to 30 ticks before the next enabled-state check.</item>
/// </list>
///
/// <see cref="Description"/>, shown in the reserve panel, lists the maximum recharge rate of each
/// deposit type the pump can recharge and says that the limit is per deposit: several pumps or
/// recipes on the same deposit do not add up.
///
/// This entity stores no instance field of its own at all - in particular, no reference to
/// <c>IVirtualResourceManager</c>. <see cref="FindAllRechargeableResources"/> reads
/// <see cref="GeologyReservoirEngineeringMod.VirtualResourceManager"/> instead, a `static`
/// field set once per game session in that mod's `Initialize` - a `static` field belongs to the
/// type, not to any individual entity instance, so it is never part of an entity's own
/// serialized state.
///
/// Having no extra fields is not, by itself, enough to make a sealed <c>Machine</c> subclass
/// saveable. The game's save system does not serialize every entity type through one fully
/// automatic path: concrete <c>Machine</c> subclasses each provide their own `public static
/// void Serialize(TSelf value, BlobWriter writer)` / `public new static TSelf Deserialize(BlobReader
/// reader)` pair, plus `SerializeData`/`DeserializeData` overrides - confirmed directly in the
/// vanilla `WellPump` class, which has this exact same boilerplate despite itself having very
/// few fields of its own. This is most likely produced by a source generator as part of the
/// base game's own build (triggered by a `[GenerateSerializer]` attribute mentioned in that
/// attribute's own documentation, requiring a `partial class` declaration to inject the
/// generated half) - not something available to an externally-compiled mod assembly, so this
/// class reproduces the same boilerplate by hand instead, calling only the base `Machine`
/// implementation in both data methods, since it has nothing of its own to add.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026).
/// <c>Machine.TryGetNewWork</c>, <c>IsEnabledNow</c> and the serialization boilerplate follow the
/// vanilla <c>WellPump</c> as read from the IL of Mafi.Core 0.8.8.
/// </summary>
public sealed class InjectionPump : Machine, IVirtualResourceMiningEntity {

    private static readonly Action<object, BlobWriter> s_serializeDataDelayedAction;
    private static readonly Action<object, BlobReader> s_deserializeDataDelayedAction;

    static InjectionPump() {
        s_serializeDataDelayedAction = (obj, writer) => ((InjectionPump)obj).SerializeData(writer);
        s_deserializeDataDelayedAction = (obj, reader) => ((InjectionPump)obj).DeserializeData(reader);
    }

    public static void Serialize(InjectionPump value, BlobWriter writer) {
        if (writer.TryStartClassSerialization(value)) {
            writer.EnqueueDataSerialization(value, s_serializeDataDelayedAction);
        }
    }

    public new static InjectionPump Deserialize(BlobReader reader) {
        if (reader.TryStartClassDeserialization(out InjectionPump obj)) {
            reader.EnqueueDataDeserialization(obj, s_deserializeDataDelayedAction);
        }
        return obj;
    }

    protected override void SerializeData(BlobWriter writer) {
        base.SerializeData(writer);
    }

    protected override void DeserializeData(BlobReader reader) {
        base.DeserializeData(reader);
    }

    public InjectionPump(
        EntityId id,
        InjectionPumpProto proto,
        TileTransform transform,
        EntityContext context,
        VirtualBuffersMap buffersMap,
        UnlockedProtosDb unlockedProtosDb,
        IVehicleBuffersRegistry vehicleBuffersRegistry,
        IEntityMaintenanceProvidersFactory maintenanceProvidersFactory,
        IAnimationStateFactory animationStateFactory)
        : base(id, proto, transform, context, buffersMap, unlockedProtosDb, vehicleBuffersRegistry, maintenanceProvidersFactory, animationStateFactory) {
    }

    /// <summary>
    /// Finds every deposit this instance is allowed to recharge/report on at its current
    /// position - restricted to <see cref="InjectionPumpProto.AllowedResourceIds"/> on this
    /// specific machine's prototype, so the water, oil, and natural gas injection pumps (see
    /// <c>MachinesData.cs</c>) each only ever see the deposit types they were registered for,
    /// even though all three use this same entity class. Returns an empty list if
    /// <see cref="GeologyReservoirEngineeringMod.VirtualResourceManager"/> hasn't been set yet
    /// (before the first <c>Initialize</c> call of a session), rather than throwing.
    /// </summary>
    internal List<IVirtualTerrainResource> FindAllRechargeableResources() {
        var found = new List<IVirtualTerrainResource>();

        IVirtualResourceManager? virtualResourceManager = GeologyReservoirEngineeringMod.VirtualResourceManager;
        if (virtualResourceManager == null) {
            return found;
        }

        ImmutableArray<Proto.ID> allowedIds = ((InjectionPumpProto)Prototype).AllowedResourceIds;
        foreach (IVirtualTerrainResource resource in virtualResourceManager.RetrieveAllResourcesAt(Position2f.Tile2i)) {
            if (allowedIds.Contains(allowedId => allowedId == resource.Product.Id)) {
                found.Add(resource);
            }
        }
        return found;
    }

    /// <summary>Fraction of capacity currently filled, used to pick the neediest resource for display.</summary>
    private static double fillRatio(IVirtualTerrainResource resource) {
        return resource.Capacity.Value == 0 ? 1.0 : (double)resource.Quantity.Value / resource.Capacity.Value;
    }

    /// <summary>
    /// Reserve-panel description, translated by the game's own mod translation system
    /// (game 0.8.8+): the ID carries the mod-ID prefix, and the translations live in
    /// <c>Translations/&lt;lang&gt;.json</c> under that same ID.
    /// </summary>
    private static readonly LocStr s_reserveDescription = Loc.Str(
        "GeologyReservoirEngineering.InjectionPumpReserveDescription",
        "Status of the underground reservoir this pump is recharging.",
        "Description of the reserve status panel shown on an injection pump");

    private static readonly LocStr2 s_maxRateLine = Loc.Str2(
        "GeologyReservoirEngineering.InjectionPumpMaxRate",
        "{0}: up to {1} per month",
        "One line of the injection pump's reserve panel: {0} is a deposit type, {1} its maximum recharge per game month");

    private static readonly LocStr s_notStackingNote = Loc.Str(
        "GeologyReservoirEngineering.InjectionPumpRateNotStacking",
        "The maximum is per deposit: more pumps or other recipes on the same deposit do not raise it.",
        "Note under the maximum recharge rates in the injection pump's reserve panel");

    /// <summary>The note that the maximum is per deposit, also shown in the deposit panels.</summary>
    internal static LocStr NotStackingNote => s_notStackingNote;

    /// <summary>Ticks in one game month (<c>Mafi.Core.Simulation.Calendar.TICKS_PER_MONTH</c>).</summary>
    private const int TICKS_PER_MONTH = 600;

    public string Description {
        get {
            var text = new System.Text.StringBuilder(s_reserveDescription.TranslatedString);
            foreach (Proto.ID depositId in ((InjectionPumpProto)Prototype).AllowedResourceIds) {
                RechargeTier? tier = GeologyRegenManager.TierOf(depositId);
                if (!tier.HasValue || !Context.ProtosDb.TryGetProto(depositId, out Proto deposit)) {
                    continue;
                }
                long perMonth = RechargeRates.ForTier(tier.Value).WholeUnitsPer(TICKS_PER_MONTH);
                text.Append('\n').Append(s_maxRateLine.Format(deposit.Strings.Name.TranslatedString, perMonth.ToString()).Value);
            }
            text.Append('\n').Append(s_notStackingNote.TranslatedString);
            return text.ToString();
        }
    }

    /// <summary>
    /// The interface declares a non-nullable return type. This can legitimately be null when no
    /// recognized deposit is present; callers should check <see cref="CapacityOfMine"/> or
    /// <see cref="QuantityLeftToMine"/> rather than relying on this value alone. When more than
    /// one recognized resource is present, reports whichever has the lowest fill percentage.
    /// </summary>
    public ProductProto ProductToMine {
        get {
            List<IVirtualTerrainResource> resources = FindAllRechargeableResources();
            if (resources.Count == 0) {
                return null!;
            }

            IVirtualTerrainResource neediest = resources[0];
            for (int i = 1; i < resources.Count; i++) {
                if (fillRatio(resources[i]) < fillRatio(neediest)) {
                    neediest = resources[i];
                }
            }
            return neediest.Product.Product;
        }
    }

    public Quantity CapacityOfMine {
        get {
            int total = 0;
            foreach (IVirtualTerrainResource resource in FindAllRechargeableResources()) {
                total += resource.Capacity.Value;
            }
            return new Quantity(total);
        }
    }

    public Quantity QuantityLeftToMine {
        get {
            int total = 0;
            foreach (IVirtualTerrainResource resource in FindAllRechargeableResources()) {
                total += resource.Quantity.Value;
            }
            return new Quantity(total);
        }
    }

    /// <summary>
    /// This reserve is being filled, not depleted, so a low-reserve notification does not apply
    /// the way it does for an extraction well.
    /// </summary>
    public bool NotifyOnLowReserve => false;

    /// <summary>
    /// What the pump can do at its current position - see the class-level remarks. This scans
    /// every deposit on the map (the game's <c>RetrieveAllResourcesAt</c> filters the full
    /// list), so the simulation reads <see cref="CachedStatus"/> instead, which
    /// <see cref="GeologyRegenManager"/> refreshes every 30 ticks.
    /// </summary>
    internal InjectionPumpStatus ComputeStatus() {
        List<IVirtualTerrainResource> resources = FindAllRechargeableResources();
        int withRoom = 0;
        foreach (IVirtualTerrainResource resource in resources) {
            if (resource.Quantity < resource.Capacity) {
                withRoom++;
            }
        }
        return InjectionPumpStatusLogic.Evaluate(resources.Count, withRoom);
    }

    /// <summary>
    /// The status last computed by <see cref="GeologyRegenManager"/>, at most 30 ticks old.
    /// <see cref="TryGetNewWork"/> runs on every tick the pump has no recipe in progress, so it
    /// must not scan the map each time. Being up to 30 ticks late is the same delay the
    /// auto-stop when full has always had.
    /// </summary>
    private InjectionPumpStatus CachedStatus() => GeologyRegenManager.StatusOf(this);

    /// <summary>
    /// Disables the pump while every compatible deposit is full. A pump with no compatible
    /// deposit stays enabled, so that <see cref="TryGetNewWork"/> can report
    /// "Invalid placement" instead of the pump looking merely switched off.
    /// </summary>
    protected override bool IsEnabledNow {
        get {
            if (!base.IsEnabledNow) {
                return false;
            }
            return GeologyRegenManager.RefreshStatus(this) != InjectionPumpStatus.AllDepositsFull;
        }
    }

    /// <summary>
    /// Refuses to start a recipe unless a compatible deposit with room lies under the pump, so
    /// input is only consumed when something is actually recharged.
    /// </summary>
    protected override State TryGetNewWork(out Percent machineUtilization) {
        switch (CachedStatus()) {
            case InjectionPumpStatus.NoCompatibleDeposit:
                machineUtilization = Percent.Zero;
                return State.InvalidPlacement;
            case InjectionPumpStatus.AllDepositsFull:
                machineUtilization = Percent.Zero;
                return State.OutputFull;
            default:
                return base.TryGetNewWork(out machineUtilization);
        }
    }
}
