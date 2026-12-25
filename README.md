# Unvaled

Say it like "unveiled". An endless fighting mode for *The Vale: Shadow of the Crown*, playable entirely by ear. You fight the game's own enemies, in the game's own places, with the game's own sounds, and see how far you get.

It also lets you skip story scenes and replay any level. Your campaign save is never touched.

## What you get

- **Normal run.** Five arenas, four waves in each, a champion at the end of every arena. Then the next tier starts, harder. Earn copper, find better weapons and armour, learn magic, visit the shop.
- **Chaos run.** The same, with random arenas and surprises: beast packs, arrow storms, the dead rising from the ground, sudden gifts.
- **Rush.** One fight that never stops. Up to six enemies at once, several charging you together, a new place every tier. Your score is your kills.
- **Bosses.** The Guardian, the Nether Bear, the Swamp Thing, the Undead Uncle, the Baker and the General.
- **Set pieces between tiers.** A raid on a ferry, a wolf chase, a burning bakery, a duel with a shaman, a camp of sleeping raiders and a hunt.
- **Practice.** Go straight to any arena or set piece, or any boss except the General.
- **Level select.** Play any listed story level, tutorial or demo without saving.
- **Story skip.** Skip a line, or fast-forward a whole scene.

## What you need

- *The Vale: Shadow of the Crown* on Windows (tested with the Steam version).
- BepInEx 5.4, the 64-bit (x64) version for Mono games. 5.4.23.2 is tested. BepInEx 6 will not work.
- Headphones.

With NVDA running, the mod speaks through NVDA. Without it, it uses the Windows voice. The mod's own lines are in English, so Windows needs an English voice installed.

## Install

1. Download BepInEx 5.4.23.2 x64 from [its releases page](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2) and extract it into the game folder, the one with `TheVale.exe` in it. In Steam: right-click the game, Manage, Browse local files.
2. Start the game once, then quit.
3. Download the mod's zip from [its releases page](https://github.com/audioses/unvaled/releases) and extract it into the same game folder. If you use Windows' "Extract All", remove the folder name it adds at the end of the path. When it is right, the game folder has `BepInEx/plugins/Unvaled/Unvaled.dll`. Keep the files there together.
4. Start the game. In the main menu, go down past the last item to **Unvaled** and press Enter. F9, or pressing the right stick, opens it too.

**To update,** quit the game and extract the new zip over the old one. Your records and settings stay.

## Your first run

1. Open **Unvaled** and choose Start.
2. Pick your difficulty, weapon, shield, armour and the rest. F4 at any step starts at once with what you picked last.
3. When you hear the sword being drawn, fight. When you hear it sheathed, you are safe.
4. Between waves, Right arrow takes an offered item and Left arrow keeps yours. Enter starts the next wave.
5. F3 repeats the last line, or tells you what the keys do.

When you die you hear how far you got and a tip. Right arrow goes again, Left arrow quits.

## Keys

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

The [player guide](docs/GUIDE.md) explains everything else: every enemy, boss, event and set piece.

## Settings

Most choices are in the menu. The rest are in `BepInEx/config/unvaled.cfg`, which appears after the first start. Edit it with the game closed. The ones people ask for most:

| Setting | Default | What it does |
|---|---|---|
| `Speech.Output` | `Auto` | `Nvda`, `Sapi` (the Windows voice) or `Off` |
| `Speech.SapiRate` | `0` | Speed of the Windows voice, from -10 to 10 |
| `Audio.Music` | `Full` | `CampOnly` for silence while you fight, or `Off` |
| `Gameplay.MostAlive` | `6` | The most enemies at once, from 2 to 6 |
| `Gameplay.SideSwipes` | `true` | `false` if you cannot tell the bosses' side attacks by ear |

All of them are in the [player guide](docs/GUIDE.md#configuration).

## Is my save safe?

Yes. Saving and achievements are blocked from the moment a run or a selected level starts until you are back in the main menu, and your own coin, gear and story are put back from your save. Quitting, dying or closing the game in the middle changes nothing. The story skip does not change your save either: everything the skipped scene would have done still happens.

Your records are kept in a file of their own, `BepInEx/config/Unvaled.records.txt`.

## If something goes wrong

- **There is no Unvaled in the menu.** Check that `BepInEx/LogOutput.log` exists in the game folder. If it does not, BepInEx is not installed in the right place. If it does, search it for `Unvaled`. If the name is not there, the mod's files are in the wrong folder: see step 3 of Install.
- **F9 plays an error sound.** The mod found a problem at startup, often after a game update, and has turned itself off. The log says why.
- **The mod does not speak.** Check that `ValeSpeech.exe` and `nvdaControllerClient.dll` are next to the mod's other files. Some antivirus programs remove them. If you set `Speech.Output` to `Off`, parts of the menu have no sound, because the game has no recording for them.
- **Loading takes a while.** The first load of a run also loads the beasts and bosses from the story levels.

Still stuck? [Open an issue](https://github.com/audioses/unvaled/issues). [CONTRIBUTING.md](CONTRIBUTING.md) says what to put in it.

## Uninstall

Quit the game and delete `BepInEx/plugins/Unvaled/`. To remove your settings and records too, delete `unvaled.cfg` and every file starting with `Unvaled.records` in `BepInEx/config/`.

## Contributing

Bug reports, ideas and code are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md) for how to report, build and test.

## Credits

*The Vale: Shadow of the Crown* is by Falling Squirrel. This is an unofficial fan mod. It contains none of the game's files, and you need your own copy to play.

Speech through NVDA uses NV Access's `nvdaControllerClient.dll`, unmodified, under the LGPL 2.1. Its licence and a link to its source are in the download.

The mod itself is under the [MIT licence](LICENSE).
