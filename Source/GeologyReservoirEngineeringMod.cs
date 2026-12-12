using System;
using GeologyReservoirEngineering.Data;
using GeologyReservoirEngineering.Runtime;
using HarmonyLib;
using Mafi;
using Mafi.Collections;
using Mafi.Core.Entities;
using Mafi.Core.Game;
using Mafi.Core.Mods;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Core.Simulation;
using Mafi.Core.Terrain;

namespace GeologyReservoirEngineering;

/// <summary>
/// Mod entry point. Registers prototypes (products, machines, research) through
/// <see cref="ProtoRegistrator"/>, and wires up the runtime deposit-recharge service through
/// the standard <see cref="IMod"/> lifecycle. Harmony is used in four places: reassigning a
/// vanilla machine's toolbar category (reflection only, no method patch, see
/// <see cref="Data.VanillaCategoryFixupData"/>); adding Fuel Gas and Natural Gas as cargo ship
/// fuel options (reflection only, no method patch, see <see cref="Data.ShipFuelData"/>);
/// co-locating Natural Gas deposits with existing crude oil at map/feature generation time (two
/// genuine method patches, see <see cref="Data.NaturalGasMapPatch"/>); and retrofitting Natural
/// Gas into already-loaded saves whose map predates this mechanism (live-state reflection, also
/// in <see cref="Data.NaturalGasMapPatch"/>). Separately, and without Harmony, saves made
/// before Natural Gas moved to Community Products are migrated by reflection on the prototype
/// database (see <see cref="Data.LegacyNaturalGasMigration"/>).
/// </summary>
public sealed class GeologyReservoirEngineeringMod : IMod {

    public bool IsUiOnly => false;

    public Option<IConfig> ModConfig => default;

    public ModManifest Manifest { get; private set; }

    public ModJsonConfig JsonConfig { get; }

    private GeologyRegenManager? m_regenManager;
    private DepositSurvey? m_depositSurvey;
    private GeothermalRainRecharge? m_geothermalRain;
    private readonly Harmony m_harmony = new("com.geology-reservoir-engineering.mod");

    /// <summary>
    /// Set once per game session in <see cref="Initialize"/>, read by
    /// <see cref="InjectionPump"/> to query current deposit state on demand. A static field
    /// belongs to the type, not to any individual entity instance, so it is never part of an
    /// entity's own serialized state - unlike an instance field of this same interface type,
    /// which the game's generic serializer cannot build a serializer for at all.
    /// </summary>
    internal static IVirtualResourceManager? VirtualResourceManager;

    /// <summary>
    /// Set once per game session in <see cref="Initialize"/>, read by <see cref="InjectionPump"/>
    /// for its cached status. Static for the same reason as <see cref="VirtualResourceManager"/>.
    /// </summary>
    internal static GeologyRegenManager? RegenManager;

    public GeologyReservoirEngineeringMod(ModManifest manifest) {
        Manifest = manifest;
        JsonConfig = new(this);
        Log.Info($"[Geology & Reservoir Engineering] {manifest.DisplayName} v{manifest.Version}");
    }

