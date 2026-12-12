using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GeologyReservoirEngineering.Logic;
using Mafi;
using Mafi.Base;
using Mafi.Core.Entities;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Unity;
using Mafi.Unity.Entities;
using UnityEngine;

namespace GeologyReservoirEngineering.Visuals;

/// <summary>
/// Gives each of the mod's seven machines its own colour and sign icon. All seven reuse the
/// vanilla Groundwater Pump model (<c>Assets/Base/Machines/Pump/LandWaterPump.prefab</c>), so
/// without this they look exactly like that pump, water drop included.
/// <list type="bullet">
/// <item>The four extraction wells take the colour their deposit has on the map and in the
/// resource list (<see cref="VirtualResourceProductProto.Gfx.ResourcesVizColor"/>, set in
/// <c>Data/ProductsData</c>), and the icon of the product the deposit yields.</item>
/// <item>The three injection pumps take the colour and icon of the fluid they inject
/// (<see cref="ProductProto.Gfx.Color"/>): Water, Fuel gas, and for the oil pump, which injects
/// four fluids, Carbon dioxide, the fluid of the research that unlocks it
/// (<see cref="INJECTED_FLUIDS"/>).</item>
/// </list>
///
/// <b>How the game is reached.</b> The game draws these seven machines with
/// <c>MbBasedEntitiesRenderer</c>, because they do not use (semi-)instanced rendering (see
/// <c>Data/MachinesData</c>). Its <c>AddEntityOnSync</c> (Mafi.Unity 0.8.8) creates the model, then
/// calls <see cref="IEntityMbInitializer.InitIfNeeded"/> on every registered implementation (the
/// game's own <c>ColorizableMaterialsInitializer</c> colours its machines there), and only after
/// that, while the building is a blueprint, swaps in the blueprint material. The blueprint code
/// (<c>StaticEntityMb.EnsureBlueprintMaterial</c> and <c>EnsureDefaultMaterial</c>) saves the
/// model's materials as they are at that moment and puts them back when the building is
/// finished, so a material set here survives construction. This class is one more
/// <see cref="IEntityMbInitializer"/>, registered through the mod's
/// <c>RegisterDependencies</c>: no Harmony patch and no reflection.
///
/// <b>What it changes.</b> The model's one material (<c>LandWaterPump</c>, shader
/// <c>Mafi/Standard</c>) is replaced, on this mod's machines only, by a copy whose main texture is
/// a repainted copy of the vanilla one: <see cref="MachinePaint"/> does the pixel work. The
/// vanilla texture is not readable from code, so it is drawn into a temporary render texture and
/// read back from there, as Recipes++ does for its machines. One material is made per machine
/// type, the first time one is drawn, and shared by every building of that type. The vanilla
/// pump, its material and its texture are never modified. Nothing is saved: the copies are
/// destroyed when the game session ends (the game disposes the services it built).
///
/// Only the buildings are repainted. The placement preview and the toolbar picture, which the
/// game builds elsewhere, keep the Groundwater pump's look.
///
/// A failure is logged once and turns the painting off until the game restarts; the machines
/// then keep the vanilla look.
///
/// Confidence: probable. The call order and the blueprint material handling were read from the
/// IL of Mafi.Unity 0.8.8; the texture, material and sign position from the game's asset bundle
/// <c>landwaterpump_55bf</c>. Not yet tested in game.
/// </summary>
public sealed class MachinePainter : IEntityMbInitializer, IDisposable {

    private const string FEATURE = "machine colours";

    /// <summary>Main texture of the Groundwater Pump's material (asset bundle landwaterpump_55bf, game 0.8.8).</summary>
    private const string VANILLA_TEXTURE_NAME = "LandWaterPump-512-albedo";

    /// <summary>
    /// What each injection pump injects, for its colour and icon. The oil pump injects carbon
    /// dioxide, seawater, steam or acid; it shows carbon dioxide, the fluid of "Enhanced oil
    /// recovery", the research that unlocks it (see <c>Data/ResearchData</c>).
    /// </summary>
    private static readonly Dictionary<MachineProto.ID, ProductProto.ID> INJECTED_FLUIDS = new() {
        [ModIds.Machines.WaterInjectionPump] = Ids.Products.Water,
        [ModIds.Machines.OilInjectionPump] = Ids.Products.CarbonDioxide,
        [ModIds.Machines.NaturalGasInjectionPump] = Ids.Products.FuelGas,
    };

