# Machine colours and sign icons

Seven machines of the mod (three geothermal wells, the natural gas well and three
injection pumps) reuse the model of the game's Groundwater pump, and the two gas
generators reuse the Diesel generator II's. Without this feature they look
exactly like those: blue paint, and on the pumps a water drop on the sign at the
top of the tower. Each machine now has its own paint colour, and the pumps their
own icon on the sign.

## Colours and icons

| Machine | Paint colour | Source | Sign icon |
|---|---|---|---|
| Geothermal well (high enthalpy) | Red `#CC281E` | Deposit colour, `Data/ProductsData` | High-pressure steam |
| Geothermal well (medium enthalpy) | Orange `#E67A14` | Deposit colour, `Data/ProductsData` | Low-pressure steam |
| Geothermal well (low enthalpy) | Gold `#E6BC28` | Deposit colour, `Data/ProductsData` | Depleted steam |
| Natural gas well | Light blue `#40BBE5` | Deposit colour, `Data/ProductsData` | Natural gas (Community Products) |
| Underground water injection pump | Colour of Water | Vanilla product `Ids.Products.Water` | Water |
| Oil injection pump | Colour of Carbon dioxide | Vanilla product `Ids.Products.CarbonDioxide` | Carbon dioxide |
| Natural gas injection pump | Colour of Fuel gas | Vanilla product `Ids.Products.FuelGas` | Fuel gas |
| Gas generator | Amber `#D79636`, colour of Fuel gas | Vanilla product `Ids.Products.FuelGas`, the fuel it burns (value read from Mafi.Base 0.8.8) | (no sign) |
| Natural gas generator | Light blue `#40BBE5`, colour of Natural gas | `CommunityProducts.CP_NaturalGas`, the fuel it burns | (no sign) |

- **Wells** use the colour their deposit has on the map and in the resource list
  (`VirtualResourceProductProto.Graphics.ResourcesVizColor`), and the icon of the
  product the deposit yields. Change a deposit's colour in `Data/ProductsData`
  and its well follows.
- **Injection pumps** use the colour (`ProductProto.Graphics.Color`) and the icon
  of the fluid they inject, both read from the product while the game runs. The
  oil injection pump injects carbon dioxide, seawater, steam or acid; it shows
  carbon dioxide, the fluid of *Enhanced oil recovery*, the research that unlocks
  it first. Design decision of the maintainer: "a colour that recalls the fluids
  that are injected".
- **Generators** use the colour of the fuel they burn. Their model has no sign.
  The natural gas generator's light blue is in the same family as the vanilla
  blue, but much brighter. The generator's paint is worn and uneven, and the
  repaint makes that unevenness stronger: the panels come out two-toned, like
  weathered paint. Worth a look in game.
- The **sign** gets a dark grey field (12 % brightness) instead of the white one:
  the game draws product icons on dark backgrounds, and some, like steam, are
  nearly white. The sign's frame takes the paint colour.

## Toolbar icons

The game gives a building with no custom icon the generated icon
`{root}/LayoutEntity/{id}.png`, and the root is "TODO" for any mod
(`LayoutEntityProto.Gfx.Initialize` and `Proto.Gfx.GetGeneratedIconPathRoot`,
IL of Mafi.Core 0.8.8), so the toolbar showed the "Coming soon" picture. The
mod's buildings now use, by path, the generated icon of the vanilla building
whose model they reuse (`Data/VanillaIcons`):
`Assets/Unity/Generated/Icons/LayoutEntity/LandWaterPump.png` for the wells and
injection pumps, `…/DieselGeneratorT2.png` for the generators (asset bundle
`layoutentity_848f`). The same icon appears in the toolbar, on the research
nodes that unlock the building, and in the blueprint and construction menus.
The icons keep the vanilla colours, so the wells and the water injection pump
share the Groundwater pump's icon and the generators the Diesel generator II's;
the buildings in the world have the colours above. The path is written out
because a vanilla building's generated icon path is only set after every mod
has registered its prototypes (see `Data/VanillaIcons`).

## How it works

1. When the game builds the model of one of these machines, it calls every
   registered `IEntityMbInitializer` (`MbBasedEntitiesRenderer.AddEntityOnSync`,
   IL of Mafi.Unity 0.8.8). The mod registers one, `Visuals/MachinePainter`, in
   `RegisterDependencies`. No Harmony patch and no reflection.
2. The first time a machine type is drawn, the painter copies the vanilla
   texture (`LandWaterPump-512-albedo` or `CombustionEngine-512-albedo`) through
   a temporary render texture, since it is not readable from code.
3. `Logic/MachinePaint` repaints the blue paint, with the values of that
   texture (`PaintProfile`), and on the pump draws the icon on the sign (values
   below), and the painter builds a new texture and a copy of the
   vanilla material that uses it.
4. That material replaces the vanilla one on the machine's model. Every building
   of the same type shares it.

