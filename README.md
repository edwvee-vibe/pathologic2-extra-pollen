# Extra Pollen for Pathologic 2

A small [BepInEx](https://github.com/BepInEx/BepInEx) plugin that makes steppe herbs (twyre, savyur, whitewhip, ashen swish)
easier to gather: they appear further away, and give off much more pollen.

In the game a steppe herb appears only 30 m away from the player: until then it physically isn't there. From 25 m it starts
to give off pollen. The pollen is a small particle effect inside the herb model: every 3 seconds the game picks a random
wind, bends the herb and emits 0–5 motes per second depending on how strong the wind is (in a calm, none at all). The motes
are not lit by the sun or the moon and keep the same brightness all the time, which is why they stand out at night, when
everything around them is dark, and are hard to see in the daytime.

The mod greatly increases both the distance at which herbs appear and the distance at which they give off pollen (150 m each
by default), and multiplies the number of motes (10 times by default). All of these can be raised much further in the config
(see the settings below). High values can affect performance.

This makes herbs much easier to spot, and with a high multiplier even in the daytime.

The motes still come and go with the wind, only more of them. Beyond 150 m they are drawn on a layer the camera doesn't cull.
Herbs in town come with the street crowds and keep their usual range.

The same pollen also hangs above the save-point grandfather clocks, over the earth-healing prototype and at a quest ambush
spot. The mod leaves it alone there unless `AlsoOtherPollen` is on.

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
