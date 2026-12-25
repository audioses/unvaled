# Milestone 4: the Vale's own endless mode

Goal: what the original developers might have made if they had built an endless mode, with a Normal and a Chaos variant. It reuses the game's own encounters, enemies and sounds, adds as little mod speech as possible, and puts the details in the README.

Evidence comes from two read-only sweeps (2026-12-01) of the decompile, the scene and bank lists, and the log. **[P]** means the sound is in a persistent bank, so it plays in any arena. **[IG]** means only the game can confirm it.

## 1. Set pieces: the story's minigames as rounds

The game has no special control modes beyond Combat, Hunting, Cinema and Locomotion. Every set piece is a script built from shared parts, such as moving sound objects, forced attacks, enemy ranged attacks and squads. The mod can rebuild them as short rounds with persistent sounds, without loading the story scene.

| Set piece | From | What you do, by ear | Feasibility |
|---|---|---|---|
| **River raid** | Ferry (29), the Sting (36) | You stand on the ferry. Rafts row in from one side, their rowing [P] panning toward you. Pirate archers shoot (incoming arrows [P], block them). Each raft hits the ferry (collision [P]), and its pirates board and fight. 1 to 3 rafts, both sides at higher tiers. | medium-high |
| **The Pursuit** | Nether wolf chase (42), snow bridge (70) | You run on a treadmill: running and bushes [P] sweep past. Chasers come from behind into the left, centre or right slot, wind up (nether-wolf growl [P]) and strike. Block or turn and strike. It lasts a fixed time. | high |
| **The Burning Bakery** | Freebird (78) | The Baker (100 HP, paddle) fights you while Fin throws fireballs from the left and right: cast, whoosh, then an impact on your shield [P cast and impact sounds, used in place of Fin's scene-only cast]. A boss round. | medium |
| **Shaman duel** | Shaman (88) | Bow in hand (Hunting control). A caster on one of three bearings casts fireballs: sidestep or shoot it. Each hit teleports it, and undead rise from the ground [P]. | medium |
| **Sleeping camp** | Camp (11), Sneak (89) | Raiders asleep (snoring [P]). Pick them off with the bow while sneaking (Shift). A noise or a miss wakes the squad, and they rush you. | medium |
| The Hunt | Hunting (73) | Already in the mod. Scenes 31 and 20 could become extra hunting grounds. | done |

## 2. New enemies

| Who | From | Role | Note |
|---|---|---|---|
| **Undead horde** (15 HP, 1.2 s wind-up) | Shaman (88) | guest family, then a Graveyard arena | All sounds [P]. They can **rise from the ground** in a slot ([P] ground spawn) instead of walking in. Needs a weapon filter so the Uncle does not join as a normal enemy. |
| **Undead Knight** (35 HP, blocks) | 88 | elite of undead waves | [P] wind-up |
| **Undead Uncle** (90 HP, always blocks) | 88 | boss, adds: undead | [P] voice lines |
| **Bandits and pirates** (bow plus sword) | Bandits (46), Ferry (29, 36) | new arena "Bandit Camp", and the river raid | [P] taunts, leader orders |
| **Fire casters** (Fin, the shaman's casters) | 78, 88 | ranged flanker guest; Chaos fireball barrage | fireball 6 m/s, slower than an arrow; one cast at a time (the throw gate) |
| **The Baker** (100 HP, counters) | 78 | mini-boss, Bakery set piece | 12 [P] voice lines |
| **Raider Chief** (giant axe plus throwing axe) | Sneak (89) | the true Clansman Ridge champion | [P] |
| **Shade** (70 HP, 0.5 s wind-up, no footsteps) | 54, 62, 73 | Chaos only, late | Needs an audible beacon (its float sound [P]) and a longer wind-up, or it is unfair. |
| Boar stampede | 20, 31 | Chaos guest | charge sound [P] |

There are no spear, crossbow or human mage enemies anywhere in the game.

## 3. Normal and Chaos

**Normal: a tour of the Vale.**
- Arenas as today, plus the new families as guests and champions.
- Between tiers, one set piece is offered (skippable, like The Hunt), rotating so each one comes up in turn: River raid, Pursuit, Bakery, Shaman, Sleeping camp, Hunt.
- Bosses close tiers as today, with the Undead Uncle and the Baker added to the pool.

**Chaos: anything, anytime.** Camp events gain:
- **Arrow storm:** a volley from one bearing. The Shepherd's own block-arrows hint plays [P].
- **Fireball barrage:** casters on both flanks, for one wave.
- **Rising dead:** the next wave rises from the ground around you.
- **River ambush:** rafts row in mid-arena.
- **Stampede:** boars charge through.
- Any set piece can replace a wave.

All of it keeps the standing rules: one charge and one throw at a time, enemies spawn spread out, no mod speech in a fight, and Space never skips anything.

## 3a. The player's decisions (2026-12-01)

- **Go:** build everything, in the order below.
- **Shades in Normal too**, because the campaign has them. They must be fair by ear the way the story makes them: use the sounds the campaign relies on, such as the float movement sound `SFX_move_sneak_float` [P], the idle and taunt, and the Shepherd's shade hint. Clamp only what is unfair, such as a minimum wind-up, never by adding mod speech. Keep them out of volleys.
- **Set pieces** are offered between tiers like The Hunt, rotating, and can be skipped (the recommended default). In Chaos they can also replace a wave.
- **The Shepherd's own recorded hints** may play once per set piece or new enemy, as the original game does (the recommended default). No mod speech in fights.

## 4. Build order

1. **Undead:** a weapon filter fix, then the horde as guests, rising spawns, the Knight elite and the Uncle boss.
2. **Projectile events:** arrow storm and fireball barrage, using the game's own ProjectileManager with persistent casts. Fire casters as guests.
3. **The Pursuit:** a slot-spawn treadmill round.
4. **River raid:** mod-moved raft sounds, pirates that shoot, then board.
5. **Bakery:** the Baker with Fin.
6. **Bandit Camp** arena and the **Raider Chief** champion.
7. **Shaman duel**, **Sleeping camp**, extra hunting grounds, Shade (later).

**Only the game can confirm:** whether scenes 29, 46, 78, 88 and 89 load inert, and whether their enemies pass the mod's template checks; the sound budget with rafts; and whether the pirates' and the Baker's movements have footsteps.
