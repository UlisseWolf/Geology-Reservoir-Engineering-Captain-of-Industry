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

## Wells

| Value | High | Medium | Low | Source |
|---|---|---|---|---|
| Output every 10 s | 6 Steam (high) | 6 Steam (low) | 6 Steam (depleted) | No recorded reason |
| Power | 220 kW | 160 kW | 110 kW | No recorded reason (falls with the steam grade) |
| Cost | 220 Steel, 3 workers | 180 Steel, 2 workers | 140 Steel, 2 workers | No recorded reason (falls with the steam grade) |
| Model and layout | vanilla Groundwater pump | same | same | Vanilla: no dedicated model exists |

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
