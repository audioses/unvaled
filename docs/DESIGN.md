# Unvaled: game design (v1)

Unvaled is an endless arena mode for *The Vale: Shadow of the Crown*. It is built for players who play by ear.

This document says what the player hears and does. `ARCHITECTURE.md` says how it is built. Where the two disagree, this document is the spec and the other one must change.

Sources: `notes/critic.md` (authoritative), the other research notes, `tools/banks.txt` and the decompile. Every Wwise event named below was checked against `banks.txt` and is in a **persistent** bank, so it can play in any scene: ATMOSPHERE, COMBAT, THEME, TRANSITION, Transitions, Enviro_SFX, GamePlay_SFX, Menu_SFX, GamePlay_VO, Interactions_VO or Menu_VO.

**[ear]** marks a clip whose exact *wording* has not been heard yet. Every clip goes through one `SoundCatalog` with config overrides (see `ARCHITECTURE.md` §10). A badly worded clip is fixed with a one-line remap, not a code change. The M0 audition pass (ARCHITECTURE §15) settles these.

---

## 1. Pillars (each one is enforced in code and tested)

1. **Every threat stays audible.** Escalation comes from enemy count, HP, damage, traits and gear. A telegraph is never shortened (§10).
2. **The mod never talks over a telegraph.** While a wave is live, the mod speaks only when you ask for it (F1/F2). Coin clinks and crowd reactions wait until no enemy is winding up or swinging, and are dropped if they wait longer than 3 s.
3. **There is never a silent "what now?"** The game's own weapon draw means *fight*. The sheath means *safe*. Every menu says its name when it opens, and every wait ends with a spoken prompt.
4. **No time pressure outside combat.** There are no menu timeouts and no auto-advance. The next wave starts only when you press Ready.
5. **Choices are quick, binary and spatial.** Option A plays at your front-left and option B at your front-right. You press Left or Right.
6. **Dying teaches.** Every death ends with a coaching tip picked from what killed you, your result, and the gap to your best. Two presses start the next run.
7. **The campaign is never touched.** Saves and achievements are blocked for the whole run, and your real save is restored on every way out (§12).

---

## 2. The run at a glance

```
Main menu → F9 / R3 → Unvaled menu → Start → setup (difficulty, weapon, shield, armour)
  Tier 1
    Round 1 (Training Grounds) : Arrival → [Camp → Briefing → Fight → Clear] × 3 → Champion → Spoils → Quartermaster → Travel
    Round 2..4 (seeded shuffle of Wolf Hollow, Soldiers' Yard, Clansman Ridge)
    Round 5 (The Pit, the General)
  Tier 2: the same rotation, harder ... endless
Death → Tip → Result → New best? → Again / Quit
```

- **Address.** Tier T (1, 2, …) → Round R (1–5, one arena each) → Wave W (1–4, wave 4 is the Champion).
- **Every progress number has a shipped clip:**
  - the round is spoken as "R of five" (`VO_interact_stats_0<R>_narrator` + `VO_interact_stats_OF_FIVE_narrator`);
  - the wave as "W of four" (`VO_interact_stats_0<W>_narrator` + `VO_interact_stats_OF_FOUR_narrator`);
  - the tier as `VO_menu_character_tier_0<T>_narrator` for T ≤ 5 (§9.4 covers T ≥ 6).
- **Telling round from wave by ear.** Each is preceded by its own earcon: `SFX_menu_open_map` before a round, `SFX_menu_accept` before a wave. The denominator differs too ("of five" against "of four").
- **Rotation length comes from the arena list.** If an arena is dropped after playtesting, "of five" becomes "of four" automatically: the clip is chosen from the list length.
- **Expected length** (estimate, to be tuned by playtest):

  | Unit | Time |
  |---|---|
  | wave | 1–2 min |
  | round | 6–9 min |
  | tier | 35–45 min |
  | first run of a new player | ends in Tier 1, Round 3–4 |

---

## 3. Controls

All bindings are free in the base game (critic §2.11) and can be rebound through BepInEx config (Input System control paths). F12 is avoided: the Steam overlay takes a screenshot on it, with a shutter sound over the narration.

| Action | Keyboard | Gamepad | Where it works |
|---|---|---|---|
| Open the Unvaled menu | **F9** | **R3** (right stick press) | Main menu only, after "press any key" |
| Status: your HP %, enemies left in the wave | **F1** | **L3 tap** | Arena, any time, mid-fight included |
| Progress: tier, round, wave, purse | **F2** | **L3 hold** (0.6 s) | Arena, any time |
| Details: the offer's stat chains; repeat the last announcement | **F3** | **R3 hold** (0.6 s) | Camp, shop, menus |
| Ready: start the briefing; skip the rest of the briefing | **F4** | **R3 tap** | Camp, briefing, death summary (= Again) |
| Pick the left option | **Left arrow** | **D-pad left** | Binary choices (camp, spoils, death) |
| Pick the right option | **Right arrow** | **D-pad right** | Binary choices |
| Menu up / down, confirm, back | game's own `MenuVertical`, `MenuConfirm` (Space/Enter/South), `MenuCancel` (Alt/East) | same | Unvaled menus |
| Character menu (gear, magic tiers, coin) | Tab (native) | Select (native) | Arena; pauses the game |
| Pause → Quit (ends the run, keeps your record) | Esc (native) | Start (native) | Arena |
| Cutscene: skip line (tap) / fast-forward scene (hold 1 s) | **F8** | **L3** | Story mode only (§13) |

