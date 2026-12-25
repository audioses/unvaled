# Unvaled milestone: bosses, breaking gear, Chaos and a human voice

**Labels.** **[V]** means checked in the code, the data dump or the log. **[G]** means a design guess that needs a playtest. **[IG]** means only the game can settle it.
**Paths.** Mod paths are relative to `src/`. `V/` is the decompile folder. Data comes from `scratchpad/strs/enemies.json`, `strs/enemy_table.txt`, `notes/assets.md` and `tools/banks.txt`. Code is cited by symbol, because `RunController.cs` line numbers are moving.

---

## 0. The problem and the goals

**What the player said:** "I'll die after this wave, I'm bored."

Their last run died in T3 R3 W3 [V log: `Summary T3 R3 W3`]. These are the reasons the run goes flat:

1. **Gear never costs anything and never goes away [V].**
   - The camp Draft offers free gear before waves 1 to 3 (`Camp.Speak` → `RunRules.OffersGear`). That's 3 offers a round.
   - `GearRoller.Offer` never offers the weapon you already hold.
   - Every player weapon has base damage 3 (`tools/items.json`).
   - So once you hold a refined weapon and quality plate, every offer is a sidegrade or a downgrade.
2. **The Quartermaster sells little [V].**
   - It sells heal (90 copper at most), the shield ladder (bought once) and second wind (150, hold one).
   - The log shows 3 second winds used in one run, so the shop is used for that and little else.
   - Whether copper piles up is unproven: the log shows no purse overflow. Income per round is [G].
3. **Nothing new happens after Tier 1 [V].**
   - Tiers only make numbers bigger. The Pit always ends a tier with the General.
   - Beast champions start at Tier 3, rolled at 50% in each middle round (`Bestiary.ChampionMinTier`, `Bestiary.Champions`).
4. **The text sounds like a form.** For example, "Wave cleared. 25 copper." plays after nearly every wave.

**Goals**

| # | Goal | Measured by |
|---|---|---|
| G1 | Something new every tier: a boss you haven't met this run | From Tier 2, each tier ends with a boss the run hasn't used yet |
| G2 | Your best combo doesn't last forever, and copper matters again | The weapon breaks about every 2-3 rounds. The shop sells something you want on most visits |
| G3 | An optional mode where anything can happen | A "Chaos run" menu entry, with events between waves |
| G4 | The mod sounds like a person | The top 37 lines rewritten, and lines heard every wave get variants |

**Rules that don't change (DESIGN §1, §10, §14):**
- No speech during fights.
- No skip on Space. Ready and skip are F4 and Enter.
- No auto-advance: Enter starts every wave, extra waves included.
- Telegraphs are never shortened. The caps stay at 10 a wave, 4 alive and 2 ranged.
- Waits stay short. Any new interlude is 3 s or less, and a boss briefing is under 6 s.

---

## 1. Bosses

### 1.1 What a boss is here

None of the game's bosses has its own class. Each one is an `EnemySoldier` with tougher data. Only `Uncle` has its own class, and the mod rejects it [V]. What made them bosses in the campaign was the scene scripting, and the mod switches that off in every arena (`SceneAdapter.DisableEventManagers`) [V].

So a mod boss is:
- a captured bestiary template, ordered as the champion of a round's wave 4 with a `Boss` id on its `SpawnOrder`;
- its **own authored HP** × `Escalation.ChampionHpMul(T)`. `WaveRunner.HomeHp` returns 0 for boss orders. Without that, every boss would get the General's 150 [V];
- the existing champion briefing slot, with the boss's own hint clip;
- the existing phase 2 at 50% HP (`WaveRunner.PhaseTwo`), with the escort drawn from the boss's add family instead of home basics.

The boss's campaign scene is never loaded as an arena in this milestone.

### 1.2 The boss fight, by ear

| Moment | What you hear | Source |
|---|---|---|
| Camp before the boss | Ready prompt: "The boss is next. Enter when you're ready." | text |
| Briefing | The family callout clip. Then the boss's own hint clip: `VO_hint_player_guardian` or `VO_hint_player_nether_bear`. Then one text line, for example "The Guardian. It never blocks, and heavy hits always crit." Under 6 s, and Enter or F4 skips it | GamePlay_VO [V] |
| Entrance | Its own walk-in, as champions do today. The Swamp Thing surfaces in place (1.4b) | |
| Fight | Game sounds only: wind-ups, swings, steps, hits | |
| Phase 2 (50% HP) | The existing crowd jeer or stinger earcon, then the adds' own approach sounds. No speech | `PhaseTwo` [V] |
| Kill | `STINGER_Boss_Defeat` and the crowd, as every champion gets today | `EnterSpoils` [V] |
| Spoils | "The Guardian's down! 160 copper." This replaces "Champion defeated." The amount is the round clear plus the boss bonus | `EnterSpoils` |

