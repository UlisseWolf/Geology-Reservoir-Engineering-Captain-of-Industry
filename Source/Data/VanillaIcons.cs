using Mafi.Core.Factory.Machines;

namespace GeologyReservoirEngineering.Data;

/// <summary>
/// Toolbar icons of vanilla buildings, for this mod's buildings that reuse their models.
///
/// The game gives every building without a custom icon the generated icon
/// <c>{root}/LayoutEntity/{id}.png</c> (<c>LayoutEntityProto.Gfx.Initialize</c>, IL of Mafi.Core
/// 0.8.8). The root comes from <c>Proto.Gfx.GetGeneratedIconPathRoot</c>: "Assets/Unity/Generated/Icons"
/// for the base game, "Assets/Dlcs/…/Generated/Icons" for a DLC, and "TODO" for any other mod. So
/// a mod's building with no custom icon points to a file that does not exist, and the toolbar
/// shows the game's "Coming soon" picture instead. The game's developers generate those icons
/// when they build the game; a mod cannot.
///
/// This mod's buildings therefore use, by path, the generated icon of the vanilla building whose
/// model they reuse. The icons are in the game's asset bundle <c>layoutentity_848f</c>; nothing is
/// copied into this repository. The icon shows the vanilla colours, not the colours that
/// <c>Visuals/MachinePainter</c> gives the buildings. The same icon is shown wherever the game
/// shows the building: toolbar, research nodes that unlock it, blueprints and construction menus.
///
/// The path is written out rather than read from the vanilla prototype
/// (<c>Graphics.IconPath</c>) because the game sets a generated icon's path only in
/// <c>Gfx.Initialize</c>, which runs after every mod has registered its prototypes
/// (<c>ProtosDb.LockAndInitializeProtos</c>); while this mod registers its own, the vanilla path is
/// still empty.
///
/// If a future game version moves the icons, the game falls back to the "Coming soon" picture
/// without logging anything (<c>AssetsDb.GetSharedSprite</c> asks for the icon with errors
/// suppressed).
///
/// Confidence: probable (path format from the IL, files seen in the asset bundle). Not yet tested
/// in game.
/// </summary>
internal static class VanillaIcons {

    /// <summary>Generated icon of a base-game building (<c>LayoutEntityProto.Gfx.Initialize</c>, Mafi.Core 0.8.8).</summary>
    private const string GENERATED_LAYOUT_ENTITY_ICON = "Assets/Unity/Generated/Icons/LayoutEntity/{0}.png";

    /// <summary>The generated toolbar icon of a base-game machine, such as <c>Ids.Machines.LandWaterPump</c>.</summary>
    public static string Of(MachineProto.ID vanillaMachine)
        => string.Format(GENERATED_LAYOUT_ENTITY_ICON, vanillaMachine.Value);
}