Rules that keep the bindings unambiguous:
- **One meaning per button in each context.**
  - R3 tap means Ready, R3 hold means Details. The tap fires on release, before 0.6 s.
  - L3 means Status in the arena and cutscene skip in story mode. The two never coexist, because the skipper is off during a run.
  - The d-pad is only used for choices. It never means Progress.
- **Left and right arrows are safe in the camp.** In combat they are the sword stick. In the camp you are in *Cinema* control, where the player state reads no input, and the Gauntlet's own menus hold the top input priority. An arrow press can therefore never swing your sword during a choice.
- **Every mod action is gated:** no other menu, message box or pause is open, and no level is loading.

---

## 4. Session flow, second by second

### 4.1 Unvaled menu (main menu, F9 / R3)

An own audio menu. It holds the top input priority while open, and closes one frame after the confirm press so the press does not leak into the game.

| Sound | Clip |
|---|---|
| Move | `SFX_menu_feedback_click` |
| End of list | `SFX_menu_end_of_list` |
| Confirm | `SFX_menu_accept` |

| # | Entry (spoken label) | Action |
|---|---|---|
| title | `VO_menu_top_of_demo_narrator` [ear] | — |
| 1 | Start: `VO_menu_demo_open_combat` [ear] | setup chain (§4.2) |
| 2 | Personal best: `VO_menu_character_review_stats_narrator` | speaks the best result for the last-used difficulty (§9.3) |
| 3 | Back: `VO_menu_back_narrator` | closes the menu |

If the mod failed its startup checks, the menu opens to `SFX_menu_end_of_list` + `SFX_transition_replay` (the error sting) and offers only Back. The campaign is untouched.

### 4.2 Setup chain (each step remembers your last pick; Ready at any step starts the run with the current picks)

| Step | Prompt | Left option (FrontLeft) | Right option (FrontRight) | Confirm sound |
|---|---|---|---|---|
| 1 Difficulty | `VO_menu_options_difficulty_narrator` | 3-entry list (up/down): `VO_menu_options_difficulty_casual_narrator` / `..._normal_narrator` / `..._hard_narrator` | | `..._<x>_confirm_narrator` |
| 2 Weapon | `VO_menu_demo_select_weapon` | light blade `VO_menu_demo_light_blade` → `Weapon_Sword_Tier_2_PLAYER` | hammer `VO_menu_demo_hammer` → `Weapon_Hammer_Tier_3_PLAYER` | `..._selected` |
| 3 Shield | `VO_menu_character_shield_narrator` | `VO_menu_demo_light_shield` → `Shield_Wood_Tier_2_PLAYER` | `VO_menu_demo_heavy_shield` → `Shield_Wood_Tier_3_PLAYER` | `..._selected` |
| 4 Armour | `VO_menu_demo_select_armour` | `VO_menu_demo_leather` → `Armour_Light_Tier_1_PLAYER` | `VO_menu_demo_plate` → `Armour_Heavy_Tier_2_PLAYER` | `..._selected` |
| 5 Go | `VO_menu_demo_open_combat_start_prompt` [ear] | — | — | confirm or Ready |

- **Difficulty is the game's own difficulty, used for this run only.** Casual is the accessibility on-ramp: 200 HP instead of 50, double damage dealt, longer gaps between enemy attacks.
  - It is set on `CombatManager.Difficulty` for the run.
  - Your saved difficulty is restored on exit, because saves are blocked and the exit restores the save buffer.
  - Records are kept per difficulty.
- **Fastest start for a returning player:** F9, Start, F4. That is three presses.
- **Loading:** after Go, the game's own load transition plays (`MUSIC_transition_victory`), then Round 1 loads.

### 4.3 Arrival in an arena (round start, about 4 s)

Arrival happens at least 1.5 s after the load, once the game has finished resetting the mixer (critic §2.1).

1. About 1 s of arena ambience on its own. This is the arena's identity.
2. `SFX_menu_open_map`.
3. Tier clip, only on the first round of a run or of a new tier.
4. "R of five" (FrontCenter, narrator).
5. Camp music starts (§11).
6. Camp (§4.4).

### 4.4 Camp (between waves, player in Cinema control, shield lowered, no enemies)

Camp speech is capped at **one reward line plus one offer**. Anything longer goes through Details.

