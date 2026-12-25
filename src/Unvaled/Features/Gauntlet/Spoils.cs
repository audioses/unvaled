using System;
using Unvaled.Core;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// DESIGN §4.8 step 3: one binary magic pick after the champion. Left is the aggressive build (flame weapon +
    /// favour of the weapon), right the defensive one (fire wall + favour of the shield); a maxed side pays copper.
    /// A training track offers only its trained spells; the other side pays copper (NEXT-MILESTONE §3.4).
    /// When both sides would pay copper there is no choice: the loot is paid at once.
    /// </summary>
    internal sealed class Spoils
    {
        private readonly RunController _run;

        public Spoils(RunController run) { _run = run; }

        /// <summary>false when there was nothing to choose: the loot is paid and the caller fires SpoilsChosen.</summary>
        /// <param name="purseFullSaid">The champion's line just said the purse is full: not again right behind it.</param>
        public bool Open(bool purseFullSaid)
        {
            RunState r = _run.Run;
            int loot = Rewards.Loot(r.At.Tier, _run.Roulette);
            if (!MagicTraining.SpoilsChoice(r.Magic, r.FireSword, r.FireWall))
            {
                _run.Deposit(loot);
                // Queued, not SayNow: the champion's reward line is still being said.
                // The coin exchange is not a voice clip, so it still marks the payout when NVDA speaks the text.
                var u = new Utterance(Channel.Coins).Clip(Cue.SpoilsLoot).Clip(Cue.CoinExchangeMedium).Coin(loot)
                    .Text("Your magic can't climb any higher. Have " + Phrases.Copper(loot) + " instead.");
                if (_run.TakeOverflow() && !purseFullSaid) u.PurseFull();
                _run.S.Announcer.Say(u);
                return false;
            }
            int? flame = MagicTraining.OffersFlame(r.Magic) ? RunRules.NextMagicTier(r.FireSword) : null;
            int? wall = MagicTraining.OffersWall(r.Magic) ? RunRules.NextMagicTier(r.FireWall) : null;
            // In Cinema control: no input grab, so Tab (current magic tiers) and Esc keep working.
            AudioMenu.Choice(Option(Channel.Keep, Cue.SpoilsFlame, flame, loot), Option(Channel.Coins, Cue.SpoilsFireWall, wall, loot),
                             side => Pick(side == Side.Left, side == Side.Left ? flame : wall, loot),
                             prompt: Lines.Narrator().Text(_run.FirstHint(RunPhase.Spoils)).Text(Phrases.SpoilsTitle()), holdInput: false,
                             enterRepeats: true);
            return true;
        }

        /// <summary>
        /// Deviation 142: a rush's spoils, after each tier's champion while you run on. Two spells that can climb are a
        /// choice; a single one climbs by itself. Never copper: a rush has no shop.
        /// </summary>
        public void OpenRush()
        {
            RunState r = _run.Run;
            int? flame = MagicTraining.OffersFlame(r.Magic) ? RunRules.NextMagicTier(r.FireSword) : null;
            int? wall = MagicTraining.OffersWall(r.Magic) ? RunRules.NextMagicTier(r.FireWall) : null;
            float opened = _run.Clock;
            if (flame.HasValue && wall.HasValue)
                AudioMenu.Choice(Option(Channel.Keep, Cue.SpoilsFlame, flame, 0), Option(Channel.Coins, Cue.SpoilsFireWall, wall, 0),
                                 side => _run.S.Announcer.SayNow(Learn(side == Side.Left, side == Side.Left ? flame.Value : wall.Value)),
                                 holdInput: false, enterRepeats: true,
                                 // The arrows also strike: one meant for the last foe must not pick.
                                 canPick: () =>
                                 {
                                     if (_run.Clock - opened >= RunController.SettleSeconds) return true;
                                     _run.NotYet();
                                     return false;
                                 });
            else if (flame.HasValue || wall.HasValue) _run.S.Announcer.Say(Learn(flame.HasValue, flame ?? wall.Value));
        }

        /// <summary>The spell's new tier and its relic's; returns the line that says so.</summary>
        private Utterance Learn(bool flame, int tier)
        {
            RunState r = _run.Run;
            if (flame)
            {
                r.FireSword = tier;
                r.HitMana = Math.Min(r.HitMana + 1, RunRules.MaxMagicTier);
            }
            else
            {
                r.FireWall = tier;
                r.BlockMana = Math.Min(r.BlockMana + 1, RunRules.MaxMagicTier);
            }
            _run.S.Loadout.ApplyMagic(r.FireSword, r.FireWall, r.HitMana, r.BlockMana);
            return new Utterance(flame ? Channel.Keep : Channel.Coins).Clip(Cue.MenuAccept).Text(Name(flame) + ", tier " + tier + ".");
        }

        private static string Name(bool flame) => flame ? "flame sword" : "fire wall";

        // The coin voice always plays at FrontRight, so a left-hand purse names only the loot; its amount is
        // spoken when taken.
        private static Utterance Option(Channel ch, Cue magic, int? tier, int loot)
        {
            bool left = ch == Channel.Keep;
            string key = left ? "Left arrow, " : "Right arrow, ";
            if (tier.HasValue)
                return new Utterance(ch).Clip(magic).Tier(tier.Value).Text(key + Name(magic == Cue.SpoilsFlame) + " tier " + tier.Value + ".");
            var u = new Utterance(ch).Clip(Cue.SpoilsLoot);
            return (left ? u : u.Coin(loot)).Text(key + Phrases.Copper(loot) + " in loot.");
        }

        private void Pick(bool flame, int? tier, int loot)
        {
            Utterance u;
            if (tier.HasValue) u = Learn(flame, tier.Value);
            else
            {
                u = new Utterance(flame ? Channel.Keep : Channel.Coins).Clip(Cue.MenuAccept).Text("Loot: " + Phrases.Copper(loot) + ".");
                _run.Deposit(loot);
                if (flame) u.Coin(loot);
                if (_run.TakeOverflow()) u.PurseFull();
            }
            _run.S.Announcer.SayNow(u);
            _run.Fire(RunTrigger.SpoilsChosen);
        }
    }
}
