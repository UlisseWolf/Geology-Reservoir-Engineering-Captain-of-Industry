# Game members reached without a public API

Every target is checked before use by `Source/Data/GameMembers.cs`. If the
game changed it, the feature in the last column is skipped with one log line
starting with `[Geology & Reservoir Engineering]`, and the rest of the mod
loads (AGENTS.md section 3).

| Member (game 0.8.8) | How | Used by | Confidence | Skipped feature if missing |
|---|---|---|---|---|
| `createVirtualResources()` on `CurlandMap`, `AlphaStaticIslandMap`, `BeachStaticIslandMap`, `GoldenPeakStaticIslandMap`, `InsulaMortis`, `YouShallNotPassStaticIslandMap` (private, returns `ImmutableArray<IVirtualTerrainResource>`) | Harmony postfix | `NaturalGasMapPatch` | signature verified; behaviour verified in game | associated gas on that map |
| `VirtualResourceFeatureGenerator.GenerateResources()` | Harmony postfix | `NaturalGasMapPatch` | signature verified; behaviour verified in game | associated gas on custom and editor maps |
| `VirtualResourceManager.m_virtualResources`, `m_virtualResourcesMap` (private fields) | reflection, read and write | `NaturalGasMapPatch.RetrofitExistingSave` | signature verified; behaviour verified in game | associated gas added to existing saves |
| the only `ImmutableArray<ToolbarEntryData>` instance field of `LayoutEntityProto.Gfx` (compiler-generated name) | reflection, write | `VanillaCategoryFixupData` | signature verified; behaviour verified in game | moving vanilla machines into this mod's subcategories |
| `CargoShipProto.AvailableFuels` (public read-only field) | reflection, write | `ShipFuelData` | signature verified; behaviour verified in game | gas ship fuels |
| `WellPumpProto.ReserveDescription` (public read-only field) | reflection, write after mod translations are merged | `WellReserveTexts` | signature verified; merge order verified in game | translated well reserve texts |
| `Mafi.Unity.Ui.Inspectors.MachineInspector` (internal class), its only constructor | Harmony postfix | `DepositPanels` | signature verified (type, base `BaseInspector<Machine>`, one constructor); behaviour verified in game | deposit panels in the machine window |
| `GroundWaterManager.GetDailyReplenishQuantity`, `WeatherManager.GetSumOfRainyFortnights` (public) | direct call | `DepositSurvey.RainPerMonth` | verified in game; the daily formula also checked by calling it on the real assembly | rain on groundwater in the deposit panels |
| `ICalendar.NewDay` (non-saveable), `IWeatherManager.RainIntensity`, `VirtualResourceManager.GetAllResourcesFor`, `IVirtualTerrainResource.AddAsMuchAs` (public) | direct call | `GeothermalRainRecharge` | verified in game (same calls as the game's `GroundWaterManager.onNewDay`, read from the IL) | rain refill of geothermal deposits |
| `ProtosDb.m_protoById` (private field) | reflection, add and remove one key while a save loads | `LegacyNaturalGasMigration` | verified (serializer round trip, PR #17) | loading 1.5.x saves' Natural gas |

"Signature verified" means each member was found with the expected signature
by a throwaway program against the real Mafi 0.8.8 assemblies, and that wrong
names or types return false without an exception (described in PR #21). What
the game does with the change was read from the IL and then tested in game by
the maintainer (game 0.8.8d, December 2026), as the class headers say.

## Protected members overridden (no reflection)

| Member | Used by | Confidence |
|---|---|---|
| `Machine.TryGetNewWork(out Percent)` | `InjectionPump` | verified in game (same early return as the vanilla `WellPump`) |
| `Entity.IsEnabledNow` | `InjectionPump` | verified in game |
| `Machine` serialization (`Serialize`, `Deserialize`, `SerializeData`, `DeserializeData`) | `InjectionPump` | verified in game (same pattern as `WellPump`; no fields of its own) |