1. **Reward** (from the wave just cleared; skipped on arrival): `SFX_shop_coin_exchange_medium` (or `_large` after a perfect wave), then `CoinPlayback.PlayCoin(reward)` ("N copper", FrontRight). If the purse is full, the purse-full cue follows (§8.4).
2. **Set offer** before waves 1–3 (Draft mode). There is none before the champion wave and none before the very first wave of a run.
   - The Quartermaster rolls a weapon + armour set (§7).
   - It is played at **FrontRight**: shop sting(s), then each item's title clip (`ItemDescription.Audio[0]`, the game's own item name).
   - **Only slots that differ from your current gear are spoken.** The sting alone tells the archetype in half a second:

     | Slot | Stings |
     |---|---|
     | weapon | `SFX_shop_weapon_blade_light` / `SFX_shop_weapon_blade_heavy` / `SFX_shop_weapon_blunt` |
     | armour | `SFX_shop_armour_leather` / `SFX_shop_armour_chain` / `SFX_shop_armour_plate` |

   - **Right = take:** `SFX_menu_accept`, then the new weapon's own draw sound (`WeaponStats.draw`), so you feel the new weapon.
   - **Left = keep:** `SFX_menu_feedback_click`.
   - **Details (F3 / R3 hold):** the items' stat chains (`ItemStatDescriptions[i].Audio`), the same ones the campaign shop uses. Weapon first.
   - Pressing Ready without choosing means keep.
3. **Ready prompt:** `VO_menu_demo_open_combat_start_prompt` [ear], spoken once. Then camp music, and you take your time.
4. **Between-wave heal:** +10% of max HP, applied silently. F1 tells you your HP.

### 4.5 Briefing (starts on Ready; Ready again skips the rest)

| Order | Sound | Emitter |
|---|---|---|
| 1 | `SFX_menu_accept` | FrontCenter |
| 2 | "W of four": `VO_interact_stats_0<W>_narrator` + `VO_interact_stats_OF_FOUR_narrator` | FrontCenter |
| 3 | Wave 1 and champion only: the arena's family callout (§6) | **LeftShoulder**. The Shepherd is your corner-man, always over your left shoulder |
| 4 | Wave 3 only: the omen line (§5.3) | LeftShoulder |
| 5 | Champion only: the champion hint (§6) | LeftShoulder |
| 6 | **Roll call** (below) | each enemy's own head, 5–7 m out |
| 7 | **Fight**: the game's own combat start. Your weapon draw, the combat-start transition and the combat mix. All enemies come alive at once. Music steps up (§11) | native |

**Roll call.** The enemies of the opening group are spawned frozen and announce themselves from where they stand, ordered left to right, with a 0.5 s gap between them. In about 3–6 s you learn **how many**, **what family** and **which side** before anything moves.
- Each enemy plays its own `VoiceSet.found`. If that is missing, it plays `discover`, then `taunt`, then its weapon's draw sound.
- An enemy spawned on your left will almost always take the left melee slot, because it walks to the closest open slot.
- **Elites add a trait signature** (§5.2) right after their bark, using their own sounds.
- **The champion is called last.** It is placed centre and barks twice (`found`, then `taunt`).
- **Cap:** the roll call never runs longer than 8 s. If the budget runs out, the remaining elite signatures are dropped first, then the second champion bark.
- **Fallback:** if the roll call is turned off in config (`Gameplay.RollCall=false`), or if frozen spawning fails its M1 check, the opening group spawns already fighting, as the base game does.

### 4.6 Fight

The mod is **silent** during the fight, except for these:

| When | Sound | Gate |
|---|---|---|
| Kill | 1–3 × `SFX_shop_coin_single0<1-5>` at FrontRight. The count is your current streak tier (§8.2) | After the death voice ends **and** no enemy is winding up or swinging; dropped after 3 s |
| Skill bonus (crit during a taunt, or a hit in the punish window after your block) | 1 × `SFX_shop_coin_single0<1-5>`; in the Pit also `AMB_crowd_final_fight_cheer` | same gate |
| The last enemy of the wave has entered | `SFX_menu_end_of_list`, once | same gate |
| A queued enemy spawns mid-wave | its natural footsteps + weapon draw (native) | Only when the sound pool allows (§10, item 3), and at least 2 s after the previous enemy's death voice ended |
| Champion drops below 50% HP (phase 2) | The Pit: `AMB_crowd_final_fight_jeer`; elsewhere: `MUSIC_combat_final_stinger` | same gate |

**On demand.** You asked for it, so it may play mid-fight; pressing again cuts it off.
- **F1 Status.**
  - HP: `VO_interact_stats_<NN>_PERCENT_narrator`. Below 20 the exact percent is used (clips 00–19 exist). Above that it is rounded down to 5.
  - Then enemies left in the wave: `VO_interact_stats_<NN>_narrator`. A wave never exceeds 10, so this always works.
- **F2 Progress.** Tier → `SFX_menu_open_map` + "R of five" → "W of four" → purse via `PlayCoin(purse, VO_interact_shop_CopperCount_narrator_you_have)`.

### 4.7 Clear

The wave is clear when every enemy the mod spawned is dead or gone.

1. The last death plays naturally.
2. The game's own combat end: sheath sound, combat-end transition and base mix. **This is "safe".**
3. A perfect wave (no HP lost) adds `AMB_crowd_streetfight_cheer_end` and then `SFX_shop_coin_exchange_large`.
4. Camp (§4.4).

### 4.8 Champion down → Spoils → Quartermaster → Travel

