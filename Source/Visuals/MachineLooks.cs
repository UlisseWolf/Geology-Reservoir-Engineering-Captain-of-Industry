using System.Collections.Generic;
using GeologyReservoirEngineering.Logic;
using Mafi;
using Mafi.Base;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;

namespace GeologyReservoirEngineering.Visuals;

/// <summary>
/// The look of every building of this mod that reuses a vanilla model: which vanilla model, and
/// where its colour comes from. Shared by <see cref="MachinePainter"/>, which repaints the
/// buildings in the world, and <see cref="MachineIcons"/>, which repaints their icons.
/// <list type="bullet">
/// <item>The four extraction wells (Groundwater Pump model) take the colour their deposit has on
/// the map and in the resource list (<see cref="VirtualResourceProductProto.Gfx.ResourcesVizColor"/>,
/// set in <c>Data/ProductsData</c>), and the icon of the product the deposit yields.</item>
/// <item>The three injection pumps (same model) take the colour and icon of the fluid they inject
/// (<see cref="ProductProto.Gfx.Color"/>): Water, Fuel gas, and for the oil pump, which injects
/// four fluids, Carbon dioxide, the fluid of "Enhanced oil recovery", the research that unlocks
/// it (see <c>Data/ResearchData</c>).</item>
/// <item>The two gas generators (Diesel Generator II model) take the colour of the fuel they burn
/// (see <c>Data/PowerGeneratorsData</c>).</item>
/// </list>
/// Uses only public members of the game's prototypes.
/// </summary>
internal static class MachineLooks {

    /// <summary>A vanilla model this mod reuses, and the values to repaint it and its icon.</summary>
    internal sealed class VanillaModel {

        /// <summary>The vanilla building, whose toolbar icon is repainted.</summary>
        public readonly MachineProto.ID VanillaMachine;

        /// <summary>Main texture of the model's material.</summary>
        public readonly string TextureName;

        public readonly PaintProfile Paint;
        public readonly PaintProfile IconPaint;

        /// <summary>Whether the texture has the Groundwater Pump's sign, which gets an icon.</summary>
        public readonly bool HasSign;

        public VanillaModel(MachineProto.ID vanillaMachine, string textureName, PaintProfile paint, PaintProfile iconPaint, bool hasSign) {
            VanillaMachine = vanillaMachine;
            TextureName = textureName;
            Paint = paint;
            IconPaint = iconPaint;
            HasSign = hasSign;
        }
    }

    /// <summary>Groundwater Pump: material <c>LandWaterPump</c>, asset bundle landwaterpump_55bf (game 0.8.8).</summary>
    private static readonly VanillaModel GROUNDWATER_PUMP = new(
        Ids.Machines.LandWaterPump, "LandWaterPump-512-albedo",
        PaintProfile.GroundwaterPump, PaintProfile.GroundwaterPumpIcon, hasSign: true);

    /// <summary>Diesel Generator II: material <c>CombustionEngine</c>, asset bundle combustionenginet2_09d6 (game 0.8.8).</summary>
    private static readonly VanillaModel DIESEL_GENERATOR_T2 = new(
        Ids.Machines.DieselGeneratorT2, "CombustionEngine-512-albedo",
        PaintProfile.DieselGeneratorT2, PaintProfile.DieselGeneratorT2Icon, hasSign: false);

    /// <summary>
    /// What a building's colour (and sign icon) comes from: its deposit when <see cref="Product"/>
    /// is null (the extraction wells), otherwise that product.
    /// </summary>
    internal sealed class Look {

        public readonly VanillaModel Model;
        public readonly ProductProto.ID? Product;

        public Look(VanillaModel model, ProductProto.ID? product) {
            Model = model;
            Product = product;
        }
    }

    /// <summary>Every building that is repainted, and its look.</summary>
    public static readonly IReadOnlyDictionary<Proto.ID, Look> All = new Dictionary<Proto.ID, Look> {
        [ModIds.Machines.WellHighEnthalpy] = new(GROUNDWATER_PUMP, null),
        [ModIds.Machines.WellMediumEnthalpy] = new(GROUNDWATER_PUMP, null),
        [ModIds.Machines.WellLowEnthalpy] = new(GROUNDWATER_PUMP, null),
        [ModIds.Machines.NaturalGasWell] = new(GROUNDWATER_PUMP, null),
        [ModIds.Machines.WaterInjectionPump] = new(GROUNDWATER_PUMP, Ids.Products.Water),
        [ModIds.Machines.OilInjectionPump] = new(GROUNDWATER_PUMP, Ids.Products.CarbonDioxide),
        [ModIds.Machines.NaturalGasInjectionPump] = new(GROUNDWATER_PUMP, Ids.Products.FuelGas),
        [ModIds.Machines.GasGenerator] = new(DIESEL_GENERATOR_T2, Ids.Products.FuelGas),
        [ModIds.Machines.NaturalGasGenerator] = new(DIESEL_GENERATOR_T2, ModIds.Products.NaturalGas),
    };

    /// <summary>The colour of a building and the icon for its sign, from its deposit or its product.</summary>
    public static bool TryGetColor(ProtosDb protosDb, Proto proto, Look look, out ColorRgba color, out string iconPath) {
        if (look.Product is ProductProto.ID productId) {
            if (protosDb.TryGetProto(productId, out ProductProto product)) {
                color = product.Graphics.Color;
                iconPath = product.Graphics.IconPath;
                return true;
            }
        }
        else if (proto is WellPumpProto well) {
            color = well.MinedProduct.Graphics.ResourcesVizColor;
            iconPath = well.MinedProduct.Product.Graphics.IconPath;
            return true;
        }
        color = default;
        iconPath = "";
        return false;
    }
}
