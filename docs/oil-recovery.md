# Oil injection pump

The oil injection pump (`OilInjectionPump`) recharges the vanilla crude oil
deposit under it. Every recipe recharges at the same rate, 30 units per month
at most (see [recharge.md](recharge.md)): recipes differ in what they consume
and in which research unlocks them, not in speed.

## Recipes

| Recipe (ID) | Input | Duration | Research | Source (input, duration, research cost) |
|---|---|---|---|---|
| Enhanced oil recovery `EnhancedOilRecoveryRecipe` | 8 Carbon dioxide | 180 s | Enhanced oil recovery (110 months, after CO2 recycling) | No recorded reason |
| Hydraulic fracturing `HydraulicFracturingRecipe` | 16 Seawater | 240 s | Hydraulic fracturing (75 months, after Thermal desalination) | No recorded reason |
| Thermal EOR, high steam `ThermalEnhancedOilRecoveryHighSteamRecipe` | 10 Steam (high) | 210 s | Thermal enhanced oil recovery (260 months, after Super heated steam) | No recorded reason |
| Thermal EOR, super steam `ThermalEnhancedOilRecoverySuperSteamRecipe` | 6 Steam (super) | 210 s | same | No recorded reason |
| Acid stimulation `AcidStimulationRecipe` | 10 Acid | 200 s | Acid stimulation (65 months, after Sulfur processing) | No recorded reason |

The long durations are a logistics cost, how much input the pump uses per
unit of time, and reflect that these are slow processes in reality; they do
not change the recharge rate.

Two thermal recipes exist because the pump has one fluid input port, so one
recipe cannot consume both steam grades.

Each research node's parent is the vanilla node that unlocks its input (CO2
recycling for CO2, Thermal desalination for seawater, Super heated steam for
super steam, Sulfur processing for acid): Design, recorded in `ResearchData`.

## Known text issue

The pump's description names CO2, seawater and steam but not acid, which the
*Acid stimulation* research adds. It should be corrected in a text PR, with
every language.

## Game code relied on

Public API only (`RecipeProtoBuilder`, `ResearchNodeProtoBuilder`). The pump
entity is the shared `InjectionPump` (see [recharge.md](recharge.md)).
