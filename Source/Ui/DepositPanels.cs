using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.WellPumps;
using Mafi.Localization;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.Ui.Library.Inspectors;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;
using GeologyReservoirEngineering.Data;
using GeologyReservoirEngineering.Runtime;

namespace GeologyReservoirEngineering.Ui;

/// <summary>
/// Adds the deposit panels to the game's machine window, after the game's own panels
/// ("Reserve status", "Global maintenance"):
/// <list type="bullet">
/// <item>on an injection pump, <b>Deposit recharge</b> and <b>Wells on this deposit</b>
/// (<see cref="PumpPanels"/>);</item>
/// <item>on a well extracting from a deposit that injection pumps can recharge (the mod's natural
/// gas and geothermal wells, the game's oil pump and groundwater pump), <b>Deposit balance</b> and
/// <b>Recharged by</b> (<see cref="WellPanels"/>).</item>
/// </list>
///
/// The game opens every machine, wells and this mod's pumps included, in one window class,
/// <c>Mafi.Unity.Ui.Inspectors.MachineInspector</c>, which is internal and derives from the public
/// <see cref="BaseInspector{TEntity}"/> of <see cref="Machine"/> (IL, Mafi.Unity 0.8.8:
/// <c>InspectorsManager</c> picks the inspector registered for the nearest base type of the
/// entity, and none is registered for <c>WellPump</c> or <c>InjectionPump</c>). A window is
/// reused for every machine it shows (a pinned one makes the game build another), so the panels
/// are added when each window is constructed, and each one shows or hides itself according to
/// the machine being inspected.
///
/// The game has no public hook into that construction, so one Harmony postfix runs after the
/// window's constructor (listed in the README). Everything inside it is public API of
/// Mafi.Unity: <see cref="BaseInspector{TEntity}.AddPanelWithHeader(UiComponent[])"/> appends a
/// panel to the window's body, and the game's own components (<see cref="Label"/>,
/// <see cref="Display"/>, <see cref="Icon"/>, <see cref="Row"/>) give the panels the game's look
/// with no image of this mod. Values update through the components' <c>ObserveValue</c>,
/// <c>ObserveState</c> and <c>ObserveVisible</c>, which the game evaluates in its UI sync update
/// (<c>UiRoot.SyncUpdate</c>), at its synchronization point with the simulation. Visibility uses
/// the window body as its runner: the updaters of a hidden component stop, so a panel that
/// watched its own visibility could never show again.
///
/// A failure while building or updating the panels is logged once and turns them off until the
/// game is restarted: it must never break the game's machine window.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026). The
/// types and members were read from the IL and metadata of Mafi.Unity 0.8.8; the patch target was
/// checked against the real assembly. Boost++ 1.4.1 adds its panel to the same window in the same
/// way (its assembly references <c>AddPanelWithHeader</c> and a constructor postfix).
/// </summary>
internal static class DepositPanels {

    private const string FEATURE = "deposit panels in the machine window";

    /// <summary>The game's machine window (internal; Mafi.Unity 0.8.8).</summary>
    private const string MACHINE_INSPECTOR_TYPE = "Mafi.Unity.Ui.Inspectors.MachineInspector";

    /// <summary>Deposits listed under one pump: the water injection pump recognizes four types.</summary>
    internal const int MAX_DEPOSIT_ROWS = 4;

    /// <summary>Wells or pumps listed before "and N more".</summary>
    internal const int MAX_ENTITY_ROWS = 6;

    private static bool s_failed;

    /// <summary>True once something went wrong: the panels stay hidden until the game restarts.</summary>
    internal static bool Failed => s_failed;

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
            Log.Info($"[Geology & Reservoir Engineering] {MACHINE_INSPECTOR_TYPE} constructor patched: {FEATURE}.");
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
            Fail(e);
        }
    }

    /// <summary>
    /// Kept out of line so that a game update that breaks one of the components it uses fails
    /// when this method is compiled, inside the postfix's try, not when the postfix is.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void build(BaseInspector<Machine> inspector) {
        var state = new PanelState(inspector);
        PumpPanels.Add(inspector, state);
        WellPanels.Add(inspector, state);
    }

    /// <summary>Logs once and hides the panels until the game is restarted.</summary>
    internal static void Fail(Exception e) {
        if (!s_failed) {
            s_failed = true;
            Log.Warning($"[Geology & Reservoir Engineering] {FEATURE} turned off: {e.GetType().Name}: {e.Message}");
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
            column.Add(entityRow(inspector, rows, i, withRate));
        }
        column.Add(new Label(LocStrFormatted.Empty)
            .ObserveValue(() => DepositPanelTexts.More(rows().Count - MAX_ENTITY_ROWS))
            .ObserveVisible(inspector.MainBody, () => rows().Count > MAX_ENTITY_ROWS));
        column.Add(new Label(DepositPanelTexts.None).ObserveVisible(inspector.MainBody, () => rows().Count == 0));
        return column;
    }

    private static Row entityRow(BaseInspector<Machine> inspector, Func<List<EntityRow>> rows, int index, bool withRate) {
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
            row.Add(new Display().ObserveValue(() => at()?.Rate ?? LocStrFormatted.Empty)
                .ObserveState(() => at()?.RateState ?? DisplayState.Neutral));
        }
        return row.ObserveVisible(inspector.MainBody, () => at() != null);
    }
}

/// <summary>
/// The numbers of the machine a window shows, recomputed at most every
/// <see cref="REFRESH_INTERVAL_MS"/> and whenever the window shows another machine.
/// </summary>
internal sealed class PanelState {

    /// <summary>How often, in milliseconds, the panels recompute their numbers.</summary>
    private const int REFRESH_INTERVAL_MS = 250;

    private readonly BaseInspector<Machine> m_inspector;
    private Machine? m_entity;
    private int m_refreshedAt;
    private PumpView m_pump = PumpView.Empty;
    private WellView m_well = WellView.Empty;

    public PanelState(BaseInspector<Machine> inspector) {
        m_inspector = inspector;
    }

    private Machine? entity => m_inspector.Entity;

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

    public bool ShowsPump => !DepositPanels.Failed && entity is InjectionPump;

    public bool ShowsWell => !DepositPanels.Failed && entity is WellPump;

    private void refreshIfStale() {
        Machine? current = entity;
        int now = Environment.TickCount;
        if (ReferenceEquals(current, m_entity) && unchecked(now - m_refreshedAt) < REFRESH_INTERVAL_MS) {
            return;
        }
        m_entity = current;
        m_refreshedAt = now;
        DepositSurvey? survey = DepositSurvey.Current;
        try {
            m_pump = current is InjectionPump pump && survey != null ? PumpView.Of(pump, survey) : PumpView.Empty;
            m_well = current is WellPump well && survey != null ? WellView.Of(well, survey) : WellView.Empty;
        }
        catch (Exception e) {
            DepositPanels.Fail(e);
            m_pump = PumpView.Empty;
            m_well = WellView.Empty;
        }
    }
}