    public void RegisterPrototypes(ProtoRegistrator registrator) {
        Log.Info("[Geology & Reservoir Engineering] Registering prototypes");

        registrator.RegisterData<ProductsData>();
        registrator.RegisterData<WorldMapData>();
        registrator.RegisterData<ToolbarCategoriesData>();
        registrator.RegisterData<VanillaCategoryFixupData>();
        registrator.RegisterData<MachinesData>();
        registrator.RegisterData<PowerGeneratorsData>();
        registrator.RegisterData<ResearchData>();

        // Registered after ResearchData: it looks up this mod's own "Natural gas extraction"
        // research node by ID to use as a ship-fuel unlock condition, which must already exist
        // in the database by the time this runs.
        registrator.RegisterData<ShipFuelData>();

        // NaturalGasMapPatch reads this static reference when the patched map-generation
        // method actually runs, later, when a map is loaded - registered here, after
        // ProductsData has added the proto to the database.
        NaturalGasMapPatch.NaturalGasProto = registrator.PrototypesDb.GetOrThrow<VirtualResourceProductProto>(ModIds.VirtualResources.NaturalGas);
        NaturalGasMapPatch.Apply(m_harmony);

        // Adds the deposit panels to the game's machine window (see Ui/DepositPanels). Guarded:
        // a game update that changes the UI types must not stop the mod from loading.
        try {
            Ui.DepositPanels.Apply(m_harmony);
        }
        catch (Exception e) {
            Log.Warning($"[Geology & Reservoir Engineering] Deposit panels skipped: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>
    /// Runs after every mod's prototypes are registered and the database is locked, and before
    /// a save's world state is read. Registers the injection pump placement validator and,
    /// when loading a save, redirects this mod's old Natural Gas
    /// product ID to the shared Community Products one for the duration of the load - see
    /// <see cref="LegacyNaturalGasMigration"/>.
    /// </summary>
    public void RegisterDependencies(DependencyResolverBuilder depBuilder, ProtosDb protosDb, bool gameWasLoaded) {
        // Refuses to place an injection pump where it has nothing to recharge.
        depBuilder.RegisterDependency<InjectionPumpAdditionValidator>().AsAllInterfaces();

        // Gives the mod's machines their own colour and sign icon (see Visuals/MachinePainter).
        // The try catches a rendering type that a game update removed; it cannot catch a
        // failure later, when the game builds its services.
        try {
            registerMachinePainter(depBuilder);
        }
        catch (Exception e) {
            Log.Warning($"[Geology & Reservoir Engineering] Machine colours skipped: {e.GetType().Name}: {e.Message}");
        }

        // Mod translations are merged only now, after every mod's RegisterPrototypes.
        WellReserveTexts.Apply(protosDb);

        if (gameWasLoaded) {
            LegacyNaturalGasMigration.BeginLoad(protosDb);
        }
    }

    /// <summary>Kept out of line so that a missing rendering type fails inside the caller's try.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void registerMachinePainter(DependencyResolverBuilder depBuilder) {
        depBuilder.RegisterDependency<Visuals.MachinePainter>().AsAllInterfaces();
        Log.Info("[Geology & Reservoir Engineering] Machine colours registered.");
    }

    public void EarlyInit(DependencyResolver resolver) { }

    /// <summary>
    /// Called once per game session. Resolves engine services through dependency injection,
    /// starts <see cref="GeologyRegenManager"/> (which subscribes to the simulation loop), and
    /// retrofits Natural Gas deposits into an already-loaded world (new or restored from a
    /// save) via <see cref="NaturalGasMapPatch.RetrofitExistingSave"/>.
    /// </summary>
    public void Initialize(DependencyResolver resolver, bool gameWasLoaded) {
        // The save has been fully read by now; drop the temporary old-ID redirect.
        LegacyNaturalGasMigration.EndLoad();

        IEntitiesManager entitiesManager = resolver.Resolve<IEntitiesManager>();
        IVirtualResourceManager virtualResourceManager = resolver.Resolve<IVirtualResourceManager>();
        ISimLoopEvents simLoopEvents = resolver.Resolve<ISimLoopEvents>();

        VirtualResourceManager = virtualResourceManager;
        m_regenManager = new GeologyRegenManager(entitiesManager, virtualResourceManager, simLoopEvents);
        RegenManager = m_regenManager;
        Mafi.Core.Environment.IWeatherManager weatherManager = resolver.Resolve<Mafi.Core.Environment.IWeatherManager>();
        m_depositSurvey = new DepositSurvey(entitiesManager, virtualResourceManager, weatherManager);
        m_geothermalRain = GeothermalRainRecharge.TryStart(resolver.Resolve<Mafi.Core.Simulation.ICalendar>(), weatherManager,
            virtualResourceManager, resolver.Resolve<Mafi.Core.Prototypes.ProtosDb>());

        NaturalGasMapPatch.RetrofitExistingSave(virtualResourceManager);

        // Before the game builds its interface, which asks for the buildings' icons.
        try {
            registerMachineIcons(resolver);
        }
        catch (Exception e) {
            Log.Warning($"[Geology & Reservoir Engineering] Machine icons skipped: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>Kept out of line so that a missing rendering type fails inside the caller's try.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void registerMachineIcons(DependencyResolver resolver) {
        Visuals.MachineIcons.Register(resolver.Resolve<Mafi.Unity.AssetsDb>(), resolver.Resolve<Mafi.Core.Prototypes.ProtosDb>());
    }

    public void MigrateJsonConfig(VersionSlim savedVersion, Dict<string, object> savedValues) { }

    public void Dispose() {
        m_regenManager?.Dispose();
        m_depositSurvey?.Dispose();
        m_depositSurvey = null;
        m_geothermalRain?.Dispose();
        m_geothermalRain = null;
        m_regenManager = null;
        RegenManager = null;
    }
}
