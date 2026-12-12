# Game members reached without a public API

Every target is checked before use by `Source/Data/GameMembers.cs`. If the
game changed it, the feature in the last column is skipped with one log line
starting with `[Geology & Reservoir Engineering]`, and the rest of the mod
loads (AGENTS.md section 3).

| Member (game 0.8.8) | How | Used by | Confidence | Skipped feature if missing |
|---|---|---|---|---|
| `createVirtualResources()` on `CurlandMap`, `AlphaStaticIslandMap`, `BeachStaticIslandMap`, `GoldenPeakStaticIslandMap`, `InsulaMortis`, `YouShallNotPassStaticIslandMap` (private, returns `ImmutableArray<IVirtualTerrainResource>`) | Harmony postfix | `NaturalGasMapPatch` | verified (found with this signature in the 0.8.8 assemblies) | associated gas on that map |
| `VirtualResourceFeatureGenerator.GenerateResources()` | Harmony postfix | `NaturalGasMapPatch` | verified | associated gas on custom and editor maps |
| `VirtualResourceManager.m_virtualResources`, `m_virtualResourcesMap` (private fields) | reflection, read and write | `NaturalGasMapPatch.RetrofitExistingSave` | verified | associated gas added to existing saves |
| the only `ImmutableArray<ToolbarEntryData>` instance field of `LayoutEntityProto.Gfx` (compiler-generated name) | reflection, write | `VanillaCategoryFixupData` | verified | moving vanilla machines into this mod's subcategories |
| `CargoShipProto.AvailableFuels` (public read-only field) | reflection, write | `ShipFuelData` | verified | gas ship fuels |
| `WellPumpProto.ReserveDescription` (public read-only field) | reflection, write after mod translations are merged | `WellReserveTexts` | verified (field found); merge order probable (IL) | translated well reserve texts |
| `ProtosDb.m_protoById` (private field) | reflection, add and remove one key while a save loads | `LegacyNaturalGasMigration` | verified (serializer round trip) | loading 1.5.x saves' Natural gas |

"Verified" here means each member was found with the expected signature by a
throwaway program against the real Mafi 0.8.8 assemblies, and that wrong names
or types return false without an exception. It does not mean tested in game.

## Protected members overridden (no reflection)

| Member | Used by | Confidence |
|---|---|---|
| `Machine.TryGetNewWork(out Percent)` | `InjectionPump` | probable (same early return as the vanilla `WellPump`) |
| `Entity.IsEnabledNow` | `InjectionPump` | probable |
| `Machine` serialization (`Serialize`, `Deserialize`, `SerializeData`, `DeserializeData`) | `InjectionPump` | probable (same pattern as `WellPump`; no fields of its own) |
