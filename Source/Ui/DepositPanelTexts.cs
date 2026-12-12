using System;
using Mafi.Localization;
using GeologyReservoirEngineering.Logic;
using GeologyReservoirEngineering.Runtime;

namespace GeologyReservoirEngineering.Ui;

/// <summary>
/// The texts of the deposit panels, translated by the game's mod translation system: every ID
/// carries the mod-ID prefix and has an entry in each <c>Translations/&lt;lang&gt;.json</c>.
/// </summary>
internal static class DepositPanelTexts {

    /// <summary>The game writes negative values with an ASCII hyphen-minus (for example <c>Fix32.ToStringFractionReduced</c>).</summary>
    private const string MINUS = "-";

    public static readonly LocStr DepositRecharge = Loc.Str(
        "GeologyReservoirEngineering.PanelDepositRecharge", "Deposit recharge",
        "Title of the injection pump panel listing the deposits it recharges");

    public static readonly LocStr WellsOnDeposit = Loc.Str(
        "GeologyReservoirEngineering.PanelWellsOnDeposit", "Wells on this deposit",
        "Title of the injection pump panel listing the wells that extract from the same deposit");

    public static readonly LocStr DepositBalance = Loc.Str(
        "GeologyReservoirEngineering.PanelDepositBalance", "Deposit balance",
        "Title of the well panel with what goes in and out of its deposit");

    public static readonly LocStr RechargedBy = Loc.Str(
        "GeologyReservoirEngineering.PanelRechargedBy", "Recharged by",
        "Title of the well panel listing the injection pumps that recharge its deposit");

    public static readonly LocStr ExtractedByWells = Loc.Str(
        "GeologyReservoirEngineering.DepositExtractedByWells", "Extracted by wells",
        "Label: how much all the wells on a deposit take out per game month");

    public static readonly LocStr Recharge = Loc.Str(
        "GeologyReservoirEngineering.DepositRecharge", "Recharge",
        "Label: how much injection pumps put back into a deposit per game month");

    public static readonly LocStr NetBalance = Loc.Str(
        "GeologyReservoirEngineering.DepositNetBalance", "Net balance",
        "Label: recharge minus extraction of a deposit per game month");

    public static readonly LocStr EstimatedDepletion = Loc.Str(
        "GeologyReservoirEngineering.DepositEstimatedDepletion", "Estimated depletion",
        "Label: how long until the deposit is empty at the current pace");

    public static readonly LocStr OtherWells = Loc.Str(
        "GeologyReservoirEngineering.DepositOtherWells", "Other wells on this deposit",
        "Label: how many other wells extract from the same deposit");

    public static readonly LocStr Recharging = Loc.Str(
        "GeologyReservoirEngineering.DepositStatusRecharging", "Recharging",
        "Status: the injection pump is putting product back into this deposit");

    public static readonly LocStr Full = Loc.Str(
        "GeologyReservoirEngineering.DepositStatusFull", "Full",
        "Status: the deposit is at its capacity");

    public static readonly LocStr NotRecharging = Loc.Str(
        "GeologyReservoirEngineering.DepositStatusNotRecharging", "Not recharging",
        "Status: the injection pump is not working right now (no input, paused, no power)");

    public static readonly LocStr Working = Loc.Str(
        "GeologyReservoirEngineering.WellStatusWorking", "Working",
        "Status of a well in the list: it is extracting");

    public static readonly LocStr NotWorking = Loc.Str(
        "GeologyReservoirEngineering.WellStatusNotWorking", "Not working",
        "Status of a well in the list: it is not extracting right now");

    public static readonly LocStr NotDepleting = Loc.Str(
        "GeologyReservoirEngineering.DepositNotDepleting", "Not depleting",
        "Estimated depletion when the deposit is not shrinking");

    public static readonly LocStr Depleted = Loc.Str(
        "GeologyReservoirEngineering.DepositDepleted", "Depleted",
        "Estimated depletion when the deposit is already empty");

    public static readonly LocStr RainNotCounted = Loc.Str(
        "GeologyReservoirEngineering.GroundwaterRainNotCounted", "Rain also refills groundwater; it is not counted here.",
        "Note under the balance of a groundwater deposit: the game refills it when it rains, which the panel does not include");

    public static readonly LocStr None = Loc.Str(
        "GeologyReservoirEngineering.ListNone", "None",
        "Shown in an empty list of wells or pumps");

    public static readonly LocStr NoDeposit = Loc.Str(
        "GeologyReservoirEngineering.PumpNoDeposit", "No deposit this pump can recharge is under it.",
        "Shown in the deposit recharge panel of a pump that stands where there is nothing to recharge");

    private static readonly LocStr1 s_perMonth = Loc.Str1(
        "GeologyReservoirEngineering.PerMonth", "{0} / month",
        "A rate per game month, {0} is a signed number such as +30 or -36");

    private static readonly LocStr1 s_months = Loc.Str1(
        "GeologyReservoirEngineering.DurationMonths", "~{0} months",
        "Estimated depletion in game months, {0} is a number");

    private static readonly LocStr1 s_years = Loc.Str1(
        "GeologyReservoirEngineering.DurationYears", "~{0} years",
        "Estimated depletion in game years, {0} is a number");

    private static readonly LocStr1 s_more = Loc.Str1(
        "GeologyReservoirEngineering.ListMore", "and {0} more",
        "Last line of a list that shows only the first entries, {0} is how many are not shown");

    /// <summary>The note that the maximum is per deposit, shared with the pump's reserve panel.</summary>
    public static LocStr MaximumPerDeposit => InjectionPump.NotStackingNote;

    /// <summary>"+30 / month", "-36 / month", "0 / month", rounded to whole units.</summary>
    public static LocStrFormatted PerMonth(double value) {
        long rounded = (long)Math.Round(value, MidpointRounding.AwayFromZero);
        string number = rounded > 0 ? "+" + rounded : rounded < 0 ? MINUS + (-rounded) : "0";
        return s_perMonth.Format(number);
    }

    public static LocStrFormatted Depletion(double? months) {
        if (!months.HasValue) {
            return NotDepleting;
        }
        if (months.Value <= 0) {
            return Depleted;
        }
        (int value, bool isYears) = Logic.DepositBalance.MonthsOrYears(months.Value);
        return (isYears ? s_years : s_months).Format(value.ToString("N0"));
    }

    public static LocStrFormatted More(int count) => s_more.Format(count.ToString());
}
