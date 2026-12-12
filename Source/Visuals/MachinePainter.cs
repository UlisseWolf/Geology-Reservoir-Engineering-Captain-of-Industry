using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GeologyReservoirEngineering.Logic;
using Mafi;
using Mafi.Base;
using Mafi.Core.Entities;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Unity;
using Mafi.Unity.Entities;
using UnityEngine;

namespace GeologyReservoirEngineering.Visuals;

/// <summary>
/// Gives the mod's buildings that reuse a vanilla model their own colour, and those on the
/// Groundwater Pump model also their own sign icon. Without this they look exactly like the
/// vanilla building whose model they borrow.
/// <list type="bullet">
/// <item>The four extraction wells (Groundwater Pump model,
/// <c>Assets/Base/Machines/Pump/LandWaterPump.prefab</c>) take the colour their deposit has on the
/// map and in the resource list (<see cref="VirtualResourceProductProto.Gfx.ResourcesVizColor"/>,
/// set in <c>Data/ProductsData</c>), and the icon of the product the deposit yields.</item>
/// <item>The three injection pumps (same model) take the colour and icon of the fluid they inject
/// (<see cref="ProductProto.Gfx.Color"/>): Water, Fuel gas, and for the oil pump, which injects
/// four fluids, Carbon dioxide, the fluid of the research that unlocks it.</item>
/// <item>The two gas generators (Diesel Generator II model,
/// <c>Assets/Base/Machines/PowerPlant/CombustionEngineT2.prefab</c>) take the colour of the fuel
/// they burn: Fuel gas and Natural gas. That model has no sign.</item>
/// </list>
/// The buildings and what they take are listed in <see cref="LOOKS"/>.
///
/// <b>How the game is reached.</b> The game draws these buildings with
/// <c>MbBasedEntitiesRenderer</c>, because they do not use (semi-)instanced rendering (see
/// <c>Data/MachinesData</c> and <c>Data/PowerGeneratorsData</c>). Its <c>AddEntityOnSync</c>
/// (Mafi.Unity 0.8.8) creates the model, then calls <see cref="IEntityMbInitializer.InitIfNeeded"/>
/// on every registered implementation (the game's own <c>ColorizableMaterialsInitializer</c>
/// colours its machines there), and only after that, while the building is a blueprint, swaps in
/// the blueprint material. The blueprint code (<c>StaticEntityMb.EnsureBlueprintMaterial</c> and
/// <c>EnsureDefaultMaterial</c>) saves the model's materials as they are at that moment and puts
/// them back when the building is finished, so a material set here survives construction. This
/// class is one more <see cref="IEntityMbInitializer"/>, registered through the mod's
/// <c>RegisterDependencies</c>: no Harmony patch and no reflection.
///
/// <b>What it changes.</b> The model's material whose main texture is the vanilla one (see
/// <see cref="VanillaModel"/>) is replaced, on this mod's buildings only, by a copy whose main
/// texture is a repainted copy of the vanilla one: <see cref="MachinePaint"/> does the pixel
/// work. The vanilla texture is not readable from code, so it is drawn into a temporary render
/// texture and read back from there, as Recipes++ does for its machines. One material is made per
/// building type, the first time one is drawn, and shared by every building of that type. The
/// vanilla buildings, their materials and their textures are never modified. Nothing is saved:
/// the copies are destroyed when the game session ends (the game disposes the services it built).
///
/// Only the buildings are repainted. The placement preview and the toolbar picture, which the
/// game builds elsewhere, keep the vanilla look.
///
/// A failure is logged once and turns the painting off until the game restarts; the buildings
/// then keep the vanilla look.
///
/// Confidence: probable. The call order and the blueprint material handling were read from the
/// IL of Mafi.Unity 0.8.8; the textures, materials and sign position from the game's asset
/// bundles <c>landwaterpump_55bf</c> and <c>combustionenginet2_09d6</c>. Not yet tested in game.
/// </summary>
public sealed class MachinePainter : IEntityMbInitializer, IDisposable {

    private const string FEATURE = "machine colours";

    /// <summary>A vanilla model this mod reuses: the main texture of its material, and its paint.</summary>
    private sealed class VanillaModel {

