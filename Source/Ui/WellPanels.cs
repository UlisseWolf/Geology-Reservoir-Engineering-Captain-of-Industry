using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.Ui.Library.Inspectors;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;

namespace GeologyReservoirEngineering.Ui;

/// <summary>
/// The two panels of a well whose deposit injection pumps can recharge: <b>Deposit balance</b>
/// and <b>Recharged by</b>. They show on the mod's natural gas and geothermal wells and on the
/// game's oil pump and groundwater pump, and stay hidden on any other well.
/// See <see cref="DepositPanels"/> for how they are added to the game's window.
/// </summary>
internal static class WellPanels {

    public static void Add(BaseInspector<Machine> inspector, PanelState state) {
        var balance = new Column(2.pt());
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.ExtractedByWells, () => state.Well.Extraction, () => DisplayState.Neutral));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.Recharge, () => state.Well.Recharge, () => DisplayState.Neutral));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.RainAverage, () => state.Well.Rain, () => DisplayState.Neutral)
            .ObserveVisible(inspector.MainBody, () => state.Well.IsGroundwater));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.NetBalance, () => state.Well.Net, () => state.Well.NetState));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.EstimatedDepletion, () => state.Well.Depletion, () => DisplayState.Neutral));
        balance.Add(DepositPanels.LabelAndValue(DepositPanelTexts.OtherWells, () => state.Well.OtherWells, () => DisplayState.Neutral));

        inspector.AddPanelWithHeader(balance)
            .Title(DepositPanelTexts.DepositBalance)
            .ObserveVisible(inspector.MainBody, () => state.ShowsWell && state.Well.HasRechargeableDeposit);

        var pumps = DepositPanels.EntityList(inspector, () => state.Well.Pumps, withRate: false);
        pumps.Add(new Label(DepositPanelTexts.MaximumPerDeposit).TinyFontSize());
        inspector.AddPanelWithHeader(pumps)
            .Title(DepositPanelTexts.RechargedBy)
            .ObserveVisible(inspector.MainBody, () => state.ShowsWell && state.Well.HasRechargeableDeposit);
    }
}