1. `STINGER_Boss_Defeat`, music `MUSIC_combat_final_end`. The crowd cheers (§11): `AMB_crowd_streetfight_cheer_end`, or `AMB_crowd_streetfight_cheer_end_final` in the Pit.
2. Round reward via `PlayCoin`. Heal 50% of max HP. A champion wave that stalled out (§10.8) pays no round reward and gets no cheer.
3. **Spoils: one binary magic pick.**
   - **Left:** Flame weapon, `VO_menu_character_flame_weapon_narrator` + `VO_menu_character_tier_0<N>_narrator`, at FrontLeft. Taking it raises flame weapon tier and Favour of the Weapon (hit mana) by 1 each.
   - **Right:** Fire wall, `VO_menu_character_fire_shield_narrator` + `VO_menu_character_tier_0<N>_narrator`, at FrontRight. Taking it raises fire wall tier and Favour of the Shield (block mana) by 1 each.
   - Each pick is the aggressive or the defensive build. Your mana fills from hits, blocks or both, and casts with the native keys: Space/RT for the flame weapon, Alt/LT for the fire wall. `SFX_magic_mana_full` tells you that you are charged.
   - When one side is at tier 5, it is replaced by a coin purse: `VO_interact_loot_narrator` + `PlayCoin(100)`.
   - Mana refills every wave, because the game zeroes it whenever combat starts. Magic is a per-wave resource, which is easy to read.
4. **Quartermaster** (§8.3).
5. **Travel.** `MUSIC_transition_victory` plays, then the next arena loads. Your HP carries over, plus 25% of max.

At the end of Round 5 the tier goes up. On arrival you hear the new tier clip, and `MUSIC_theme_victory` plays in the first camp.

### 4.9 Death → summary → again

1. You die normally: death voice, weapon drop, `SFX_transition_death`. The game's reload is intercepted.
2. The mixer is forced back to base and there is a 1 s wait. Then, at FrontCenter:
   1. **Tip:** one `VO_prompt_player_replay_*` line chosen from what killed you (§9.1). This is the game's own retry coaching, aimed at your actual mistake.
   2. **Result:** the depth you reached: tier clip, round "R of five", wave "W of four".
   3. **New best:** `AMB_crowd_streetfight_cheer_end_final` + `MUSIC_combat_final_stinger`. **Not a new best:** `SFX_menu_end_of_list`, then your best is spoken the same way, so you hear the gap.
3. **Again or Quit**, spatial:
   - **Left = Quit:** `VO_menu_pause_quit_narrator` at FrontLeft.
   - **Right = Again:** `SFX_transition_replay` + `VO_menu_main_start_game_narrator` [ear] at FrontRight.
   - Ready also means Again. Again restarts at Tier 1 Round 1 with the same setup.
4. **If the summary turns out to be inaudible after the death transition** (verified in M1), config `Gameplay.DeathSummary=AfterReload` plays the same summary right after the arena reloads instead.

Quitting from the pause menu also records your depth. It ends the run the same way, without the tip.

---

## 5. Enemy variety from existing logic

### 5.1 Template rules (applied once to every captured enemy template)

- **Arena-friendly behaviour:**
  - `_meleeRegion = None`: take the closest open slot instead of waiting forever for one slot;
  - `_waitForClosestSpot = false`;
  - `Squad = null`;
  - start frozen (Cinema behaviour) when the roll call is on, otherwise Combat.
- **No fake archers.** If the template's arrow accuracy (`rangeHitChance`) is 0, its pre-melee arrow phase is removed (`_rangedAttacksBeforeMoveToMelee = 0`). Many melee enemies carry a bow that always misses, and those shots would waste the shared pool of 8 arrows and add noise.
- **No crash-throws.** `_chargeThrowChance = 0` unless the template has ranged weapon stats.
- **Shared assets are never edited.** Damage changes go onto a per-scene copy of the enemy weapon stats.

### 5.2 Elite traits (each needs the template's own sounds; a probe skips a trait whose sounds are missing)

| Trait | What changes | Needs these sounds | Roll-call signature | How to beat it |
|---|---|---|---|---|
| Duelist | parries everything, counters often (block chance 1, counter 0.6) | weapon `parry`, voice `counterAttack` | parry clang, then counter voice | heavy attack (guard break) |
| Charger | always charges in (`chargeInChance` 1) | voice `charge` with a length | charge yell | block as the yell ends |
| Ironhide | shrugs off 2 light hits during its wind-up (`_hitResistCount` 2) | armour impact sounds | armour clank | heavy attack, or wait for the punish window |
| Phantom | teleports between slots (`_teleportChangePosition`) | armour `changePosition` | the shimmer | track where the shimmer lands |
| Frenzied | combos more often (`comboPickerChance` 0.6) | combo patterns, `fastPreAttack`, voice `preComboAttack` | the combo wind-up voice | hold the block through the combo |
| Braggart | taunts often (`tauntChance` 0.6, up to 5) | voice `taunt` | taunt, twice | hit during a taunt = guaranteed crit (+5 copper) |

- Elites also get **HP ×1.5** and pay double.
- **Side swipes are never added** to any enemy. An authored side swipe is kept only when its wind-up and its swing are both audible; the General's and the Guardian's come from the story scenes' own event (ARCHITECTURE Deviation 147).
- **Armour is never swapped between species**, because armour carries the wind-up sounds. What you hear is what hits you.

