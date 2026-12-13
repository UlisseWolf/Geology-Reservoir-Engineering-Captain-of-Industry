# Deposit panels

The game's machine window shows a deposit's reserve ("Reserve status"), but not
what fills it and what empties it. The mod adds panels at the end of the window,
after the game's own panels ("Reserve status", "Global maintenance"), built with
the game's own UI components, so they look like the rest of the window. They add
nothing to saves.

## Injection pumps

**Deposit recharge**: one block per deposit under the pump (the water injection
pump can stand on up to four: three geothermal tiers and groundwater).

| Line | Meaning |
|---|---|
| Name, icon | The deposit type, with the icon of its product |
| Status | *Recharging* (the pump is working and the deposit has room), *Full*, or *Not recharging* (the pump is paused, has no input or no power) |
| Maximum recharge | The deposit's maximum per month: +1200 geothermal, +133 groundwater, +30 oil and natural gas ([recharge.md](recharge.md)); green while recharging |
| Extracted by wells | What all the wells on this deposit take out per month |
| Net balance | Recharge minus extraction per month, see below |

A pump with no deposit under it shows a line saying so. A note repeats that the
maximum is per deposit.

**Wells on this deposit**: up to six wells, each with *Working* or *Not
working* and its extraction per month, then "and N more", or *None*. On the
water injection pump, standing on several deposits, it lists the wells of all
of them.

## Wells on a rechargeable deposit

These panels show on every well whose deposit injection pumps can recharge: the
mod's natural gas well and three geothermal wells, and the game's oil pump and
groundwater pump. On any other well they stay hidden. On groundwater and the
geothermal deposits, a line **Rain (this year's average)** shows what rain adds,
see below; it also shows in the injection pump's block for those deposits.

**Deposit balance**:

| Line | Meaning |
|---|---|
| Extracted by wells | Every well on this deposit, this one included |
| Recharge | Recharge from injection pumps, see below |
| Net balance | Recharge minus extraction |
| Estimated depletion | Reserve divided by the net loss: in months below two years, else in years; *Not depleting* when the balance is zero or positive, *Depleted* when it is empty |
| Other wells on this deposit | How many other wells extract from it |

**Recharged by**: up to six injection pumps on the deposit with their status,
then "and N more", or *None*, and the note that the maximum is per deposit.


## How the numbers are computed

`Source/Logic/DepositBalance.cs`, tested in `tests/LogicTests/DepositBalanceTests.cs`.

| Number | Formula | Source |
|---|---|---|
| A well's extraction per month | recipe output × recipe multiplier × 600 ÷ recipe duration in ticks, once the well is built, while it is not paused | `MachineProto.RecipeBindings` (the multiplier scales the output as in the game's `RecipeWrapper`); 600 ticks per month is `Calendar.TICKS_PER_MONTH`. Groundwater pump: 8 every 10 s = 48. Natural gas well: 6 every 10 s = 36, the 36 per 60 s the game's recipe shows |
| Recharge per month | the deposit's maximum, while at least one built injection pump that is not paused stands on it | `RechargeRates`, [recharge.md](recharge.md) |
| Recharge of a full deposit | at most what the wells take out | a full deposit cannot take more (the game's `AddAsMuchAs` stops at capacity). The Recharge and Rain lines show what pumps and rain can add; on a full deposit the net balance is capped, so the lines do not add up to it |
| Net balance | recharge + rain − extraction | |
| Estimated depletion | reserve ÷ (extraction − recharge − rain) | |
| Rain on geothermal deposits, per month | the same, times 10 % (low enthalpy), 5 % (medium) or 1 % (high) | [geothermal.md](geothermal.md#rain) |
| Rain on groundwater, per month | daily refill at 100 % rain × sum of this year's rain intensities × 15 ÷ 12 | the game adds every day configured capacity × 0.185 % × rain intensity (`GroundWaterManager.onNewDay`, public `GetDailyReplenishQuantity`); each year's weather is planned in 24 periods of 15 days (`WeatherManager`, public `GetSumOfRainyFortnights`). A 900,000 deposit gets 1665 a day at full rain, checked by calling the game's function |

The rates are the planned ones: a well or pump counts once it is built and while
it is not paused,
whether or not it is working at that moment (waiting for power, output space or
input), so the balance does not flicker; its status shows what it is doing now.
A pump on a full deposit counts too, though the game disables it until there is
room again: the cap above then applies. Boost and maintenance are not counted.
Values are rounded to whole units, so groundwater's 133.3 shows as +133, and the
depletion estimate shows at least one month.

Rain is the average month of this year's planned weather: in a rainy fortnight
the deposit fills faster, in a dry one slower, and the figure changes on the
first day of each year. A forced weather (the cheat command, sandbox weather or
the map editor) is not counted; while one is active over the first day of a year
the game does not switch to the new year's plan, so the figure keeps the old
year's average until it does. The
small emergency refill the game gives an empty groundwater deposit on dry days
(up to 200 units, while the "replenish when low" setting is on) is not counted either.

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

A window is reused for every machine it shows (the game builds another when one
is pinned), so the panels are added to each window when it is built, and each
shows or hides itself for the machine on screen. Harmony applies the postfix
once per game run, however many games are loaded. Their numbers are
recomputed at most every 250 ms and whenever the window shows another machine.

Before patching, `GameMembers` checks that the class exists, derives from
`BaseInspector<Machine>` and has exactly one constructor. If not, the game log
has one line starting with `[Geology & Reservoir Engineering]` and the window
stays as the game made it. An error while building or updating the panels is
logged once and turns them off until the game is restarted; it never breaks the
window.

The mod ships no image for these panels: icons come from the products'
prototypes, and frames, colors and fonts from the game's own components.

Confidence: verified. The patch target was checked against the real
Mafi.Unity 0.8.8 assembly with a throwaway program (type found, base class
`BaseInspector<Machine>`, one constructor; every method of the built mod
compiled by the runtime against the game's assemblies; described in the pull
request), and the panels were tested in game by the maintainer (game 0.8.8d,
December 2026).