        public readonly string TextureName;
        public readonly PaintProfile Paint;

        /// <summary>Whether the texture has the Groundwater Pump's sign, which gets an icon.</summary>
        public readonly bool HasSign;

        public VanillaModel(string textureName, PaintProfile paint, bool hasSign) {
            TextureName = textureName;
            Paint = paint;
            HasSign = hasSign;
        }
    }

    /// <summary>Groundwater Pump: material <c>LandWaterPump</c>, asset bundle landwaterpump_55bf (game 0.8.8).</summary>
    private static readonly VanillaModel GROUNDWATER_PUMP = new("LandWaterPump-512-albedo", PaintProfile.GroundwaterPump, hasSign: true);

    /// <summary>Diesel Generator II: material <c>CombustionEngine</c>, asset bundle combustionenginet2_09d6 (game 0.8.8).</summary>
    private static readonly VanillaModel DIESEL_GENERATOR_T2 = new("CombustionEngine-512-albedo", PaintProfile.DieselGeneratorT2, hasSign: false);

    /// <summary>
    /// What a building's colour (and icon) comes from: its deposit when <see cref="Product"/> is
    /// null (the extraction wells), otherwise that product.
    /// </summary>
    private sealed class Look {

        public readonly VanillaModel Model;
        public readonly ProductProto.ID? Product;

        public Look(VanillaModel model, ProductProto.ID? product) {
            Model = model;
            Product = product;
        }
    }