**Reward:** a boss adds `Scale(50)` to the round-clear payment, paid and spoken in that same Spoils line. At Tier 2 that's 110 + 55 = 165, said as a multiple of 5 [G].

### 1.3 The boss pool

Stats are from `enemies.json` and `assets.md` [V], unless marked.

| Boss | Template (source scene) | The fight, by sound | Hint line | Phase 2 | Feasibility | Ships in |
|---|---|---|---|---|---|---|
| **The General** (Tier 1, as today) | `Enemy_general` (92, the Pit). HP 150, wind-up 3.0 s, always blocks, weapon guard break 0.9 | Voice wind-ups. Side swipes (1.0 s, 2 per combo, alternating sides) stay **off** until 1.4a | as today | knight escort | Live [V] | already |
| **Nether Bear** | `Enemy_nether_bear` (74, captured [V log]). HP 150, wind-up 3.0 s, combo wind-up 0.5 s, charges, **never blocks**, light hits never crit (Armour_Bear), weapon guard break 0.9, resist 1 | A voice wind-up, then a swing or a charge | "The Nether Bear. Light hits won't crit it. Go heavy, and don't trust your block." | 2 nether wolves from one side (`nether_wolves`, captured [V log]) | **High** | Slice 4 |
| **The Guardian** (full, not Easy) | `Enemy_guardian` (53, opt-in, never captured [IG]). HP 100, slam wind-up 3.5 s, cooldown 1-3 s, **never blocks**, light hits never crit, **heavy hits always crit** (Armour_Guardian), resist 3 capped at 2 (`Spawner.Tune` [V]), weapon guard break 1.0, heavy damage 5 | Slow slam with `SFX_effort_guardian_preattack`. A blocked slam usually breaks your guard, and a better shield lowers the chance. Walks in with its own steps [V banks]. Side swipe (1.0 s, 1 per combo, chance 0.4) **off until 1.4a** | "The Guardian. It never blocks, and heavy hits always crit. Don't block the slam." | none | **High** if 53 captures [IG] | Slice 5 (swipes off), 5b (swipes on) |
| **Swamp Thing** ("the lake monster", see Q1) | `Enemy_swamp_monster_STAGE01` → `_STAGE02` → `_FINAL`. Taken from **104 or 35**: wind-up 1.0 s, swing 0.3 s. Not 74, whose wind-ups are 0.6 s and swings 0.2 s [V] | Three bodies in turn. Every attack is a combo (combo chance 1.0). It teleports between slots and never blocks. Between stages, about 2.5 s with no speech: `_dive`, `_swim`, `_surface` somewhere else [V banks] | "Something big's in the water. Three times, so keep your breath." | the stages are the phases | **Medium.** Needs spawn-in-slot and a new bestiary source [IG load] | Slice 8 |
| **Undead Uncle** | `Enemy_undead_uncle` (88). HP 90, wind-up 1.8 s, always blocks | voice wind-ups | | 2 undead | **Medium.** 88 is untested | later |
| **The Baker** | `Enemy_baker` (78). HP 100, wind-up 1.5 s, cooldown 0-2 s | | | | **Medium.** 78 isn't a source | later |

**Swamp HP:** each stage gets a fixed 40 × `ChampionHpMul` [G]. Its authored 15-20 is too short, and the home HP of 150 is too long.
**Not usable:** Uncle and Theo (`Uncle` class, 10000 HP), the Shaman (an NPC) and Odedan (cutscene only).
**Late elites, never bosses:** the Shade, Darko and the Raider Chief.

### 1.4 Small engine pieces

