# Geology & Reservoir Engineering: feature pages

One page per feature, with the values the mod uses and where each comes from,
and the game code each feature relies on. The README gives the overview; these
pages are for players who want the numbers and for contributors (AGENTS.md
section 5: "every value is right and has a reason").

| Page | Feature |
|---|---|
| [recharge.md](recharge.md) | Injection pumps and how deposits are recharged |
| [geothermal.md](geothermal.md) | Geothermal deposits and wells |
| [oil-recovery.md](oil-recovery.md) | Oil injection pump recipes |
| [natural-gas.md](natural-gas.md) | Natural gas deposits, well, recipes, storage, World Map rig, 1.5.x migration |
| [power-and-ships.md](power-and-ships.md) | Gas generators and cargo ship fuels |
| [deposit-panels.md](deposit-panels.md) | Deposit panels in the injection pump and well windows |
| [machine-colours.md](machine-colours.md) | Paint colour and sign icon of the wells and injection pumps |
| [research-tree.md](research-tree.md) | Research node positions and Procedural Research Tree |
| [game-members.md](game-members.md) | Every Harmony patch and private member the mod reaches, with its confidence |

## How values are sourced

Each table has a *Source* column:

- **Vanilla** names the base-game prototype or recipe the value copies, read
  from the IL of Mafi.Base 0.8.8.
- **Design** points to the reason recorded in the README *Design notes* or in
  the code.
- **No recorded reason** means the value has been in the mod since an earlier
  version and nobody wrote down why. They are not known to be wrong, but a
  change to them needs a reason (AGENTS.md section 5).

Times are in game seconds at normal speed; a game month is 600 ticks
(`Calendar.TICKS_PER_MONTH`), 60 seconds.