### 5.3 Omens (wave 3 of every round except Tier 1 Round 1; one per wave, seeded, never the same omen twice in a row)

| Omen | Announcement (LeftShoulder) | Effect | Arenas |
|---|---|---|---|
| Surrounded | `VO_hint_player_surrounded` | +1 enemy; spawn arc widened to ±130° | all |
| Volley | `VO_effort_shepherd_prompt_arrows` | +1 ranged enemy (still at most 2 ranged alive) | Soldiers' Yard, Clansman Ridge |
| Braggarts | `VO_effort_shepherd_prompt_attack` [ear] | every enemy taunts often (Braggart knobs, if it has a taunt voice) | all |
| Iron | `VO_hint_player_use_heavy` | every enemy +1 hit resist (max 2) | all |
| Kindled (blessing) | `VO_prompt_player_cast_flame` [ear] | full mana the moment the fight starts | only once you own a flame weapon or fire wall tier |

### 5.4 Waves and escalation

**Wave recipe** (T = tier, R = round 1–5; every total is capped at 10, so "enemies left" is always speakable):

| W | Total enemies | Opening group (roll call) | Composition | Alive at once |
|---|---|---|---|---|
| 1 | 2 + (T − 1) | 2 | basic | 2 |
| 2 | 3 + (T − 1) + ⌊(R − 1)/2⌋ | 2 | basic; +1 ranged in ranged arenas; +1 veteran and 1 elite from T ≥ 2 | 3 |
| 3 | 4 + (T − 1) + ⌊(R − 1)/2⌋ + omen | 3 | basic + 1 veteran + elites (1 at T ≤ 2, 2 at T ≥ 3) | 3 |
| 4 | champion + escorts (§6) | champion + escorts up to the cap | champion last in the roll call | 3 |

- From T ≥ 3, "alive at once" is +1, to a hard maximum of 4. The sound-pool budget can lower it (§10).
- The rest of the wave queues and walks in as enemies fall.
- At most 2 ranged enemies are alive at any time.
- An arena without a role uses the nearest one: the Pit has no basic soldiers, so veterans fill in; Wolf Hollow is wolves only.

**Escalation per tier:**

| T | Enemy HP × (first → last wave of the tier) | Champion HP × | Enemy damage per hit | Copper × |
|---|---|---|---|---|
| 1 | 1.00 → 1.38 | 1.0 | +0 | 1.0 |
| 2 | 1.15 → 1.53 | 1.1 | +0 | 1.1 |
| 3 | 1.30 → 1.68 | 1.2 | +1 | 1.2 |
| 4 | 1.45 → 1.83 | 1.3 | +1 | 1.3 |
| 5 | 1.60 → 1.98 | 1.4 | +2 | 1.4 |
| 10 | 2.35 → 2.73 | 1.9 | +4 | 1.9 |

**Formulas:**

| Quantity | Formula |
|---|---|
| Enemy HP × | 1 + 0.15 × (T − 1) + 0.02 × (wave index in tier, 0–19) |
| Champion HP × | min(1 + 0.1 × (T − 1), 2.0) |
| Damage bonus | ⌊(T − 1)/2⌋ |
| Copper × | 1 + 0.1 × (T − 1) |

- **The sawtooth is deliberate.** HP drops slightly at each new tier (1.38 → 1.15), so the Training Grounds feels like a breather after the Pit.
- **Damage rises slowly** because base hits are 2–3 and your HP is 50 on Normal: +1 is a 33–50% jump.
- **The player side scales** through gear, shields, magic tiers and Second Wind.

---

## 6. Arenas (v1 rotation)

Every arena is an existing scene. Its story scripts are switched off on arrival, and its own enemies are captured as templates before they can move.

