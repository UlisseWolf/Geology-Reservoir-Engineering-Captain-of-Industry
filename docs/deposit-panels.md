# Deposit panels

The game's machine window shows a deposit's reserve ("Reserve status"), but not
what fills it and what empties it. The mod adds panels below "Reserve status",
built with the game's own UI components, so they look like the rest of the
window. They add nothing to saves.

## Injection pumps

**Deposit recharge**: one block per deposit under the pump (the water injection
pump can stand on up to four: three geothermal tiers and groundwater).

| Line | Meaning |
|---|---|
| Name, icon | The deposit type, with the icon of its product |
| Status | *Recharging* (the pump is working and the deposit has room), *Full*, or *Not recharging* (the pump is paused, has no input or no power) |
| Maximum recharge | The deposit's maximum per month: +1200 geothermal, +133 groundwater, +30 oil and natural gas ([recharge.md](recharge.md)) |
| Extracted by wells | What all the wells on this deposit take out per month |
| Net balance | Recharge minus extraction per month, see below |

A pump with no deposit under it shows a line saying so. A note repeats that the
maximum is per deposit.

**Wells on this deposit**: up to six wells, each with *Working* or *Not
working* and its extraction per month, then "and N more", or *None*.

## Natural gas well

**Deposit balance**:

| Line | Meaning |
|---|---|
| Extracted by wells | Every well on this deposit, this one included |
| Recharge | Recharge from injection pumps, see below |
| Net balance | Recharge minus extraction |
| Estimated depletion | Reserve divided by the net loss: in months below two years, else in years; *Not depleting* when the balance is zero or positive |
| Other wells on this deposit | How many other wells extract from it |

**Recharged by**: up to six injection pumps on the deposit with their status,
then "and N more", or *None*, and the note that the maximum is per deposit.

The panels appear only on the natural gas well, as asked. The same code can
serve the other wells.

## How the numbers are computed

`Source/Logic/DepositBalance.cs`, tested in `tests/LogicTests/DepositBalanceTests.cs`.

| Number | Formula | Source |
|---|---|---|
| A well's extraction per month | recipe output × 600 ÷ recipe duration in ticks, while the well is enabled | `MachineProto.RecipeBindings`; 600 ticks per month is `Calendar.TICKS_PER_MONTH`. Groundwater pump: 8 every 10 s = 48. Natural gas well: 6 every 10 s = 36, the 36 per 60 s the game's recipe shows |
| Recharge per month | the deposit's maximum, while at least one enabled injection pump stands on it | `RechargeRates`, [recharge.md](recharge.md) |
| Recharge of a full deposit | at most what the wells take out | a full deposit cannot take more |
| Net balance | recharge − extraction | |
| Estimated depletion | reserve ÷ (extraction − recharge) | |

Extraction is nominal: boost, maintenance and power shortages are not counted.
Values are rounded to whole units, so groundwater's 133.3 shows as +133.

A well belongs to the deposit the game itself gives it: the first resource of
its mined product at its position (`IVirtualResourceManager.RetrieveResourcesAt`,
as in the `WellPump` constructor, IL of Mafi.Core 0.8.8). A pump's deposits are
the ones it recharges.

## How the panels are added

The game opens every machine, wells and this mod's pumps included, in one window
class, `Mafi.Unity.Ui.Inspectors.MachineInspector`. It is internal, so the mod
cannot derive from it, and the game builds it with no hook for mods. The mod
adds one Harmony postfix to its only constructor (`Source/Ui/DepositPanels.cs`)
and from there uses only public API of `Mafi.Unity`:

| Member | Use |
|---|---|
| `BaseInspector<Machine>.AddPanelWithHeader(UiComponent[])`, `PanelWithHeader.Title` | adds a panel with a title at the end of the window's body |
| `BaseInspector<Machine>.Entity`, `MainBody` | the machine shown, and the component that runs the panels' updates |
| `Label`, `Display`, `Icon`, `Row`, `Column` | the game's components: text, the dark value boxes with state colors, product icons from their prototype |
| `ObserveValue`, `ObserveState`, `ObserveVisible` | values, colors and visibility, evaluated by the game at its synchronization point with the simulation |

The game reuses one window for every machine, so the panels are added once and
each shows or hides itself for the machine on screen. Their numbers are
recomputed at most every 250 ms and whenever the window shows another machine.

Before patching, `GameMembers` checks that the class exists, derives from
`BaseInspector<Machine>` and has exactly one constructor. If not, the game log
has one line starting with `[Geology & Reservoir Engineering]` and the window
stays as the game made it. An error while building or updating the panels is
logged once and turns them off for the session; it never breaks the window.

The mod ships no image for these panels: icons come from the products'
prototypes, and frames, colors and fonts from the game's own components.

Confidence: the patch target was verified against the real Mafi.Unity 0.8.8
assembly (type, base class, one constructor), and every method of the mod
compiled with the runtime's just-in-time compiler against the game's
assemblies. How the panels look and update was read from the IL; not tested in
game.