**a. Side-swipe swing sound (Slice 5b).** This unlocks the Guardian's swipes and the General's.
- `EnemyStateBossCombo.EndSwipe` calls `SwingWeapon(..., WeaponStats.SwingSound(BossCombo), ...)`. That sound is null for both bosses, and `EnemyAdapter.SideSwipeProblem` rejects them for it [V].
- Fix: on the per-clone weapon copy (`Spawner.WeaponFor`, made for bosses even when the damage bonus is 0), fill the BossCombo slot of `_swingSounds` with the weapon's own Single swing sound. Let `SideSwipeProblem` accept the template when the copy has that slot filled. There's no Harmony patch.
- The sound plays from the weapon rig. During the wind-up the rig moves from centre to the side slot, and when `…Right` is raised it moves to `MeleeSlot(Left)` [V `BeginSwipe`]. So the wind-up already pans toward the side the swipe comes from.
- **Gate [IG]:** if the swipe can't be told from a front swing, or the General's alternating pair feels unfair, swipes stay off. Both bosses still work without them.

**b. Spawn in slot (Slice 8 only).** A boss stage spawns at its melee slot position (`CombatManager.MeleeSlot`) instead of 4-7 m out, and plays `_surface` there. Whether the AI takes that slot without walking is [IG]. If it doesn't, teleport after Start with `BaseEnemy.Teleport`.

**c. Staged boss (Slice 8).** No new order type: the opening holds stage 1, `Queue` holds stages 2 and 3, and `AliveCap` is 1. The existing `TrySpawn` brings the next stage when one dies. On that spawn, play `_dive` at the dead stage, then `_swim`, then `_surface`, about 2.5 s in all.

**d. Resist.** This is already handled: families are capped at 2 in `Spawner.Tune`, and `AddHitResist` never goes past max(current, 2) [V]. Add a `Tune` test only if none exists.

### 1.5 Where bosses go in the run

| When | Boss | Change |
|---|---|---|
| Tier 1, round 5 (Pit) | The General, as today | none |
| Tier 2+, round 5 (Pit) | From the boss pool, with **no repeats until the pool runs out**. Tier 2 takes the Guardian, or the Nether Bear if 53 wasn't captured | `WaveRecipe.ChampionWave`: if round 5 and T ≥ 2, take `Bosses.Pick(rng, used, captured)` |
| Tier 2+, middle rounds | Beast champion at 50% in each middle round, as today but from Tier 2. **Boss families are left out**, so only the plain bear stays a middle champion | `ChampionMinTier` 3 → 2, nether bear and guardian set to `Champion = false` |
| Tier 5+ | The General comes back into the pool with swipes on (once 5b passes). HP scales with `ChampionHpMul` | pool entries carry a minimum tier |

---

## 2. Breaking gear and a shop worth visiting

### 2.1 Wear and breaking (weapon and armour, never the shield)

**The rule:** gear wears by a fixed count. You get two warnings, and it **breaks only when you walk into camp**, never in a fight. There's no randomness, so it's fair and you can learn it by ear.

| | Weapon | Armour |
|---|---|---|
| Life | 12 | 16 |
| Each wave cleared | +1 | +1 |
| Champion or boss wave | +2 | +2 |
| "Worn" warning | at 6 | at 8 |
| "Cracked" warning (says the exact waves left) | at 10 | at 13 |
| Breaks | at 12, on camp entry | at 16, on camp entry |
| Back to 0 | whenever the slot gets a new item (Draft, break, purchase) | same |

- A round adds 5, so a weapon lasts about **2.4 rounds** and armour about **3.2** [G].
- Wear is added in `OnWaveOver` (both paths). It needs no fight hooks.
- **You can check it any time:** Tab (your kit) and F3 in camp add "worn" or "cracked, 2 waves left" after the item's name.
- **The shield never wears.** Its raise delay is block timing (DESIGN §7).
- **Roulette:** wear is off.

**When it breaks (in camp, before anything else is said):**
1. The snap: `SFX_combat_guardbreak_blade_heavy_PLAYER` [V GamePlay_SFX].
2. The drop: the weapon's own `drops[]` clatter.
3. A replacement is **forced** from `GearRoller.Offer` for that slot. It's never the broken item. The new weapon's draw sound plays.
4. The line: "Your refined arming sword snapped! Here, take this war hammer."
5. **That camp has no Draft offer.** There's only one gear event per camp.

If nothing can be rolled, the slot keeps the old item and the break waits for the next camp.

**Build:** a pure `Core/Loadout/Wear.cs` (counters, thresholds, crossings and tests), two ints in `RunState`, one hook at the top of `Camp.Speak`, and one line in the Tab readout. About 120 lines with tests.

### 2.2 Fewer free offers (Normal, from Tier 2)

From Tier 2, the Draft offers free gear **only at the round's first camp**, before wave 1. That's one change in `RunRules.OffersGear`. Every weapon does the same base damage, so 3 free offers a round would replace anything that broke within a camp, and the shop would stay pointless [G, see Q3].

