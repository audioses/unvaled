using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The English text live speech says (Speech.Output). Numbers are digits: the screen reader voices them. Each
    /// builder mirrors the clips its line plays, so with Speech.ReplaceVoiceClips on the text says the same thing.
    /// </summary>
    public static class Phrases
    {
        /// <summary>Text for cues chosen at run time (callouts, coaching, omens, tips) and fixed shop lines; null for sounds.</summary>
        public static string Of(Cue c)
        {
            string s;
            return CueText.TryGetValue(c, out s) ? s : null;
        }

        private static readonly Dictionary<Cue, string> CueText = new Dictionary<Cue, string>
        {
            { Cue.FamilyWarriors, "Warriors." },
            { Cue.FamilyWolves, "Wolves." },
            { Cue.FamilySoldiers, "Soldiers." },
            { Cue.FamilyRaiders, "Raiders." },
            { Cue.FamilyBear, "Bear." },
            { Cue.FamilyNetherWolves, "Nether wolves." },
            { Cue.FamilyNetherBear, "Nether bear." },
            { Cue.FamilyGuardian, "Guardian." },
            { Cue.FamilyUndead, "Undead." },
            { Cue.FamilyCreatures, "Creatures." },
            // Deviation 94: the game's miss is silent, so the side is the mod's own; hits and kills have no line.
            { Cue.ArrowMissLeft, "Missed left." },
            { Cue.ArrowMissRight, "Missed right." },
            { Cue.ArrowMissClose, "Just missed." },
            { Cue.ArrowMissWide, "Wide miss." },
            // MILESTONE-3 §4: the champion's briefing (enemies present) stays plain; camp, shop and summary may smile.
            { Cue.HintHeavy, "This one's tough. Go heavy." },
            { Cue.HintAttack, "Strike first with this one." },
            { Cue.HintCombos, "Watch for its combos." },
            { Cue.HintShield, "Keep your shield up for this one." },
            { Cue.HintAvoidArrows, "Watch out for arrows." },
            { Cue.CoachSideSwipe, "Watch for side swipes." },
            { Cue.HintNetherBear, "The Nether Bear. Light hits won't crit it. Go heavy, and don't trust your block." },
            { Cue.HintGuardian, "The Guardian. It never blocks, and heavy hits always crit. Don't block the slam." },
            { Cue.HintSwampThing, "The Swamp Thing. Something big's in the water. It comes up three times. When it drags you under, swing to break free." },
            // MILESTONE-4: the clip is the Shepherd's undead hint [ear]; the line keeps to the template's facts (block 1.0).
            { Cue.HintUndead, "The Undead Uncle. He always blocks. Go heavy." },
            // MILESTONE-4 Slice 3: the clip is the Shepherd's shade hint [ear]; the line keeps to the template's facts
            // (untouchable unless it winds up or swings).
            { Cue.FamilyShade, "Shade." },
            { Cue.HintShade, "It can only be hurt as it attacks." },
            // MILESTONE-4 Slice 6: the Bandit Camp's callout; the Baker as a boss (78's Enemy_baker: block 1.0, counter 0.8).
            { Cue.FamilyBandits, "Bandits." },
            { Cue.HintBaker, "The Baker. He blocks and counters. Go heavy." },
            { Cue.OmenSurrounded, "Bad omen: they'll come from every side." },
            { Cue.OmenVolley, "Bad omen: one more archer." },
            { Cue.OmenBraggarts, "Good omen: braggarts. They taunt, so strike while they boast." },
            { Cue.OmenIron, "Bad omen: iron. They shrug off an extra light hit, so go heavy." },
            { Cue.OmenKindled, "Good omen: you start with full mana." },
            { Cue.TipPatterns, "That one countered you. Learn its rhythm." },
            { Cue.TipAvoid, "They got you from range. Keep moving." },
            { Cue.TipMoveQuick, "When they charge, get out of the way fast." },
            { Cue.TipShield, "You hadn't blocked in a while. Use your shield." },
            { Cue.TipCareful, "Pick your moments. Don't rush in." },
            { Cue.ShopConfirm, "Enter again to buy it." },
            { Cue.BreatherTenSeconds, "10 seconds." },
            { Cue.NeedMana, "Not enough mana." },
        };

        /// <summary>
        /// The Hunt's keys (Hunting control: PlayerMove walks, PlayerForceSneak sneaks, PlayerAttack turns while held and
        /// adds its own angle on release, so the hunt aims by turning and letting go; a volley aims with the held key, VolleyKeys).
        /// </summary>
        public const string HuntKeys = "W A S D or the left stick walks. Hold Shift to sneak. Turn to face a sound with the left and right arrows "
                                       + "or the right stick, and let go. Hold Space or right trigger about 2 seconds to draw, and release to shoot "
                                       + "straight ahead. "
                                       // Squad.NotifyPlayer holds the player from the boar's discovery until it is within 1.5 m, then switches to
                                       // Combat; taught once per run here, not in every intro (deviation 94).
                                       + "A boar that notices you holds you in place, but you can still turn: shoot it, or your sword comes out "
                                       + "when it reaches you. F1 tells the time and arrows left. " + HuntStopKeys + " ends the hunt.";

        private const string HuntStopKeys = "F4 or a right stick click, twice,";

        /// <summary>The first F4 or R3 tap in the hunt (R3 is also the aiming stick's click).</summary>
        public const string HuntStopAsk = "Press F4 or click the right stick again to end the hunt.";

        /// <summary>F3 in the hunt while a boar's charge has the sword out (Combat control).</summary>
        public const string HuntSwordKeys = "Sword out: swing toward the boar with the arrow keys or the right stick. The bow comes back once it is gone. "
                                            + HuntStopKeys + " ends the hunt.";

        /// <summary>A set piece's opening once its rules have been heard (HintBook): its name, and Enter.</summary>
        public static string PieceStart(SetPiece piece)
        {
            switch (piece)
            {
                case SetPiece.Pursuit: return "The Pursuit. Enter starts it now.";
                case SetPiece.RiverRaid: return "The River raid. Enter starts it now.";
                case SetPiece.Bakery: return "The Burning Bakery. Enter starts it now.";
                case SetPiece.Shaman: return "The Shaman duel. Enter starts it now.";
                case SetPiece.SleepingCamp: return "The Sleeping camp. Enter starts it now.";
                default: return "The Hunt. The time starts when this line ends. Enter starts it now.";
            }
        }

        /// <summary>The Hunt's opening line, its rules the first time ever (PieceStart afterwards); the keys likewise.</summary>
        public static string HuntIntro(int tier, int pay, string keys) =>
            "The Hunt, before tier " + tier + ". " + (int)Hunt.Seconds + " seconds or " + Hunt.Arrows + " arrows, and every kill pays " + Copper(pay) + ". "
            + "Game comes one at a time, from any side, even behind you. Turn to face its sound. "
            + "Game freezes when it hears you from afar. Come any closer and it runs. So shoot from where you stand."
            + (keys != null ? " " + keys : "")
            + " The time starts when this line ends. Enter starts it now.";

        /// <summary>F1 and F2 in the hunt.</summary>
        public static string HuntStatus(float secondsLeft, int arrowsLeft, int kills) =>
            HuntLeft(secondsLeft, arrowsLeft) + ", " + Count(kills, "kill", "kills") + ".";

        /// <summary>The unasked 30 s warning: the mod's own limits only, no kills (deviation 94).</summary>
        public static string HuntWarning(float secondsLeft, int arrowsLeft) => HuntLeft(secondsLeft, arrowsLeft) + ".";

        private static string HuntLeft(float secondsLeft, int arrowsLeft) =>
            (int)Math.Ceiling(Math.Max(0f, secondsLeft)) + " seconds left, " + Count(arrowsLeft, "arrow", "arrows") + " left";

        /// <summary>A move key while a boar's Squad holds the player (DisableMove swallows it silently).</summary>
        public const string HuntHeld = "The boar holds you in place: aim with the arrow keys and shoot.";

        public const string HuntTimeUp = "Time's up.", HuntLastArrow = "That was your last arrow.", HuntStopped = "You call it off.",
                            HuntHurt = "You're badly hurt.", HuntNoGame = "No game stirs in this forest.", HuntNoBow = "You've got no bow in hand.";

        /// <summary>"Time's up. 3 kills from 8 arrows, 30 copper."</summary>
        public static string HuntEnd(string why, int kills, int arrows, int copper) =>
            why + " " + Count(kills, "kill", "kills") + " from " + Count(arrows, "arrow", "arrows")
            + (copper > 0 ? ", " + Copper(copper) : "") + ".";

        /// <summary>The Pursuit's keys (Combat control: the shield on the move keys, the sword on the attack keys), once per run.</summary>
        public const string PursuitKeys = "W A S D or the left stick raises your shield toward a sound. The arrow keys or the right stick strike toward it. "
                                          + "F1 tells the time left. " + HuntStopKeys + " ends it.";

        public const string PursuitStopAsk = "Press F4 or click the right stick again to end the chase.";

        /// <summary>A short fact, then the keys the first time per run.</summary>
        public static string PursuitIntro(string keys) =>
            "The Pursuit. Wolves chase you. Each runs up from behind, to your left, right or ahead."
            + (keys != null ? " " + keys : "") + " Enter starts it now.";

        /// <summary>F1 and F2 in the chase.</summary>
        public static string PursuitStatus(float secondsLeft, int kills) =>
            (int)Math.Ceiling(Math.Max(0f, secondsLeft)) + " seconds left, " + Count(kills, "kill", "kills") + ".";

        public const string PursuitAllDown = "The pack is down.", PursuitNoWolves = "No wolves on your trail.";

        /// <summary>"Time's up. 5 kills, 50 copper."</summary>
        public static string PursuitEnd(string why, int kills, int copper) =>
            why + " " + Count(kills, "kill", "kills") + (copper > 0 ? ", " + Copper(copper) : "") + ".";

        // The River raid (MILESTONE-4 Slice 5) shares the Pursuit's keys, F1 and end lines: both are Combat control held in place.
        public const string RaidStopAsk = "Press F4 or click the right stick again to end the raid.";

        public static string RaidIntro(string keys) =>
            "The River raid. You hold the ferry. Rafts row in from the side, their archers shooting. "
            + "Block the arrows, then fight the pirates who board." + (keys != null ? " " + keys : "") + " Enter starts it now.";

        public const string RaidAllDown = "The river is clear.", RaidNoPirates = "No pirates on the river.";

        // The Burning Bakery (MILESTONE-4 Slice 6) shares the Pursuit's keys, F1 and end lines too.
        public const string BakeryStopAsk = "Press F4 or click the right stick again to leave the bakery.";

        public static string BakeryIntro(string keys) =>
            "The Burning Bakery. The Baker fights you. Fin throws fire from both sides: block it."
            + (keys != null ? " " + keys : "") + " Enter starts it now.";

        public const string BakeryWon = "The Baker is down.", BakeryNoBaker = "No baker in the bakery.";

        /// <summary>The bow set pieces' keys (the Shaman duel, the Sleeping camp), once per run: the volley's, then F1 and F4.</summary>
        public const string BowPieceKeys = VolleyKeys + " F1 tells the time left. " + HuntStopKeys + " ends it.";

        // The Shaman duel (MILESTONE-4 Slice 7) shares the Pursuit's end line.
        public const string ShamanStopAsk = "Press F4 or click the right stick again to end the duel.";

        public static string ShamanIntro(string keys) =>
            "The Shaman duel. Bow up. The shaman casts fire from ahead, or 45 degrees left or right. "
            + "Shoot him before the fireball flies. Walk with W A S D to dodge. Each hit sends him elsewhere. Then the dead rise, and your sword comes out."
            + (keys != null ? " " + keys : "") + " Enter starts it now.";

        /// <summary>F1 and F2 in the duel: "42 seconds left, 2 of 4 hits."</summary>
        public static string ShamanStatus(float secondsLeft, int hits, int needed) =>
            (int)Math.Ceiling(Math.Max(0f, secondsLeft)) + " seconds left, " + hits + " of " + needed + " hits.";

        public const string ShamanWon = "The shaman is beaten.", ShamanNoCaster = "No shaman in these woods.";

        // The Sleeping camp (MILESTONE-4 Slice 7) shares the Pursuit's F1 and end lines.
        public const string CampStopAsk = "Press F4 or click the right stick again to leave the camp.";

        public static string CampIntro(string keys) =>
            "The Sleeping camp. Raiders sleep ahead and to your sides. Turn to a sleeper's voice and shoot. "
            + "A hit, a close miss or creeping too near wakes them. They search, then rush you, and your sword comes out. "
            + "Hold Shift with W A S D to creep." + (keys != null ? " " + keys : "") + " Enter starts it now.";

        public const string CampWon = "The camp is quiet.", CampNoRaiders = "No raiders in this camp.";

        /// <summary>
        /// The volley's keys: held in place, PlayerAttack turns between draws (RunController.TurnInVolley, deviation 86; the
        /// turn eases out over about a second) and, while the bow is drawn, only aims: held on release it adds its angle
        /// (HuntingPlayerState.CheckAttack), so ±90 and ±45 hit the volley's bearings exactly, as before deviation 86.
        /// </summary>
        public const string VolleyKeys = "Bow up. You stay in place. Turn to face a sound with the left and right arrows, and let go. Hold Space or right trigger to draw, and release to shoot straight ahead.";

        /// <summary>A shield or fire wall key during a volley (Hunting control has neither).</summary>
        public const string BowOnly = "Bow only until the sword comes out.";

        /// <summary>A volley wave's briefing line; the keys the first time per run.</summary>
        public static string Volley(bool keys) =>
            "Volley! Bow first. Your sword comes out when one gets close." + (keys ? " " + VolleyKeys : "");

        public static string Copper(int amount) => amount + " copper";

        public static string Count(int n, string one, string many) => n + " " + (n == 1 ? one : many);

        /// <summary>
        /// MILESTONE-3 §4.1: the variants' draw. Never Run.Rng, which would change seeded runs; tests swap it.
        /// Returns a value in [0, n).
        /// </summary>
        public static Func<int, int> Roll = new Random().Next;

        /// <summary>false: <see cref="Pick"/> always says its first variant (exact-match tests).</summary>
        public static bool Variants = true;

        private static readonly Dictionary<string, int> LastPick = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>
        /// One of a line's variants, never the one said last for the same line (keyed by the first variant, so
        /// variants carry no amounts or names: those are added around the pick, in the same place every time).
        /// </summary>
        public static string Pick(params string[] v)
        {
            if (!Variants || v.Length < 2) return v[0];
            int last, roll = Roll(v.Length);
            int i = (roll + (LastPick.TryGetValue(v[0], out last) && roll == last ? 1 : 0)) % v.Length;
            LastPick[v[0]] = i;
            return v[i];
        }

        /// <summary>The camp's reward line, after every wave: "That's the wave. 25 copper."</summary>
        public static string WaveReward(int copper, bool perfect) =>
            (perfect ? "Perfect. " : "") + Copper(copper) + ".";

        /// <summary>The camp's Ready line: "Enter starts wave 3 of 4." / "Enter brings the champion."</summary>
        public static string Ready(int wave, int waves, bool boss = false) =>
            boss ? "Boss next." : wave == waves ? "Champion next." : "Wave " + wave + " of " + waves + " next.";

        /// <summary>The camp offer's prompt. The names come from the game (one item, or "X and the Y"), so no article.</summary>
        public static string OfferPrompt(string offered) =>
            "On offer: " + offered + ".";

        public static string KeepSide(string yours) => "Left: keep your " + yours + ".";

        public static string TakeSide(string offered) => "Right: take the " + offered + ".";

        public static string Kept() => "Kept.";

        public static string Taken(string taken) => "Took the " + taken + ".";

        /// <summary>Roulette: the offer is taken without a choice.</summary>
        public static string Forced(string taken) => "New gear: " + taken + ".";

        /// <summary>The first Enter with the offer still open (deviation 95).</summary>
        public static string OfferReminder(string offered) =>
            "Still on offer: " + offered + ". Enter again skips it.";

        /// <summary>A boss is named, once a tier, so it has no variants: "The Nether Bear's down! 165 copper."</summary>
        public static string BossDown(string boss, int copper) => boss + " is down. " + Copper(copper) + ".";

        public static string ChampionDown(int copper) =>
            "Champion down. " + Copper(copper) + ".";

        /// <summary>MILESTONE-3 §6.2: F3 in camp, and the once-only "creaking" warning. Names stay literal.</summary>
        public static string Condition(string item, Condition c) => "Your " + item + " is " + c.ToString().ToLowerInvariant() + ".";

        /// <summary>A break at camp entry; armour "gives out" (it has no blade to snap).</summary>
        public static string Broke(string broken, string replacement, bool weapon) =>
            "Your " + broken + " broke. Now: " + replacement + ".";

        /// <summary>MILESTONE-3 §2.3: the Quartermaster's buy-back of what broke, at its own cost.</summary>
        public static string BuyBack(string item, int copper) => "Your old " + item + ", " + Copper(copper) + ".";

        /// <summary>Said as the shop opens, so a one-visit buy-back is never missed by leaving early.</summary>
        public static string SmithHas(string item) => "Your old " + item + " is for sale.";

        /// <summary>MILESTONE-3 §3.1: the first arrival of a Chaos run.</summary>
        public const string ChaosArrival = "Chaos run.";

        /// <summary>Rush's F2: "Tier 3, 14 kills. 220 copper."</summary>
        public static string RushProgress(int tier, int kills, int purse) =>
            "Tier " + tier + ", " + Count(kills, "kill", "kills") + ". " + Copper(purse) + ".";

        /// <summary>Rush's summary: "12 kills in 4 minutes."</summary>
        public static string RushScore(int kills, float seconds) =>
            Count(kills, "kill", "kills") + " in " + Count(Math.Max(1, (int)Math.Round(seconds / 60f)), "minute", "minutes") + ".";

        /// <summary>
        /// MILESTONE-3 §3.4: an event's camp line, said once before the Ready line (F3 repeats it). <paramref name="name"/>:
        /// the pack's family (plural), the broken or the windfall item, or the Blessing's left gift; <paramref name="other"/>:
        /// the broken weapon's replacement, or the right gift.
        /// </summary>
        public static string Chaos(ChaosEvent e, string name = null, string other = null)
        {
            switch (e)
            {
                case ChaosEvent.BeastPack: return "Next wave: " + name + ".";
                case ChaosEvent.SurpriseVolley: return "Next wave opens with the bow.";
                case ChaosEvent.RisingDead: return "Next wave rises from the ground.";
                case ChaosEvent.ArrowStorm: return "Next wave: arrow storm.";
                case ChaosEvent.FireballBarrage: return "Next wave: fireballs from both sides.";
                case ChaosEvent.RiverAmbush: return "Next wave: river ambush.";
                case ChaosEvent.BrokenWeapon: return Broke(name, other, true);
                // "their", no article: the game's armour titles are mass nouns ("padded armour", "traveling clothes").
                case ChaosEvent.Windfall: return "Free: " + name + ".";
                default: return "Gift. Left " + name + ", right " + other + ".";
            }
        }

        /// <summary>A Blessing's gift after its key: "heals you", "raises your flame sword to tier 3", "gives you 100 copper".</summary>
        public static string Gift(Boon b, int copper, bool flame, int tier)
        {
            switch (b)
            {
                case Boon.Heal: return "heals you";
                case Boon.SecondWind: return "gives you a second wind";
                case Boon.Magic: return "raises your " + (flame ? "flame sword" : "fire wall") + " to tier " + tier;
                default: return "gives you " + Copper(copper);
            }
        }

        /// <summary>A side of the Blessing's choice: "Left arrow heals you."</summary>
        public static string GiftSide(bool left, string gift) => (left ? "Left arrow " : "Right arrow ") + gift + ".";

        /// <summary>The gift taken: "Full health." / "Flame sword, tier 3." / "100 copper."</summary>
        public static string GiftTaken(Boon b, int copper, bool flame, int tier)
        {
            switch (b)
            {
                case Boon.Heal: return "Full health.";
                case Boon.SecondWind: return "Second wind ready.";
                case Boon.Magic: return (flame ? "Flame sword" : "Fire wall") + ", tier " + tier + ".";
                default: return Copper(copper) + ".";
            }
        }

        /// <summary>The first Enter with the Blessing still open: the second skips it.</summary>
        public static string GiftReminder(string left, string right) =>
            "Gift waiting. Enter again skips it.";

        /// <summary>A second wind spent in the last fight: said at the next camp or champion line, never in the fight.</summary>
        public const string SecondWindSpent = "Second wind used.";

        public static string SpoilsTitle() => "Spoils.";

        public static string ShopOpen(int purse) =>
            "Shop. " + Copper(purse) + ".";

        public static string CantAfford(int purse) => "Not enough. " + Copper(purse) + ".";

        public static string Bought(int left) => "Bought. " + Copper(left) + " left.";

        public static string ShopLeave() => "Next arena.";

        public static string Down() => "Down.";

        /// <summary>
        /// "Tier 2. Round 3 of 5." (the tier only where the arrival clip says it); with the arrival scene's place,
        /// "Wolf Hollow, round 2 of 5."
        /// </summary>
        public static string Arrival(int? tier, int round, int rounds, string place = null) =>
            (tier.HasValue ? "Tier " + tier.Value + ". " : "") + (place != null ? place + ", round " : "Round ") + round + " of " + rounds + ".";

        public static string Wave(int wave, int waves) =>
            "Wave " + wave + " of " + waves + (wave == waves ? ". The champion." : ".");

        /// <summary>"tier 1, round 2 of 5, wave 3 of 4".</summary>
        public static string Depth(Depth d, int rounds) =>
            "tier " + d.Tier + ", round " + d.Round + " of " + rounds + ", wave " + d.Wave + " of " + RunRules.WavesPerRound;

        public static string Status(int percent, int? enemiesLeft, int? mana = null, int maxMana = 0) =>
            "Health " + percent + " percent." + (enemiesLeft.HasValue ? " " + Count(enemiesLeft.Value, "enemy", "enemies") + " left." : "")
            + (mana.HasValue ? " Mana " + mana.Value + " of " + maxMana + "." : "");

        public const string FlameBurning = "Flame still burning.";

        /// <summary>
        /// The end of a melee briefing after a spell is gained: the keys of the spells not yet named this run, after
        /// ManaIntro and the game's mana-full sound on the run's first (the fight leaves mana full to that sound). F3 in
        /// a fight repeats the keys.
        /// </summary>
        public static string SpellKeys(bool flame, bool wall) =>
            ((flame ? " Space or right trigger: flame sword." : "") + (wall ? " Alt or left trigger: fire wall." : "")).TrimStart();

        public const string ManaIntro = "When your mana fills, you hear this sound and can cast.";

        /// <summary>A training tier's menu entry; tier 1 warns where it matters (a tier-1 flame is silent on impact).</summary>
        public static string TrainingTier(int tier, bool flame) =>
            "Tier " + tier + "." + (tier == 1 && flame ? " Tier one flame makes no impact sound." : "");

        /// <summary>"normal", or "normal, flame sword training tier 2": which records a personal best is read from.</summary>
        public static string RecordKind(string difficulty, MagicTrack track, int tier, bool chaos = false, bool rush = false) =>
            difficulty + (track == MagicTrack.Earn ? "" : ", " + Menus.ForTrack(track).Name + (MagicTraining.Trains(track) ? " tier " + tier : ""))
            + (chaos ? ", chaos" : "") + (rush ? ", rush" : "");

        /// <summary>The menu's saved run: "Continue: normal, tier 2, round 3 of 5, wave 2 of 4."</summary>
        public static string Continue(RunSave s) =>
            "Continue: " + (s.Run.Chaos ? "chaos, " : "") + Menus.ForDifficulty(s.Run.Difficulty).Name + ", "
            + Depth(Core.Depth.Of(s.Run.At), s.Run.At.RoundsPerTier) + (s.Shop ? ", shop." : ".");

        public static string Progress(RunAddress at, int purse) =>
            "Tier " + at.Tier + ", round " + at.Round + " of " + at.RoundsPerTier + ", wave " + at.Wave + " of " + at.WavesPerRound
            + ". " + Copper(purse) + ".";

        /// <summary>Where a bearing (degrees from the player's facing, positive = right) is, in words.</summary>
        public static string Direction(float bearing)
        {
            float b = bearing % 360f;
            if (b > 180f) b -= 360f;
            if (b <= -180f) b += 360f;
            float a = Math.Abs(b);
            string side = b < 0f ? "left" : "right";
            if (a <= 20f) return "ahead";
            if (a <= 65f) return "front " + side;
            if (a <= 115f) return side;
            if (a < 160f) return "behind " + side;
            return "behind";
        }

        // Beast families: their GameObject names end in a qualifier ("Enemy_wolf_easy", "Enemy_swamp_monster_STAGE01",
        // "Enemy_guardian Easy") or need two words, so the family prefix names them. Longer prefixes first.
        private static readonly (string prefix, string name)[] Families =
        {
            ("Enemy_nether_bear", "nether bear"), ("Enemy_nether_wolf", "nether wolf"), ("Enemy_swamp_monster", "swamp monster"),
            ("Enemy_undead_knight", "undead knight"), ("Enemy_undead_uncle", "undead uncle"),
            ("Enemy_wolf", "wolf"), ("Enemy_bear", "bear"), ("Enemy_boar", "boar"), ("Enemy_guardian", "guardian"), ("Enemy_shade", "shade"),
            ("FireAttack", "fire caster"), ("Enemy_streetfighter03_Darko", "Darko"), ("Enemy_pirate_leader", "pirate leader"),
            ("Enemy_warrior_duel_wield", "dual-wielder"), ("Enemy_warrior_ranged", "archer"),
        };

        /// <summary>
        /// A template's spoken name from its key ("Enemy_warrior_captain01|weapon|armour" → "captain"): a beast family's
        /// name, else the last word of the GameObject name, digits dropped; the role when nothing usable is left.
        /// </summary>
        public static string EnemyName(string key, EnemyRole role)
        {
            string name = key ?? "";
            int bar = name.IndexOf('|');
            if (bar >= 0) name = name.Substring(0, bar);
            foreach (var f in Families)
                if (name.StartsWith(f.prefix, StringComparison.OrdinalIgnoreCase)) return f.name;
            if (name.StartsWith("Enemy_", StringComparison.OrdinalIgnoreCase)) name = name.Substring(6);
            string last = null;
            foreach (string part in name.Split('_', ' ', '-', '(', ')'))
            {
                string w = new string(part.Where(char.IsLetter).ToArray()).ToLowerInvariant();
                if (w.Length > 2 && w != "flee") last = w;   // the road's deserters: "Enemy_warrior_knight _FLEE"
            }
            switch (last)
            {
                case null: return RoleName(role);
                case "ranged": return "archer";
                case "streetfighter": return "street fighter";
                default: return last;
            }
        }

        /// <summary>The roll-call label: "champion captain", "duelist knight", "warrior".</summary>
        public static string FoeName(string key, EnemyRole role, string traitId, bool champion) =>
            (champion ? "champion " : traitId != null ? traitId + " " : "") + EnemyName(key, role);

        private static string RoleName(EnemyRole r)
        {
            switch (r)
            {
                case EnemyRole.Ranged: return "archer";
                case EnemyRole.Veteran: return "veteran";
                case EnemyRole.Champion: return "champion";
                default: return "enemy";
            }
        }

        /// <summary>
        /// The briefing's enemy line, left to right: "3 of them: knight left, captain ahead, warrior right." (one alone:
        /// "Just one: captain ahead."). When some walk in later: "5 in all. 3 here now: ... 2 more on the way." No
        /// opening group (no roll call): "5 enemies." A guest group (<see cref="Guests"/>, always queued last) is one of
        /// the later ones, never an extra group: "... 1 more on the way, then 2 wolves from the right." /
        /// "5 enemies, among them 2 wolves from the right."
        /// </summary>
        public static string Enemies(int total, IList<(string name, float bearing)> opening, string guests = null, int guestCount = 0)
        {
            if (guests == null) guestCount = 0;
            if (opening == null || opening.Count == 0) return Count(total, "enemy", "enemies") + (guests != null ? ", among them " + guests : "") + ".";
            string list = string.Join(", ", opening.OrderBy(o => Signed(o.bearing)).Select(o => o.name + " " + Direction(o.bearing)).ToArray());
            int later = total - opening.Count;
            if (later <= 0) return (opening.Count == 1 ? "Just one" : opening.Count + " of them") + ": " + list + ".";
            string now = total + " in all. " + opening.Count + " here now: " + list + ". ";
            if (guestCount <= 0) return now + Later(later) + ".";
            int before = later - guestCount;
            return now + (before > 0 ? Later(before) + ", then " : Later(later) + ": ") + guests + ".";
        }

        private static string Later(int n) => n + " more on the way";

        /// <summary>The guest group, for <see cref="Enemies"/>: "2 wolves from the right" / "a bear from the left".</summary>
        public static string Guests(FamilyDef family, int count, int side)
        {
            if (family == null || count <= 0) return null;
            string from = " from the " + (side < 0 ? "left" : "right");
            if (count > 1) return count + " " + family.Many + from;
            string a = "aeiou".IndexOf(family.One[0]) >= 0 ? "an " : "a ";
            return a + family.One + from;
        }

        private static float Signed(float bearing)
        {
            float b = bearing % 360f;
            return b > 180f ? b - 360f : b <= -180f ? b + 360f : b;
        }

        /// <summary>
        /// The controls hint a phase speaks the first time per run (HintBook) and again on F3; null = none.
        /// <paramref name="scenes"/>: sound scenes are on, so their skip keys are taught. <paramref name="wear"/>: gear
        /// wears (not in Roulette), so camp's F3 says how worn it is, and the shop stocks gear whose stats F3 reads.
        /// </summary>
        public static string Hint(RunPhase phase, bool scenes = true, bool wear = true)
        {
            switch (phase)
            {
                case RunPhase.Arrival:
                    return "Welcome to Unvaled. 4 waves an arena, and the fourth brings a champion. "
                           + "F1 is your health. F2 is where you are. F3 repeats the last line."
                           + (scenes ? " Enter, F8 or a stick click skips a sound scene." : "");
                case RunPhase.Camp:
                    return "This is camp. You rest here between waves and can't move. "
                           + "When gear's on offer, right arrow takes it, left arrow keeps yours. "
                           + "Enter starts the next wave. While gear's on offer, Enter twice keeps yours and starts it. "
                           + "Tab shows your kit.";
                case RunPhase.Briefing:
                    return "The enemies call out from where they stand. Enter skips to the fight."
                           + (scenes ? " While a champion walks in, Enter first ends its entrance." : "");
                case RunPhase.Fighting:
                    return "F1 tells your health and the enemies left.";
                case RunPhase.Spoils:
                    return "Spoils. After each champion you pick one reward with the left or right arrow, and it lasts the whole run. "
                           + "Enter says the choices again.";
                case RunPhase.Shop:
                    return "Up and down arrows browse, Enter twice buys, Escape cancels a purchase or leaves for the next arena."
                           + (wear ? " F3 on a weapon or armour reads its stats." : "");
                case RunPhase.Hunt:
                    return HuntKeys;
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// Which key hints the player has heard: each is said once ever, unprompted (playtest: "the user already knows the
    /// keystrokes"). <paramref name="heard"/> and the save callback hold it across runs and launches as a comma list.
    /// </summary>
    public sealed class HintBook
    {
        private readonly HashSet<string> _said;
        private readonly Action<string> _save;

        public HintBook(string heard = "", Action<string> save = null)
        {
            _said = new HashSet<string>((heard ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
            _save = save;
        }

        /// <summary>true the first time ever a phase with a hint asks; it is then marked as heard.</summary>
        public bool First(RunPhase phase) => Phrases.Hint(phase) != null && First(phase.ToString());

        /// <summary>true the first time ever <paramref name="id"/> asks; it is then marked as heard.</summary>
        public bool First(string id)
        {
            if (!_said.Add(id)) return false;
            Save();
            return true;
        }

        public bool Heard(string id) => _said.Contains(id);

        /// <summary>A hint cut off before it was said: owed again.</summary>
        public void Owe(string id)
        {
            if (_said.Remove(id)) Save();
        }

        public void Reset()
        {
            _said.Clear();
            Save();
        }

        private void Save() => _save?.Invoke(string.Join(",", _said.OrderBy(s => s, StringComparer.Ordinal)));
    }
}