    /// <summary>The extraction wells, coloured like their deposit.</summary>
    private static readonly HashSet<MachineProto.ID> WELLS = new() {
        ModIds.Machines.WellHighEnthalpy,
        ModIds.Machines.WellMediumEnthalpy,
        ModIds.Machines.WellLowEnthalpy,
        ModIds.Machines.NaturalGasWell,
    };

    private static bool s_failed;

    private readonly AssetsDb m_assetsDb;
    private readonly ProtosDb m_protosDb;

    /// <summary>The painted material of each machine type; null when painting it failed.</summary>
    private readonly Dictionary<MachineProto.ID, Material?> m_materials = new();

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
        if (entityMb.Entity is not Machine machine) {
            return;
        }
        MachineProto proto = machine.Prototype;
        if (!WELLS.Contains(proto.Id) && !INJECTED_FLUIDS.ContainsKey(proto.Id)) {
            return;
        }
        if (!m_materials.TryGetValue(proto.Id, out Material? painted)) {
            painted = createMaterial(proto, entityMb.gameObject);
            m_materials[proto.Id] = painted;
        }
        if (painted != null) {
            replaceVanillaMaterial(entityMb.gameObject, painted);
        }
    }

    // ---- The machine's look ---------------------------------------------------------------------

    /// <summary>The colour and the icon of a machine, from its deposit or its injected fluid.</summary>
    private bool tryGetLook(MachineProto proto, out ColorRgba color, out string iconPath) {
        if (proto is WellPumpProto well && WELLS.Contains(proto.Id)) {
            color = well.MinedProduct.Graphics.ResourcesVizColor;
            iconPath = well.MinedProduct.Product.Graphics.IconPath;
            return true;
        }
        if (INJECTED_FLUIDS.TryGetValue(proto.Id, out ProductProto.ID fluidId)
            && m_protosDb.TryGetProto(fluidId, out ProductProto fluid)) {
            color = fluid.Graphics.Color;
            iconPath = fluid.Graphics.IconPath;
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
    private Material? createMaterial(MachineProto proto, GameObject model) {
        Material? vanilla = findVanillaMaterial(model);
        if (vanilla == null) {
            Log.Warning($"[Geology & Reservoir Engineering] {proto.Id}: no material with texture {VANILLA_TEXTURE_NAME} on its model. Skipping: {FEATURE}.");
            return null;
        }
        if (!tryGetLook(proto, out ColorRgba color, out string iconPath)) {
            Log.Warning($"[Geology & Reservoir Engineering] {proto.Id}: its deposit or injected fluid was not found. Skipping: {FEATURE}.");
            return null;
        }

        Texture2D texture = paintTexture(vanilla.mainTexture, color, iconPath, proto.Id.ToString());
        var material = new Material(vanilla) {
            name = $"{vanilla.name} ({proto.Id})",
            mainTexture = texture,
        };
        Log.Info($"[Geology & Reservoir Engineering] {proto.Id}: painted #{color.R:X2}{color.G:X2}{color.B:X2}.");
        return material;
    }

    private static Material? findVanillaMaterial(GameObject model) {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(includeInactive: true)) {
            foreach (Material material in renderer.sharedMaterials) {
                if (isVanilla(material)) {
                    return material;
                }
            }
        }
        return null;
    }

    private static bool isVanilla(Material? material)
        => material != null && material.mainTexture != null && material.mainTexture.name == VANILLA_TEXTURE_NAME;

    /// <summary>
    /// Puts the painted material in place of the vanilla one on every renderer of the model.
    /// A model the game reuses from its pool already has it, and is left as it is.
    /// </summary>
    private static void replaceVanillaMaterial(GameObject model, Material painted) {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(includeInactive: true)) {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++) {
                if (isVanilla(materials[i])) {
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

    /// <summary>The vanilla texture with the paint and the sign of this machine.</summary>
    private Texture2D paintTexture(Texture vanilla, ColorRgba color, string iconPath, string machineName) {
        float[] pixels = TexturePixels.Read(vanilla, out int width, out int height);
        MachinePaint.RepaintBlue(pixels, color.R / 255.0, color.G / 255.0, color.B / 255.0);
        if (tryReadIcon(iconPath, out float[] icon, out int iconWidth, out int iconHeight)) {
            MachinePaint.DrawSignIcon(pixels, width, height, icon, iconWidth, iconHeight);
        }
        else {
            Log.Warning($"[Geology & Reservoir Engineering] {machineName}: icon {iconPath} not found; the sign keeps the water drop.");
        }
        return TexturePixels.Write(pixels, width, height, vanilla, $"{VANILLA_TEXTURE_NAME} ({machineName})");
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
