using System.Reflection;
using Mafi;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Prototypes;
using Mafi.Localization;

namespace GeologyReservoirEngineering.Data;

/// <summary>
/// The reserve-panel texts of this mod's four wells, translated into the player's language.
///
/// <c>WellPumpProto.ReserveDescription</c> is a plain string, copied once when the well is
/// registered and shown as is by <c>WellPump.Description</c>; the vanilla wells pass
/// <c>Loc.Str(...).TranslatedString</c> there. For a mod that is not enough: the game merges
/// mod translations (<c>LocalizationManager.MergeModTranslations</c>) only after every mod's
/// <c>RegisterPrototypes</c> has run (<c>GameBuilder.RegisterModsPrototypes</c>, IL of Mafi.Core
/// 0.8.8), so at registration a mod's own texts are still English in the first game of a session.
///
/// <see cref="Apply"/> therefore sets the field again from <c>IMod.RegisterDependencies</c>, which
/// the game calls after the merge and before the world is created or loaded. The field is public
/// but read-only, so it is written by reflection after checking its type; if that fails the wells
/// keep the text they were registered with. Like the vanilla wells, the text does not follow a
/// language change made while a game is running.
///
/// Confidence: probable. Merge order and field read from the IL of Mafi.Core 0.8.8; not yet tested
/// in game.
/// </summary>
internal static class WellReserveTexts {

    /// <summary>Public read-only field of <c>WellPumpProto</c> (IL, Mafi.Core 0.8.8).</summary>
    private const string RESERVE_DESCRIPTION_FIELD = nameof(WellPumpProto.ReserveDescription);

    public static readonly LocStr HighEnthalpy = Loc.Str(
        "GeologyReservoirEngineering.GeothermalWellHighEnthalpyReserve",
        "Shows the overall status of the high enthalpy geothermal reservoir. Left un-recharged, it will slowly deplete; an injection pump built nearby will recharge it over time.",
        "Reserve panel of the high enthalpy geothermal well");

    public static readonly LocStr MediumEnthalpy = Loc.Str(
        "GeologyReservoirEngineering.GeothermalWellMediumEnthalpyReserve",
        "Shows the overall status of the medium enthalpy geothermal reservoir. Left un-recharged, it will slowly deplete; an injection pump built nearby will recharge it over time.",
        "Reserve panel of the medium enthalpy geothermal well");

    public static readonly LocStr LowEnthalpy = Loc.Str(
        "GeologyReservoirEngineering.GeothermalWellLowEnthalpyReserve",
        "Shows the overall status of the low enthalpy geothermal reservoir. Left un-recharged, it will slowly deplete; an injection pump built nearby will recharge it over time.",
        "Reserve panel of the low enthalpy geothermal well");

    public static readonly LocStr NaturalGas = Loc.Str(
        "GeologyReservoirEngineering.NaturalGasWellReserve",
        "Shows the overall status of the natural gas deposit.",
        "Reserve panel of the natural gas well");

    public static void Apply(ProtosDb protosDb) {
        FieldInfo? field = typeof(WellPumpProto).GetField(RESERVE_DESCRIPTION_FIELD, BindingFlags.Instance | BindingFlags.Public);
        if (field == null || field.FieldType != typeof(string)) {
            Log.Warning($"[Geology & Reservoir Engineering] WellPumpProto.{RESERVE_DESCRIPTION_FIELD} is missing or changed; " +
                "the wells' reserve-panel texts stay in the language they were registered with.");
            return;
        }

        set(protosDb, field, ModIds.Machines.WellHighEnthalpy, HighEnthalpy);
        set(protosDb, field, ModIds.Machines.WellMediumEnthalpy, MediumEnthalpy);
        set(protosDb, field, ModIds.Machines.WellLowEnthalpy, LowEnthalpy);
        set(protosDb, field, ModIds.Machines.NaturalGasWell, NaturalGas);
    }

    private static void set(ProtosDb protosDb, FieldInfo field, Proto.ID wellId, LocStr text) {
        if (protosDb.TryGetProto(wellId, out WellPumpProto well)) {
            field.SetValue(well, text.TranslatedString);
        }
    }
}
