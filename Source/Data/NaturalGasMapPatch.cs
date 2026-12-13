using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GeologyReservoirEngineering.Logic;
using HarmonyLib;
using Mafi;
using Mafi.Base.Terrain.FeatureGenerators;
using Mafi.Base.Terrain.Maps;
using Mafi.Collections;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core;
using Mafi.Core.Map;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Core.Terrain;
using Mafi.Core.Terrain.Generation;

namespace GeologyReservoirEngineering.Data;

/// <summary>
/// Co-locates a Natural Gas deposit with every existing crude oil deposit, representing
/// associated gas - gas dissolved in or capping the same reservoir as the oil, the most common
/// real-world condition for a producing oil field. Three independent mechanisms are needed,
/// because oil deposits reach the game through three different code paths:
///
/// <list type="number">
/// <item>
/// <b>Built-in maps.</b> Each of the six built-in static island maps hard-codes its deposits'
/// positions in a private <c>createVirtualResources()</c> method that directly constructs
/// <c>SimpleVirtualResource</c> instances and returns a fixed
/// <c>ImmutableArray&lt;IVirtualTerrainResource&gt;</c>. There is no supported API to add to
/// that list, so <see cref="MapPostfix"/> patches this method on all six map classes
/// (<c>CurlandMap</c>, <c>AlphaStaticIslandMap</c>, <c>BeachStaticIslandMap</c>,
/// <c>GoldenPeakStaticIslandMap</c>, <c>InsulaMortis</c>, <c>YouShallNotPassStaticIslandMap</c>)
/// - these are just named starting-location choices presented when starting a new game, with no
/// single "default" among them, so all six need patching for the deposit to appear regardless
/// of which one the player picks.
/// </item>
/// <item>
/// <b>Map-editor-placed and custom/downloaded maps (e.g. from COI Hub).</b> These do not go
/// through <c>IStaticIslandMap.CreateIslandMap()</c> at all - a custom map is loaded as a save
/// file via <c>LoadGameArgsFromMapFile</c>, and both the map editor and a loaded custom map
/// represent each hand-placed deposit as a
/// <c>Mafi.Base.Terrain.FeatureGenerators.VirtualResourceFeatureGenerator</c> instance (visible
/// in an exported map file's serialized contents, where crude oil deposits are stored as this
/// exact type alongside an <c>IVirtualTerrainResourceGenerator</c> reference). Each instance's
/// public <c>GenerateResources()</c> method is what turns its own configuration (product,
/// position, capacity, radius) into the actual <c>SimpleVirtualResource</c> placed on the
/// terrain - <see cref="GeneratorPostfix"/> patches this instance method, so it runs for every
/// deposit placed this way regardless of which map (or map editor session) it came from.
/// </item>
/// <item>
/// <b>Already-existing saves.</b> Neither patch above helps a save whose map/deposits were
/// generated before this mod (or this version of it) was installed: deposit positions are
/// computed once, at generation time, and from then on simply deserialized as fixed data on
/// every load - no generation method runs again, so there is nothing left for a method patch to
/// intercept. <see cref="RetrofitExistingSave"/> instead mutates the live, already-deserialized
/// <c>VirtualResourceManager</c> directly: it holds every currently known deposit in two
/// private fields (<c>m_virtualResources</c>, a flat list, and <c>m_virtualResourcesMap</c>, a
/// cache grouped by product), populated once from generation for a new game and otherwise
/// restored verbatim from a save with no further processing. Reading and overwriting both
/// fields via Harmony's <c>AccessTools</c> reflection (the same technique
/// <see cref="VanillaCategoryFixupData"/> uses on prototype data) lets this mod add missing gas
/// deposits to an already-loaded game world, whether newly started or restored from a save -
/// called from <c>GeologyReservoirEngineeringMod.Initialize</c>, which runs once per game
/// session regardless of whether a new game was created or an existing save was loaded. Unlike
/// the two patches above, which touch prototype/generation-time data no player has interacted
/// with yet, this mutates live, already-simulated game state, which makes it worth testing
/// carefully around save/reload cycles before relying on it in an important save.
/// </item>
/// </list>
///
/// All three only add new deposits; none of them alter or remove any existing entry. None
/// depends on the others - a given world could plausibly pick up gas deposits through more than
/// one of them over time, and each independently avoids adding a duplicate where one it already
/// added (or another of the three already added) is present at the same position.
///
/// This is independent of - and in addition to - registering Natural Gas as a standard
/// <see cref="Mafi.Core.Products.VirtualResourceProductProto"/> (see <c>ProductsData.cs</c>),
/// which alone already makes it freely placeable in the map editor, unrelated to any oil
/// deposit. Nothing here affects that.
///
/// Where the gas goes and how much is decided by <see cref="AssociatedGasPlanner"/>, shared by
/// the three mechanisms and tested in <c>tests/LogicTests</c>. Every patch target and private
/// field is checked first (<see cref="GameMembers"/>): if the game changed it, that one
/// mechanism logs a warning and is skipped, and the rest of the mod still loads.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026). The
/// patched methods and private fields were read from the IL of Mafi.Base and Mafi.Core 0.8.8; the
/// placement rule is also checked by a differential test against the 1.5 code.
/// </summary>
internal static class NaturalGasMapPatch {