| R | Arena | Scene (build index) | Why it is here | Roster → roles | Champion (wave 4) | Family callout | Champion hint |
|---|---|---|---|---|---|---|---|
| 1 | Training Grounds | `Player_Equipment_DEMO` (102) | The developers' own wave arena. Lowest risk, and always the run's first round | warriors (hp25) → basic; knight, fast streetfighter02 (0.4 s swings) → veteran | **Captain** (captain01, Captain's Hammer) HP ×2.5, hit resist 1 | `VO_effort_shepherd_prompt_warriors` | `VO_effort_shepherd_prompt_attack` [ear] |
| 2–4 | Wolf Hollow | `CH02_06a_combat_wolves` (23) | A beast vocabulary. Fast 0.6 s swings and constant charges teach early blocks | wolves (hp12, combo 1.0, charge 1.0) → basic | **Alpha** (a wolf) HP ×4 + Ironhide | `VO_effort_shepherd_prompt_wolves` | `VO_hint_player_combos` |
| 2–4 | Soldiers' Yard | `CH06_03_combat_stores` (86) | First ranged pressure: real archers (accuracy 0.7) | warriors → basic; warrior_ranged → ranged; captain01 → veteran | **Knight** HP ×2.5 | `VO_effort_shepherd_prompt_soldiers` | `VO_effort_shepherd_prompt_sheild` |
| 2–4 | Clansman Ridge | `CH03_10_combat_clansman` (49) | A "listen for the incoming axe" rhythm: thrown axes while charging | raiders (hp25, battle axe + throwing axe) → basic, ranged (only 2 keep their throws) | **Clan Chief** (raider) HP ×3 + Charger | `VO_effort_shepherd_prompt_raiders` | `VO_hint_player_avoid_arrows` [ear] |
| 5 | The Pit | `CH07_04_prize` (92) | The flagship finale: crowd bed, cheers and jeers | knights, captain02 → veteran (no basics here) | **The General** (hp150, the game's own final duel; his side swipes play the story's own sound, Deviation 147) | `VO_effort_shepherd_prompt_soldiers` | `VO_hint_player_combos` |

- **Order.** Rounds 2–4 are a seeded shuffle of the three middle arenas, so every run plays differently. Round 1 is always the Training Grounds and Round 5 always the Pit.
- **Champion scaling.** Champion HP = authored × the champion multiplier above × min(1 + 0.1 × (T − 1), 2.0). Escorts: min(1 + ⌊(T − 1)/2⌋, 3) of the arena's basic (or veteran) role.
- **Phase 2.** At 50% HP the champion gains +1 hit resist (max 2), and one more escort is queued. The cue is in §4.6.
- **The Pit's crowd** (`AMB_crowd_final_fight_loop_base`) is played by the mod, because the scene's crowd is driven by its story scripts (critic C5).
- **Ambience cap.** Arenas with more than 2 self-playing ambience loops (Soldiers' Yard has 4) keep only the 2 nearest, which saves sound-pool room for telegraphs.

**Held out of v1, on purpose (roadmap §15):**

| Arena | Reason |
|---|---|
| Beast Den (74) | up to 10 ambience loops |
| Graveyard (88) | 26 story scripts, bow-carrying undead, 5 loops |
| Guardian's Hall (53) | a guardian-only roster, 7 loops |

Each comes back only after live pool measurements show that no telegraph is ever dropped.

---

## 7. Loadout: randomized weapon + armour sets

**What is offered.** Only items the game describes (critic C10) are used, because the character menu crashes on undescribed items. Junk and training items never appear. The pool widens through the tier:

| When | Weapons (cost ≤) | Armour (cost ≤) |
|---|---|---|
| Tier 1, Rounds 1–2 | 60: sturdy sword, heavy sword, battle axe, war hammer | 60: padded, crude halfplate |
| Tier 1, Rounds 3–4 | 150: + quality long sword, quality short sword, quality battle axe, quality arming sword | 150: + basic chain |
| Tier 1, Round 5 | 300: + refined arming sword, refined short sword, refined battle axe, refined war hammer | 250: + quality chain |
| Tier ≥ 2 | all of the above | all, + plate banded leather, quality plate |

**How it is rolled.**
- The roll is seeded.
- It never offers your current weapon.
- 70% of the time it prefers a different weapon archetype (light blade, heavy blade or blunt), so the offer is a real decision.
- Armour is re-rolled independently. The set offers 1 or 2 changed slots.

**Modes** (config `Gameplay.Armoury`):

| Mode | Behaviour |
|---|---|
| `Draft` (default) | Take or keep, as in §4.4 |
| `Roulette` | The set is forced before every wave, champion included: stings and titles only, no choice. Copper rewards ×1.5 for the chaos |

**Why the shield is never randomized.**
- Shield raise delay (0.05–0.20 s) *is* block timing. Re-rolling it would punish practised timing in a game built on blocking by ear.
- Swing speed and stamina changing between weapons (0.5–1.0 s swings, heavy armour ×1.15) *is* fun variety: re-read your kit every wave.
- Shield upgrades are bought (§8.3).

**Applied safely.**
- Gear is swapped only in the camp, with the shield lowered.
- Stock items are put into your inventory with the game's own `GiveItem`. There are never modified copies.
- There is never an empty weapon, armour or shield slot.
- The character menu (Tab) reads your current kit aloud for free.

---

## 8. Economy

### 8.1 Income (every amount is a multiple of 5, so the game's coin voice can say it)

| Event | Copper |
|---|---|
| Kill, normal | 5 × streak tier (1, 2 or 3) |
| Kill, elite | 10 × streak tier |
| Kill, champion | 50 |
| Wave clear | 10 + 5 × W (15 / 20 / 25) |
| Perfect wave (no HP lost) | +25 |
| Showboat: a crit while the enemy taunts | +5 |
| Riposte: a hit while the enemy reels from your block | +5 |
| Round clear (champion) | 50 × min(T, 5) |

- From Tier 2 on, every payout is × (1 + 0.1 × (T − 1)), rounded to 5. Roulette multiplies by a further 1.5.

### 8.2 Streak

| Kills without taking damage | Streak tier |
|---|---|
| 0–2 | 1 |
| 3–5 | 2 |
| 6+ | 3 |

- Any HP loss resets the streak.
- It is never spoken. You **hear** it as the number of coin clinks on each kill.

### 8.3 Quartermaster (after the champion's spoils, before travel)

An own audio menu.

| Moment | Sound |
|---|---|
| Open | `VO_interact_shop_enter_alex` + purse (`PlayCoin(purse, VO_interact_shop_CopperCount_narrator_you_have)`) |
| Select an entry | label, then price (`PlayCoin(price)`) |
| First confirm | `VO_interact_shop_confirm_narrator` |
| Second confirm, purchase | `SFX_shop_coin_exchange_medium` + `VO_interact_item_gained_narrator` (items) |
| Second confirm, not enough copper | `VO_interact_shop_NSF_alex` |
| Leave (always the last entry, or Back) | `VO_interact_shop_leave_alex` |

| Entry | Label | Price | Effect |
|---|---|---|---|
| Restore health | `VO_interact_stats_100_PERCENT_narrator` | 40 + 10 × (T − 1), max 90 | HP to full |
| Shield upgrade | `SFX_shop_shield_wood`/`SFX_shop_shield_metal` + the next shield's title | the item's own cost: oak 20, quality wooden 30, metal 70, banded 300 | the next shield up the ladder. Only offered while a better one exists |
| Second wind | `SFX_transition_replay` | 150 (hold at most 1) | The next lethal hit leaves you at 40% HP with 2 s of invulnerability, `SFX_transition_replay` (and a cheer in the Pit) |

### 8.4 Purse cap

- The purse caps at **1995**, the most the game's coin voice can say (critic C7).
- When a reward would overflow, you hear the reward, then `VO_interact_shop_CopperCount_narrator_you_have` + "1995 copper" + `SFX_menu_end_of_list`. The overflow is lost, which pushes you to spend.
- Coin is never silently lost.

---

## 9. Feedback, scoring and records

### 9.1 Death tips (`VO_prompt_player_replay_*`, GamePlay_VO)

| What killed you | Tip |
|---|---|
| an enemy's counter-attack | `VO_prompt_player_replay_patterns` |
| an arrow or thrown axe | `VO_prompt_player_replay_avoid` |
| a charge | `VO_prompt_player_replay_move_quick` |
| anything, with no successful block in the last 15 s | `VO_prompt_player_replay_sheild` |
| anything else | `VO_prompt_player_replay_careful` |

### 9.2 Score

- The score is **depth**: tier, then round, then wave reached.
- Ties are broken by total copper earned. That is stored, but not spoken in v1.

### 9.3 Personal best

- Kept per difficulty in `BepInEx/config/Unvaled.records.txt`, **never** in the game save.
- Written at every round clear (crash safety) and at run end.
- Spoken from the Unvaled menu and in the death summary.
- If you change the game difficulty mid-run from the pause menu, the run is filed under the **easiest** difficulty that was active.

### 9.4 Speaking numbers (one planner, tested against the bank list)

| Value | How it is spoken |
|---|---|
| 0–10 | `VO_interact_stats_0<N>_narrator` / `VO_interact_stats_10_narrator` |
| 15–100, multiples of 5 | `VO_interact_stats_<NN>_narrator` |
| HP percent | `..._<NN>_PERCENT_narrator` (00–19 exact, then steps of 5, rounded down) |
| Tier ≤ 5 | `VO_menu_character_tier_0<T>_narrator` |
| Tier ≥ 6 | `VO_menu_character_tier_05_narrator` + `SFX_transition_replay` + the number of tiers beyond 5 (speakable up to tier 15: "tier five, again, three") |
| Copper | the game's `CoinPlayback` (0 and multiples of 5 up to 1995) |

Any number the planner cannot speak returns nothing, and the call site has a defined fallback. **No mod-spoken number is ever silently wrong.**

---

## 10. Fairness invariants (enforced in code, unit-tested)

1. **Never lower** these values below authored: `_preAttackTime`, `_preComboAttackTime`, `_preAttackSideSwipeTime`, `_counterDelayTime`, `_delayBeforeTeleport`, the combo `_attackDelays`, or enemy swing durations.
2. **One telegraph at a time.** Every spawned enemy's gap between attack starts is at least max(wind-up) + max(swing) + 0.5 s, and it is fixed at spawn so a mid-run difficulty change cannot shrink it.
3. **Sound-pool budget** (the game has 40 voices):
   - spawns wait while fewer than 8 are free;
   - the alive cap drops as the pool fills;
   - at most 2 ranged enemies are alive (the game has 8 arrows).
   - A dropped wind-up is an invisible attack, the worst failure an audio game can have.
4. **Mod values have limits; authored values are kept.** Values the mod sets obey these clamps: counter chance ≤ 0.6, hit resist ≤ 2, attack cooldown ≥ 1.5 s, punish window ≥ 0.6 s. The game's own authored values are left as shipped.
5. **The mod's speech gate** (§1, pillar 2).
6. **Spatial separation:**

   | Channel | Emitter |
   |---|---|
   | narrator | front-centre |
   | coins and offers | front-right |
   | keep / quit | front-left |
   | Shepherd | left shoulder |
   | enemies | world space |

7. **Spawn geometry.**
   - Enemies appear at your height, 5–7 m away, at bearings from {−60°, 0°, +60°, −100°, +100°}; ±130° only with Surrounded. That is always inside the 145° the game expects.
   - Spawns are at least 40° apart, with a 0.8 s stagger so footsteps never merge.
   - Enemies walk at about 1 m/s, so every approach can be heard for about 5 s.
8. **Every wave ends.**
   - A dead enemy that has not vanished after 10 s is removed.
   - A wave with live enemies and no attack for 60 s despawns the stragglers and counts as cleared, without the clear bonus.

---

## 11. Music and crowd

| Phase | Track (COMBAT / THEME) |
|---|---|
| Camp | `MUSIC_combat_quiet` |
| Waves 1–2 | `MUSIC_combat_warrior01` |
| Wave 3 | `MUSIC_combat_warrior02_WO_leadin` |
| Champion | `MUSIC_combat_final` (never the `_LOUD` version behind telegraphs) |
| Champion death | `MUSIC_combat_final_end` + `STINGER_Boss_Defeat` |
| New tier's first camp | `MUSIC_theme_victory` |

- **Config `Audio.Music`:**

  | Value | Behaviour |
  |---|---|
  | `Full` (default) | everything above |
  | `CampOnly` | silence behind telegraphs |
  | `Off` | no mod music |

- **Crowd.** The Pit plays `AMB_crowd_final_fight_loop_base` all round, `AMB_crowd_final_fight_cheer` on skill bonuses and clears, and `AMB_crowd_final_fight_jeer` on phase 2 and on your death. Perfect waves and champion kills cheer in every arena; the Gauntlet is a spectacle.

---

## 12. Campaign safety (what the player is promised)

- Starting, playing, dying, quitting, crashing or Alt-F4 during a run **never changes your campaign save** and never unlocks achievements.
- Your coin, gear, magic tiers, story flags and difficulty are restored when the run ends.
- Volume and rumble changed in the pause menu during a run are kept.
- If anything goes wrong inside the mod, you hear the error sting (`SFX_menu_end_of_list` + `SFX_transition_replay`) and are returned to the main menu with your save intact. You are never left in silence with captured controls.

---

## 13. Cutscene skip (separate module, story mode only)

| Input | Effect | Sound |
|---|---|---|
| **F8 / L3 tap** | Skip the current dialogue line. The next line plays | `SFX_menu_feedback_click` |
| **F8 / L3 hold 1 s** | Fast-forward the scene: waits collapse, walks become instant moves, every line is skipped | `SFX_menu_accept` |

**Where it is active.** The player must be in Cinema control, with the game not paused, no level loading, and no Gauntlet run. Config `Cutscene.Scope`:
- `CineScenes` (default): only `*_cine_*` scenes;
- `AnyCinema`: also scripted moments inside levels.

**It always stops by itself:**
- at a choice, a confirmation or a shop;
- at any gameplay gate (a fight, a trigger zone, a tutorial check);
- when control leaves Cinema.

It stops with `SFX_menu_end_of_list`, then the game's own prompt plays.

**The save is the same as an unskipped playthrough.** Every flag, coin, item and tier event still runs, in its original order. The scene still ends through the game's own scene-end save. The skipper never touches saves itself.

---

## 14. Accessibility rules (checklist for every new feature)

- Every state change has a sound from the existing catalogue. A content test fails the build if a menu entry, omen, trait or offer has no cue.
- No spoken information is required during combat. Everything mid-fight is either native enemy audio or optional on-demand readouts.
- No timers on decisions. Opt-in breather timer: `Gameplay.BreatherSeconds` (default 0 = off) speaks `VO_menu_stats_duration_10_sec_narrator` at 10 s and clicks the last 3 s.
- Binary choices are spatial: left option front-left, right option front-right. Lists use the game's own menu keys and ticks.
- Repeat is always available (F3 / R3 hold).
- Nothing relies on vision. The Gauntlet has no visual UI in v1. Sighted helpers can follow the BepInEx log.

---

## 15. v1 scope and roadmap

**v1 (ships complete):**
- Unvaled menu, setup, records.
- 5 arenas (102, 23, 86, 49, 92), 4 waves each, endless tiers.
- Roll call, 6 elite traits, 5 omens, 5 champions with phase 2.
- Draft and Roulette weapon + armour sets.
- Coins, streaks, skill bonuses, purse cap.
- Spoils magic pick and the Quartermaster (heal, shield, second wind).
- Death tips and summary, music ladder, crowd in the Pit.
- Campaign safety and the fail-safe.
- Cutscene skip.

**Roadmap (in priority order):**
1. **More arenas, after pool measurements:**
   - Beast Den (74): nether bear champion, teleporting swamp monsters.
   - Graveyard (88): undead horde, `SFX_move_ground_spawn` on spawns, Undead Uncle champion.
   - Guardian's Hall (53): a heavy-attack-only champion duel after the Pit.
2. **Oaths:** opt-in round modifiers sworn on arrival, for +copper.
3. **Daily seed** with its own record line.
4. **Verbosity levels** (Full / Brief / Earcons) and an optional screen-reader backend.
5. **Practice room:** plays each arena's telegraphs and the mod's earcons in a safe loop.
6. **Light meta-progression:** for example, unlocking a starting shield.
7. **Composed numbers** ("twenty" + "three"), once the clips are confirmed to be bare numbers.
8. **Fightmaster barks:** lease the Training Grounds bank in other arenas.
9. **Bow interlude round:** a Hunting-control spike, because the bow does not work in combat control.
