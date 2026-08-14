# PeakAutoClimber

A [BepInEx 5](https://docs.bepinex.dev/) mod for **PEAK** (Steam AppID 3527290) by Landfall / Aggro Crab.

Auto-climb assist plus a toolkit of co-op features: infinite stamina, fake stamina sync,
a zombie that hunts your friends, pranks, item spawning and more.

> ⚠️ **Fair-play note**: PEAK is a PvE co-op game with **no anti-cheat**, and this mod is
> intended for **single-player / private lobbies with friends only**. Using it in public
> lobbies may ruin other players' experience. Use it responsibly.

---

## Features

| Key | Function |
|---|---|
| `F4` | Spawn a **Scout Statue** item (searched before the generic "Scout" match — no more cookies 😄) |
| `F5` | Toggle **stamina use reduction** — cycles OFF → `x0.7` → `x0.5` → `x0.3` for **all** stamina-consuming actions (climbing, sprinting, jumping, gliding…; never affects food/recovery; ignored while `F9` lock is on; state shown in the on-screen HUD) |
| `Y` | Cycle **speed multiplier** — walk/run: `x1` → `x1.2` → `x3` → `x6` → `x1`; **jetpack ascent** is boosted independently: `x5` / `x10` / `x20` for the corresponding tiers (HUD shows both) |
| `P` | Spawn a **Warp Fungus** (throw it, hold the use key, teleport to its landing spot) |
| `F6` | Toggle **auto-climb** — automatically grabs walls, climbs ropes/vines |
| `F8` | Spawn an **infinite-fuel jetpack** into your inventory |
| `F9` | Toggle **stamina lock** — stamina never drains, bar stays at full, and a **realistic fake stamina curve is synced** to remote players (they see a normal draining/regenerating bar) |
| `F10` (hold ≥0.6s) | Spawn an **infinite Rescue Hook** (grappling-hook mobility tool) |
| `F10` (tap) | **Clear all negative statuses** (injury, poison, webs, thorns, petrify, …) + refill stamina + wake up — **keeps the Curse status, the Weight status, the bonus-stamina bar and invincibility** so friends don't notice |
| `F11` | Aim at a friend and press: **spawn a zombie that chases them** (it wakes up, climbs walls and re-locks the target every 2 s). Press again: destroy all zombies |
| `F12` | Spawn a **Panacea** item (cures afflictions) — if not found, all item names are dumped to the log |
| `U` | **Petrify** / un-petrify the aimed friend (full statue! works in any lobby) |
| `I` | Aim at a friend: **downed friend → carry them** (rescue); **conscious friend → launch them sky-high** (`WarpPlayerRPC`, no guards — always works) |
| `O` | **Thorns + webs** on the aimed friend / remove them (status push requires **you** to be the room host) |
| `F7` | Dump debug state **and the full item-name list** to the log |

### Companion mod: NumberryHide

If your friend uses the **Numberry** mod (the one that shows stamina numbers), give them
`NumberryHide.dll`:

- When a player views **someone else's** stamina bar (e.g. while spectating), the number is
  replaced with a (configurable) funny text instead of revealing real stamina.
- Your own copy of Numberry keeps working normally, so you can still see your friends' numbers.
- Requires the original Numberry mod to be installed (it hooks into it).

---

## Requirements

- PEAK on Windows (Steam). Tested on `2.0.a` (Unity `6000.3.15`), BepInEx `5.4.23.3`.
- [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64, Mono) installed in the PEAK folder.
- (Optional) The [Numberry](https://thunderstore.io/) stamina-numbers mod — only for `NumberryHide.dll`.

## Installation

1. **Install BepInEx** (if you haven't already): extract a BepInEx 5 x64 release into
   `<SteamLibrary>\steamapps\common\PEAK\` so that the game folder contains
   `winhttp.dll`, `doorstop_config.ini` and the `BepInEx\` folder.
2. **Copy the mod**: put `dist\PeakAutoClimber.dll` into `<PEAK>\BepInEx\plugins\`.
3. **Start PEAK** via Steam. Verify the log `<PEAK>\BepInEx\LogOutput.log` contains
   `[PeakAutoClimber] v4 loaded`.
4. **Your friends** (optional): send them `dist\NumberryHide.dll` to install the same way.

## Usage

- `F6` in-game, then stand facing a wall — the character climbs by itself. Ropes and vines
  are grabbed automatically (interact is simulated), stamina is locked while auto-climb is on.
- `F5` halves stamina drain while climbing — friends will think you just have great stamina
  management. When `F9` (lock) is on, it takes precedence.
- `F11` needs a friend in your crosshair (raycast up to 30 m). The zombie spawns ~3 m behind
  them, wakes up, and hunts them — even up walls. Press `F11` again to despawn.
- `U` / `I` / `O` also target the character in your crosshair. All pranks toggle: press again
  to undo (petrify → un-petrify, carry → drop, thorns → remove).
- `F12` / `F10`-long spawn items with the game's own debug spawner at your aim point and
  pick them up. Item names are resolved from the runtime item database, so they work even
  if the game renames prefabs — if an item is not found, the full item list is logged; press
  `F7` to dump it anytime.

## Building from source

No .NET SDK needed — the build uses the .NET Framework compiler that ships with Windows.

```
powershell -ExecutionPolicy Bypass -File build\build.ps1
```

- Edit `$gameDir` at the top of `build\build.ps1` if your PEAK installation is elsewhere.
- The script compiles against your game's assemblies + your BepInEx installation, so
  game updates that change the API will show up as compile errors you can fix.
- Outputs land in `dist\` (`PeakAutoClimber.dll`, `NumberryHide.dll`).

## How it works (short)

- **Input injection**: a Harmony postfix on `CharacterInput.Sample` re-applies forced inputs
  (`movementInput`, `interactWasPressed`, …) after the game samples the keyboard.
- **Wall climb**: the game already attempts a wall grab every frame;
  `CharacterClimbing.TryToStartWallClimb(forceAttempt, overide, botGrab, distance)` is invoked
  via reflection with the bot flags, and `movementInput.y` drives the climb.
- **Stamina lock**: `Character.UseStamina` is patched to always succeed, and
  `currentStamina`/`extraStamina` are clamped every fixed update (no more unbounded bar growth).
- **Fake stamina sync**: `CharacterSyncer.GetDataToWrite` is patched so the `stammina` /
  `extraStammina` values in the sync package are replaced with a simulated curve.
- **Zombie**: `PhotonNetwork.Instantiate("MushroomZombie_Player", …)` + `RPC_Arise`,
  then `SetCurrentTarget(friend, 15)` re-applied every 2 s and the AI state forced to `Chasing`.
- **Items**: `ItemDatabase` (runtime item registry) is searched by name/component, then the
  game's own `ItemDatabase.Add(item)` debug spawner is used.
- **Pranks**: status changes go through the game's `RPC_ApplyStatusesFromFloatArray` network
  channel so every client agrees; carrying uses the native `RPCA_StartCarry` / `RPCA_Drop`.

## Troubleshooting

- **Nothing loads** → check `<PEAK>\BepInEx\LogOutput.log`; make sure `winhttp.dll` and
  `BepInEx\` are directly in the game folder and BepInEx 5 (not 6) is used.
- **Item doesn't spawn** → press `F7` and share the log — the item list shows the exact
  prefab names for the current game version.
- **Key conflicts** → `U`/`I`/`O` are unbound by default; `F11`/`F12` may conflict with
  Steam overlay screenshots (rebind Steam's screenshot key if needed).

## Docs

- [`docs/PEAK功能普查-灵感手册.md`](docs/PEAK功能普查-灵感手册.md) — a Chinese-language survey of
  PEAK's internal systems (decompiled), with gameplay ideas that inspired this mod.

## Disclaimer

Not affiliated with Landfall or Aggro Crab. PEAK is a trademark of its respective owners.