### 2.3 Quartermaster stock (buy back your favourite)

Each visit stocks **one weapon and one armour** at the item's own `Cost`: weapons 30 to 300, armour 50 to 500 [V `Gear`].
- **If a slot broke since the last shop,** that slot's stock is the item that broke: "Your old refined arming sword, back from the smith. 300 copper."
- **Otherwise** it's a seeded `GearRoller.Offer` roll. F3 reads its stats, as `Camp.Details` does.
- **A purchase applies at once.** The shop runs in Cinema (`EnterSpoils` → `EndCombat`), and the shield ladder already calls `ApplyKit` there [V].
- No sell-back, no mending.

**The loop:** a break hands you something new for free, which is the variety. You play it for the rest of the round. Then you pay the full price to get your favourite back. Second wind, heal, shield and buy-back now compete for one round's income.

**Not in this milestone:** Mend (it would keep the best combo forever for about 100 copper a round) and the matchup hint.

### 2.4 Second wind fix (a rule bug)

`PlayerDamaged` says "Second wind! 2 seconds untouchable. You have none left." **in the middle of a fight** [V].
- In the fight, it's sound only: `Cue.Replay` already plays.
- At the next camp, or in the Spoils line after a champion wave: "That was your second wind. The Quartermaster sells another."

---

## 3. Chaos mode

### 3.1 Setup

- **Unvaled menu:** Start / **Chaos run** / Personal best / Back (`GauntletMenu.OpenTop`).
- Chaos run sets `Setup.Chaos`, then goes through the same setup chain. `RunState.Chaos` holds it, and "Again" keeps it.
- **Records:** submitted with `magic = MagicTag + "+chaos"`. `Submit` already keys bests by that string [V], so there's no API change.
- **On arrival:** "Chaos. Anything goes tonight."

### 3.2 Standing rules in Chaos

| Rule | How |
|---|---|
| **No free gear in camp.** Gear comes from events, breaks and the shop | `OffersGear` returns false when Chaos is on |
| Wear is on | as in Normal |
| A random arena each round, never the current one. "Round R of five" still counts | write `Run.Rotation[Round]` when the shop closes (`EnterLoading`, `ShopClosed` case) |
| Wave 4 may be a boss: 0% at T1, 30% at T2, 45% at T3+. Round 5 is always a boss from Tier 2. Repeats are fine once the pool runs out | `Bosses.Pick`, as in 1.5 |
| Guests on waves 2-3 from T1 R2, ignoring the arena pairings. Still one guest family a wave, so 2 families at most | relax the gate in `WaveRecipe.NormalWave` |
| Copper as in Normal [G]. Gear now costs copper, so raise it only if a playtest shows the purse starving | none |
| Bestiary sources as in Normal. 88 stays out | none |
| **Never changes:** 10 a wave, 4 alive, 2 ranged, one charge or throw at a time, the 40° spread, telegraphs | every plan still goes through `WaveRecipe` |

### 3.3 Events between waves (v1)

A pure, seeded, tested `Core/Run/ChaosDirector.cs` rolls at **camp entry before waves 2 to 4**, never at the run's first camp.

- **Chance of an event:** `p = min(0.30 + 0.10×(T−1) + 0.02×(R−1), 0.85)`. That's 32% at T1 R2, about 40% at T2, about 50% at T3 and 70% at T5 [G].
- One event per camp. From Tier 3, one fight event and one gear event may fire together, so the camp says two sentences at most.

| Event | Kind | T1 | T2 | T3 | T4+ | Gate | Limit | Reuses |
|---|---|---|---|---|---|---|---|---|
| **Beast pack:** the next wave's basics become one captured family | fight | 20 | 20 | 15 | 12 | T1 R2+ | not twice in a row | guest orders |
| **Surprise volley:** the next wave opens with the bow | fight | 8 | 6 | 5 | 4 | bow in kit | any wave 2-4, never before a boss (player, 2026-12-01) | `Volley` |
| **Broken weapon:** the weapon breaks now | gear | 10 | 12 | 12 | 12 | T1 R2+ | 2 camps between gear events | 2.1 break path |
| **Windfall:** a free item one cost band up, or the next shield rung | gear | 10 | 8 | 6 | 5 | T1 R2+ | same gear cooldown | forced offer |
| **Blessing:** Left or Right between two boons: full heal, second wind, +1 magic tier, or 50 × tier copper | buff | 15 | 12 | 10 | 8 | | not twice in a row | `AudioMenu.Choice` |