    /// <summary>
    /// Every building this class repaints. The oil injection pump injects carbon dioxide,
    /// seawater, steam or acid; it shows carbon dioxide, the fluid of "Enhanced oil recovery", the
    /// research that unlocks it (see <c>Data/ResearchData</c>). The generators show the fuel they
    /// burn (see <c>Data/PowerGeneratorsData</c>).
    /// </summary>
    private static readonly Dictionary<Proto.ID, Look> LOOKS = new() {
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

    private static bool s_failed;

    private readonly AssetsDb m_assetsDb;
    private readonly ProtosDb m_protosDb;

    /// <summary>The painted material of each building type; null when painting it failed.</summary>
    private readonly Dictionary<Proto.ID, Material?> m_materials = new();

    public MachinePainter(AssetsDb assetsDb, ProtosDb protosDb) {
        m_assetsDb = assetsDb;
        m_protosDb = protosDb;
    }

    /// <summary>Destroys the painted textures and materials when the game session ends.</summary>
    public void Dispose() {
        foreach (Material? material in m_materials.Values) {
            if (material != null) {
                UnityEngine.Object.Destroy(material.mainTexture);
                UnityEngine.Object.Destroy(material);
            }
        }
        m_materials.Clear();
    }

    public void InitIfNeeded(EntityMb entityMb) {
        if (s_failed) {
            return;
        }
        try {
            paintIfOurs(entityMb);
        }
        catch (Exception e) {
            s_failed = true;
            Log.Warning($"[Geology & Reservoir Engineering] {FEATURE} turned off: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>Kept out of line so that a missing game member fails inside the try above.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void paintIfOurs(EntityMb entityMb) {
        // The game gives an entity whose model failed to build an empty model with no entity
        // (EmptyEntityMb, EntityMbFactory.CreateMbFor in Mafi.Unity 0.8.8) and still runs the
        // initializers on it, as the game's own ColorizableMaterialsInitializer notes.
        if (entityMb.Entity is not IEntity entity) {
            return;
        }
        Proto proto = entity.Prototype;
        if (!LOOKS.TryGetValue(proto.Id, out Look look)) {
            return;
        }
        if (!m_materials.TryGetValue(proto.Id, out Material? painted)) {
            painted = createMaterial(proto, look, entityMb.gameObject);
            m_materials[proto.Id] = painted;
        }
        if (painted != null) {
            replaceVanillaMaterial(entityMb.gameObject, look.Model, painted);
        }
    }

    // ---- The building's look ----------------------------------------------------------------------

    /// <summary>The colour and the icon of a building, from its deposit or its product.</summary>
    private bool tryGetColor(Proto proto, Look look, out ColorRgba color, out string iconPath) {
        if (look.Product is ProductProto.ID productId) {
            if (m_protosDb.TryGetProto(productId, out ProductProto product)) {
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

    /// <summary>
    /// A copy of the vanilla material with the repainted texture, or null (logged) when the
    /// model or the look is not what this class expects.
    /// </summary>
    private Material? createMaterial(Proto proto, Look look, GameObject model) {
        Material? vanilla = findVanillaMaterial(model, look.Model);
        if (vanilla == null) {
            Log.Warning($"[Geology & Reservoir Engineering] {proto.Id}: no material with texture {look.Model.TextureName} on its model. Skipping: {FEATURE}.");
            return null;
        }
        if (!tryGetColor(proto, look, out ColorRgba color, out string iconPath)) {
            Log.Warning($"[Geology & Reservoir Engineering] {proto.Id}: its deposit or product was not found. Skipping: {FEATURE}.");
            return null;
        }

        Texture2D texture = paintTexture(vanilla.mainTexture, look.Model, color, iconPath, proto.Id.ToString());
        var material = new Material(vanilla) {
            name = $"{vanilla.name} ({proto.Id})",
            mainTexture = texture,
        };
        Log.Info($"[Geology & Reservoir Engineering] {proto.Id}: painted #{color.R:X2}{color.G:X2}{color.B:X2}.");
        return material;
    }

    private static Material? findVanillaMaterial(GameObject model, VanillaModel vanillaModel) {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(includeInactive: true)) {
            foreach (Material material in renderer.sharedMaterials) {
                if (isVanilla(material, vanillaModel)) {
                    return material;
                }
            }
        }
        return null;
    }

    private static bool isVanilla(Material? material, VanillaModel vanillaModel)
        => material != null && material.mainTexture != null && material.mainTexture.name == vanillaModel.TextureName;

    /// <summary>
    /// Puts the painted material in place of the vanilla one on every renderer of the model.
    /// A model the game reuses from its pool already has it, and is left as it is.
    /// </summary>
    private static void replaceVanillaMaterial(GameObject model, VanillaModel vanillaModel, Material painted) {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(includeInactive: true)) {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++) {
                if (isVanilla(materials[i], vanillaModel)) {
                    materials[i] = painted;
                    changed = true;
                }
            }
            if (changed) {
                renderer.sharedMaterials = materials;
            }
        }
    }

    // ---- Pixels -----------------------------------------------------------------------------------

    /// <summary>The vanilla texture with the paint, and the sign where the model has one.</summary>
    private Texture2D paintTexture(Texture vanilla, VanillaModel model, ColorRgba color, string iconPath, string machineName) {
        float[] pixels = TexturePixels.Read(vanilla, out int width, out int height);
        MachinePaint.RepaintBlue(pixels, model.Paint, color.R / 255.0, color.G / 255.0, color.B / 255.0);
        if (model.HasSign) {
            if (tryReadIcon(iconPath, out float[] icon, out int iconWidth, out int iconHeight)) {
                MachinePaint.DrawSignIcon(pixels, width, height, icon, iconWidth, iconHeight);
            }
            else {
                Log.Warning($"[Geology & Reservoir Engineering] {machineName}: icon {iconPath} not found; the sign keeps the water drop.");
            }
        }
        return TexturePixels.Write(pixels, width, height, vanilla, $"{model.TextureName} ({machineName})");
    }

    /// <summary>
    /// The product icon's pixels. <c>AssetsDb.TryGetSharedAsset</c> is the lookup the game's own
    /// <c>GetSharedSprite</c> makes first (IL, Mafi.Unity 0.8.8); unlike <c>GetSharedSprite</c>,
    /// which falls back to a "Coming soon" picture, it reports a missing icon.
    /// </summary>
    private bool tryReadIcon(string iconPath, out float[] pixels, out int width, out int height) {
        Texture2D? icon = null;
        if (string.IsNullOrEmpty(iconPath)
            || !m_assetsDb.TryGetSharedAsset(iconPath, out icon, suppressErrors: true, doNotCache: false)
            || icon == null) {
            pixels = Array.Empty<float>();
            width = height = 0;
            return false;
        }
        pixels = TexturePixels.Read(icon, out width, out height);
        return true;
    }
}
