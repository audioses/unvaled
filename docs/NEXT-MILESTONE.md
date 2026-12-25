# Unvaled: proposal for the next milestone

**Labels.** **[V]** means checked in the code or data. **[G]** means a guess or design judgement. **[IG]** means it can only be settled in the game.

**Paths.**
- `V/` is the local decompile of the game (not in the repository).
- Mod paths are relative to `src/`.
- Bank membership comes from `scratchpad/tools/banks.txt`.
- "P" means a persistent bank, loaded everywhere (`V/SceneController.cs:9, 30-42`).
- "A" means the arena's own scene bank. It is loaded while that arena is the current level (`V/SceneController.cs:137` unloads it, `:140` loads it). This is a new finding: the arena's own story sounds can be used, but only inside that arena.

---

## 0. Short answers to the three questions

### 0.1 What F1 and the other keys do

| Key (gamepad) | In a wave (briefing or fight) | In camp, spoils or shop | Source |
|---|---|---|---|
| **F1** (L3 tap) | Your HP as a percent clip, then the number of enemies left. Clips only, no NVDA text, because the next block or swing would cut NVDA off | HP percent plus a text line | `ModConfig.cs:77`, `RunController.cs:153-158, 186-194` |
| **F2** (L3 hold) | Tier, then "round R of five", "wave W of four", and your copper. A shop sound at the end means your second wind is ready | the same, plus text | `ModConfig.cs:78`, `RunController.cs:196-204` |
| **F3** (R3 hold) | Repeats the last line, then the controls for this phase | in camp, also the offered gear's stats | `RunController.cs:162-172`, `Camp.cs:124` |
| **F4** (R3 tap) | Skips the briefing and roll call and starts the fight | Ready (starts the briefing); Again on the death summary | `ModConfig.cs:80`, `RunController.cs:116, 120` |
| Left / Right arrow | your sword stick (the game's own) | pick the left or right option | `ModConfig.cs:81-82` |
| **F8** (L3) | **Does nothing during a run.** Cutscene skip only works in story mode (`CutsceneSkipFeature.cs:65` returns early while `SaveGuard.Active`) | | |
| F9 (R3) | | main menu only: opens the Unvaled menu | `ModConfig.cs:76` |

Pressing the same readout key again cuts it off, so you can hear a wind-up in silence (`RunController.cs:174-180`).

### 0.2 More cinematic scenes before battles

Yes. Section 4 describes them. The mod already has every building block: the Announcer queue, a routine runner (`R`), placed enemy barks (RollCall), and the game's own walk and enemy-move actions.

### 0.3 Are the bow and hunting levels hooked in?

**No [V].**
- `Arenas.All` holds exactly five arenas: Training, Wolves, Yard, Ridge and Pit (`Core/Content/Arenas.cs:52`).
- No hunting scene is in the table: 19, 20, 31, 73 and 97.
- The player never gets a bow (`Core/Run/Kit.cs:4-12`; `Services/LoadoutService.cs:40`).
- Every fight forces Combat control (`RunController.cs:470`), where the game's bow is a stub (`V/CombatPlayerState.cs:281-284`).

Section 5 says how the hunting levels should come in.

---

## 1. Mixed enemy rosters

### 1.1 Why you only heard humans [V]
- `Game/EnemyAdapter.cs:88` rejects any template whose armour has no fast or slow wind-up sound. Wolf, bear and nether-wolf armour have none; beasts warn with their voice instead (`V/BaseEnemy.cs:278-279, 289-290`).
- `EnemyAdapter.cs:89-91` rejects side-swipers whose third swing sound is null. That rejects the General.
- As a result, Wolf Hollow has no usable template and throws "no usable enemy template" (`RunController.cs:747-748`). The Pit falls back to its veterans (`WaveRecipe.cs:107-112`).

### 1.2 Player experience
- **Tier 1:** each arena plays its home family, and the wolves now work. The Pit gets the General back.
- **From Tier 2:** waves 2 and 3 may add one guest family. Guests always enter as a group from one side. The briefing names each family once, and the Shepherd calls out each family at most once (two callouts maximum).
- **The roll call says real names**, for example "two wolves right, warrior ahead". Today it says "STAGE" or "Easy", because the name is the last word of the GameObject name (ARCHITECTURE Deviation 53).
- **Champions from Tier 3:** the bestiary can supply a bear, a nether bear or a guardian as the champion of one middle arena.
- **Kept out until they have an approach cue:** swamp monsters and the shade. Their footsteps are null or almost null (from the research data dump, confirmed by the challenge).

### 1.3 Approach
1. **Fix the rejects first.** Changing `EnemyAdapter.cs:88-91` gives you working wolves and the General back, and nothing more. The other beasts are not in any current arena scene (challenge, item 12).
2. **Bestiary.** Additively load scenes 73, 74, 53 and 88 once at run start. Make them inert in `sceneLoaded`, clone their enemies into a session bank held in Init, then unload the scenes. This is the only route to humans and beasts in one wave, because no enemy prefabs exist as assets.
3. **Optional cheap arenas:** add 105 (nether wolves) or 32 (wolves) as single-family arenas. 74, 88 and 53 stay gated by live sound-pool measurements (`docs/DESIGN.md:337`).

### 1.4 Family table

Every Shepherd callout below is in GamePlay_VO (P) [V].

| Family | Source scene | Callout | Notes |
|---|---|---|---|
| wolves | 23 / 73 | `VO_effort_shepherd_prompt_wolves` | Single attacks and combos sound the same (same preAttack event) |
| bear | 73 | `..._prompt_bear` | Light hits never crit (takeCrit -1) except while it taunts |
| nether wolves | 74 / 105 | `..._prompt_nether_wolves` | Same combo-cue caveat as wolves |
| nether bear | 74 | `..._prompt_nether_bear` | Champion candidate |
| guardian | 53 | `..._prompt_guardian` | Champion only. The side swipe is announced by voice only; the swing itself is silent |
| undead / undead knight / undead uncle | 88 | `..._prompt_undead` | The bow-carrying undead are already neutralised |
| shade, swamp monster | 73, 74 | `..._prompt_shade`, `..._prompt_creatures` | Held until they have an approach cue |

**Pairings [G]:**
- soldiers with wolves ("war hounds");
- raiders with a bear;
- undead with nether wolves.

Training Grounds and the Pit stay pure human, because their soundscape is a crowd.

### 1.5 Implementation steps

**Game/**
- `EnemyAdapter.Reject`: accept a voice `preAttack` (plus `preComboAttack` if the enemy combos), or the armour wind-ups. For side swipes, accept voice `preSideSwipeAttack` or armour `sideSwipePreAttack`; otherwise set `_sideSwipeChance = 0` instead of rejecting.
- Keep **Phantom** off any template using `Armour_Bear`. Its `changePosition` sound is a quick-attack growl, so every teleport would sound like an incoming attack (challenge, missed point 1; `EnemyAdapter.cs:35`, `Traits.cs:32-36`).
- `SceneAdapter`: add `LoadInert(scene)`:
  - check the name with `CanStreamedLevelBeLoaded`;
  - save `GameManager.LocationType`, `Hub`, `isHub` and `allowCharacterMenu`;
  - in `sceneLoaded`, call `SetActive(false)` on every root;
  - restore the saved values and unload.
- In every arena, set `Reinforcements` to `enabled = false`. Its spawns are `Instantiate` calls with no parent, so they land in the active scene (Init). The capture prefix would miss them, and they would join the fight uncounted (`V/Reinforcements.cs:61-66`) [V code path, IG effect].

**Services/**
- New `Bestiary` with its **own holder** in Init. `TemplateBank`'s holder is moved into the arena and cleared on every load (`TemplateBank.cs:76, 120-125`).
- `Spawner.Spawn` already accepts any template.

**Features/**
- In `GauntletPatches`, extend the CharacterStart prefix as a backstop: any enemy whose scene is a bestiary scene is captured and destroyed.
- Build the bestiary during the run's first load. The game's load transition music covers the wait.

**Core/**
- New `Content/Bestiary.cs`: key prefix → family, display name, callout cue, role and minimum tier.
- `WaveRecipe`: add a guest draw (one family, waves 2-3, Tier 2 and up), and spawn guests on one side of `SpawnRing`.
- `Phrases.FoeName`: use the name table.
- Tests: every callout is persistent; no wave has more than two families; no guest appears in Tier 1.

### 1.6 Risks and the in-game checks that settle them [IG]
1. Before the fix, `LogOutput.log` should show `rejected Enemy_wolf … missing wind-up sound`.
2. Whether voice-only beast wind-ups and the silent guardian or General swing feel fair.
3. That `sceneLoaded` runs before any `Start`. Check with a log counter in a `Start` prefix; it must stay at 0.
4. That after the unload, each template's Weapon, Armour, VoiceSet and MovementSet and its sound-source transforms are still non-null, and are children of the template.
5. The sound-pool load per beast (breathing and idle loops) against the 40-voice pool.
6. How often charges trigger from 5-7 m: the wolf voice is 1.5 s, the bear 2.85 s.

---

## 2. The bow

### 2.1 Approach: a "volley opening" in Hunting control

This copies the campaign's own pattern: `Squad.NotifyPlayer` freezes the player, waits for an enemy within 1.5 m, then switches to Combat (`V/Squad.cs:155-176`).

It reuses only game code:
- `HuntingPlayerState`: draw, aim, release, nock and reload (`V/HuntingPlayerState.cs:30-81`);
- arrows hit any `Character` of another faction (`V/Character.cs:312-329`).

There is no input clash, because `PlayerFireSword` is not read in Hunting.

### 2.2 Player experience
1. A volley wave's briefing adds: "Volley! Hold Space or right trigger to draw, aim with the arrow keys, release." On entering Hunting, the game's own nock sound means "bow ready".
2. Enemies spawn at bearings 0, ±45 and ±90 only. Keyboard diagonals give exactly those angles. At 6 m the hit tolerance is about ±10° (research math), so the current ±60 and ±100 spots cannot be hit.
3. Hits play the enemy armour's arrow impact and its hurt voice (native).
   - A miss is silent in the game: the flight sound just stops.
   - The mod adds the Shepherd's own hunting coach lines: `VO_effort_shepherd_hunt_prompt_miss_left`, `_miss_right`, `_miss_wide`, `_miss_close`, `_hit` and `_kill` (all GamePlay_VO, P [V]).
   - The game's own left/right miss counters (`V/WeaponProjectile.cs:114-126`) only run for characters that track awareness (`V/Character.cs:150-155`). For combat enemies, the mod computes the miss side itself from the arrow's path [G].
4. When the first foe is within 1.5 m, or after a timeout (about 10 s), or when only ranged foes are left, the game switches to Combat. Its own weapon draw and combat-start sound mean "sword now".

### 2.3 How it fits sword and shield fights
- The volley is a **softening phase**: 3 damage per arrow, or ×3-4 on a crit or against a taunting enemy.
- During the volley there is **no shield and no mana** (`V/PlayerState.cs:24`). So volleys only open waves with no ranged role. Ranged spawns are held back until melee starts.
- **Which waves [G]:** wave 1 of rounds 2 and up, and only after the player picks "volley openings" in setup.
- Wolves charge at chance 1.0, so their window is short. That makes them a good "shoot fast" lesson.

### 2.4 Implementation steps
- **Core:**
  - `Run/Kit.cs`: add `Bow` (default `Weapon_Bow_Tier_1_PLAYER`).
  - `WavePlan.Volley` flag.
  - `SpawnRing`: volley bearings.
  - Tests: volley waves never have the Ranged role in the opening group.
- **Services:** `LoadoutService.cs:40`: include the bow in `ApplyKit` (`GiveItem` routes `RangedWeapon` correctly, `V/Player.cs:490-499`).
- **Features:**
  - `RunController.EnterFighting`: for a volley wave, set `DisableMove = true` and switch to `Hunting` instead of Combat.
  - `WaveRunner.Tick`: proximity or timeout, then clear `DisableMove`, **stop the Draw sound** (`HuntingPlayerState.ExitState` is empty, `V/HuntingPlayerState.cs:26-28`), then switch to Combat.
  - `EndCombat` (`RunController.cs:486-490`): also leave Hunting. A wave can end inside a volley.
  - `GauntletMenu`: a "Bow" step (Off / Volley openings).
- Later: bow tiers in Quartermaster offers. The bow item voice clips `VO_interact_item_bow_01..04_narrator` and `SFX_shop_bow` exist (notes).

### 2.5 Risks [IG]
1. That player arrows actually hit cloned enemies. Kinematic trigger against kinematic trigger is plausible; the campaign's boar level relies on it.
2. The position and rotation of the Hunting child object, which is where arrows start.
3. Enemy walk and charge speed, which sets the length of the shooting window.
4. That the Draw and Flight sounds are audible in the arena mix.
5. The switch from Hunting to Combat together with `MusicDirector`.
6. Shades are untouchable while moving, so keep them out of volleys.

---

## 3. Magic training

All of this follows the challenge's corrections.

### 3.1 Player experience
- **New setup step "Magic"** after Armour. The first entry is the default:
  1. **Earn (as now):** Spoils is unchanged.
  2. Flame sword.
  3. Fire wall.
  4. Both.
  5. No magic.
- A training track then asks for a tier, 1-5, using `Utterance.Tier`. The tier-1 entry warns: "tier one flame makes no impact sound". A tier-1 flame is silent on impact because the fire impact needs a damage bonus above 0 (`V/Character.cs:402`). **Default to tier 2.**
- Every label uses existing persistent clips: `Cue.SpoilsFlame`, `Cue.SpoilsFireWall`, `VO_menu_character_flame_weapon_narrator`, `..._fire_shield_narrator`, `VO_menu_character_tier_0N_narrator`.
- **First training wave:** full mana at the start, so the first cast and its key are taught at once. After that, normal charging. Kindled only rolls on wave 3 (`WaveRecipe.cs:57`), so this needs its own hook.
- **Audio cues:**

  | Moment | Sound |
  |---|---|
  | Mana full | the game's own `SFX_magic_mana_full`. The game's ready loop is null (challenge, from the asset), so the mod loops `SFX_magic_mana_loop` (P) on the Body source until you cast or the wave ends [IG: does it loop, does it suit?] **Superseded by ARCHITECTURE deviation 79: no loop, no line; the game's sound only.** |
  | Spell key pressed without full mana | `VO_prompt_player_cast_need_mana` (P), rate-limited |
  | 3 s before the flame expires | a cue, read from the private `_flamingSwordTimer` |
  | F1 during a fight | adds "mana N of 50" |
  | First "mana full" hint | NVDA text only: "Space or right trigger: flame sword. Alt or left trigger: fire wall." **Superseded by deviation 79: said at the end of a melee briefing, with a sample of the mana-full sound; F3 in a fight repeats it.** |

  **Never** use `VO_prompt_player_cast_flame` or `_cast_fire` as a hint. They are the player's own cast shouts (PlayerVoiceSet), so the hint would sound like a real cast.
- **Fix the existing clash:** `Cue.OmenKindled = VO_prompt_player_cast_flame` (`Core/Speech/Clips.cs:79`). Change it to `VO_effort_shepherd_magic_prompt` (wording [IG]) or to text.

### 3.2 Tiers and relics
- A training track sets the chosen spell(s) to the tier, and **both** relics (hit mana and block mana) to the same tier.
- The mana pool is shared, and charging only needs any spell tier above 0 (`V/CombatPlayerState.cs:327-339`).
- Mana is 50 (asset). Hits to full: 13, 9, 7, 6, 5 for relic tiers 1-5. Blocks to full: 25, 17, 13, 10, 9.

### 3.3 Waves that reward each spell
- **Throng** (fire wall): many low-HP basics, all three melee slots full, no ranged. The wall hits every enemy holding a slot, including enemies still walking in (`V/CombatManager.cs:336-345`; `V/BaseEnemy.cs:1375-1404`).
- **Brute** (flame sword): one or two armoured high-HP foes (knights, a captain, the General). Avoid the duelist trait: parried swings give 0 mana.
- **Both:** a champion with escorts. Wall the escorts, burn the sword for the champion.
- **Later:** fire casters from the bestiary (88 FireAttack, 78 Fin) to train block mana. Whether blocked fireballs count is [IG].

### 3.4 Implementation steps
- **Features:**
  - `GauntletMenu`: `SetupPicks.Magic` and `MagicTier`. `ArmourStep` goes to `MagicStep`, which goes to `GoStep` (`GauntletMenu.cs:108, 130`).
  - `RunController.NewRun` (`:321-331`): set the run's tiers and relics. Nothing else is needed, because `PrepareArena`'s `ApplyMagic` pushes them on every load (`:714-716`).
  - `Spoils`: restrict to trained spells **only when a training track is chosen**. Skip it entirely for "No magic".
  - `WaveRunner`: the ready loop, "need mana", flame expiry.
  - `EndCombat`: reset `_fireWallQueueTimer`. A wall cast in the last second of a wave would otherwise hit the next wave's first enemies [IG].
  - `RunController.SettleSeconds` (`:23`): lengthen it for Camp. Space and the right trigger are also MenuConfirm, so spamming a cast after a clear could start the next wave.
- **Services:** `LoadoutService.ApplyMagic` is unchanged. It uses raw setters, which are save-safe.
- **Core:** a `magic` field in `RunEntry` (`RecordBook.cs:73-81`), so trained runs do not pollute personal bests.

### 3.5 Risks [IG]
- How audible a tier-1 flame is.
- ~~Whether the mana loop actually loops.~~ (The loop is removed: deviation 79.)
- The wording of `VO_effort_shepherd_magic_prompt` and `_need_mana`.
- How a bare Alt behaves with NVDA running.

---

## 4. Cinematic pre-battle scenes (new)

### 4.1 How the game builds its own scenes [V]
- **The building block is `EventAudioSequencer`:** an array of `Sequence` entries played one after another (`V/EventAudioSequencer.cs:32-80`).
  - Each step plays with `getDuration:true`.
  - It advances after the clip's duration plus `postDelay`, or at `overrideSequenceTime` if that is set (`:64`).
- **Positioning:** each `Sequence` plays either at a scene GameObject (`sourceOfEvent`) or at one of the player's fixed points: Head, FrontLeft, LeftShoulder and so on (`V/Sequence.cs:19-35`).
- **Moving emitters:** an `AudioWrapper` follows its transform every frame (`V/AudioWrapper.cs:72-74`). Moving the transform moves the sound.
- **The player walks** through `EventMovePlayer`, which sets `Player.CinemaMove` (`V/EventMovePlayer.cs:26-32`). `CinemaPlayerState` walks the player there (`V/CinemaPlayerState.cs:11-44`), and the player's own footsteps play because `StepDistance` and `MoveType` come from the request (`V/Player.cs:399-420`; `V/Character.cs:210-240`).
- **Enemies walk** through `EventMoveEnemy`, which calls the public `BaseEnemy.ActionMoveToPos(Vector3, moveType)` (`V/EventMoveEnemy.cs:24`; `V/BaseEnemy.cs:1369-1388`). The enemy's own armour and footstep sounds play. Enemies in Cinema behaviour make no decisions of their own (`V/BaseEnemy.cs:139-142`), which is exactly how the mod's frozen roll-call enemies are held (`Spawner.cs:52`).
- **Unknown events fail silently:** `PostEvent` returning 0 just frees the voice (`V/AudioWrapper.cs:96-100`).

### 4.2 Sound palette [V for bank membership; wording and tone IG]

**Persistent banks (P), usable everywhere:**

| Bank | Events |
|---|---|
| Enviro_SFX | `AMB_crowd_streetfight_prefight_loop`, `_streetfight_cheer`, `_cheer_end_final`, `AMB_crowd_final_fight_loop_base`, `_cheer`, `_jeer`, `AMB_battle`, `AMB_battle_charge`, `SFX_battle_charge`, `SFX_enviro_camp_army_marching_loop`, `SFX_enviro_door_open` / `_close`, `SFX_enviro_fire`, the distant-fight `*_BACKGROUND` impacts and Shepherd efforts |
| GamePlay_SFX | `SFX_effort_wolf_howling`, `SFX_effort_netherwolf_howling`, `SFX_effort_bear_intro`, `SFX_effort_wolf_1st_growl` / `_2nd_growl`, `SFX_move_walk_plate` / `chain` / `leather`, `SFX_relic_cinema`, `SFX_rift_cinema` |
| GamePlay_VO | `VO_effort_captain01_charge`, `VO_effort_raider02_charge` / `03`, `VO_effort_warrior0N_charge`, all `VO_effort_shepherd_prompt_*`, `VO_effort_shepherd_encourage` |
| COMBAT | `MUSIC_combat_drums01`, `MUSIC_combat_drums_final_quiet` |
| Transitions | `STINGER_Boss_Defeat` |

**Arena banks (A), usable only in their own arena:**

| Arena | Events |
|---|---|
| Pit (`CH07_04_prize`) | `SFX_story_7_03_prisoner_War_Horn`, `SFX_enviro_7_04_prize_Cheering_Booing`, `SFX_enviro_7_04_prize_Hammer_Carry`, `VO_story_7_04_prize_intro_05_general`, `VO_story_7_04_prize_combat_03..07_general` |
| Training Grounds | `VO_story_5_02_fights_barks_fightmaster` |
| Yard | `SFX_story_6_03_combat_stores_fire` |
| Ridge | `SFX_enviro_3_10_combat_clan_rockslide_long` |

Story voice lines may mention plot events. Audition each one before using it [IG].

### 4.3 Player experience: the scripts

Bearings are relative to your facing. The text is spoken through NVDA at the end, merged with the existing "round R of five" line (`RunController.cs:376-382`).

**Arrival scene, once per arena per run, at most 16 s plus the round line:**
1. 2 s of the arena's own ambience.
2. You walk 3 m forward: your own armour and footsteps (CinemaMove).
3. Three or four placed sounds for the arena (table below).
4. Round earcon, tier, "R of five", NVDA text.

| Arena | Beats | NVDA text (example) |
|---|---|---|
| Training Grounds | prefight crowd loop behind you, 10 m, rising (P) → fightmaster bark ahead, 8 m (A) → streetfight cheer (P) | "The Training Grounds. Fighters ring the yard; the fight-master calls you in." |
| Wolf Hollow | wolf howl far left, 20 m (P) → howl far right (P) → growl close ahead (P) | "Wolf Hollow. Night forest. Howls on both sides." |
| Soldiers' Yard | burning stores ahead-left (A) → marching loop sliding from right 15 m to ahead 10 m over 6 s (P, moving emitter) → distant battle (P) | "The Soldiers' Yard. The stores burn; a column marches in from the right." |
| Clansman Ridge | rockslide behind you (A) → raider charge cry far left, then far right (P) | "Clansman Ridge. Rocks seal the path behind you. Raiders cry from the slopes." |
| The Pit | war horn far ahead, 25 m (A) → crowd bed starts (P, already the Pit's bed) → cheering and booing around you (A) | "The Pit. A war horn; the camp crowd presses around the ring." |

**Champion entrance, before wave 4's roll call, at most 10 s; full form the first time per run, then off:**
- Drums: `MUSIC_combat_drums_final_quiet` (P). In the Pit, the crowd jeer instead.
- The champion is spawned frozen 12 m ahead and **walks** to its roll-call spot 6 m ahead with `ActionMoveToPos(…, Walk)`. Its own plate or paws approach you.
- Signatures:
  - Pit: hammer drag (A), then one General line (A).
  - Captain: `VO_effort_captain01_charge` (P).
  - Alpha wolf: a howl from its own position (P).
  - Clan Chief: its own `VoiceSet.taunt`.
- Then the normal roll call runs. The champion's second bark is dropped so it does not repeat.

**Tier change, at most 8 s, every new tier:**
- `SFX_rift_cinema` (P, tone [IG]), the tier clip, `AMB_crowd_streetfight_cheer_end_final` (P).
- NVDA text: "Tier 2. Enemies hit harder and champions grow." Generate it from `RunRules`, so it never lies.

**Skipping:**
- Enter, F4 or R3 tap, or **F8** skips. Skipping stops every scene sound, snaps the walk or the champion to its end point (`Character.Teleport`, `V/Character.cs:127-133`), and still says the round line.
- A press in the very first frame is ignored. There is no 1 s settle wait here.
- **Gamepad clash:** L3 is both Status and SkipCutscene (`ModConfig.cs:77, 83`). During a scene, readouts are suppressed and an L3 tap means skip.

**Replays:** config `Gameplay.Scenes = FirstPerRun | Always | Off`. Optionally, F8 in camp replays this arena's scene on keyboard.

### 4.4 Implementation steps
- **Core** (pure, tested):
  - `Cutscene/ScenePlan.cs`: `Beat { Event; Source = Narrator | Shepherd | Point(bearing, m) | Moving(fromBearing, toBearing, m, s) | Champion; StartAt; MaxSeconds; Loop }`, plus `Text`.
  - `Content/Scenes.cs`: one plan per arena id, plus champion and tier plans.
  - `SceneBook`: first time per run, the same pattern as `HintBook`.
  - Tests:
    - every event is in a persistent bank, **or** in that arena's own bank. This needs an arena-bank fixture extracted from `banks.txt`; today's linter only knows persistent events (`ContentLinterTests.cs:43-46`);
    - the sum of `MaxSeconds` is at most 16 s for an arrival, 10 s for a champion, 8 s for a tier;
    - every scene has text.
- **Services:**
  - New `Stage`: emitter transforms under a holder in Init, placed relative to the player's facing, moved per frame.
  - It plays through `SoundCatalog.Get(name)` and `SoundManager.PlaySound(se, goId, t, stopOnLoad:true, getDuration:true)`.
  - `StopAll` stops each playing sound by (SoundEvent, goId). Fades must be whole seconds: the wrapper casts the fade time to an int before multiplying by 1000 (`audio-ui.md`, AudioWrapper note).
  - Before each beat, check that at least `MinFreeWrappers` voices are free; drop the beat otherwise.
- **Game:** `EnemyAdapter.WalkTo(e, pos)` wraps `ActionMoveToPos`. `PlayerAdapter.WalkTo(dest)` sets `CinemaMove` with the same fields `EventMovePlayer` sets.
- **Features:**
  - New `Gauntlet/ScenePlayer`: a coroutine on `R` with a hard 20 s wall-clock cap.
  - `RunController.Arrive()` (`:369-385`): run the scene between the ambience and the round line.
  - `Tick`: add a skip case for `RunPhase.Arrival` (`:114-122`).
  - `Brief()` (`:434-457`): the champion entrance before the roll call.
  - `Spawner`: a spawn-distance override for the champion.

### 4.5 Risks [IG]
1. Arena-bank wording: story lines may name Alex or plot events. Audition them in each arena, which means extending DevTools F10 to scene events.
2. How audible emitters are at 15-25 m with Wwise attenuation. Tune distances by ear.
3. The player walk hitting a `Boundary` wall (wall-bump sound), and the moved spawn point changing ambience distance. Fallback: teleport back after the scene.
4. Whether a frozen (Cinema-behaviour) clone actually runs `MoveToPos`. The game's own `EventMoveEnemy` relies on this, but it is unproven on mod clones.
5. Loops left playing after a skip: `StopAll`, plus `stopOnLoad`, cover loads.
6. Order against `MusicDirector`: the scene must finish before camp music starts, and the Pit's crowd bed must not start twice.

---

## 5. Hunting levels (bow hunting): whether and how

**Not as melee arenas [V].**
- CH05_02_hunting (73) has 34 EventManagers and prey `Reinforcements` that spawn in `Update` with no gate (`V/Reinforcements.cs:61-89`).
- Whether its spawner is infinite depends on the serialized `_infiniteSpawn` flag (`:80`). The notes say infinite; the challenge says finite. [IG]
- Spawned boars are `EnemySoldier`s placed in Init, so the capture prefix misses them.

**Yes, in two steps:**
1. **As a bestiary source (Part 1):** 73 gives the bear, the shade and the wolves (hp12 and hp16). The player never visits it.
2. **Later, as "The Hunt", an opt-in bonus round between tiers (about 90 s or 10 arrows):**
   - Hunting control with free movement, the scene's own prey spawner left running, story scripts off.
   - Prey are `HuntingAnimal`s: they freeze when you are far and flee when you are close (`V/HuntingAnimal.cs:10-42`).
   - The game already counts left and right misses (`V/WeaponProjectile.cs:114-126`), hits, kills and escapes (`V/Animal.cs:121-123, 174-179, 190-191`; `V/PlayerManager.cs:6-46`).
   - The mod polls `PlayerManager.ReactionCount` and plays the matching persistent Shepherd hunting line: `VO_effort_shepherd_hunt_intro`, `_prompt_miss_left` / `_right` / `_wide` / `_close`, `_hit`, `_kill`, `_escaped`, `_another`, `_charge`, plus `VO_hint_player_bow_or_charge`.
   - All prey sounds are in GamePlay_SFX (P) [V].
   - Copper per kill.
   - **Prerequisites:** the bow in `Kit` (Part 2) and the inert-scene and `Reinforcements` handling (Part 1).

**[IG] for the Hunt:**
- whether prey spawn and behave with story scripts off;
- that boar charges are survivable without a shield;
- how far prey sounds carry.

**Open_Combat_DEMO (105)**, with six nether wolves and the developers' Hunting demo, is the best first **volley-showcase arena** once Parts 1 and 2 are done.

---

## 6. Order of work (safest first)
1. **Reject fix plus the Phantom guard** (Game/EnemyAdapter). Check: Wolf Hollow runs and the General returns. Small diff, big win.
2. **Disable `Reinforcements` in every arena** (Game/SceneAdapter). One line; protects every future arena.
3. **Magic setup step, with the corrected defaults** and the Kindled clip fix. Uses only existing paths (raw setters, `ApplyMagic`).
4. **Arrival scenes for the five arenas.** Start with persistent-only beats, then add the A-bank beats after auditioning them. No gameplay risk.
5. **Champion entrance** (enemy walk-in) and the tier scene.
6. **Bow in the Kit plus volley openings.**
7. **Bestiary plus name table**, then guest families in waves.
8. **Single-family arenas 105 and 32**; then The Hunt bonus round.
9. 74, 88 and 53 only after live sound-pool measurements (`docs/DESIGN.md:337`).

## 7. Questions only you can answer
1. "The bow shooting doesn't work": do you mean **your own bow** (you cannot shoot in the arena at all), or **enemy archers** (they miss on purpose, or some never shoot)?
2. Bow style: **volley openings** (stand still, shoot as they come in, then the sword), a separate **Hunt bonus round** with free movement, or both?
3. In mixed waves, should **humans and beasts share one wave**, or should each wave stay one family and the mix happen across waves?
4. Scenes: are campaign **story voices** (the Shepherd, the General, the fight-master) welcome even if they reference story events, or do you want **sounds plus NVDA text only**? And should the scenes play the first time per run or every visit?
5. Magic training: which **default tier** do you want (I suggest 2, because tier-1 flame is silent on impact), and should trained runs keep **separate records**?

---

Not checked: the scene-bank voice lines' wording, Armour_Wolf's impact sounds (which decide whether the Alpha's ironhide trait can apply), the serialized `_infiniteSpawn` flag in level 73, and `UseAwareness()` per class. Main risk: the scenes rely on arena-bank events, so a wrong event is silent rather than an error (`V/AudioWrapper.cs:96-100`). The per-arena bank test in 4.4 is what catches that.
## 8. The player's answers (2026-12-01)
1. Bow: nothing broken. It did not fire because the arena runs in sword (Combat) control, which is expected.
2. Bow style: **both**: volley openings on some waves, plus the separate Hunt bonus round.
3. Mixed rosters: **random**: some waves mix humans and beasts, others stay one family.
4. Scenes: **story voices are welcome** (Shepherd, General, fight-master) alongside effects and NVDA text. Lines that clearly name plot events should still be dropped; the player can flag any with DevTools F10 audition.
5. Magic (decided by default, not asked): default tier 2; trained runs keep a separate record tag so they do not mix with earned-magic bests.