**Mercy rule.** Under 35% HP, Broken weapon drops to weight 0 and Blessing doubles.
**Fixed.** No event fires twice in a row, and nothing changes a cap or a telegraph.

**Later (not this milestone):**
- **Merchant.** Needs `Quartermaster.Open(Action onLeave)`, because `LeaveShop` advances the round.
- **Ambush and wandering boss (extra waves).** These need three things: a pending-plan override, because the briefing re-plans from `Run.At`; an F2 word for "extra wave"; and `EnterCamp` skipping `NextWave` and the heal exactly once. Ambushes come from one side, not from behind.
- Gold rush, double omen, cursed deal, 88 as a source, and human bosses as Chaos guests.

### 3.4 How events sound

Each event is said once in camp, before the Ready prompt. F3 repeats it, and nothing plays in the fight.

| Event | Sound (P banks [V]) | Line |
|---|---|---|
| Beast pack | the family callout | "Wolves next. The whole pack." |
| Surprise volley | bow draw | "Bow first next wave. They're already lined up." |
| Broken weapon | guardbreak snap, drop, new draw | "Your sword just snapped. Here, take this axe." |
| Windfall | the new item's draw or sting | "Someone left a quality chain shirt by the fire. It's yours." |
| Blessing | `SFX_relic_cinema` | "Pick a gift. Left arrow heals you, right arrow gives you a second wind." |

---

## 4. A human voice

### 4.1 Voice guide

**Speaker:** the Shepherd as your corner-man (`Channel.Shepherd`, "over the left shoulder" [V]). He's warm, terse and dry, has seen a hundred fighters, and likes this one.

1. **Contractions everywhere.** No more than 12 words a sentence, one idea each. Periods and commas, never semicolons, because NVDA barely pauses on them.
2. **Humour only where it's safe:** camp, shop, rewards, menus and the death summary. Anything with enemies present stays plain.
3. **Keys come first.** In choice lines the key is the subject, within the first three words: "Left arrow keeps your X."
4. **Numbers.** Digits for every amount, count and depth, because coin clips need multiples of 5 and the tests assert them. **The number goes in the same place in every variant**, at the end.
5. **Variants:** 2 to 4 for any line heard at least once a wave. Same facts, the same length within about 3 words, and never the same variant twice in a row.
6. **Never vary:** in-fight cues, F1 and F2 readouts, key-teaching hints and menu labels. Those are learned like earcons.
7. **Keep "omen", "champion" and "boss" as marker words.**

**Implementation**
- In `Phrases`, add `public static Func<int,int> Roll = new Random().Next;`, `public static bool Variants = true;`, and `Pick(params string[] v)`:
  - with Variants off, return `v[0]`;
  - otherwise `i = Roll(n)`, and if `i == last[v[0]]` then `i = (i + 1) % n`.
- Never draw from `Run.Rng`, which would change seeded runs.
- Exact-match tests (`PhrasesTests`, `HuntTests`, `MagicTrainingTests`) set `Variants = false`.

### 4.2 Rewrite table (most heard first)

