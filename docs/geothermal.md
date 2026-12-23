# Geothermal deposits and wells

Three geothermal deposit tiers, each a `VirtualResourceProductProto` backed by a
vanilla steam product, each extracted by its own well (the vanilla `WellPump`
entity cannot mine more than one product). Researched together by
*Geothermal extraction*.

## Deposits

| Deposit (ID) | Yields | Map colour | Thickness | Source |
|---|---|---|---|---|
| Geothermal reservoir (high enthalpy) `GeothermalHighEnthalpy` | Steam (high) | red `#CC281E` | 6 tiles | Steam grade and colour: Design (`ProductsData`: real high-enthalpy reservoirs flash into high-pressure steam; red to orange to gold, hottest to coolest). Thickness: no recorded reason |
| Geothermal reservoir (medium enthalpy) `GeothermalMediumEnthalpy` | Steam (low) | orange `#E67A14` | 8 tiles | as above |
| Geothermal reservoir (low enthalpy) `GeothermalLowEnthalpy` | Steam (depleted) | gold `#E6BC28` | 10 tiles | as above |

The deposits are not placed on the built-in maps by this mod; they are placed
in the map editor like any vanilla deposit.

## Rain

Rain refills the geothermal deposits, as it refills groundwater in the game, by
a share of groundwater's rate (`Source/Runtime/GeothermalRainRecharge.cs`,
`Source/Logic/RainRecharge.cs`):

| Deposit | Share of groundwater's rain | A 100,000 deposit, one day at full rain | Source |
|---|---|---|---|
| High enthalpy | 1 % | 1.85 | Design (README "Design notes"): deep, hot reservoirs take little rain water |
| Medium enthalpy | 5 % | 9.25 | as above |
| Low enthalpy | 10 % | 18.5 | as above: shallow reservoirs take the most |

Groundwater's rate is the game's: every new day, configured capacity × 0.185 % ×
the day's rain intensity, up to the deposit's capacity
(`GroundWaterManager.onNewDay`, IL of Mafi.Core 0.8.8). The mod does the same on
the same calendar event with the same rain, adds the whole units with
`AddAsMuchAs` (which stops at capacity) and carries each deposit's fraction of a
unit to the next day. Nothing is saved: a reload loses at most one unit per
deposit. The deposit panels show the average month of this year's weather
([deposit-panels.md](deposit-panels.md)).

Compared with an injection pump (at most +1200 a month on a geothermal deposit,
[recharge.md](recharge.md)), rain gives in an average month of a year whose
weather periods add up to 600 % of rain:

| Deposit capacity | Low (10 %) | Medium (5 %) | High (1 %) |
|---|---|---|---|
| 100,000 | +139 / month | +69 / month | +14 / month |
| 500,000 | +694 / month | +347 / month | +69 / month |
| 1,000,000 | +1,388 / month | +694 / month | +139 / month |

Rain stays well below a pump on small and medium deposits; a low-enthalpy
deposit of about 865,000 or more gets as much from rain as from a pump in such
a year.

## Wells

| Value | High | Medium | Low | Source |
|---|---|---|---|---|
| Output every 10 s | 6 Steam (high) | 6 Steam (low) | 6 Steam (depleted) | No recorded reason |
| Power | 220 kW | 160 kW | 110 kW | No recorded reason (falls with the steam grade) |
| Cost | 40 Construction parts II, 2 workers, maintenance 4 Maintenance I | same | same | Vanilla: Groundwater pump, whose model and layout it uses (`Costs.Machines.LandWaterPump`, read by `WellPumpsData`, Mafi.Base 0.8.9) |
| Model, layout and animation | vanilla Groundwater pump (`LandWaterPump.prefab`, looping animation as `AnimationParams.Loop()`, played by the model's Animator: no semi-instanced rendering) | same | same | Vanilla: no dedicated model exists; the animation parameters are the ones `WellPumpsData` sets for the Groundwater pump (IL, Mafi.Base 0.8.8). Semi-instanced animation needs data baked by the game's developers, which a mod cannot have (see `MachinesData.groundwaterPumpAnimation`) |

## Research

| Node | Cost | Parents | Source |
|---|---|---|---|
| Underground water injection `SubsurfaceInjectionResearch` | 28 months | Groundwater pump | No recorded reason |
| Geothermal extraction `GeothermalExtractionResearch` | 90 months | Underground water injection, Power generation II, Water recovery, Power generation III | No recorded reason |

## Game code relied on

`WellPumpProtoBuilder`, `VirtualResourceProductProto` and
`ResearchNodeProtoBuilder` (public API). The wells' reserve-panel text,
`WellPumpProto.ReserveDescription`, is a plain string: it is set at
registration and set again by reflection once the game has merged mod
translations, which happens after every mod's `RegisterPrototypes`
(`WellReserveTexts`, see [game-members.md](game-members.md)).
