using Mafi.Core.Prototypes;

namespace GeologyReservoirEngineering.Data;

/// <summary>
/// The icon path of each building of this mod that reuses a vanilla model. No asset bundle holds
/// these paths: <c>Visuals/MachineIcons</c> registers a repainted copy of the vanilla icon under
/// each of them while the game runs (<c>AssetsDb.SetRuntimeOverride</c>). The game reads the path
/// from the prototype's custom icon (<c>LayoutEntityProto.Gfx.IconPath</c>) and loads it through
/// <c>AssetsDb.GetSharedSprite</c>, which checks those overrides first.
/// </summary>
internal static class ModIcons {

    /// <summary>Prefix of the icon paths; the mod ID keeps them apart from other mods' paths.</summary>
    private const string ICON_PATH = "Assets/GeologyReservoirEngineering/Icons/{0}.png";

    public static string Of(Proto.ID building) => string.Format(ICON_PATH, building.Value);
}