| # | Where | Now | New (variants separated by " / ") |
|---|---|---|---|
| 1 | `Camp.Speak`, every wave | Wave cleared. 25 copper. | That's the wave. 25 copper. / Done. 25 copper. / Cleared. 25 copper for that. / Not bad. 25 copper. |
| 2 | `Camp.Speak`, perfect | Perfect wave! 40 copper. | Not a scratch! 40 copper. / Untouched. 40 copper. / Clean as you like. 40 copper. |
| 3 | `Camp.Speak` | Press Enter to start wave 3 of 4. | Enter starts wave 3 of 4. / Enter when you're ready. Wave 3 of 4. |
| 4 | `Camp.Speak`, champion | Press Enter to start wave 4 of 4. | Enter brings the champion. / Enter when you're ready. The champion's next. |
| 5 | `Camp.Offer` | Gear on offer: X. F3 repeats it with its stats. | There's an X going, if you want it. F3 for stats. / Fresh kit: an X. F3 for stats. |
| 6 | `Camp.Offer` | Left arrow: keep your X. / Right arrow: take the X. | Left arrow keeps your X. / Right arrow takes the X. |
| 7 | `Camp.Pick` left | You keep your gear. | Keeping yours. / Fair enough, yours stays. / Sticking with what works. |
| 8 | `Camp.Pick` right | You take the X. | The X is yours. / X it is. / Swapped. You've got the X now. |
| 9 | `Camp.Offer`, Roulette | Your new gear: X. | No choice this time. You've got the X. |
| 10 | `Camp.ConfirmedPastOffer` | Gear on offer: X. Right arrow takes it, left arrow keeps yours. Enter again keeps your gear and starts the wave. | Hold on, there's an X on offer. Right arrow takes it, left arrow keeps yours. Enter again skips it and starts the wave. |
| 11 | `Phrases.Enemies` | 3 enemies: knight left, captain ahead, warrior right. | 3 of them: knight left, captain ahead, warrior right. / For one: Just one: captain ahead. |
| 12 | `Phrases.Enemies`, later arrivals | 5 enemies. 3 here now: … 2 more come later. | 5 in all. 3 here now: … 2 more on the way. / For one: One more on the way. |
| 13 | `Phrases.Wave` | Wave 4 of 4: the champion. | Wave 4 of 4. The champion. |
| 14 | `Phrases.Arrival` + scene text | Wolf Hollow. Night forest. Howls on both sides. Round 2 of 5. | Wolf Hollow, round 2 of 5. Night in the forest, and howls on both sides. |
| 15 | `Scenes.TierText` | Tier 3. Enemies are tougher and hit harder. More of them fight at once. Champions grow and bring more escorts. | Tier 3. They're tougher now, and they hit harder. More of them at once. The champions are bigger, and they bring friends. |
| 16 | Scenes entrances | Drums. A champion knight marches in. | Drums. Here comes the champion, a knight. / The drums start. A champion knight marches in. |
| 17 | `EnterSpoils` | Champion defeated. 50 copper. | Champion down! 50 copper. / The champion falls. 50 copper. / That's the champion. 50 copper. A boss uses its name: The Guardian's down! 165 copper. |
| 18 | `Spoils` title | Choose your spoils. | Your spoils. Pick one. / Spoils. Take one. |
| 19 | `Spoils` sides | Left arrow: flame sword, tier 2. / Right arrow: loot, 40 copper. | Left arrow, flame sword tier 2. / Right arrow, 40 copper in loot. |
| 20 | `Spoils`, magic maxed | Your magic is at its top tier. Loot: 40 copper. | Your magic can't climb any higher. Have 40 copper instead. |
| 21 | `Quartermaster.Open` | Quartermaster. You have 120 copper. | The Quartermaster. You've got 120 copper. / Quartermaster's open. Your purse: 120 copper. |
| 22 | `Quartermaster.Buy`, short | Not enough copper. You have 40 copper. | You can't afford that. You've got 40 copper. / Not enough coin. You've got 40 copper. |
| 23 | `Quartermaster.Buy` | Bought. You have 70 copper left. | It's yours. 70 copper left. / Done. 70 copper left. / Pleasure doing business. 70 copper left. |
| 24 | ShopLeave | You leave the Quartermaster. | Back to it. / Off to the next fight. |
| 25 | ShopConfirm | Press Enter again to buy. | Enter again to buy it. |
| 26 | `Lines` purse full | Your purse is full at 1995 copper; the rest is lost. | Your purse is full at 1995 copper. The rest is lost, so go spend some. |
| 27 | `Phrases.HuntOffer` | The Hunt: a bonus round with your bow … Right arrow hunts, left arrow skips; Enter says this again. | Fancy a hunt before tier 3? Right arrow hunts, left arrow skips. Your bow, the forest, about 60 seconds or 8 arrows, 10 copper a kill. Enter repeats this. |
| 28 | `LeaveShop` hunt choice | Hunt selected. / Hunt skipped. | To the forest, then. / No hunt this time. |
| 29 | `Phrases.HuntEnd` | Time is up. The hunt is over: 3 kills from 8 arrows, 30 copper. | Time's up. 3 kills from 8 arrows, 30 copper. (Other openers: That was your last arrow. / You call it off. / You're badly hurt.) |
| 30 | `RunSummary` | You fell. / You reached tier 1, round 2 of 5, wave 3 of 4. / New personal best! | You're down. / That one got you. Then: You made it to tier 1, round 2 of 5, wave 3 of 4. / New personal best! Furthest you've ever gone. |
| 31 | Tips | Tip: use your shield. You had not blocked for a while. | You hadn't blocked in a while. Use your shield. / That one countered you. Learn its rhythm. / When they charge, get out of the way fast. / Those arrows got you. Keep moving. / Pick your moments. Don't rush in. |
| 32 | Omens and hints | Champion hint: use heavy attacks. / Omen: iron. … | This one's tough. Go heavy. / Bad omen: iron. They shrug off an extra light hit, so go heavy. / Bad omen: they'll come from every side. / Bad omen: one more archer. / Good omen: you start with full mana. |
| 33 | Hint Camp | Camp. You rest here between waves… | This is camp. You rest here between waves and can't move. When gear's on offer, right arrow takes it, left arrow keeps yours. Enter starts the next wave. Tab shows your kit and its wear. |
| 34 | Hint Arrival | Welcome to the Gauntlet. Each round is 4 waves in one arena; … | Welcome to the Gauntlet. Four waves an arena, and the fourth brings a champion. F1 is your health, F2 where you are, F3 repeats the last line and the keys. |
| 35 | Menus | Unvaled menu. / Difficulty. / Choose your weapon. / normal selected. / Ready. | The Gauntlet. / Pick a difficulty. / Pick your weapon. / Normal. / All set. Enter starts the run, Escape goes back. |
| 36 | Death choice | Left arrow: quit to the main menu. / Right arrow or Enter: fight again. | Left arrow quits to the main menu. / Right arrow or Enter, go again. |
| 37 | `PlayerDamaged` | Second wind! 2 seconds untouchable. You have none left. (mid-fight) | Sound only in the fight. Next camp or Spoils line: That was your second wind. The Quartermaster sells another. |

