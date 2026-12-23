# Natural gas

The product is `CommunityProducts.CP_NaturalGas` from
[Community Products](https://github.com/Kayser1444/CoI_CommunityProducts), a
required dependency since 2.0.0. This mod adds the deposit and everything that
produces or uses the gas.

## Deposit and associated gas

| Value | Amount | Source |
|---|---|---|
| Deposit `NaturalGasDeposit` map colour | `#40BBE5` | No recorded reason in the current code (history: sampled from the pre-2.0.0 mod icon, commit 09e5935) |
| Thickness | 7 tiles | No recorded reason |
| Associated gas at every crude oil deposit | 40% of the oil deposit's configured capacity, rounded down, at the same position and with the same radius (on custom and editor maps: the placement's configured position at height 0) | Design (`AssociatedGasPlanner`): most producing oil fields hold associated gas; the 40% itself has no recorded reason |

Associated gas reaches the map three ways (built-in maps, custom and editor
maps, existing saves); the rule is `Source/Logic/AssociatedGasPlanner.cs`,
tested in `tests/LogicTests/AssociatedGasTests.cs`. The game members involved
are in [game-members.md](game-members.md).

Six built-in maps are patched. The game also contains a seventh map class,
`Mafi.Base.Temporary.CraterStaticIslandMap`, with two oil deposits; it is in a
`Temporary` namespace and is not patched.

## Buildings and recipes

| Item | Values | Source |
|---|---|---|
| Natural gas well `NaturalGasWell` | 6 Natural gas every 10 s; 180 kW; 40 Construction parts II, 2 workers, maintenance 4 Maintenance I | Output and power: no recorded reason. Cost: vanilla: Groundwater pump, whose model and layout it uses (`Costs.Machines.LandWaterPump`, read by `WellPumpsData`, Mafi.Base 0.8.9) |
| Treatment `NaturalGasTreatmentRecipe` (Chemical plant / Chemical plant II) | 12 Natural gas → 10 Fuel gas + 1 Sour water; 20 s / 10 s | No recorded reason |
| Flaring `NaturalGasFlaringRecipe` (Flare) | 16 Natural gas → 4 Polluted air, 20 s | Vanilla: same quantities as `FlareFuelGas` |
| Steam `NaturalGasSteamGenerationRecipe` (Boiler (gas)) | 8 Water + 12 Natural gas → 8 Steam (high) + 10 Exhaust, 10 s | Vanilla `SteamGenerationFuelGas` for water, gas, steam and duration. Exhaust instead of its 12 Carbon dioxide: Design (`MachinesData`: untreated gas burns dirtier); the quantity 10: no recorded reason |
| Storage `NaturalGasStorageRecipe` (natural gas injection pump) | 10 Fuel gas, 60 s | No recorded reason |
| Thermal recovery `NaturalGasThermalRecoveryRecipe` (same pump) | 12 Steam (low), 200 s | No recorded reason |
| Natural gas rig `NaturalGasRig` (World Map) | 10 Natural gas every 20 s, 0.4 Unity, 16 levels, 1,000,000 reserve, the vanilla Oil rig icons and level cost function (Construction parts II 200 up to level 4, then Construction parts III 100 + (level − 3) × 100; 9 workers; level × 18 Unity and maintenance) | Vanilla: Oil rig (`WorldMapEntitiesData`, IL of Mafi.Base 0.8.8). One difference: the vanilla starting cost has 8 workers and no Unity or maintenance, the mod uses its level-1 cost; no recorded reason |

## Research

| Node | Cost | Parents | Unlocks | Source |
|---|---|---|---|---|
| Natural gas extraction `NaturalGasExtractionResearch` | 85 months | Hydrogen production | well, treatment, flaring, boiler recipe, thermal recovery, both gas generators, natural gas ship fuel | Parent: Design (`ResearchData`: gas-handling technologies); cost: no recorded reason |
| Underground gas storage `NaturalGasStorageResearch` | 100 months | Natural gas extraction | natural gas injection pump, storage recipe | Parent: Design (storage builds on extraction); cost: no recorded reason |

## Migration from 1.5.x

To load a 1.5.x save, follow the steps in the README, *Migrating from 1.5.x*.

Up to 1.5.x the mod had its own product `NaturalGasProduct`. While a save
loads, that ID is aliased to the Community Products product
(`Source/Data/LegacyNaturalGasMigration.cs`); without it the game rejects the
save. Confidence: verified with the game's own serializer; the in-game checklist
of PR #17 was ticked by the maintainer before merging.
