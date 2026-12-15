# Extra Pollen for Pathologic 2

A small [BepInEx](https://github.com/BepInEx/BepInEx) plugin that makes the steppe herbs (twyre, savyur, whitewhip, ashen
swish) give off ten times more of their glowing motes. They are easiest to see at night.

## How it works

Each herb model has a small particle effect called `Pollen`. Within 25 m of the player the game picks a random wind every
3 seconds, bends the herb and emits 0–5 motes per second depending on how strong the wind is (in a calm, none at all).
The mod multiplies that rate, so the motes still come and go with the wind, only more of them.

It also lets herbs give off motes up to 150 m away (`PollenDistance`). Beyond 150 m the motes are drawn on a layer the camera
doesn't cull. Steppe herbs normally exist only within 30 m of the player, so they are spawned at least as far as
`PollenDistance`, or further with `HerbDistance` (then they also no longer pop in right next to you).
Herbs in town come with the street crowds and keep their usual range.

The same effect also hangs above the save-point grandfather clocks and in a couple of quest spots. Those are left alone
unless `AlsoOtherPollen` is on.

The mod doesn't modify game files or saves. To uninstall, delete the `BepInEx\plugins\pathologic2-extra-pollen` folder.

## Requirements

- **Pathologic 2** for Windows, game version 2.1 (Unity 2022.3). Written for 2.1.31648.
- **BepInEx 5, 64-bit (x64)**, tested with 5.4.23. BepInEx 6 is not supported.

## Installation

1. Install BepInEx 5 x64 into the game folder (next to `Pathologic.exe`) and start the game once.
2. Extract `Pathologic2ExtraPollen-<version>.zip` into the game folder. The plugin ends up in
   `BepInEx\plugins\pathologic2-extra-pollen\Pathologic2ExtraPollen.dll`.
3. Start the game. `BepInEx\LogOutput.log` should contain a line like
   `Pathologic 2 Extra Pollen 1.0.0: Enabled=True, Multiplier=10, ...`.

## Usage

The mod is on by default. Press **Keypad \*** in game to switch between the mod and vanilla.
If your keyboard has no numeric keypad, set `ToggleKey` to another key in the config.

### Settings

Stored in `BepInEx\config\pathologic2.extrapollen.cfg` (created on the first start).

| Key | Default | Description |
|---|---|---|
| `Enabled` | `true` | `false`: vanilla. |
| `Multiplier` | `10` | How many times more motes herbs emit (0–1000). Values in the hundreds cost CPU: every herb within 25 m keeps up to 5 × Multiplier × 3 s motes alive. |
| `PollenDistance` | `150` | How far from the player herbs give off motes, in metres (25–1000; vanilla 25). |
| `HerbDistance` | `150` | How far from the player steppe herbs are spawned, in metres (30–1000; vanilla 30). Never less than `PollenDistance`: herbs have to exist where they give off motes. A 150 m radius holds up to ~85 herbs (200 m: ~120) instead of ~20; together with a high `Multiplier` this gets heavy. |
| `AlsoOtherPollen` | `false` | Also multiply the same effect above the save-point clocks and in quest spots. |
| `ToggleKey` | `KeypadMultiply` | Key that toggles `Enabled` in game. Modifiers are supported. |
| `ShowMessages` | `true` | Show an on-screen message when toggling. |

## License

MIT, see `LICENSE`.