**Lines for the new features (same voice):**
- **Wear:**
  - Worn: "Your sword's getting dull."
  - Cracked: "Your sword's cracked. 2 more waves and it's gone."
  - Armour: "Your armour's cracked. 3 more waves and it's gone."
- **Break:** "Your refined arming sword snapped! Here, take this war hammer."
- **Buy-back:** "Your old refined arming sword, back from the smith. 300 copper."
- **Boss:**
  - Before: "The boss is next. Enter when you're ready."
  - Briefing: "The Guardian. It never blocks, and heavy hits always crit. Don't block the slam."
  - Spoils: "The Guardian's down! 165 copper."

**Stays literal:** key names, every amount and depth, item, family and arena names, the in-fight cues, and the F1 and F2 formats.

---

## 5. Build order, risks, and what only the game can confirm

| Slice | What | Main files | Size | Playable result |
|---|---|---|---|---|
| **1. Voice pass** | `Phrases.Pick` and `Variants`, rows 1-37, the second-wind fix. Tests set `Variants = false` | Phrases.cs, Camp.cs, Quartermaster.cs, Spoils.cs, RunSummary.cs, Scenes.cs, RunController.cs | S | Same game, sounds human |
| **2. Breaking gear** | `Wear.cs` and tests, `RunState` counters, the break at camp entry (no Draft offer in that camp), warnings, wear in Tab, Draft only at wave 1 from Tier 2 | Core/Loadout/Wear.cs, RunState.cs, RunRules.cs, Camp.cs | M (~120) | The best combo breaks about every 2-3 rounds |
| **3. Shop stock** | One weapon and one armour, buy-back, applied at once | Quartermaster.cs | S (~60) | Copper buys back what broke |
| **4. Boss frame + Nether Bear** | `Bosses` pool (no repeats), `SpawnOrder.Boss`, `HomeHp` opt-out, Pit boss from Tier 2, boss hint clip and Spoils line, boss bonus, `ChampionMinTier` 3 → 2 with boss families out of the middle pool, phase-2 adds from the boss's family | WaveRecipe.cs, Bestiary.cs, WaveRunner.cs, RunController.cs, Rewards.cs | M | A new fight ends Tier 2 |
| **5. Guardian (swipes off)** | 53 in `DefaultSources`, the full Guardian at Tier 2 | Bestiary.cs | S | The Guardian as a boss |
| **5b. Swing sound** | Fill the BossCombo slot of `_swingSounds` on the weapon copy, and `SideSwipeProblem` accepts it. Gated on an in-game check | Spawner.cs, EnemyAdapter.cs | S | The bosses' signature move |
| **6. Chaos v1** | Flag, menu entry, records tag, no camp offers, random arena, wave-4 bosses, relaxed guests, `ChaosDirector` with its 5 events and tests | GauntletMenu.cs, RunState.cs, Core/Run/ChaosDirector.cs, Camp.cs, RunController.cs, WaveRecipe.cs | M | The random mode |
| **8. Swamp Thing** | Source 104 (or 35), spawn-in-slot, stages through the queue with cap 1, dive/swim/surface, fixed stage HP | Bestiary.cs, WaveRunner.cs, Spawner.cs | M | The "lake monster" |
| **Later** | Merchant, ambush, wandering boss, gold rush, double omen, cursed deal, Mend (only if breaks feel like a tax), the matchup hint, Undead Uncle (88), Baker (78), 104 as an arena | | | |

