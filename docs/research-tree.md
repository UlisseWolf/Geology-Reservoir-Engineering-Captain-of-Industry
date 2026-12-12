# Research tree positions

The mod adds eight research nodes. Their unlocks, costs and parents are on the
feature pages ([geothermal.md](geothermal.md), [oil-recovery.md](oil-recovery.md),
[natural-gas.md](natural-gas.md)); this page covers where they sit on the
research screen. Positions are set with `ResearchNodeProtoBuilder.SetGridPosition`
in `Source/Data/ResearchData.cs` (public API).

## Positions

| Node (ID) | Position | Up to 1.5.x | Parents (vanilla position) |
|---|---|---|---|
| Underground water injection `SubsurfaceInjectionResearch` | (32, 29) | (28, 29) | Groundwater pump (24, 25) |
| Geothermal extraction `GeothermalExtractionResearch` | (84, 33) | (82, 33) | Underground water injection, Power generation II (40, 31), Water recovery (60, 31), Power generation III (76, 31) |
| Acid stimulation `AcidStimulationResearch` | (68, 35) | (70, 35) | Sulfur processing (56, 21) |
| Hydraulic fracturing `HydraulicFracturingResearch` | (100, 11) | same | Thermal desalination (80, 23) |
| Natural gas extraction `NaturalGasExtractionResearch` | (104, 3) | (102, 3) | Hydrogen production (88, 3) |
| Underground gas storage `NaturalGasStorageResearch` | (108, 3) | (108, 1) | Natural gas extraction |
| Enhanced oil recovery `EnhancedOilRecoveryResearch` | (132, 7) | same | CO2 recycling (124, 7) |
| Thermal enhanced oil recovery `ThermalEnhancedOilRecoveryResearch` | (200, 33) | same | Super heated steam (156, 33) |

Vanilla positions are read from the IL of Mafi.Base 0.8.8
(`ResearchNodesPositionSetup`, 209 nodes). Thermal enhanced oil recovery stays
far right of its parent to clear another mod's nodes (see the comment in
`ResearchData.cs`).

## Placement rules

Every position follows these rules. They were checked with a script against
all 209 vanilla positions:

| Rule | Why |
|---|---|
| X is a multiple of 4 | Every vanilla node has one, so each mod node sits in a vanilla column. Procedural Research Tree's column tools and Grid layouts work by column (same X). Three nodes used to be 2 units off a column. |
| No other node is closer than 4 units in both X and Y | 4 is the smallest spacing between two vanilla nodes, in either direction. |
| Each node is right of all its parents | Research progresses left to right in vanilla. |
| The first two rules still hold with every vanilla node shifted 4 units right | Kayser's Pre-Industrial Era (KPIE) adds research and shifts the tree 4 units right (Procedural Research Tree's changelog for 1.1.0, and its text "compensate for Kayser's Pre-Industrial Era (+4 X)"). Whether KPIE also shifts the nodes of other mods was not checked. If it shifts only vanilla, the old positions of Underground water injection, Geothermal extraction and both natural gas nodes overlapped a vanilla node; if it shifts every node, this rule changes nothing. It is a precaution either way. |

Nodes of other mods cannot be known in advance, so these rules cannot rule out
a collision with them.

## Procedural Research Tree

[Procedural Research Tree](https://coigame.com/Mod/1209/Procedural-Research-Tree)
(mod ID `procedural-research-tree`, 1.1.2 or later) is a required dependency.
It handles what the rules above cannot: its default layout, *Overlap
Correction 1*, keeps branches that do not collide where their mod put them and
moves the branches that do (readme of 1.1.2). Its changelog for 0.1.0b says the
moves are vertical, in steps of 4 grid units; the 1.1.2 readme does not repeat
it. It never changes prerequisites, costs, unlocks or research progress, and it
can be removed from a save. The player can pick another layout (*Vanilla*,
*Grid 1*, *Grid 2* or a custom one); then nodes go where that layout puts them. Its *Vanilla (Original)* layout shows the positions in the table above.

This mod does not call any Procedural Research Tree code; it has no public API.
The dependency is declared only in `manifest.json`, so the game makes players
install it.

**Existing saves.** When a save is loaded, the game selects the mods the save
was made with. The mod selection (`ModUiContextExtensions.IsModValid`,
Mafi.Unity 0.8.8) marks a mod whose required dependency is not selected as
invalid ("Is missing a dependency: …") and blocks the load. A save made without
Procedural Research Tree therefore loads only after the player enables it
there; its manifest allows adding it to a saved game. Unticking this mod
instead loads the save without it and fails with `CorruptedSaveException:
Failed cast loaded proto '__PHANTOM__FAILED_TO_LOAD__NaturalGasRig'`. The README
section *Migrating from 1.5.x* tells players what to do. It is required, not optional, because the maintainer asked for it;
the nodes' positions already clear vanilla research without it, so moving it to
`optional_mod_dependencies` would not break anything in this mod. With the default layout, a node of this mod moves only if another
mod puts research where this mod's nodes are.

Confidence: the vanilla positions and the rules are checked against the game
DLLs; how Procedural Research Tree lays out the nodes is taken from its
description and changelog and was not tested in game.
