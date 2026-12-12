using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.WellPumps;
using Mafi.Core.Prototypes;
using Mafi.Core.Terrain;
using Mafi.Core.Terrain.Generation;
using Mafi.Localization;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.Ui.Library.Inspectors;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;
using GeologyReservoirEngineering.Data;
using GeologyReservoirEngineering.Logic;
using GeologyReservoirEngineering.Runtime;

namespace GeologyReservoirEngineering.Ui;

/// <summary>
/// Adds the deposit panels to the game's machine window, below "Reserve status":
/// <list type="bullet">
/// <item>on an injection pump, <b>Deposit recharge</b> (each deposit under the pump: status,
/// maximum recharge, what its wells take out, net balance) and <b>Wells on this deposit</b>;</item>
/// <item>on the natural gas well, <b>Deposit balance</b> (extraction, recharge, net balance,
/// estimated depletion, other wells) and <b>Recharged by</b> (the injection pumps on its
/// deposit).</item>
/// </list>
///
/// The game opens every machine, wells and this mod's pumps included, in one window class,
/// <c>Mafi.Unity.Ui.Inspectors.MachineInspector</c>, which is internal and derives from the public
/// <see cref="BaseInspector{TEntity}"/> of <see cref="Machine"/> (IL, Mafi.Unity 0.8.8:
/// <c>InspectorsManager</c> picks the inspector registered for the nearest base type of the
/// entity). The game builds one window per class and reuses it for every machine it shows, so
/// the panels are added once, when the window is constructed, and each one shows or hides
/// itself according to the machine being inspected.
///
/// The game has no public hook into that construction, so one Harmony postfix runs after the
/// window's constructor (the only Harmony use here, listed in the README). Everything inside it
/// is public API of Mafi.Unity: <see cref="BaseInspector{TEntity}.AddPanelWithHeader(UiComponent[])"/>
/// appends a panel to the window's body, and the game's own components (<see cref="Label"/>,
/// <see cref="Display"/>, <see cref="Icon"/>, <see cref="Row"/>) give the panels the game's look
/// with no image of this mod. Values update through the components' <c>ObserveValue</c>,
/// <c>ObserveState</c> and <c>ObserveVisible</c>, which the game evaluates at its
/// synchronization point with the simulation.
///
/// A failure while building or updating the panels is logged once and leaves the window
/// without them: it must never break the game's machine window.
///
/// Confidence: probable. The types and members were read from the IL and metadata of Mafi.Unity
/// 0.8.8, and the approach matches how another published mod (Boost++) extends the same window.
/// Not yet tested in game.
/// </summary>
internal static class DepositPanels {

    private const string FEATURE = "deposit panels in the machine window";

    /// <summary>The game's machine window (internal; Mafi.Unity 0.8.8).</summary>
    private const string MACHINE_INSPECTOR_TYPE = "Mafi.Unity.Ui.Inspectors.MachineInspector";

    /// <summary>Deposits listed under one pump: the water injection pump recognizes four types.</summary>
    private const int MAX_DEPOSIT_ROWS = 4;

    /// <summary>Wells or pumps listed before "and N more".</summary>
    private const int MAX_ENTITY_ROWS = 6;

    /// <summary>How often, in milliseconds, the panels recompute their numbers.</summary>
    private const int REFRESH_INTERVAL_MS = 250;

    private static bool s_failed;

    /// <summary>Patches the machine window's constructor, after checking that it is the one expected.</summary>
    public static void Apply(Harmony harmony) {
        if (!GameMembers.TryGetType(MACHINE_INSPECTOR_TYPE, FEATURE, out Type inspectorType)) {
            return;
        }
        if (!typeof(BaseInspector<Machine>).IsAssignableFrom(inspectorType)) {
            Log.Warning($"[Geology & Reservoir Engineering] {MACHINE_INSPECTOR_TYPE} no longer inspects Machine. Skipping: {FEATURE}.");
            return;
        }
        if (!GameMembers.TryGetOnlyConstructor(inspectorType, FEATURE, out ConstructorInfo constructor)) {
            return;
        }
        var postfix = new HarmonyMethod(typeof(DepositPanels).GetMethod(nameof(constructorPostfix), BindingFlags.Static | BindingFlags.NonPublic));
        if (GameMembers.TryPatch(harmony, constructor, postfix, FEATURE)) {
            Log.Info($"[Geology & Reservoir Engineering] Patched {MACHINE_INSPECTOR_TYPE} constructor: {FEATURE}.");
        }
    }

    private static void constructorPostfix(object __instance) {
        if (s_failed) {
            return;
        }
        try {
            build((BaseInspector<Machine>)__instance);
        }
        catch (Exception e) {
            fail(e);
        }
    }

