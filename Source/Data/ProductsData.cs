using Mafi;
using Mafi.Base;
using Mafi.Core.Mods;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;

namespace GeologyReservoirEngineering.Data;

/// <summary>
/// Registers the three geothermal deposit tiers as <see cref="VirtualResourceProductProto"/>,
/// following the same pattern the base game uses for VirtualCrudeOil and Groundwater
/// (<c>Mafi.Base.Prototypes.Machines.WellPumpsData</c>). Each tier is backed by an existing
/// vanilla steam product for extraction purposes, but has its own distinct name/description
/// rather than reusing that product's own vanilla strings - a deposit and the product it
/// eventually yields are conceptually different things, and sharing the exact same displayed
/// name made the three tiers hard to tell apart in resource lists (they all also inherited that
/// steam product's own near-white/grey UI color for the same reason, addressed below):
///
/// | Tier            | Backing product        |
/// |-----------------|------------------------|
/// | High enthalpy   | High-pressure steam    |
/// | Medium enthalpy | Low-pressure steam     |
/// | Low enthalpy    | Depleted steam         |
///
/// This mirrors real-world geothermal classification: high-enthalpy reservoirs are hot enough
/// to flash directly into high-pressure steam, medium-enthalpy reservoirs yield lower-pressure
/// steam, and low-enthalpy reservoirs only produce a depleted steam quality.
///
/// <c>VirtualResourceProductProto.Gfx.ResourcesVizColor</c> (the field this class sets via each
/// deposit's <c>Gfx</c> constructor argument) is a distinct color specific to the deposit
/// itself, not inherited from the backing steam product either. The three tiers use a red →
/// orange → gold gradient (hottest to coolest), clearly distinct from each other and from any
/// vanilla resource's own color, rather than three similar pale tones that were hard to
/// distinguish in the resource list/map overlay.
///
/// Because these are registered as standard <see cref="VirtualResourceProductProto"/> entries,
/// they are automatically available in the in-game map editor's resource-feature list, in the
/// same way as vanilla deposits.
/// </summary>
internal class ProductsData : IModData {

    public void RegisterData(ProtoRegistrator registrator) {
        ProtosDb db = registrator.PrototypesDb;

        ProductProto steamHi = db.GetOrThrow<ProductProto>(Mafi.Base.Ids.Products.SteamHi);
        ProductProto steamLo = db.GetOrThrow<ProductProto>(Mafi.Base.Ids.Products.SteamLo);
        ProductProto steamDepleted = db.GetOrThrow<ProductProto>(Mafi.Base.Ids.Products.SteamDepleted);

        db.Add(new VirtualResourceProductProto(
            ModIds.VirtualResources.GeothermalHighEnthalpy,
            Proto.CreateStr(
                ModIds.VirtualResources.GeothermalHighEnthalpy,
                "Geothermal reservoir (high enthalpy)",
                "A hot geothermal reservoir, hot enough to flash directly into high-pressure steam when tapped."),
            steamHi,
            isResourceFinal: false,
            new VirtualResourceProductProto.Gfx(13379614, 6.0.TilesThick())));

        db.Add(new VirtualResourceProductProto(
            ModIds.VirtualResources.GeothermalMediumEnthalpy,
            Proto.CreateStr(
                ModIds.VirtualResources.GeothermalMediumEnthalpy,
                "Geothermal reservoir (medium enthalpy)",
                "A moderately hot geothermal reservoir, yielding lower-pressure steam when tapped."),
            steamLo,
            isResourceFinal: false,
            new VirtualResourceProductProto.Gfx(15104532, 8.0.TilesThick())));

        db.Add(new VirtualResourceProductProto(
            ModIds.VirtualResources.GeothermalLowEnthalpy,
            Proto.CreateStr(
                ModIds.VirtualResources.GeothermalLowEnthalpy,
                "Geothermal reservoir (low enthalpy)",
                "A cooler geothermal reservoir, only yielding a depleted steam quality when tapped."),
            steamDepleted,
            isResourceFinal: false,
            new VirtualResourceProductProto.Gfx(15121448, 10.0.TilesThick())));

        registerNaturalGas(registrator);
    }

    /// <summary>
    /// Registers the Natural Gas deposit type, yielding the shared Natural Gas product from the
    /// Community Products library (<c>ModIds.Products.NaturalGas</c>, a storable fluid distinct
    /// from vanilla Fuel Gas). This mod no longer registers a Natural Gas product of its own or
    /// ships its icon: the product, its icon, and its translated name and description all come
    /// from Community Products, which this mod's manifest declares as a dependency so it is
    /// always registered first. Saves made with the old, mod-owned product are migrated by
    /// <see cref="LegacyNaturalGasMigration"/>.
    ///
    /// The deposit is placed two ways, independent of each other: automatically available in
    /// the map editor (a consequence of being registered as a standard
    /// <see cref="VirtualResourceProductProto"/>, same as every other deposit in this mod), and
    /// co-located with existing crude oil deposits on the game's built-in maps via
    /// <see cref="NaturalGasMapPatch"/>, which reads the resource ID registered here. The
    /// deposit keeps its own strings (rather than the product's, as before) since the product
    /// no longer belongs to this mod; the displayed name is unchanged.
    /// </summary>
    private static void registerNaturalGas(ProtoRegistrator registrator) {
        ProtosDb db = registrator.PrototypesDb;

        ProductProto naturalGas = db.GetOrThrow<ProductProto>(ModIds.Products.NaturalGas);

        db.Add(new VirtualResourceProductProto(
            ModIds.VirtualResources.NaturalGas,
            Proto.CreateStr(
                ModIds.VirtualResources.NaturalGas,
                "Natural gas",
                "An underground natural gas deposit, often found together with crude oil."),
            naturalGas,
            isResourceFinal: true,
            new VirtualResourceProductProto.Gfx(4242405, 7.0.TilesThick())));
    }
}
