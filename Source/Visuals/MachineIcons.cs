using System;
using System.Collections.Generic;
using GeologyReservoirEngineering.Data;
using GeologyReservoirEngineering.Logic;
using Mafi;
using Mafi.Core.Prototypes;
using Mafi.Unity;
using UnityEngine;

namespace GeologyReservoirEngineering.Visuals;

/// <summary>
/// Gives each building of <see cref="MachineLooks"/> its own icon, in the colours it has in the
/// world: the vanilla building's icon with its blue paint repainted like the building.
///
/// <b>Why.</b> The game gives a mod's building no usable generated icon (the generated path
/// starts with "TODO", see <c>Data/VanillaIcons</c>), and a mod cannot generate one the way the
/// game's developers do. The buildings' prototypes therefore point to their own icon path
/// (<see cref="ModIcons.Of"/>), a path that exists in no asset bundle, and this class supplies
/// the picture for it.
///
/// <b>How the game is reached.</b> <c>AssetsDb.SetRuntimeOverride(path, asset)</c> (public,
/// Mafi.Unity 0.8.8) registers an asset under a path. <c>AssetsDb.TryGetSharedAsset</c> looks in
/// those overrides first, and <c>GetSharedSprite</c>, which the toolbar, the research screen, the
/// blueprints and the construction menus use for building icons, builds its sprite from that
/// lookup and caches it by path. The override must therefore be in place before the interface
/// first asks for the icon: <see cref="Register"/> runs from the mod's <c>Initialize</c>, which
/// the game calls before it creates the game's services and interface
/// (<c>GameBuilder.initializeGame</c>: <c>InitializeModsOrThrow</c>, then
/// <c>InstantiateAllAndLock</c>). No Harmony patch and no reflection.
///
/// <b>What it changes.</b> For each building, the vanilla icon (<c>Data/VanillaIcons</c>) is read
/// back through a render texture (<see cref="TexturePixels"/>), repainted with
/// <see cref="MachinePaint.RepaintBlue"/> using the icon's own <see cref="PaintProfile"/> (a lit
/// render is more saturated than the model's texture), and registered under the building's icon
/// path. If a building's colour cannot be found, its path gets the vanilla icon unchanged; if this
/// class fails entirely, the game shows its "Coming soon" picture. Each case is logged.
///
/// The game clears its sprite cache at every scene change (<c>Main.cleanupRootScene</c> calls
/// <c>AssetsDb.ClearCachedAssets</c>) but never its runtime overrides, so the icons are rebuilt
/// for each game session, with that session's colours, and reused when a building's colour has
/// not changed. A replaced icon is destroyed: the sprite built from it was dropped with the
/// cache. Nine 256 × 256 pictures with mipmaps; nothing is saved or written to disk.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026). Read
/// from the IL of Mafi.Unity and Mafi.Core 0.8.8; icons and their paint measured on the game's
/// asset bundle layoutentity_848f.
/// </summary>
internal static class MachineIcons {

    /// <summary>An icon this class made, and the colour it was made with.</summary>
    private sealed class Icon {

        public readonly ColorRgba Color;
        public readonly Texture2D Texture;

        public Icon(ColorRgba color, Texture2D texture) {
            Color = color;
            Texture = texture;
        }
    }

    /// <summary>The repainted icon of each building, kept between game sessions.</summary>
    private static readonly Dictionary<Proto.ID, Icon> s_icons = new();

    /// <summary>
    /// Registers every building's icon with the game. Call on Unity's main thread, before the
    /// interface is built. One building that fails does not stop the others.
    /// </summary>
    public static void Register(AssetsDb assetsDb, ProtosDb protosDb) {
        var vanillaPixels = new Dictionary<MachineLooks.VanillaModel, VanillaIcon?>();
        int registered = 0;
        foreach (KeyValuePair<Proto.ID, MachineLooks.Look> entry in MachineLooks.All) {
            try {
                if (registerOne(assetsDb, protosDb, entry.Key, entry.Value, vanillaPixels)) {
                    registered++;
                }
            }
            catch (Exception e) {
                Log.Warning($"[Geology & Reservoir Engineering] {entry.Key}: icon failed: {e.GetType().Name}: {e.Message}");
            }
        }
        Log.Info($"[Geology & Reservoir Engineering] Machine icons registered: {registered} of {MachineLooks.All.Count}.");
    }

    /// <summary>A vanilla icon and its pixels, read once per model.</summary>
    private sealed class VanillaIcon {

        public readonly Texture2D Texture;
        public readonly float[] Pixels;
        public readonly int Width, Height;

        public VanillaIcon(Texture2D texture) {
            Texture = texture;
            Pixels = TexturePixels.Read(texture, out Width, out Height);
        }
    }

    /// <summary>Registers one building's icon; false (logged) when it cannot.</summary>
    private static bool registerOne(AssetsDb assetsDb, ProtosDb protosDb, Proto.ID id, MachineLooks.Look look,
        Dictionary<MachineLooks.VanillaModel, VanillaIcon?> vanillaPixels) {
        if (!vanillaPixels.TryGetValue(look.Model, out VanillaIcon? vanilla)) {
            vanilla = readVanilla(assetsDb, look.Model);
            vanillaPixels[look.Model] = vanilla;
        }
        if (vanilla == null) {
            Log.Warning($"[Geology & Reservoir Engineering] {id}: vanilla icon {VanillaIcons.Of(look.Model.VanillaMachine)} not found; the game will show its placeholder.");
            return false;
        }

        string path = ModIcons.Of(id);
        if (!protosDb.TryGetProto(id, out Proto proto)
            || !MachineLooks.TryGetColor(protosDb, proto, look, out ColorRgba color, out _)) {
            Log.Warning($"[Geology & Reservoir Engineering] {id}: colour not found; using the vanilla icon.");
            assetsDb.SetRuntimeOverride(path, vanilla.Texture);
            if (s_icons.TryGetValue(id, out Icon? stale)) {
                UnityEngine.Object.Destroy(stale.Texture);
                s_icons.Remove(id);
            }
            return true;
        }

        if (s_icons.TryGetValue(id, out Icon? existing) && existing.Color.Equals(color)) {
            if (!assetsDb.TryGetRuntimeOverride(path, out UnityEngine.Object current) || current != existing.Texture) {
                assetsDb.SetRuntimeOverride(path, existing.Texture);
            }
            return true;
        }

        float[] pixels = (float[])vanilla.Pixels.Clone();
        MachinePaint.RepaintBlue(pixels, look.Model.IconPaint, color.R / 255.0, color.G / 255.0, color.B / 255.0);
        Texture2D texture = TexturePixels.Write(pixels, vanilla.Width, vanilla.Height, vanilla.Texture, $"{vanilla.Texture.name} ({id})");
        assetsDb.SetRuntimeOverride(path, texture);
        if (existing != null) {
            UnityEngine.Object.Destroy(existing.Texture);
        }
        s_icons[id] = new Icon(color, texture);
        return true;
    }

    private static VanillaIcon? readVanilla(AssetsDb assetsDb, MachineLooks.VanillaModel model) {
        string path = VanillaIcons.Of(model.VanillaMachine);
        if (!assetsDb.TryGetSharedAsset(path, out Texture2D texture, suppressErrors: true, doNotCache: false) || texture == null) {
            return null;
        }
        return new VanillaIcon(texture);
    }
}