    /// <summary>Logs once and turns the panels off for the rest of the session.</summary>
    internal static void fail(Exception e) {
        if (!s_failed) {
            s_failed = true;
            Log.Warning($"[Geology & Reservoir Engineering] {FEATURE} turned off: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void build(BaseInspector<Machine> inspector) {
        var state = new PanelState(inspector);
        PumpPanels.Add(inspector, state);
        WellPanels.Add(inspector, state);
    }

    /// <summary>
    /// The numbers of the machine shown now, recomputed at most every
    /// <see cref="REFRESH_INTERVAL_MS"/> and whenever the window shows another machine.
    /// </summary>
    internal sealed class PanelState {

        private readonly BaseInspector<Machine> m_inspector;
        private Machine? m_entity;
        private int m_refreshedAt;
        private PumpView m_pump = PumpView.Empty;
        private WellView m_well = WellView.Empty;

        public PanelState(BaseInspector<Machine> inspector) {
            m_inspector = inspector;
        }

        public Machine? Entity => m_inspector.Entity;

        public PumpView Pump {
            get {
                refreshIfStale();
                return m_pump;
            }
        }

        public WellView Well {
            get {
                refreshIfStale();
                return m_well;
            }
        }

        public bool ShowsPump => !s_failed && Entity is InjectionPump;

        public bool ShowsNaturalGasWell => !s_failed && Entity is WellPump well && well.Prototype.Id == ModIds.Machines.NaturalGasWell;

        private void refreshIfStale() {
            Machine? entity = Entity;
            int now = Environment.TickCount;
            if (ReferenceEquals(entity, m_entity) && unchecked(now - m_refreshedAt) < REFRESH_INTERVAL_MS) {
                return;
            }
            m_entity = entity;
            m_refreshedAt = now;
            DepositSurvey? survey = DepositSurvey.Current;
            try {
                m_pump = entity is InjectionPump pump && survey != null ? PumpView.Of(pump, survey) : PumpView.Empty;
                m_well = entity is WellPump well && survey != null ? WellView.Of(well, survey) : WellView.Empty;
            }
            catch (Exception e) {
                fail(e);
                m_pump = PumpView.Empty;
                m_well = WellView.Empty;
            }
        }
    }

    // ---- What the panels show, computed from the survey -------------------------------------

    /// <summary>One deposit under an injection pump.</summary>
    internal sealed class DepositRow {
        public LocStrFormatted Name;
        public Option<IProtoWithIcon> Icon;
        public LocStrFormatted Status;
        public DisplayState StatusState;
        public LocStrFormatted Recharge = LocStrFormatted.Empty;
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
    }

    internal sealed class PumpView {
        public static readonly PumpView Empty = new();
        public readonly List<DepositRow> Deposits = new();
        public readonly List<EntityRow> Wells = new();

        public static PumpView Of(InjectionPump pump, DepositSurvey survey) {
            var view = new PumpView();
            foreach (IVirtualTerrainResource deposit in pump.FindAllRechargeableResources()) {
                List<WellPump> wells = survey.WellsOn(deposit);
                view.Deposits.Add(depositRow(pump, deposit, wells, survey));
                foreach (WellPump well in wells) {
                    view.Wells.Add(wellRow(well));
                }
            }
            return view;
        }

        private static DepositRow depositRow(InjectionPump pump, IVirtualTerrainResource deposit, List<WellPump> wells, DepositSurvey survey) {
            double extraction = 0;
            foreach (WellPump well in wells) {
                extraction += DepositSurvey.ExtractionPerMonth(well);
            }
            DepositBalanceResult balance = survey.BalanceOf(deposit);
            bool isFull = deposit.Quantity >= deposit.Capacity;
            bool recharging = !isFull && pump.IsEnabled && pump.CurrentState == Machine.State.Working;
            return new DepositRow {
                Name = deposit.Product.Strings.Name,
                Icon = Option<IProtoWithIcon>.Some(deposit.Product.Product),
                Status = isFull ? DepositPanelTexts.Full : recharging ? DepositPanelTexts.Recharging : DepositPanelTexts.NotRecharging,
                StatusState = isFull ? DisplayState.Neutral : recharging ? DisplayState.Positive : DisplayState.Warning,
                Recharge = DepositPanelTexts.PerMonth(DepositSurvey.MaxRechargePerMonth(deposit)),
                Extraction = DepositPanelTexts.PerMonth(-extraction),
                Net = DepositPanelTexts.PerMonth(balance.NetPerMonth),
                NetState = balance.NetPerMonth < 0 ? DisplayState.Warning : DisplayState.Positive,
            };
        }

        private static EntityRow wellRow(WellPump well) {
            bool working = well.IsEnabled && well.CurrentState == Machine.State.Working;
            return new EntityRow {
                Name = well.Prototype.Strings.Name,
                Status = working ? DepositPanelTexts.Working : DepositPanelTexts.NotWorking,
                StatusState = working ? DisplayState.Positive : DisplayState.Inactive,
                Rate = DepositPanelTexts.PerMonth(-DepositSurvey.ExtractionPerMonth(well)),
            };
        }
    }

    internal sealed class WellView {
        public static readonly WellView Empty = new();
        public bool HasDeposit;
        public LocStrFormatted Extraction = LocStrFormatted.Empty;
        public LocStrFormatted Recharge = LocStrFormatted.Empty;
        public LocStrFormatted Net = LocStrFormatted.Empty;
        public DisplayState NetState;
        public LocStrFormatted Depletion = LocStrFormatted.Empty;
        public LocStrFormatted OtherWells = LocStrFormatted.Empty;
        public readonly List<EntityRow> Pumps = new();

        public static WellView Of(WellPump well, DepositSurvey survey) {
            IVirtualTerrainResource? deposit = survey.DepositOf(well);
            if (deposit == null) {
                return Empty;
            }
            List<WellPump> wells = survey.WellsOn(deposit);
            double extraction = 0;
            foreach (WellPump other in wells) {
                extraction += DepositSurvey.ExtractionPerMonth(other);
            }
            DepositBalanceResult balance = survey.BalanceOf(deposit);
            var view = new WellView {
                HasDeposit = true,
                Extraction = DepositPanelTexts.PerMonth(-extraction),
                Recharge = DepositPanelTexts.PerMonth(balance.EffectiveRechargePerMonth),
                Net = DepositPanelTexts.PerMonth(balance.NetPerMonth),
                NetState = balance.NetPerMonth < 0 ? DisplayState.Warning : DisplayState.Positive,
                Depletion = DepositPanelTexts.Depletion(balance.MonthsToDepletion),
                OtherWells = new LocStrFormatted(Math.Max(0, wells.Count - 1).ToString()),
            };
            bool isFull = deposit.Quantity >= deposit.Capacity;
            foreach (InjectionPump pump in survey.PumpsOn(deposit)) {
                bool recharging = !isFull && pump.IsEnabled && pump.CurrentState == Machine.State.Working;
                view.Pumps.Add(new EntityRow {
                    Name = pump.Prototype.Strings.Name,
                    Status = isFull ? DepositPanelTexts.Full : recharging ? DepositPanelTexts.Recharging : DepositPanelTexts.NotRecharging,
                    StatusState = isFull ? DisplayState.Neutral : recharging ? DisplayState.Positive : DisplayState.Warning,
                });
            }
            return view;
        }
    }

    // ---- Building blocks with the game's components --------------------------------------------

    /// <summary>A label that fills the row, followed by a value display.</summary>
    internal static Row LabelAndValue(LocStr label, Func<LocStrFormatted> value, Func<DisplayState> state) {
        var row = new Row(2.pt());
        row.AlignItemsCenter();
        row.Add(new Label(label).FlexGrow(1));
        row.Add(new Display().ObserveValue(value).ObserveState(state));
        return row;
    }

    /// <summary>
    /// Up to <see cref="MAX_ENTITY_ROWS"/> rows of wells or pumps, then "and N more", or "None"
    /// when the list is empty.
    /// </summary>
    internal static Column EntityList(BaseInspector<Machine> inspector, Func<List<EntityRow>> rows, bool withRate) {
        var column = new Column(2.pt());
        for (int i = 0; i < MAX_ENTITY_ROWS; i++) {
            int index = i;
            EntityRow? at() {
                List<EntityRow> list = rows();
                return index < list.Count ? list[index] : null;
            }
            var row = new Row(2.pt());
            row.AlignItemsCenter();
            row.Add(new Label(LocStrFormatted.Empty).ObserveValue(() => at()?.Name ?? LocStrFormatted.Empty).FlexGrow(1));
            row.Add(new Display().ObserveValue(() => at()?.Status ?? LocStrFormatted.Empty)
                .ObserveState(() => at()?.StatusState ?? DisplayState.Neutral));
            if (withRate) {
                row.Add(new Display().ObserveValue(() => at()?.Rate ?? LocStrFormatted.Empty).ObserveState(() => DisplayState.Warning));
            }
            column.Add(row.ObserveVisible(inspector.MainBody, () => at() != null));
        }
        column.Add(new Label(LocStrFormatted.Empty)
            .ObserveValue(() => DepositPanelTexts.More(rows().Count - MAX_ENTITY_ROWS))
            .ObserveVisible(inspector.MainBody, () => rows().Count > MAX_ENTITY_ROWS));
        column.Add(new Label(DepositPanelTexts.None).ObserveVisible(inspector.MainBody, () => rows().Count == 0));
        return column;
    }

    internal static int MaxDepositRows => MAX_DEPOSIT_ROWS;
}