    /// <summary>
    /// Set once, during <see cref="ProductsData"/> registration, before any of the three
    /// mechanisms above can possibly run.
    /// </summary>
    internal static VirtualResourceProductProto? NaturalGasProto;

    /// <summary>Private method of every built-in map class that returns its deposits (IL, Mafi.Base 0.8.8).</summary>
    private const string MAP_DEPOSITS_METHOD = "createVirtualResources";

    /// <summary>Private fields of <see cref="VirtualResourceManager"/> holding every deposit (IL, Mafi.Core 0.8.8).</summary>
    private const string DEPOSITS_LIST_FIELD = "m_virtualResources";
    private const string DEPOSITS_BY_PRODUCT_FIELD = "m_virtualResourcesMap";

    /// <summary>
    /// The built-in maps, by full name (Mafi.Base 0.8.8), so that a map removed in a game update
    /// skips only that map instead of failing to load this class.
    /// </summary>
    private static readonly string[] PATCHED_MAP_TYPES = {
        "Mafi.Base.Terrain.Maps.CurlandMap",
        "Mafi.Base.Terrain.Maps.AlphaStaticIslandMap",
        "Mafi.Base.Terrain.Maps.BeachStaticIslandMap",
        "Mafi.Base.Terrain.Maps.GoldenPeakStaticIslandMap",
        "Mafi.Base.Terrain.Maps.InsulaMortis",
        "Mafi.Base.Terrain.Maps.YouShallNotPassStaticIslandMap",
    };

    public static void Apply(Harmony harmony) {
        var postfix = new HarmonyMethod(AccessTools.Method(typeof(NaturalGasMapPatch), nameof(MapPostfix)));
        int patchedMaps = 0;
        foreach (string mapTypeName in PATCHED_MAP_TYPES) {
            string feature = $"associated natural gas on the {mapTypeName} map";
            if (GameMembers.TryGetType(mapTypeName, feature, out Type mapType)
                && GameMembers.TryGetMethod(mapType, MAP_DEPOSITS_METHOD, Type.EmptyTypes, typeof(ImmutableArray<IVirtualTerrainResource>), feature, out MethodInfo original)
                && GameMembers.TryPatch(harmony, original, postfix, feature)) {
                patchedMaps++;
            }
        }

        const string generatorFeature = "associated natural gas on custom and editor maps";
        bool patchedGenerator = GameMembers.TryGetMethod(typeof(VirtualResourceFeatureGenerator), nameof(VirtualResourceFeatureGenerator.GenerateResources),
                Type.EmptyTypes, typeof(ImmutableArray<IVirtualTerrainResource>), generatorFeature, out MethodInfo generatorOriginal)
            && GameMembers.TryPatch(harmony, generatorOriginal, new HarmonyMethod(AccessTools.Method(typeof(NaturalGasMapPatch), nameof(GeneratorPostfix))), generatorFeature);

        Log.Info($"[Geology & Reservoir Engineering] Associated natural gas: patched {patchedMaps} of {PATCHED_MAP_TYPES.Length} built-in maps" +
            (patchedGenerator ? " and the custom map generator." : "; the custom map generator was skipped."));
    }

    /// <summary>
    /// Runs after a built-in map's <c>createVirtualResources()</c>: adds the associated gas of every
    /// crude oil deposit in the returned list.
    /// </summary>
    private static void MapPostfix(ref ImmutableArray<IVirtualTerrainResource> __result) {
        if (NaturalGasProto == null) {
            return;
        }
        List<IVirtualTerrainResource> additions = planAssociatedGas(__result.AsEnumerable().ToList(), NaturalGasProto);
        if (additions.Count > 0) {
            __result = __result.AddRange(additions);
        }
    }

