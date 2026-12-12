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
/// The icons are made once per game run and kept for the rest of it: the game keeps the sprites
/// it built from them in its cache across game sessions, so they must not be destroyed. That is
/// nine 256 × 256 pictures. Nothing is saved or written to disk.
///
/// Confidence: probable (read from the IL of Mafi.Unity and Mafi.Core 0.8.8; icons and their
/// paint measured on the game's asset bundle layoutentity_848f). Not yet tested in game.
/// </summary>
internal static class MachineIcons {

    /// <summary>The repainted icon of each building, made the first time and kept for the game run.</summary>
    private static readonly Dictionary<Proto.ID, Texture2D> s_icons = new();

    /// <summary>Registers every building's icon with the game. Call on Unity's main thread, before the interface is built.</summary>
    public static void Register(AssetsDb assetsDb, ProtosDb protosDb) {
        int registered = 0;
        foreach (KeyValuePair<Proto.ID, MachineLooks.Look> entry in MachineLooks.All) {
            if (!s_icons.TryGetValue(entry.Key, out Texture2D? icon)) {
                icon = createIcon(assetsDb, protosDb, entry.Key, entry.Value);
                if (icon == null) {
                    continue;
                }
                s_icons[entry.Key] = icon;
            }
            assetsDb.SetRuntimeOverride(ModIcons.Of(entry.Key), icon);
            registered++;
        }
        Log.Info($"[Geology & Reservoir Engineering] Machine icons registered: {registered} of {MachineLooks.All.Count}.");
    }

    /// <summary>The repainted icon, the vanilla one if the colour is unknown, or null (logged) if there is no vanilla icon.</summary>
    private static Texture2D? createIcon(AssetsDb assetsDb, ProtosDb protosDb, Proto.ID id, MachineLooks.Look look) {
        string vanillaPath = VanillaIcons.Of(look.Model.VanillaMachine);
        if (!assetsDb.TryGetSharedAsset(vanillaPath, out Texture2D vanilla, suppressErrors: true, doNotCache: false) || vanilla == null) {
            Log.Warning($"[Geology & Reservoir Engineering] {id}: vanilla icon {vanillaPath} not found; the game will show its placeholder.");
            return null;
        }
        if (!protosDb.TryGetProto(id, out Proto proto)
            || !MachineLooks.TryGetColor(protosDb, proto, look, out ColorRgba color, out _)) {
            Log.Warning($"[Geology & Reservoir Engineering] {id}: colour not found; using the vanilla icon.");
            return vanilla;
        }
        float[] pixels = TexturePixels.Read(vanilla, out int width, out int height);
        MachinePaint.RepaintBlue(pixels, look.Model.IconPaint, color.R / 255.0, color.G / 255.0, color.B / 255.0);
        return TexturePixels.Write(pixels, width, height, vanilla, $"{vanilla.name} ({id})", mipmaps: false);
    }
}
