# Injection pumps and recharge

Three injection pumps put a fluid back underground and recharge the deposit
under them. They differ only in which deposits they accept.

| Pump | Accepts | Recipes |
|---|---|---|
| Water injection pump (`UndergroundInjectionPump`) | the three geothermal tiers, Groundwater | Water |
| Oil injection pump (`OilInjectionPump`) | Crude oil | see [oil-recovery.md](oil-recovery.md) |
| Natural gas injection pump (`NaturalGasInjectionPump`) | Natural gas | see [natural-gas.md](natural-gas.md) |

## Rules

| Rule | Where |
|---|---|
| Maximum per deposit: geothermal 1200/month, Groundwater 133/month, crude oil and natural gas 30/month | `Source/Logic/RechargeRates.cs` |
| One credit per deposit per tick, however many pumps or recipes work on it | `RechargeLedger` |
| A deposit is its position **and** resource type, so oil and its associated gas are recharged separately (fixed in 1.6.0) | `GeologyRegenManager` |
| A pump recharges on every tick it works; recipe length does not matter | `GeologyRegenManager` |
| No compatible deposit under the pump: "Invalid placement", no recipe, nothing consumed | `InjectionPump.TryGetNewWork` |
| Every compatible deposit full: the pump disables itself until one has room | `InjectionPump.IsEnabledNow` |
| A new pump can only be placed over a compatible deposit | `InjectionPumpAdditionValidator` |

The rules are tested in `tests/LogicTests/RechargeTests.cs`.

## Values

| Value | Amount | Source |
|---|---|---|
| Geothermal rate | 60 units per 30 ticks | Design: reinjection is fast and intentional (README *Design notes*) |
| Groundwater rate | 20 units per 90 ticks | Design: aquifers recharge slowly |
| Crude oil and natural gas rate | 6 units per 120 ticks | Design: recovery is a modest, bounded improvement, not a refill |
| Enabled-state check interval | 30 ticks | Same window as the geothermal rate; the auto-stop when full does not need per-tick precision |
| Pump power | 220 kW each | No recorded reason |
| Pump cost | 200 Steel, 2 workers each | No recorded reason |
| Water injection recipe | 8 Water every 10 s | No recorded reason |

Up to 1.6.0 the rates used the game's `Fix32` and drifted from these fractions
(1603 instead of 1600 Groundwater units and 358 instead of 360 oil or gas units
per year); they are exact since 1.6.0.

## Game code relied on

`Machine.WorkedThisTick`, `Machine.TryGetNewWork`, `Entity.IsEnabledNow`,
`IVirtualResourceManager.RetrieveAllResourcesAt`,
`IVirtualTerrainResource.AddAsMuchAs`, `IEntityAdditionValidator<LayoutEntityAddRequest>`.
All public or protected; no Harmony. Confidence: probable (read from the IL of
Mafi.Core 0.8.8, not yet tested in game since 1.6.0). See
[game-members.md](game-members.md).