    /// <summary>
    /// A feature generator produces the deposit of one map-editor placement. The gas goes at the
    /// configured position with height 0 and the configured capacity and radius, unless the
    /// result already has gas there, as in 1.5.x and earlier.
    /// </summary>
    private static void GeneratorPostfix(VirtualResourceFeatureGenerator __instance, ref ImmutableArray<IVirtualTerrainResource> __result) {
        if (NaturalGasProto == null) {
            return;
        }
        VirtualResourceFeatureGenerator.Configuration config = __instance.ConfigMutable;
        if (config.VirtualResource == null || config.VirtualResource.Id != IdsCore.Products.VirtualCrudeOil) {
            return;
        }

        Tile3i gasPosition = config.Position.Tile2iRounded.ExtendZ(0);
        bool alreadyHasGas = __result.AsEnumerable().Any(r => r.Product.Id == NaturalGasProto.Id && r.Position == gasPosition);
        if (alreadyHasGas) {
            return;
        }

        int gasCapacity = AssociatedGasPlanner.GasCapacityFor(config.ConfiguredCapacity.Value);
        __result = __result.Add(new SimpleVirtualResource(NaturalGasProto, new Quantity(gasCapacity), gasPosition, config.MaxRadius));
    }

    /// <summary>
    /// Adds missing associated gas to an already-loaded world, new or restored from a save. Called
    /// once per game session from <c>GeologyReservoirEngineeringMod.Initialize</c>; on a brand new
    /// game the deposit list may not be populated yet, and there is then nothing to do.
    /// </summary>
    public static void RetrofitExistingSave(IVirtualResourceManager virtualResourceManager) {
        if (NaturalGasProto == null) {
            return;
        }
        const string feature = "adding associated natural gas to an existing save";
        if (virtualResourceManager is not VirtualResourceManager manager) {
            Log.Warning($"[Geology & Reservoir Engineering] IVirtualResourceManager is not the expected VirtualResourceManager type; skipping: {feature}.");
            return;
        }
        if (!GameMembers.TryGetField(typeof(VirtualResourceManager), DEPOSITS_LIST_FIELD, typeof(ImmutableArray<IVirtualTerrainResource>), feature, out FieldInfo listField)
            || !GameMembers.TryGetField(typeof(VirtualResourceManager), DEPOSITS_BY_PRODUCT_FIELD,
                typeof(Dict<VirtualResourceProductProto, ImmutableArray<IVirtualTerrainResource>>), feature, out FieldInfo mapField)) {
            return;
        }

        var current = (ImmutableArray<IVirtualTerrainResource>)listField.GetValue(manager);
        if (current.IsNotValid) {
            // On a brand new game, mod Initialize() can run before the vanilla
            // VirtualResourceManager has populated this field for the freshly generated map -
            // its default value is an uninitialized ImmutableArray wrapping a null backing
            // array, which throws if enumerated. There is nothing to retrofit yet in that case:
            // the two generation-time patches in this file already handle a brand new game's
            // deposits directly, so simply skipping here is correct, not a fallback.
            return;
        }

        List<IVirtualTerrainResource> additions = planAssociatedGas(current.AsEnumerable().ToList(), NaturalGasProto);
        if (additions.Count == 0) {
            return;
        }

        ImmutableArray<IVirtualTerrainResource> newList = current.AddRange(additions);
        listField.SetValue(manager, newList);

        Dict<VirtualResourceProductProto, ImmutableArray<IVirtualTerrainResource>> newMap = newList
            .AsEnumerable()
            .GroupBy(r => r.Product)
            .ToDict(g => g.Key, g => g.ToImmutableArray());
        mapField.SetValue(manager, newMap);

        Log.Info($"[Geology & Reservoir Engineering] Added {additions.Count} natural gas deposit(s) to an already-loaded world.");
    }

    /// <summary>Gas deposits to add to <paramref name="resources"/>, at the oil deposits' own position and radius.</summary>
    private static List<IVirtualTerrainResource> planAssociatedGas(List<IVirtualTerrainResource> resources, VirtualResourceProductProto naturalGas) {
        var deposits = resources.Select(asDeposit).ToList();
        return AssociatedGasPlanner.Plan(deposits)
            .Select(gas => (IVirtualTerrainResource)new SimpleVirtualResource(
                naturalGas, new Quantity(gas.GasCapacity), gas.Position, resources[gas.OilDepositIndex].MaxRadius))
            .ToList();
    }

    private static AssociatedGasPlanner.Deposit<Tile3i> asDeposit(IVirtualTerrainResource resource) => new(
        resource.Position,
        isCrudeOil: resource.Product.Id == IdsCore.Products.VirtualCrudeOil,
        isNaturalGas: NaturalGasProto != null && resource.Product.Id == NaturalGasProto.Id,
        resource.ConfiguredCapacity.Value);
}
