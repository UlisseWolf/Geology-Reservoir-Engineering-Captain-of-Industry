# Injection pumps and recharge

Three injection pumps put a fluid back underground and recharge the deposit
under them. They differ only in which deposits they accept. Rain also refills
groundwater (the game) and the geothermal deposits (this mod, see
[geothermal.md](geothermal.md#rain)).

| Pump | Accepts | Recipes |
|---|---|---|
| Water injection pump (`UndergroundInjectionPump`) | the three geothermal tiers, Groundwater | Water |
| Oil injection pump (`OilInjectionPump`) | Crude oil | see [oil-recovery.md](oil-recovery.md) |
| Natural gas injection pump (`NaturalGasInjectionPump`) | Natural gas | see [natural-gas.md](natural-gas.md) |

All three use the vanilla Groundwater pump's model (`LandWaterPump.prefab`) and
its looping animation, which plays while the pump works. They do not use
semi-instanced rendering, so the game plays the model's own Animator (see
[geothermal.md](geothermal.md)).

## Rules

| Rule | Where |
|---|---|
| Maximum per deposit: geothermal 1200/month, Groundwater 133/month, crude oil and natural gas 30/month | `Source/Logic/RechargeRates.cs` |
| One credit per deposit per tick, however many pumps or recipes work on it | `RechargeLedger` |
| A deposit is its position **and** resource type, so oil and its associated gas are recharged separately (fixed in 2.0.0) | `GeologyRegenManager` |
| A pump recharges on every tick it works; recipe length does not matter | `GeologyRegenManager` |
| No compatible deposit under the pump: "Invalid placement", no recipe, nothing consumed | `InjectionPump.TryGetNewWork` |
| Every compatible deposit full: the pump disables itself until one has room | `InjectionPump.IsEnabledNow` |
| A new pump can only be placed over a compatible deposit | `InjectionPumpAdditionValidator` |

The game-independent rules (rates, ledger, pump status) are tested in
`tests/LogicTests/RechargeTests.cs`; placement, "Invalid placement" and the
per-tick work check are game-side and are in the in-game test plan of PR #18.

## Values

| Value | Amount | Source |
|---|---|---|
| Geothermal rate | 60 units per 30 ticks | Design for the ordering (README *Design notes*: reinjection is fast and intentional); the amount: no recorded reason, unchanged since 1.4 |
| Groundwater rate | 20 units per 90 ticks | Design for the ordering (aquifers recharge slowly); the amount: no recorded reason |
| Crude oil and natural gas rate | 6 units per 120 ticks | Design for the ordering (a modest, bounded improvement, not a refill); the amount: no recorded reason |
| Enabled-state check interval | 30 ticks | Design (`GeologyRegenManager`): the auto-stop when full does not need per-tick precision; 30 is inherited from the earlier sampling interval |
| Pump power | 220 kW each | No recorded reason |
| Pump cost | 40 Construction parts II, 2 workers, maintenance 4 Maintenance I, each | Vanilla: Groundwater pump, whose model and layout it uses (`Costs.Machines.LandWaterPump`, read by `WellPumpsData`, Mafi.Base 0.8.9) |
| Water injection recipe | 8 Water every 10 s | No recorded reason (it matches the vanilla Groundwater pump's 8 Water every 10 s) |

Before 2.0.0 the rates used the game's `Fix32` and drifted from these fractions
(1603 instead of 1600 Groundwater units and 358 instead of 360 oil or gas units
per year); they are exact since 2.0.0.

## Game code relied on

`Machine.WorkedThisTick`, `Machine.TryGetNewWork`, `Entity.IsEnabledNow`,
`Entity.UpdateIsEnabled`, the `IEntitiesManager` entity events and
`GetAllEntitiesOfType` (subscribed with `AddNonSaveable`),
`IVirtualResourceManager.RetrieveAllResourcesAt`,
`IVirtualTerrainResource.AddAsMuchAs`, `IEntityAdditionValidator<LayoutEntityAddRequest>`.
All public or protected; no Harmony. Confidence: verified (read from the IL of
Mafi.Core 0.8.8, tested in game by the maintainer, December 2026). See
[game-members.md](game-members.md).
