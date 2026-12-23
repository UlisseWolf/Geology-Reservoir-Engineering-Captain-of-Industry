# Changelog

Changes on `staging` that are not released yet are listed under *Unreleased*.
The maintainer gives the section its version number and date at release and
sets the same version in `manifest.json`.

## Unreleased (2.0.1)

### Changed

- The three geothermal wells, the natural gas well and the three injection
  pumps cost the same as the vanilla Groundwater pump, whose model and layout
  they use (`Costs.Machines.LandWaterPump`): 40 Construction parts II, 2
  workers, maintenance of 4 Maintenance I and construction priority 8. Before
  they cost only Steel (140 to 220), 2 workers (3 for the high-enthalpy well),
  no maintenance and priority 9, with no recorded reason. The save format does
  not change. Each building saves its own copy of its maintenance cost, and the
  game refreshes it from the prototype when a save loads
  (`EntityMaintenanceProvider`, IL of Mafi.Core 0.8.9), so buildings placed
  before this change should start to use Maintenance I, with full maintenance.
  Not yet tested in game.
- The mod needs Captain of Industry 0.8.9 or later (`min_game_version` and
  `max_verified_game_version` in `manifest.json`). It is built and checked
  against the 0.8.9 assemblies, and the vanilla Groundwater pump cost it now
  uses (`Costs.Machines.LandWaterPump`) was not checked on 0.8.8.

## 2.0.0 (2026-12-13)

### Changed

- Natural Gas now comes from the [Community Products](https://github.com/Kayser1444/CoI_CommunityProducts)
  library (`CommunityProducts.CP_NaturalGas`), a new required dependency
  (`CommunityProducts >= 0.1.6`). Saves from 1.5.x are migrated when they load
  with Community Products enabled. The mod no longer ships an asset bundle.
- Injection pumps can only be built over a deposit they can recharge. A pump
  that already stands where there is none shows "Invalid placement" and no
  longer consumes its input.
- The injection pump's reserve panel lists the maximum recharge per deposit and
  explains that more pumps or recipes on the same deposit do not raise it.
- Procedural Research Tree (`procedural-research-tree >= 1.1.2`) is a new
  required dependency. With its default layout it moves research branches that
  collide, including collisions with research of other mods. A save made
  without it loads after the steps in the README, *Migrating from 1.5.x*: load
  both dependencies in a new game first, then the old save (tested in game
  with a 1.5.0 save).
- Five research nodes moved onto the vanilla research grid and out of the way
  of Kayser's Pre-Industrial Era: Underground water injection (28, 29) to
  (32, 29), Geothermal extraction (82, 33) to (84, 33), Acid stimulation
  (70, 35) to (68, 35), Natural gas extraction (102, 3) to (104, 3), and
  Underground gas storage (108, 1) to (108, 3). Prerequisites and costs are
  unchanged.
- Recharge totals are exact: 1600 instead of 1603 groundwater units and 360
  instead of 358 oil or gas units per game year.

### Added

- The Gas generator and the Natural gas generator have their own paint colour
  instead of the Diesel generator II's blue: the colour of the fuel they burn
  (Fuel gas, Natural gas). Made in memory from the game's texture, like the
  pumps' colours; nothing is added to saves.
- New panels in the machine window, after the game's own panels. An injection
  pump shows each deposit under it (status, maximum recharge, what its wells
  take out, net balance) and the wells on that deposit. A well on a deposit
  that injection pumps can recharge (natural gas, geothermal, and the game's
  oil and groundwater pumps) shows its deposit's balance (extraction,
  recharge, rain on groundwater and geothermal deposits as this year's monthly
  average, net balance, estimated depletion, other wells) and the injection
  pumps that recharge it. Nothing is added to saves.
- Rain refills the geothermal deposits, as it refills groundwater in the game,
  by a share of groundwater's rate: 10 % for low enthalpy, 5 % for medium, 1 %
  for high. The deposit panels count it in the balance.
- The geothermal wells, the natural gas well and the three injection pumps have
  their own paint colour and sign icon instead of the Groundwater pump's blue
  and water drop. Wells take their deposit's colour (red, orange and gold for
  high, medium and low enthalpy, light blue for natural gas) and the icon of
  what they extract; injection pumps take the colour and icon of the fluid they
  inject (water, carbon dioxide for the oil pump, fuel gas). The textures are
  made in memory from the game's own; nothing is added to saves.
- All 22 languages of the game: 16 new machine-translated languages, and the
  Portuguese translation is now Brazilian Portuguese (`pt_BR.json`).

### Fixed

- The geothermal wells, the natural gas well and the three injection pumps now
  play the Groundwater pump's animation while working. They reused its model
  but declared no animation, so they stood still. They no longer use
  semi-instanced rendering, whose animations need data baked by the game's
  developers, so the game plays the model's own Animator instead. Existing
  saves load unchanged: the game rebuilds animations from the prototype when
  loading.
- The toolbar, the research screen, the blueprints and the construction menus
  showed the game's "Coming soon" picture instead of an icon for the
  geothermal wells, the natural gas well, the three injection pumps and the
  two gas generators. The game looks up a mod building's generated icon in
  a folder that does not exist for mods. Each now has its own icon, made while
  the game runs from the icon of the vanilla building whose model it reuses
  (Groundwater pump, Diesel generator II), repainted in the building's colours.
- The oil injection pump, painted in Carbon dioxide's grey (`#CCCCCC`), got
  pink-red highlights: a grey colour has no hue, and the repaint treated it as
  red. Grey targets now stay grey.
- The Gas generator and the Natural gas generator now play the Diesel
  generator II's animation while working. They used semi-instanced rendering,
  whose animations need data baked by the game's developers, so they stood
  still; the game now plays the model's own Animator, as for the pumps.
  Existing saves load unchanged.
- The Portuguese translation was never loaded: the game reads `pt_BR.json`,
  not `pt.json`.
- The reserve-panel texts of the geothermal and natural gas wells were English
  in every language; they are now translated.

- An oil injection pump and a natural gas injection pump on the same site
  competed for one recharge, so one of the two deposits was never recharged.

- If a game update changes one of the game's internal methods or fields this
  mod relies on, only the feature that needs it is skipped, with a line in the
  game log, instead of the mod failing to load.

### For contributors

- Removed `Assets/Geothermal/NaturalGasEngine-512-albedo.png`, an unused
  recoloured copy of the game's generator texture: game assets are not kept in
  the repository, and the generators are now repainted while the game runs.
- Harmony patches are applied once per game run. Before, every game started or
  loaded in the same run applied them again, so each postfix ran once more per
  load; the natural gas map postfixes skip deposits that already have gas, so
  this had no visible effect.

- `docs/` has one page per feature with every value and its source, and a
  table of the game members the mod reaches without a public API.

- Every Harmony patch and reflective access checks its target first
  (`Source/Data/GameMembers.cs`); a game update that changes one skips that
  feature with a log line instead of stopping the mod from loading.
- The associated-gas placement rule moved to `Source/Logic/AssociatedGasPlanner.cs`
  and is tested, including a differential test against the 1.5 code.

- `AGENTS.md` sets the rules for contributors and coding agents; pull requests
  use `.github/pull_request_template.md` and are checked by the `Tests` and
  `PR checks` workflows.
- Game-independent rules live in `Source/Logic` and are tested in
  `tests/LogicTests`.

## 1.5.0 and earlier

See the release notes in `manifest.json` (`description_long`) and the git
history.
