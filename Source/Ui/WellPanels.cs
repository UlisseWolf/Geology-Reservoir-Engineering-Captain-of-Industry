using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.Ui.Library.Inspectors;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;

namespace GeologyReservoirEngineering.Ui;

/// <summary>
/// The two panels of the natural gas well: <b>Deposit balance</b> and <b>Recharged by</b>.
/// See <see cref="DepositPanels"/> for how they are added to the game's window.
/// </summary>
internal static class WellPanels {

    public static void Add(BaseInspector<Machine> inspector, DepositPanels.PanelState state) {
        var balance = new Column(2.pt());
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.ExtractedByWells, () => state.Well.Extraction, () => DisplayState.Warning));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.Recharge, () => state.Well.Recharge, () => DisplayState.Positive));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.NetBalance, () => state.Well.Net, () => state.Well.NetState));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.EstimatedDepletion, () => state.Well.Depletion, () => DisplayState.Neutral));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.OtherWells, () => state.Well.OtherWells, () => DisplayState.Neutral));

        inspector.AddPanelWithHeader(balance)
            .Title(DepositPanelTexts.DepositBalance)
            .ObserveVisible(inspector.MainBody, () => state.ShowsNaturalGasWell && state.Well.HasDeposit);

        var pumps = DepositPanels.EntityList(inspector, () => state.Well.Pumps, withRate: false);
        pumps.Add(new Label(DepositPanelTexts.MaximumPerDeposit).TinyFontSize());
        inspector.AddPanelWithHeader(pumps)
            .Title(DepositPanelTexts.RechargedBy)
            .ObserveVisible(inspector.MainBody, () => state.ShowsNaturalGasWell && state.Well.HasDeposit);
    }
}
