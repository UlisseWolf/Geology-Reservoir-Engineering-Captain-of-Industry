# Natural gas

The product is `CommunityProducts.CP_NaturalGas` from
[Community Products](https://github.com/Kayser1444/CoI_CommunityProducts), a
required dependency since 1.6.0. This mod adds the deposit and everything that
produces or uses the gas.

## Deposit and associated gas

| Value | Amount | Source |
|---|---|---|
| Deposit `NaturalGasDeposit` map colour | `#40BBE5` (from the product icon) | Design |
| Thickness | 7 tiles | No recorded reason |
| Associated gas next to every crude oil deposit | 40% of the oil deposit's configured capacity, rounded down, same position and radius | Design: most producing oil fields hold associated gas; 40% is a balance choice |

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
| Natural gas well `NaturalGasWell` | 6 Natural gas every 10 s; 180 kW; 200 Steel, 2 workers | No recorded reason |
| Treatment `NaturalGasTreatmentRecipe` (Chemical plant / Chemical plant II) | 12 Natural gas → 10 Fuel gas + 1 Sour water; 20 s / 10 s | No recorded reason |
| Flaring `NaturalGasFlaringRecipe` (Flare) | 16 Natural gas → 4 Polluted air, 20 s | Vanilla: same quantities as `FlareFuelGas` |
| Steam `NaturalGasSteamGenerationRecipe` (Boiler (gas)) | 8 Water + 12 Natural gas → 8 Steam (high) + 10 Exhaust, 10 s | Vanilla `SteamGenerationFuelGas` uses the same water, gas and steam; its byproduct is 12 Carbon dioxide instead of 10 Exhaust (no recorded reason for the difference) |
| Storage `NaturalGasStorageRecipe` (natural gas injection pump) | 10 Fuel gas, 60 s | No recorded reason |
| Thermal recovery `NaturalGasThermalRecoveryRecipe` (same pump) | 12 Steam (low), 200 s | No recorded reason |
| Natural gas rig `NaturalGasRig` (World Map) | 10 Natural gas per cycle, 0.4 Unity, uses the vanilla Oil rig icons | No recorded reason |

## Research

| Node | Cost | Parents | Unlocks |
|---|---|---|---|
| Natural gas extraction `NaturalGasExtractionResearch` | 85 months | Hydrogen production | well, treatment, flaring, boiler recipe, thermal recovery, both gas generators, natural gas ship fuel |
| Underground gas storage `NaturalGasStorageResearch` | 100 months | Natural gas extraction | natural gas injection pump, storage recipe |

## Migration from 1.5.x

Up to 1.5.x the mod had its own product `NaturalGasProduct`. While a save
loads, that ID is aliased to the Community Products product
(`Source/Data/LegacyNaturalGasMigration.cs`); without it the game rejects the
save. Confidence: verified with the game's own serializer; the in-game checklist
of PR #17 was ticked by the maintainer before merging.
