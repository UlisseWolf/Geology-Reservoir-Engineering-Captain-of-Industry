using System.Collections.Generic;
using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Prototypes;
using Mafi.Core.Terrain.Generation;
using Mafi.Localization;
using Mafi.Unity.UiToolkit.Library;
using GeologyReservoirEngineering.Logic;
using GeologyReservoirEngineering.Runtime;

namespace GeologyReservoirEngineering.Ui;

/// <summary>One deposit under an injection pump, as the <b>Deposit recharge</b> panel shows it.</summary>
internal sealed class DepositRow {
    public LocStrFormatted Name;
    public Option<IProtoWithIcon> Icon;
    public LocStrFormatted Status;
    public DisplayState StatusState;
    public LocStrFormatted Recharge = LocStrFormatted.Empty;
    public DisplayState RechargeState;
    public LocStrFormatted Extraction = LocStrFormatted.Empty;
    public LocStrFormatted Net = LocStrFormatted.Empty;
    public DisplayState NetState;
}

/// <summary>A well or a pump in a list.</summary>
internal sealed class EntityRow {
    public LocStrFormatted Name;
    public LocStrFormatted Status;
    public DisplayState StatusState;
    public LocStrFormatted Rate = LocStrFormatted.Empty;
    public DisplayState RateState;
}

/// <summary>Shared rules for the status shown next to a deposit or a pump.</summary>
internal static class DepositStatus {

    /// <summary>
    /// A deposit is <i>Full</i> at capacity, <i>Recharging</i> while a pump on it is working,
    /// else <i>Not recharging</i> (pumps paused, without input or power).
    /// </summary>
    public static (LocStrFormatted Text, DisplayState State) Of(IVirtualTerrainResource deposit, bool pumpWorking) {
        if (deposit.Quantity >= deposit.Capacity) {
            return (DepositPanelTexts.Full, DisplayState.Neutral);
        }
        return pumpWorking
            ? (DepositPanelTexts.Recharging, DisplayState.Positive)
            : (DepositPanelTexts.NotRecharging, DisplayState.Warning);
    }

    public static bool IsWorking(Machine machine) => machine.CurrentState == Machine.State.Working;

    /// <summary>The game also refills groundwater when it rains, which the balance does not include.</summary>
    public static bool IsGroundwater(IVirtualTerrainResource deposit) => deposit.Product.Id == Mafi.Core.IdsCore.Products.Groundwater;

    public static DisplayState Signed(double perMonth) =>
        perMonth < 0 ? DisplayState.Warning : perMonth > 0 ? DisplayState.Positive : DisplayState.Neutral;
}

/// <summary>What the injection pump's panels show.</summary>
internal sealed class PumpView {
    public static readonly PumpView Empty = new();
    public bool HasGroundwater;
    public readonly List<DepositRow> Deposits = new();
    public readonly List<EntityRow> Wells = new();

    public static PumpView Of(InjectionPump pump, DepositSurvey survey) {
        var view = new PumpView();
        foreach (IVirtualTerrainResource deposit in pump.FindAllRechargeableResources()) {
            List<WellPump> wells = survey.WellsOn(deposit);
            view.HasGroundwater |= DepositStatus.IsGroundwater(deposit);
            view.Deposits.Add(depositRow(pump, deposit, wells, survey));
            foreach (WellPump well in wells) {
                view.Wells.Add(wellRow(well));
            }
        }
        return view;
    }

    private static DepositRow depositRow(InjectionPump pump, IVirtualTerrainResource deposit, List<WellPump> wells, DepositSurvey survey) {
        DepositBalanceResult balance = survey.BalanceOf(deposit, wells);
        (LocStrFormatted status, DisplayState statusState) = DepositStatus.Of(deposit, DepositStatus.IsWorking(pump));
        return new DepositRow {
            Name = deposit.Product.Strings.Name,
            Icon = Option<IProtoWithIcon>.Some(deposit.Product.Product),
            Status = status,
            StatusState = statusState,
            Recharge = DepositPanelTexts.PerMonth(DepositSurvey.MaxRechargePerMonth(deposit)),
            RechargeState = statusState == DisplayState.Positive ? DisplayState.Positive : DisplayState.Neutral,
            Extraction = DepositPanelTexts.PerMonth(-DepositSurvey.ExtractionPerMonth(wells)),
            Net = DepositPanelTexts.PerMonth(balance.NetPerMonth),
            NetState = DepositStatus.Signed(balance.NetPerMonth),
        };
    }

    private static EntityRow wellRow(WellPump well) {
        bool working = DepositStatus.IsWorking(well);
        double rate = DepositSurvey.ExtractionPerMonth(well);
        return new EntityRow {
            Name = well.Prototype.Strings.Name,
            Status = working ? DepositPanelTexts.Working : DepositPanelTexts.NotWorking,
            StatusState = working ? DisplayState.Positive : DisplayState.Inactive,
            Rate = DepositPanelTexts.PerMonth(-rate),
            RateState = DepositStatus.Signed(-rate),
        };
    }
}

/// <summary>What a well's panels show; empty unless its deposit can be recharged.</summary>
internal sealed class WellView {
    public static readonly WellView Empty = new();
    public bool HasRechargeableDeposit;
    public bool IsGroundwater;
    public LocStrFormatted Extraction = LocStrFormatted.Empty;
    public LocStrFormatted Recharge = LocStrFormatted.Empty;
    public LocStrFormatted Net = LocStrFormatted.Empty;
    public DisplayState NetState;
    public LocStrFormatted Depletion = LocStrFormatted.Empty;
    public LocStrFormatted OtherWells = LocStrFormatted.Empty;
    public readonly List<EntityRow> Pumps = new();

    public static WellView Of(WellPump well, DepositSurvey survey) {
        IVirtualTerrainResource? deposit = survey.DepositOf(well);
        if (deposit == null || !GeologyRegenManager.TierOf(deposit.Product.Id).HasValue) {
            return Empty;
        }
        List<WellPump> wells = survey.WellsOn(deposit);
        DepositBalanceResult balance = survey.BalanceOf(deposit, wells);
        var view = new WellView {
            HasRechargeableDeposit = true,
            IsGroundwater = DepositStatus.IsGroundwater(deposit),
            Extraction = DepositPanelTexts.PerMonth(-DepositSurvey.ExtractionPerMonth(wells)),
            Recharge = DepositPanelTexts.PerMonth(balance.EffectiveRechargePerMonth),
            Net = DepositPanelTexts.PerMonth(balance.NetPerMonth),
            NetState = DepositStatus.Signed(balance.NetPerMonth),
            Depletion = DepositPanelTexts.Depletion(balance.MonthsToDepletion),
            OtherWells = new LocStrFormatted(System.Math.Max(0, wells.Count - 1).ToString()),
        };
        foreach (InjectionPump pump in survey.PumpsOn(deposit)) {
            (LocStrFormatted status, DisplayState statusState) = DepositStatus.Of(deposit, DepositStatus.IsWorking(pump));
            view.Pumps.Add(new EntityRow { Name = pump.Prototype.Strings.Name, Status = status, StatusState = statusState });
        }
        return view;
    }
}
