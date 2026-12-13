# Geology & Reservoir Engineering

A geology and subsurface-resources mod for [Captain of Industry](https://coigame.com), built as
a shared foundation layer for other mods rather than a standalone content pack. It adds
geothermal energy and a general-purpose underground injection system, and is designed for other
mods to depend on and extend — in the same spirit as `worldgen-plus-plus` or `recipes-plus-plus`.

- **Geology** — new deposit types registered as virtual terrain resources, generated as part of
  normal map/scenario data and selectable in the in-game map editor like any vanilla resource.
- **Reservoir engineering** — the machines and runtime systems that extract from, and inject
  back into, those deposits.

Nearly everything is built on the game's public modding API (`ProtoRegistrator`, `IMod`
lifecycle hooks, dependency injection). A few specific features have no supported API and use
Harmony — see [How this mod uses Harmony](#how-this-mod-uses-harmony).

Version 2.0.0 was tested in game by the maintainer on Captain of Industry 0.8.8d, including
loading a save made with 1.5.0 (see [Migrating from 1.5.x](#migrating-from-15x)).

## Features

The numbers behind each feature, with where each value comes from, are in [docs/](docs/README.md).

### Geothermal energy

Three deposit tiers — High, Medium, and Low enthalpy — each with a dedicated extraction well and
its own color (red / orange / gold) and name in the resource list, distinct from the vanilla
steam products they're backed by:

| Tier            | Backing product      | Color  |
|------------------|-----------------------|--------|
| High enthalpy    | High-pressure steam   | Red    |
| Medium enthalpy  | Low-pressure steam    | Orange |
| Low enthalpy     | Depleted steam        | Gold   |

All three wells are listed under a new "Geothermal" subcategory of the vanilla Power production
toolbar menu.

### Underground water injection

A dedicated pump recharges geothermal reservoirs and the vanilla Groundwater deposit, consuming
water and auto-stopping once the target deposit is full. Geothermal and Groundwater recharge at
different, independently-tuned rates (see
[Design notes](#design-notes-and-known-limitations)). The pump can't recharge crude oil or
Natural Gas — those have their own dedicated pumps, below.

The vanilla Groundwater Pump is also moved alongside it, into a new "Groundwater" subcategory of
the "Water" menu (Harmony).

### How recharge works

All three injection pumps follow the same rules.

| Deposit | Maximum recharge per deposit |
|---|---|
| Geothermal reservoir (any enthalpy tier) | 1200 per month |
| Groundwater | 133 per month (1600 per year) |
| Crude oil | 30 per month |
| Natural gas | 30 per month |

- **The maximum is per deposit.** One pump that works continuously reaches it. More pumps on
  the same deposit only make it more likely that one of them is working at any moment; they
  never raise the maximum. Different recipes of the same pump do not add up either: every recipe
  recharges at the deposit's rate and differs only in what it consumes.
- **Pumps recharge while they work.** A pump that works a third of the time recharges a third
  of the maximum. Recipe length does not matter, only how much of the time the pump is working.
- **Crude oil and its associated Natural gas are separate deposits** that happen to share a
  position. An oil injection pump and a natural gas injection pump on the same site each recharge
  their own deposit at its full rate.
- **A pump must be built over a deposit it can recharge.** Placing one elsewhere is refused. A
  pump that already stands where there is no such deposit (built before 2.0.0) shows
  **Invalid placement** and does not run its recipe, so it consumes nothing.
- **A pump stops when every deposit it can recharge is full**, and starts again once one has
  room.
- The pump's reserve panel shows these maximum rates and the per-deposit rule.

### Oil recovery

A second pump offers five recovery techniques directly on the vanilla crude oil deposit:

- **Enhanced oil recovery** — CO₂ gas injection
- **Hydraulic fracturing** — seawater-based fracturing fluid
- **Thermal EOR** — steam injection (two recipes, High and Super-pressurized steam)
- **Acid stimulation** — matrix acidizing, improving near-wellbore permeability

All five recharge the deposit toward its existing capacity, at a slower, separately-tuned rate
than geothermal/groundwater. Listed under a new "Oil wells" subcategory alongside the vanilla
Oil Pump (also reassigned there - Harmony).

### Natural gas

A fluid product distinct from vanilla Fuel Gas: Fuel Gas is refined (`CrudeOil → ... →
FuelGas`), Natural Gas is the raw, unrefined gas as extracted from the ground.

The product itself is `CommunityProducts.CP_NaturalGas`, provided by the
[Community Products](https://github.com/Kayser1444/CoI_CommunityProducts) library, so other mods
can produce and consume the same gas. This mod adds the deposits, wells, pumps, recipes, and
research around it. See [Migrating from 1.5.x](#migrating-from-15x) for existing saves.

- **Deposits** co-located with every crude oil deposit, on all six built-in maps, on
  custom/downloaded maps, in the map editor, and retrofitted into existing saves (Harmony) —
  representing associated gas, the most common real-world condition for an oil field.
- **Extraction** via a dedicated well, built in the same deposit radius as a vanilla Oil Pump, so
  both can run simultaneously on a co-located site.
- **Treatment**: a Chemical Plant recipe converts Natural Gas into vanilla Fuel Gas, making it
  usable anywhere Fuel Gas already is. It can also be burned directly, untreated, in a Flare or
  gas-fired Boiler.
- **Underground storage**: a third pump offers two independent recipes on the deposit —
  injecting treated Fuel Gas for storage, or Low-pressure steam for thermal enhanced recovery.
  Low-pressure steam is produced by the medium enthalpy geothermal well; the low enthalpy well
  produces Depleted steam, which this pump does not accept.
- **World Map**: a Natural Gas Rig, using the same public API the vanilla Oil Rig already uses
  (see [WorldGen++ compatibility](#worldgen-compatibility)).

### Cargo ship fuel

Fuel Gas and Natural Gas are both available as alternative cargo ship fuels (Harmony),
alongside Diesel/Heavy Oil/Hydrogen, compatible with each other but not the liquid/hydrogen
options. Fuel Gas matches Diesel's consumption and pollutes less (65%); Natural Gas consumes 30%
more and pollutes more (140%), reflecting untreated gas burning less cleanly.

### Power generation

Two electricity generators reusing the vanilla Diesel Generator II's model, animation and stats —
one burning Fuel Gas, one burning Natural Gas (30% more fuel, 30% more pollution), each painted
in the colour of its fuel. Listed under a
new "Electric generators" subcategory alongside the vanilla Diesel Generator, also moved there
(Harmony).

### Research

| Node                          | Unlocks                          | Depends on |
|--------------------------------|-----------------------------------|------------|
| Geothermal extraction          | The three geothermal wells       | Underground water injection, Power generation II, Water recovery, Power generation III (vanilla) |
| Enhanced oil recovery          | The oil injection pump + one recipe | CO2 recycling (vanilla) |
| Hydraulic fracturing           | The oil injection pump + one recipe | Thermal desalination (vanilla) |
| Thermal enhanced oil recovery  | The oil injection pump + two recipes | Super heated steam (vanilla) |
| Acid stimulation               | The oil injection pump + one recipe | Sulfur processing (vanilla) |
| Natural gas extraction         | The natural gas well, treatment/Flare/Boiler/thermal gas recovery recipes, both electricity generators | Hydrogen production (vanilla) |
| Underground gas storage        | The natural gas injection pump + one recipe | Natural gas extraction |

The nodes sit on the vanilla research grid, clear of vanilla research, and the research screen
is laid out by [Procedural Research Tree](https://coigame.com/Mod/1209/Procedural-Research-Tree),
a required dependency. See [docs/research-tree.md](docs/research-tree.md).

### Languages

All 22 languages of the game. See [Localization](#localization) below.

| Languages | Translated by |
|---|---|
| English | the text in the code |
| Italian, French, Spanish, German | the author, before 2.0.0 (new 2.0.0 texts machine translated) |
| Catalan, Czech, Estonian, Hungarian, Japanese, Korean, Norwegian Bokmål, Dutch, Polish, Brazilian Portuguese, Russian, Swedish, Turkish, Ukrainian, Simplified Chinese, Traditional Chinese | **machine translated** in 2.0.0, using the game's own terms for vanilla products and buildings |

Corrections from native speakers are welcome: edit `Translations/<language>.json`.

**Polish:** the game translates Fuel gas as "Gaz ziemny", the usual Polish name of natural gas,
and Community Products 0.1.6 uses the same name for its Natural gas. This mod calls the deposit
"Surowy gaz ziemny" (raw natural gas) to tell them apart; the product name itself can only be
changed in Community Products.

## How this mod uses Harmony

Seven independent uses of Harmony or reflection:

1. **Toolbar category reassignment** (reflection only, no method patch) — the vanilla Groundwater
   Pump, Oil Pump, and Diesel Generator (both tiers) are moved into this mod's own subcategories.
   There's no supported API to change a prototype's toolbar category after construction.
2. **Cargo ship fuel options** (reflection only, no method patch) — `CargoShipProto.AvailableFuels`
   is `readonly`; this mod appends two entries to the existing array on every ship tier.
3. **Natural Gas deposit placement** (two method patches) — every built-in map hard-codes its
   deposits in a private method with no supported extension point, so this mod patches it on all
   six maps. A second patch covers the map editor and custom/downloaded maps, which place
   deposits through a different, shared code path.
4. **Retrofit for existing saves** — a save generated before this mod (or before a given
   mechanism existed) doesn't re-run deposit generation on load, so this mod reaches into the
   live, already-deserialized resource manager once per session and adds any missing Natural Gas
   deposits directly. This is the most invasive mechanism in the mod: **back up your save before
   loading it with this version installed.**
5. **Translated well reserve texts** (reflection only) — `WellPumpProto.ReserveDescription` is a
   read-only string set at registration, before the game merges mod translations, so the four
   wells' texts are set again once translations are available.
6. **Natural Gas migration from 1.5.x saves** (reflection only) — while a save loads, the old
   product ID `NaturalGasProduct` is added as an alias to the prototype database's private ID
   table, so the save resolves it to Community Products' Natural gas (see
   [Migrating from 1.5.x](#migrating-from-15x)).
7. **Deposit panels in the machine window** (one method patch) — the game builds its machine
   window, `MachineInspector`, in an internal class with no hook for mods, so a postfix on its
   constructor adds this mod's panels with the window's public `AddPanelWithHeader` and the
   game's own UI components (see [docs/deposit-panels.md](docs/deposit-panels.md)).

Because these reach into internal implementation details rather than documented APIs, they're
more likely than the rest of the mod to break on a game update. Each one first checks that the
method or field it needs still exists with the expected signature (`Source/Data/GameMembers.cs`).
If the game changed it, that feature alone is skipped and the game log has a line starting with
`[Geology & Reservoir Engineering]` that names the member, so a game update degrades one feature
instead of stopping the mod from loading. On load the log also says how many of the six built-in
maps were patched.

## Requirements

- Captain of Industry, version 0.8.8 or later.
- [Community Products](https://github.com/Kayser1444/CoI_CommunityProducts) 0.1.6 or later,
  which provides the Natural Gas product. It is a required manifest dependency.
- [Procedural Research Tree](https://coigame.com/Mod/1209/Procedural-Research-Tree) 1.1.2 or
  later, which lays out the research screen. It is a required manifest dependency, chosen by
  the maintainer; the mod calls none of its code.
- .NET Framework 4.8 SDK (for building from source).

[Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`) is bundled in `Libs/`; no
separate installation step is needed.

## Installation

Download the release archive and extract it into your Captain of Industry `Mods` folder:

```
Mods/
  GeologyReservoirEngineering/
    manifest.json
    GeologyReservoirEngineering.dll
    0Harmony.dll
    Translations/
```

If you are upgrading an existing install, delete its old `AssetBundles/` folder: 2.0.0 no longer
ships one.

The folder name must match the mod's manifest `id` (`GeologyReservoirEngineering`).

## Building from source

1. Set the `COI_ROOT` environment variable to your Captain of Industry installation directory,
   or create an `Options.user` file in the project root overriding `GameDir`.
2. Build with `dotnet build -c Release`, or open the project in your IDE of choice.

The build automatically deploys the compiled DLL, `Libs/0Harmony.dll`, `manifest.json`, and
`Translations/` to `%APPDATA%\Captain of Industry\Mods\GeologyReservoirEngineering\`, and
removes the Natural Gas icon bundle that builds before 2.0.0 deployed there. The game assemblies
are only needed at build time (`Mafi`, `Mafi.Core`, `Mafi.Base`, `Mafi.Unity`, and the two
Unity modules `UnityEngine.CoreModule` and `UnityEngine.UIElementsModule` that `Mafi.Unity`'s
public types build on); no reference to Community Products' DLL is needed, since the product is
looked up by ID.

## Project structure

```
Source/
  GeologyReservoirEngineeringMod.cs   Mod entry point (IMod implementation)
  ModIds.cs                           Prototype IDs owned by this mod
  Data/
    ProductsData.cs                   Geothermal/Natural Gas deposit registration
    LegacyNaturalGasMigration.cs      Loads 1.5.x saves' Natural Gas as the Community Products one
    ToolbarCategoriesData.cs          Toolbar subcategories
    VanillaCategoryFixupData.cs       Reassigns vanilla machines' categories (Harmony, reflection)
    ShipFuelData.cs                   Adds Fuel Gas/Natural Gas as cargo ship fuel (Harmony, reflection)
    NaturalGasMapPatch.cs             Co-locates Natural Gas with crude oil deposits (Harmony, method patch)
    WorldMapData.cs                   Natural Gas Rig on the World Map
    MachinesData.cs                   Extraction wells and the three injection pumps
    PowerGeneratorsData.cs            Fuel Gas / Natural Gas electricity generators
    VanillaIcons.cs                   Paths of the vanilla icons the mod's icons start from
    ModIcons.cs                       Icon paths of the mod's buildings that reuse a vanilla model
    ResearchData.cs                   Research tree nodes
  Runtime/
    GeologyRegenManager.cs            Connects the recharge logic to the game's pumps and deposits
    InjectionPumpAdditionValidator.cs Refuses to place a pump with nothing to recharge
    InjectionPumpProto.cs             Custom machine prototype
    InjectionPump.cs                  Custom machine entity
    DepositSurvey.cs                  Which wells and pumps work on a deposit, and their rates
  Ui/
    DepositPanels.cs                  Adds the deposit panels to the machine window (Harmony, method patch)
    PumpPanels.cs, WellPanels.cs      The panels of the injection pumps and of the natural gas well
    DepositPanelTexts.cs              Their translatable texts
  Visuals/
    MachineLooks.cs                   Which vanilla model and colour each repainted building has
    MachinePainter.cs                 Paint colour of the machines, sign icon of the pumps
    MachineIcons.cs                   Icons of those buildings, repainted in their colours
    TexturePixels.cs                  Reads and writes texture pixels for it
  Logic/                              Game-independent rules (rates, ledger, pump status), tested
tests/LogicTests/                     Tests for Source/Logic: `dotnet run --project tests/LogicTests`
docs/                                 One page per feature: values, their source, game code relied on
Translations/
  it.json, fr.json, es.json, de.json, pt.json
Libs/
  0Harmony.dll
manifest.json
LICENSE
```

## Custom assets

This mod ships no AssetBundle. Natural Gas's icon (a recolored variant of the vanilla Fuel Gas
icon) moved to Community Products together with the product. To add custom icons or models in
the future, follow the "Assets creation" section of the official modding guide (Unity Editor
required), put the built bundle in `AssetBundles/` with its name listed in
`mafi_bundles.manifest`; the `.csproj` deploys that folder automatically when it exists.

## Migrating from 1.5.x

Up to 1.5.x this mod registered its own Natural Gas product as `NaturalGasProduct`. From 2.0.0 it
uses `CommunityProducts.CP_NaturalGas` instead.

**Back up your save before loading it with this version.**

From 2.0.0 this mod also requires Community Products 0.1.6 or later and Procedural Research Tree
1.1.2 or later. A save made without either of them does not list it, and the game unticks this
mod in the save's **Mods & DLCs** screen because a dependency is not selected; this mod's box is
then locked (its manifest does not allow removing it from a save), so it cannot be ticked again
there. Loading the save without this mod fails (`CorruptedSaveException …
__PHANTOM__FAILED_TO_LOAD__…`). Once the dependencies are loaded in the game session, the mod
screen keeps this mod ticked, so load them once first:

1. Install Community Products 0.1.6 or later and Procedural Research Tree 1.1.2 or later.
2. Start a new game with Geology & Reservoir Engineering, Community Products and Procedural
   Research Tree enabled, and wait until it has loaded.
3. Without closing the game, return to the main menu and load the old save. In its
   **Mods & DLCs** screen, check that Geology & Reservoir Engineering, Community Products and
   Procedural Research Tree are all ticked, and tick any dependency that is not.
4. Save the game. The save now lists both dependencies and loads normally from then on, also
   after restarting the game.

The maintainer tested these steps in game (0.8.8d) with a 1.5.0 save that already had Community
Products and lacked Procedural Research Tree: the dependency was already ticked in step 3, and the
saved game loaded normally after a restart. For a save that also lacks Community Products the
same steps follow from the game's code (`ModTile`, Mafi.Unity 0.8.8), not yet tested in game.

While a save loads, the mod temporarily redirects the old ID to the Community Products product,
so gas already in pipes, tanks, machine buffers, and ship fuel settings carries over (see
`Source/Data/LegacyNaturalGasMigration.cs`). The game has no supported way to rename a product,
so this reaches into a private field of the prototype database, like the other mechanisms in
[How this mod uses Harmony](#how-this-mod-uses-harmony). Mods that referenced `NaturalGasProduct` directly should switch to
`CommunityProducts.CP_NaturalGas`.

## Localization

The mod uses the game's native mod translation system (Captain of Industry 0.8.8+, see the
[official guide](https://coigame.com/Modding/Translations)). The English text is written in the
source code; `Translations/<lang>.json` holds a JSON array of `["<stringId>", "<text>"]` pairs. A
proto's name and description use the IDs `<protoId>__name` and `<protoId>__desc` (e.g.
`UndergroundInjectionPump__name`). Other texts, such as the injection pump's reserve panel and
placement error, use IDs prefixed with the mod ID, e.g.
`GeologyReservoirEngineering.InjectionPumpReserveDescription`.

The game loads only the file names of its own languages (`ca`, `cs`, `de`, `es`, `et`, `fr`,
`hu`, `it`, `ja`, `ko`, `nb_NO`, `nl`, `pl`, `pt_BR`, `ru`, `sv`, `tr`, `uk`, `zh_Hans`,
`zh_Hant`); before 2.0.0 the Portuguese file was named `pt.json` and was never loaded.
`.github/scripts/check_translations.py`, run by CI, checks that every file has every ID, that
placeholders such as `{0}` match, and that no file is missing or misnamed.

To list every string ID of the mod, start a game with the mod enabled and run
`export_mod_translations GeologyReservoirEngineering` in the console: it writes a
`template.json`.

## Design notes and known limitations

- **Extraction stays three separate machines.** The vanilla `WellPump` entity is sealed and its
  mined product is fixed at registration time, with no supported way to merge the three
  geothermal wells into one universal machine without Harmony. They share a single research
  unlock instead.
- **Recharge uses three independently-tuned tiers** (Geothermal, Groundwater, crude
  oil/Natural Gas), not one shared rate — geothermal reinjection is fast and intentional,
  Groundwater recharges much slower (closer to real aquifer timescales), and oil/Natural Gas
  recharge slowest of all, reflecting a modest recovery improvement rather than an indefinite
  refill.
- **Rain refills geothermal deposits by depth.** The game refills groundwater every day by
  0.185 % of its capacity times the rain intensity. Geothermal deposits get a share of that:
  10 % for low enthalpy, 5 % for medium, 1 % for high, because rain water reaches a shallow,
  low-enthalpy reservoir far more than a deep, hot one. Shares well below groundwater's keep
  the injection pumps the main way to sustain small and medium geothermal fields; a
  low-enthalpy deposit of about 865,000 or more gets as much from rain as from one pump in a
  rainy year (figures in [docs/geothermal.md](docs/geothermal.md)).
- **Recipe duration does not affect recharge pace.** A machine is "working" on every tick a
  recipe is in progress, not just when it completes, so a 240-second recipe recharges a deposit
  just as reliably as a 10-second one provided its input never runs out. Only the rates in
  `Source/Logic/RechargeRates.cs` control pacing.
- **Recharge accumulates every tick**, crediting a small fraction of each tier's rate on any
  tick a qualifying pump is working, rather than sampling activity at infrequent periodic
  checks — so one continuously-working pump reliably reaches a tier's maximum rate, instead of
  needing several redundant pumps to make it likely at least one is active at a sampled instant.
- **Recharge is capped once per deposit per tick, not once per pump** — multiple pumps on the
  same deposit improve the odds one is working on a given tick, without compounding each other's
  contribution. A deposit is identified by its position and its resource type. Up to 1.5.x it
  was identified by position alone, so an oil injection pump and a natural gas injection pump on
  a co-located site competed for one credit per tick, and the one processed second was never
  recharged.
- **Recharge uses exact fractions.** Up to 1.5.x the per-tick rates used the game's `Fix32`
  type, which rounded them to 1/1024 and gave 1603 instead of 1600 Groundwater units and 358
  instead of 360 oil or gas units per game year. The game-independent logic in `Source/Logic`
  now keeps exact fractions, and `tests/LogicTests` checks the yearly totals.
- **`GeologyRegenManager` tracks its own pump list incrementally** (via entity add/remove
  events), rather than re-querying the engine's entity collection every tick, which caused a
  crash under the frequent per-tick accumulation above. Its event subscriptions all use the
  `NonSaveable` variants: a plain `Add` on an engine event stores the callback, and therefore the
  subscribing object, in the save game, which fails for a service that isn't serializable.
- **The reserve status panel aggregates across every resource a pump recognizes** (relevant only
  to the water pump, which can see multiple deposit types at once) rather than showing just the
  first one found.
- **The injection pump entity stores no custom persisted fields**; it reads a static manager
  reference instead, since the engine's generic serializer can't handle an interface-typed field
  on a saved entity, and a saved `Machine` subclass needs hand-written serialization boilerplate
  that only the base game's own build pipeline normally generates.
- **Each injection pump is a fully dedicated machine** restricted to one deposit category at the
  entity level, rather than one shared pump with runtime restriction logic — this is what lets
  the oil and Natural Gas pumps coexist cleanly on a co-located site.

- **The seven machines are repainted while the game runs**, not with textures of their own:
  all reuse the Groundwater pump model, and the mod copies its texture in memory, repaints the
  blue paint with the deposit's colour (wells) or the injected fluid's (pumps), and puts the
  product's icon on the sign. The repository holds no image from the game. Details and values
  in [docs/machine-colours.md](docs/machine-colours.md).

## Compatibility

This mod depends on [Community Products](https://github.com/Kayser1444/CoI_CommunityProducts)
(`CommunityProducts >= 0.1.6`) for the Natural Gas product and on
[Procedural Research Tree](https://coigame.com/Mod/1209/Procedural-Research-Tree)
(`procedural-research-tree >= 1.1.2`) for the research screen layout. It's intended to be declared as a
`mod_dependencies` entry by mods that build on its deposits, machines, or research nodes —
prototype IDs are in `Source/ModIds.cs`. Mods that only need the Natural Gas product can depend
on Community Products alone.

`manifest.json`'s `primary_dlls` lists `0Harmony.dll` before the mod's own DLL, ensuring this
mod's bundled Harmony instance initializes deterministically regardless of mod load order.

### WorldGen++ compatibility

World Map mines are a core game feature, not something WorldGen++ introduces — the vanilla Oil
Rig already uses the same public `WorldMapMineProto` API WorldGen++ itself builds on. This mod's
Natural Gas Rig uses that same API directly, so WorldGen++ is a genuinely optional companion:
the Rig works identically with or without it installed.

## License

Licensed under the Captain of Industry Open License (COI-Open) v1.0. See [LICENSE](LICENSE) for
the full text.
