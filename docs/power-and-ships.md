# Gas generators and ship fuels

## Generators

Both reuse the vanilla Diesel generator II model, layout and construction
cost (`Costs.Machines.DieselGeneratorT2`) and sit with it in the
"Electric generators" toolbar subcategory.

| Value | Gas generator `GasGenerator` | Natural gas generator `NaturalGasGenerator` | Source |
|---|---|---|---|
| Output | 5000 kW | 5000 kW | Vanilla: Diesel generator II |
| Fuel every 20 s | 6 Fuel gas | 8 Natural gas (6 × 130% = 7.8, rounded) | Vanilla Diesel generator II burns 6 Diesel; +30% for untreated gas is a design choice |
| Exhaust every 20 s | 8 | 10 (8 × 130% = 10.4, rounded) | Vanilla: Diesel generator II emits 8 Exhaust; +30% for natural gas: Design (`PowerGeneratorsData`), rounded |
| Generation priority, buffer size, animation, destroy reason | 10, ×4, loop at 150%, used as fuel | same | Vanilla: Diesel generator II |

`Quantity.ScaledBy` rounds to the nearest unit (checked against Mafi 0.8.8:
6 → 8 and 8 → 10 at 130%), so the natural gas generator burns 33% more fuel
and emits 25% more Exhaust, not exactly 30% for both.

## Cargo ship fuels

Two fuels are added to every cargo ship that can burn Diesel, copying the
Diesel entry's consumption and cost.

| Fuel | Consumption | Pollution | Unlocked by | Compatible with | Source |
|---|---|---|---|---|---|
| Fuel gas | same as Diesel | 65% | Gas combustion (vanilla) | Natural gas | Design (`ShipFuelData`): treated gas burns cleaner; the 65% itself: no recorded reason |
| Natural gas | Diesel × 130% | 140% | Natural gas extraction | Fuel gas | Design (`ShipFuelData`): untreated gas burns less efficiently and dirtier; the exact percentages: no recorded reason |

`CargoShipProto.AvailableFuels` is read-only, so the entries are appended by
reflection (see [game-members.md](game-members.md)).