The game swaps in its blueprint material while a building is under
construction. It saves the model's materials just before (after the
initializers) and restores them when the building is finished
(`StaticEntityMb.EnsureBlueprintMaterial` and `EnsureDefaultMaterial`), so the
painted material comes back after construction.

Nothing is saved and nothing is written to disk: the textures are made in memory
every time the game starts. The textures and materials are destroyed when the
game session ends. The vanilla Groundwater pump and Diesel generator II keep
their look, and so do the placement preview and the toolbar picture of the mod's
machines, which the game builds without the initializers.

These machines are drawn without semi-instanced rendering, which is also what
lets them animate (see `Data/MachinesData` and `Data/PowerGeneratorsData`). With
it, the game would share one material between all buildings of a model and play
animations from data baked in advance, which a mod cannot have.

## Values

| Value | Number | Source |
|---|---|---|
| Hue range of the blue paint | 190° to 230°, 5° soft edges | Measured on `LandWaterPump-512-albedo` (game 0.8.8): 57,561 of the texture's 262,144 pixels; the other saturated colours are the green motor (about 120°) and the yellow and rust parts (10° to 50°) |
| Saturation of paint, pump | none up to 0.18, full from 0.26 | Same texture: in the paint's hue range, grey metal with a slight blue cast from the texture compression reaches about 0.15, and paint starts at about 0.26 |
| Reference saturation and brightness, pump | 0.39 and 0.50 | Median of the paint pixels: a pixel this shade becomes exactly the target colour. Darker or duller pixels keep their ratio to it; brighter ones share out the rest of the range up to full, so highlights are not flattened |
| Hue range, generator | 190° to 230°, 5° soft edges | Measured on `CombustionEngine-512-albedo` (game 0.8.8): the blue paint is in this range too; the other saturated colours are rust (0° to 30°), yellow (30° to 60°) and red paint (340° to 360°), plus compression noise in the dark background around 300° |
| Saturation of paint, generator | none up to 0.09, full from 0.22 | Same texture: the paint is worn, and on the large blue panels its palest pixels reach about 0.09; three grey metal areas measured stay below about 0.10 (three quarters below 0.07 to 0.10). Full from 0.22 rather than 0.15 so the step from worn to full paint is soft |
| Reference saturation and brightness, generator | 0.31 and 0.42 | Median of the paint pixels with a saturation of 0.15 or more (35,265 pixels) |
| Sign field | x 193, y 167, 23 × 30 pixels from the bottom-left corner | Same texture: the white field inside the blue frame, scaled if the game loads the texture at another size |
| Sign background | 12 % grey | Design: dark, like the game's own icon backgrounds |

## Game code it relies on

| Member | Use | Confidence |
|---|---|---|
| `Mafi.Unity.Entities.IEntityMbInitializer.InitIfNeeded(EntityMb)` | Called for every new model | Probable (IL) |
| `MbBasedEntitiesRenderer.AddEntityOnSync` | Calls the initializers before `updateBlueprintVisual` | Probable (IL) |
| `StaticEntityMb.EnsureBlueprintMaterial` / `EnsureDefaultMaterial` | Save and restore the model's materials around construction | Probable (IL) |
| `AssetsDb.TryGetSharedAsset<Texture2D>(string, out, bool, bool)` | Loads a product icon by its path; false when it is missing (the lookup `GetSharedSprite` makes before falling back to a "Coming soon" picture) | Probable (IL) |
| `WellPumpProto.MinedProduct`, `VirtualResourceProductProto.Graphics`, `ProductProto.Graphics` | Colours and icon paths | Public API |
| Material with main texture `LandWaterPump-512-albedo` (asset bundle `landwaterpump_55bf`) | The material that is replaced on the pumps | Read from the game's asset bundle |
| Material `CombustionEngine` with main texture `CombustionEngine-512-albedo` (asset bundle `combustionenginet2_09d6`) | The material that is replaced on the generators | Read from the game's asset bundle |
| `LayoutEntityProto.Gfx.Initialize`, `Proto.Gfx.GetGeneratedIconPathRoot` | Generated icon path `{root}/LayoutEntity/{id}.png`, root "TODO" for a mod | Probable (IL) |
| `customIconPath` of `MachineProto.Gfx` and `ElectricityGeneratorFromProductProto.Gfx`, `SetCustomIconPath` of the well builder (`IconIsCustom`) | The vanilla icon set by path; `Initialize` then keeps it | Probable (IL) |
| `assets/unity/generated/icons/layoutentity/landwaterpump.png` and `dieselgeneratort2.png` (asset bundle `layoutentity_848f`) | The icons used | Read from the game's asset bundle |
| `IEntity.Prototype` | Which building a model belongs to (the generators are `LayoutEntity`, not `Machine`) | Public API |

If the model has no material with that texture, or an icon is missing, the game
log says so and that machine keeps the vanilla look or the water drop. Any other
failure turns the feature off until the game restarts.

Recipes++ (CC BY-NC 4.0) recolours its machines with the same read-back
technique (`Graphics.Blit` and `ReadPixels`); no code was taken from it.
