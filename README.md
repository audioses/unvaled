# Unvaled

Unvaled is a mod for *The Vale: Shadow of the Crown*. It adds an endless arena mode, a level select and a way to skip story scenes. It does not change your campaign save.

## Features

- **Normal run:** five arenas per tier with four waves each. The last wave of every arena has a champion or a boss. Between waves you collect copper, gear and magic, and you can use a shop. Each tier is harder than the last.
- **Chaos run:** a normal run with random arenas and random events, such as beast packs and arrow storms.
- **Rush:** one continuous fight with no waves and up to six enemies at a time. Your score is the number of kills.
- **Bosses:** the Guardian, the Nether Bear, the Swamp Thing, the Undead Uncle, the Baker and the General.
- **Set pieces:** special fights between tiers, including a ferry raid, a wolf chase, a duel with a shaman and a hunt.
- **Saved runs:** a normal or Chaos run is saved at every camp and shop. Quit whenever you like and choose Continue later.
- **Practice:** start at any arena, set piece or boss.
- **Level select:** play story levels, tutorials and demos without saving, with the weapon and armour you pick.
- **Story skip:** skip a single line or fast-forward a whole scene.

## Requirements

- *The Vale: Shadow of the Crown* on Windows (tested with the Steam version).
- Headphones are recommended.

The mod speaks through NVDA if it is running, and through the Windows voice otherwise. Its text is in English, so the Windows voice needs to be an English one.

## Installation

1. Download [Unvaled.zip](https://github.com/audioses/unvaled/releases/latest/download/Unvaled.zip).
2. Open the game folder. In Steam, right-click the game and choose Manage, then Browse local files.
3. Open the zip and copy everything in it into the game folder.
4. Start the game. **Unvaled** is the last item in the main menu.

The zip includes BepInEx, the mod loader. If you already use BepInEx 5 with this game, copy only the `BepInEx/plugins/Unvaled` folder.

To update, close the game and copy the new files over the old ones. Your settings and records are kept.

## Getting started

1. Open **Unvaled** in the main menu and choose Start. F9 or pressing the right stick also opens it.
2. Pick your difficulty, weapon, shield, armour and the rest. Press F4 at any step to start with your previous choices.
3. The fight begins when you hear your sword being drawn and ends when you hear it sheathed.
4. Between waves, Right arrow takes an offered item and Left arrow keeps yours. Enter starts the next wave.
5. F3 repeats the last line, or tells you what the keys do.

When you die, the mod reads your result and a tip. Press Right arrow to try again or Left arrow to quit.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Raise the shield toward a sound | W A S D | Left stick |
| Strike toward a sound | Arrow keys | Right stick |
| Flame sword, fire wall (when your mana is full) | Space, Alt | RT, LT |
| Draw the bow: hold about 2 seconds, release to shoot | Space | RT or RB |
| Turn while the bow is out | Left and Right arrow | Right stick |
| Health and enemies left | F1 | Tap the left stick |
| Tier, round, wave and copper | F2 | Hold the left stick |
| Repeat the last line, or say the keys | F3 | Hold the right stick |
| Ready, skip the intro | Enter or F4 | A, or tap the right stick |
| Your gear and magic | Tab | Select |
| End the run | Escape, then Quit | Start, then Quit |
| Story: skip a line | Enter or F8 | Tap the left stick |
| Story: fast-forward the scene | Hold F8 for a second | Hold the left stick for a second |

"Left stick" and "Right stick" with tap or hold mean pressing the stick in.

The [player guide](docs/GUIDE.md) covers enemies, bosses, events and set pieces in detail.

## Configuration

Other settings are in `BepInEx/config/unvaled.cfg`, which is created the first time you start the game with the mod. Close the game before editing it. Common settings:

| Setting | Default | What it does |
|---|---|---|
| `Speech.Output` | `Auto` | `Nvda`, `Sapi` (the Windows voice) or `Off` |
| `Speech.SapiRate` | `0` | Speed of the Windows voice, from -10 to 10 |
| `Audio.Music` | `Full` | `CampOnly` for silence while you fight, or `Off` |
| `Gameplay.MostAlive` | `6` | The most enemies at once, from 2 to 6 |
| `Gameplay.SideSwipes` | `true` | `false` if you cannot tell the bosses' side attacks by ear |

For the rest, see the [player guide](docs/GUIDE.md#configuration).

## Save data

Saving and achievements are turned off during runs and selected levels. Your campaign progress, coin and gear are restored when you return to the main menu. Skipping a story scene has the same effect on your campaign as listening to it.

Personal bests are stored separately in `BepInEx/config/Unvaled.records.txt`, and your saved run in `BepInEx/config/Unvaled.run.txt`.

## Troubleshooting

- **There is no Unvaled in the menu.** Check that `winhttp.dll` and the `BepInEx` folder are in the same folder as `TheVale.exe`. If the zip was extracted into a folder of its own, move its contents up into the game folder. BepInEx may also fail to start if the path to the game contains letters outside the English alphabet, such as ö.
- **F9 plays an error sound.** The mod found a problem at startup, often after a game update, and has turned itself off. The log says why.
- **The mod does not speak.** Check that `ValeSpeech.exe` and `nvdaControllerClient.dll` are next to the mod's other files. Some antivirus programs remove them. If you set `Speech.Output` to `Off`, parts of the menu have no sound, because the game has no recording for them.
- **The first run takes a while to load.** This is normal. The mod loads enemies from several story levels.

For anything else, [open an issue](https://github.com/audioses/unvaled/issues). [CONTRIBUTING.md](CONTRIBUTING.md) lists what to include.

## Uninstalling

Close the game and delete the `BepInEx` folder, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version` from the game folder. This also deletes your settings and records.

If you use other BepInEx mods, delete only `BepInEx/plugins/Unvaled`.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for reporting bugs, building and testing.

## Credits

*The Vale: Shadow of the Crown* is made by Falling Squirrel. Unvaled is an unofficial fan mod and does not include any game files.

The download includes BepInEx and NV Access's NVDA controller client. Their licences and sources are listed in [THIRD-PARTY.txt](lib/THIRD-PARTY.txt). Unvaled itself is under the [MIT licence](LICENSE).
