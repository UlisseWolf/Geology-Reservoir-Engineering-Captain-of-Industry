# Gas generators and ship fuels

## Generators

Both reuse the vanilla Diesel generator II model, layout and construction
cost (`Costs.Machines.DieselGeneratorT2`) and sit with it in the
"Electric generators" toolbar subcategory.

| Value | Gas generator `GasGenerator` | Natural gas generator `NaturalGasGenerator` | Source |
|---|---|---|---|
| Output | 5000 kW | 5000 kW | Vanilla: Diesel generator II |
| Fuel every 20 s | 6 Fuel gas | 8 Natural gas (6 × 130% = 7.8, rounded) | Vanilla Diesel generator II burns 6 Diesel; +30% for untreated gas is a design choice |
| Exhaust every 20 s | 8 | 10 (8 × 130% = 10.4, rounded) | Vanilla: Diesel generator II emits 8 Exhaust |

`Quantity.ScaledBy` rounds to the nearest unit (checked against Mafi 0.8.8:
6 → 8 and 8 → 10 at 130%), so the natural gas generator burns 33% more fuel,
not exactly 30%.

## Cargo ship fuels

Two fuels are added to every cargo ship that can burn Diesel, copying the
Diesel entry's consumption and cost.

| Fuel | Consumption | Pollution | Unlocked by | Compatible with | Source |
|---|---|---|---|---|---|
| Fuel gas | same as Diesel | 65% | Gas combustion (vanilla) | Natural gas | Design: treated gas burns cleaner |
| Natural gas | Diesel × 130% | 140% | Natural gas extraction | Fuel gas | Design: untreated gas burns less efficiently and dirtier |

`CargoShipProto.AvailableFuels` is read-only, so the entries are appended by
reflection (see [game-members.md](game-members.md)).
