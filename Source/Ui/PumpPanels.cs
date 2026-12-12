using System.Collections.Generic;
using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Localization;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.Ui.Library.Inspectors;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;

namespace GeologyReservoirEngineering.Ui;

/// <summary>
/// The two panels of an injection pump: <b>Deposit recharge</b> and <b>Wells on this
/// deposit</b>. See <see cref="DepositPanels"/> for how they are added to the game's window.
/// </summary>
internal static class PumpPanels {

    public static void Add(BaseInspector<Machine> inspector, PanelState state) {
        var deposits = new Column(4.pt());
        for (int i = 0; i < DepositPanels.MAX_DEPOSIT_ROWS; i++) {
            deposits.Add(depositBlock(inspector, state, i));
        }
        deposits.Add(new Label(DepositPanelTexts.NoDeposit)
            .ObserveVisible(inspector.MainBody, () => state.Pump.Deposits.Count == 0));
        deposits.Add(new Label(DepositPanelTexts.MaximumPerDeposit).TinyFontSize());

        inspector.AddPanelWithHeader(deposits)
            .Title(DepositPanelTexts.DepositRecharge)
            .ObserveVisible(inspector.MainBody, () => state.ShowsPump);

        inspector.AddPanelWithHeader(DepositPanels.EntityList(inspector, () => state.Pump.Wells, withRate: true))
            .Title(DepositPanelTexts.WellsOnDeposit)
            .ObserveVisible(inspector.MainBody, () => state.ShowsPump);
    }

    /// <summary>One deposit: icon, name, status and maximum recharge; then extraction and net balance.</summary>
    private static Column depositBlock(BaseInspector<Machine> inspector, PanelState state, int index) {
        DepositRow? at() {
            List<DepositRow> list = state.Pump.Deposits;
            return index < list.Count ? list[index] : null;
        }

        var header = new Row(2.pt());
        header.AlignItemsCenter();
        header.Add(new Icon().ObserveValue(() => at()?.Icon ?? Option<Mafi.Core.Prototypes.IProtoWithIcon>.None));
        header.Add(new Label(LocStrFormatted.Empty).ObserveValue(() => at()?.Name ?? LocStrFormatted.Empty).FontBold().FlexGrow(1));
        header.Add(new Display().ObserveValue(() => at()?.Status ?? LocStrFormatted.Empty)
            .ObserveState(() => at()?.StatusState ?? DisplayState.Neutral));
        header.Add(new Display().ObserveValue(() => at()?.Recharge ?? LocStrFormatted.Empty)
            .ObserveState(() => at()?.RechargeState ?? DisplayState.Neutral));

        var block = new Column(2.pt());
        block.Add(header);
        block.Add(DepositPanels.LabelAndValue(DepositPanelTexts.ExtractedByWells,
            () => at()?.Extraction ?? LocStrFormatted.Empty, () => DisplayState.Neutral));
        block.Add(DepositPanels.LabelAndValue(DepositPanelTexts.RainAverage,
            () => at()?.Rain ?? LocStrFormatted.Empty, () => DisplayState.Neutral)
            .ObserveVisible(inspector.MainBody, () => at()?.IsGroundwater ?? false));
        block.Add(DepositPanels.LabelAndValue(DepositPanelTexts.NetBalance,
            () => at()?.Net ?? LocStrFormatted.Empty, () => at()?.NetState ?? DisplayState.Neutral));
        return block.ObserveVisible(inspector.MainBody, () => at() != null);
    }
}