**ChaosDirector tests:**
- no gated event below its tier;
- the mercy rule;
- no event twice in a row;
- the gear cooldown;
- every event has a P-bank cue and a line;
- every Chaos plan keeps a total of 10 or fewer, 4 or fewer alive, 2 or fewer ranged, and 2 or fewer families.

**Risks**
- **The swing sound (5b).** If a swipe can't be told apart from a front swing, swipes stay off.
- **Wear tuning.** 12 and 16 are guesses. Log `wear weapon=N armour=N` at each camp, and log the purse at each shop entry, for one playtest.
- **The Draft cut.** It may make Tier 2 feel stingy. Q3 asks the player.
- **Load and pool.** 53 in Normal from Slice 5, and 104 or 35 for the Swamp Thing, add load time and maybe sound-pool pressure (DESIGN:337). Two sources built in 0.6 s [V log].
- **Pace.** The boss briefing must stay under 6 s, and Enter skips it.

**Only the game can confirm:**
- whether the 53 Guardian passes `EnemyAdapter.Reject` (it has never been captured);
- whether 104 or 35 loads inert and its swamp templates survive the unload;
- whether a filled BossCombo swing slot reads as a side swipe;
- whether the swamp teleport's `changePosition` sound is audible and doesn't sound like an attack;
- whether a spawned-in-slot boss holds its slot;
- whether the full Guardian is beatable at Tier 2 with this player's shield.

---

## 6. The player's answers (2026-12-01): these override the text above

1. **The lake monster is the swamp creature** that pulls Alex under. It becomes the three-stage Swamp Thing boss (Slice 8).
2. **Breaking is a small random chance per wave**, not the fixed counts in 2.1. The rest of 2.1 stays as written:
   - The break happens on camp entry, never in a fight.
   - The same snap, drop and draw sequence plays, with the same line.
   - That camp has no Draft offer.
   - The shield never wears.
   - Roulette has wear off.
   - **The roll:** at camp entry, roll once for the weapon and once for the armour. The chance grows with how long you have held the item:
     - `p = clamp(0.02 + 0.015 × (wavesHeld − 3), 0, 0.20)`. `wavesHeld` counts waves cleared with this item; a champion or boss wave counts 2.
     - So the chance is 0% for a fresh item, about 8% after 7 waves, and capped at 20% (weapon). Armour uses 0.75 × p.
     - At most one break per camp, weapon rolled first.
     - The run's seeded Rng makes it deterministic per seed, so it can be tested.
   - **Mercy:** no break below 35% HP and none in the first camp of a run.
   - **Condition by ear on request:** Tab and F3 in camp say the item's condition from p:
     - "solid" under 5%;
     - "worn" from 5% to under 12%;
     - "creaking" from 12% up.
   - **Warning:** when an item first reaches "creaking", the camp says it once: "Your sword is creaking." There is no other warning, so the break itself is a surprise, as the player asked.
   - **Tuning:** the numbers are guesses [G]. Log `wear weapon=N (p) armour=N (p)` at each camp.
3. **From Tier 2, one free Draft offer per arena**, at the round's first camp. The rest come from breaks, the shop and Chaos events.

## 6a. Questions for the player (answered above)

1. **By "lake monster", do you mean the swamp creature that pulls Alex under the water?**
   - **Yes (default):** it becomes a three-stage boss.
   - It's a different monster: tell me where it is in the story.
2. **How should weapons break?**
   - **They wear out over about 2 or 3 arenas, with two warnings, and break only in camp (default).**
   - A small random chance after each wave.
   - Only in Chaos mode.
3. **From Tier 2, is one free gear offer per arena OK?** The other gear comes from breaks and the shop.
   - **Yes (default).**
   - No, keep 3 free offers per arena.

Not checked: the order of the armour damage-reduction table (the matchup hint is cut anyway), the income per round, and whether Mono would have inlined `IncreaseReactionCount` (that approach is dropped). Nothing was edited or built.