using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// DESIGN §4.4: between waves, in Cinema control with the shield lowered. One reward line and one offer at most,
    /// then the Ready prompt; no timer unless Gameplay.BreatherSeconds asks for one.
    /// </summary>
    internal sealed class Camp
    {
        private readonly RunController _run;
        private int _reward, _whole;
        private bool _perfect, _counting, _enterWarned;
        private float _breather;
        private Utterance _ready, _rewardLine, _purseLine, _gearLine, _warning, _chaosLine;
        private AudioMenu _choice;
        private string _rewardText, _reminder, _chaosText;

        public Camp(RunController run) { _run = run; }

        /// <summary>The wave clear just paid (already deposited), spoken on entry.</summary>
        public void SetReward(int amount, bool perfect)
        {
            _reward = amount;
            _perfect = perfect;
        }

        public void Enter()
        {
            _counting = false;
            _breather = _run.S.Config.BreatherSeconds.Value;
            _whole = int.MaxValue;
            _choice = null;
            _gearLine = _warning = _chaosLine = null;
            _reminder = _chaosText = null;
            _enterWarned = false;
            _run.R.Start(Speak());
        }

        private IEnumerator Speak()
        {
            Announcer a = _run.S.Announcer;
            // MILESTONE-3 §6.2: a break comes before anything else and replaces this camp's offer (one gear event a camp).
            bool broke = !_run.Roulette && Break();
            // MILESTONE-3 §2.4: a second wind spent in the fight is named here, never in the fight. Playtest: before a
            // Chaos event, or a relic's new second wind was heard as "used" right after it was picked.
            bool wind = _run.TakeSecondWindSpent();
            if (_run.Run.Chaos)
            {
                if (wind) a.Say(new Utterance(Channel.Coins).Text(Phrases.SecondWindSpent));
                wind = false;
                Chaos(broke);
            }
            if (!_run.Roulette) Creak();   // after Chaos: an item its event replaced is new, so it cannot have creaked
            // Playtest: the offer comes first, at once. A pause before it sounded like "no gear" and the player's
            // Enter left the camp before the offer was heard; the reward follows it.
            if (!broke && RunRules.OffersGear(_run.Run.At, _run.StartAt, _run.Roulette, _run.Run.Chaos)) Offer();
            _rewardLine = _purseLine = null;
            // With the reward; a stalled wave pays nothing (no reward line), so the second wind is then named on its own.
            if (_reward > 0)
            {
                _rewardText = Phrases.WaveReward(_reward, _perfect) + (wind ? " " + Phrases.SecondWindSpent : "");
                a.Say(_rewardLine = new Utterance(Channel.Coins).Clip(_perfect ? Cue.CoinExchangeLarge : Cue.CoinExchangeMedium).Coin(_reward)
                       .Text(_rewardText));
            }
            else if (wind) a.Say(_rewardLine = new Utterance(Channel.Coins).Text(_rewardText = Phrases.SecondWindSpent));
            if (_run.TakeOverflow()) a.Say(_purseLine = new Utterance(Channel.Coins).PurseFull());
            if (_warning != null) a.Say(_warning);   // after the offer and the reward: offer first, at once
            bool perfect = _perfect;
            _reward = 0;
            _perfect = false;
            RunAddress at = _run.Run.At;
            bool boss = _run.Run.ChaosBoss || Bosses.Available(at, _run.S.Bestiary.Templates.Families).Count > 0;
            // The story follows from the wave just fought; the first camp of an arena follows its arrival line instead.
            string story = at.Wave > 1 ? _run.Saga.Camp(_run.Arena.Id, at.Wave, at.WavesPerRound, boss, _run.WaveEndHpPercent, perfect) : null;
            _ready = Lines.Narrator().Clip(Cue.ReadyPrompt).Text(_run.FirstHint(RunPhase.Camp)).Text(story).Text(Phrases.Ready(at.Wave, at.WavesPerRound, boss));
            a.Say(_ready);
            if (perfect)
            {
                // Alongside the reward line, not queued ahead of it (that held the line back) nor at camp entry (it
                // masked the offer's sting, which tells the kind of gear).
                yield return _run.R.Until(() => a.Last == _rewardLine || !a.Pending(_rewardLine));
                _run.S.Music.CrowdReact(Cue.PerfectCheer);
            }
            yield return _run.R.Until(() => !a.Busy);
            _counting = _breather > 0f;
        }

        // At camp entry: roll the weapon, then the armour; a break snaps, drops, draws the forced replacement and says so.
        private bool Break()
        {
            RunState r = _run.Run;
            float pw = Wear.Chance(Wear.Held(r, GearSlot.Weapon), GearSlot.Weapon), pa = Wear.Chance(Wear.Held(r, GearSlot.Armour), GearSlot.Armour);
            GearSlot? slot = Wear.Roll(r, Wear.Mercy(r.At, _run.StartAt, _run.WaveEndHpPercent), _run.Rng);
            Log.Info("camp", r.At + " wear weapon=" + Wear.Held(r, GearSlot.Weapon) + " (" + pw.ToString("0.000") + ") armour="
                             + Wear.Held(r, GearSlot.Armour) + " (" + pa.ToString("0.000") + ") hp=" + _run.WaveEndHpPercent + "%" + (slot.HasValue ? ", " + slot.Value + " breaks" : ""));
            var u = new Utterance(Channel.Coins);
            bool broke = slot.HasValue && Snap(slot.Value, u);
            if (broke) _run.S.Announcer.Say(_gearLine = u);
            return broke;
        }

        // An item that just reached "creaking" is named once, the only warning (the break stays a surprise). A new item's
        // count is 0, so only an item kept through this camp can have just creaked. Speak says it.
        private void Creak()
        {
            foreach (GearSlot s in new[] { GearSlot.Weapon, GearSlot.Armour })
                if (Wear.JustCreaked(_run.Run, s))
                    _warning = (_warning ?? Lines.Narrator()).Text(Phrases.Condition(Lines.NameOf(SlotItem(s)), Unvaled.Core.Condition.Creaking));
        }

        // A break's forced replacement, added to u: weapon, the snap, its own drop clatter and the new one's draw; armour has
        // neither, so its sting tells the kind. false: nothing fits, the slot keeps its item and the break waits.
        private bool Snap(GearSlot slot, Utterance u)
        {
            RunState r = _run.Run;
            bool weapon = slot == GearSlot.Weapon;
            string was = weapon ? r.Kit.Weapon : r.Kit.Armour;
            ItemStats old = _run.S.Loadout.Find(was);
            string next = Wear.Replacement(slot, r.At, r.Kit, _run.Rng);
            ItemStats fresh = _run.S.Loadout.Find(next);
            if (!fresh)
            {
                Log.Info("camp", "no replacement for the " + slot + ": the break waits for the next camp");
                return false;
            }
            // The next shop stocks it (§2.3); a second break in that slot before then keeps the first, the favourite.
            if (weapon) r.BrokeWeapon = r.BrokeWeapon ?? was; else r.BrokeArmour = r.BrokeArmour ?? was;
            r.Kit = weapon ? new Kit(next, r.Kit.Armour, r.Kit.Shield, r.Kit.Bow) : new Kit(r.Kit.Weapon, next, r.Kit.Shield, r.Kit.Bow);
            _run.S.Loadout.ApplyKit(r.Kit);
            u.Clip(Cue.GearSnap);
            var oldBlade = old as WeaponMeleeStats;
            var newBlade = fresh as WeaponMeleeStats;
            if (weapon) u.Sound(oldBlade && oldBlade.drops != null ? System.Array.Find(oldBlade.drops, d => d) : null)
                         .Sound(newBlade ? newBlade.draw : null);
            else u.Clip(Gear.Find(next).Sting);
            u.Text(Phrases.Broke(Lines.NameOf(old), Lines.NameOf(fresh), weapon));
            return true;
        }

        // MILESTONE-3 §3.3-3.4: the Chaos roll, after a wear break (one gear event a camp). Each event is said once, here,
        // before the Ready line, as one line (the Blessing as its choice's prompt); F3 repeats it. Nothing plays in the fight.
        private void Chaos(bool broke)
        {
            RunState r = _run.Run;
            ISet<string> captured = _run.S.Bestiary.Templates.Families;
            List<FamilyDef> packs = ChaosDirector.Packs(_run.Arena, captured, r.At.Tier);
            Player p = PlayerManager.Player;
            List<Boon> boons = ChaosDirector.Boons(RunRules.Percent(p.HitPoints, p.MaxHitPoints), r.SecondWind, r.FireSword, r.FireWall);
            // §3.2: a wave 4's boss is rolled here, so the Ready line can say the boss is next. Rolled first: a boss
            // wave never opens with a Surprise volley (the Swamp Thing surfaces beside you; a boss has its own briefing).
            r.ChaosBoss = ChaosDirector.Boss(r.At, captured, _run.Rng);
            bool bossNext = r.ChaosBoss || Bosses.Due(r.At);
            var camp = new ChaosCamp
            {
                At = r.At, Start = _run.StartAt, HpPercent = _run.WaveEndHpPercent, Bow = r.Volleys && !bossNext && _run.VolleyPossible(),
                Pack = packs.Count > 0, Rising = captured.Contains(Bestiary.RisingFamily), Boarders = RiverRaid.FamilyOf(captured) != null,
                Arrows = !bossNext && BarrageRunner.Source(_run, BarrageKind.Arrows) != null, Fire = !bossNext && BarrageRunner.Source(_run, BarrageKind.Fire) != null,
                Windfall = ChaosDirector.WindfallPool(r.Kit).Count > 0, Blessing = boons.Count >= 2, GearBlocked = broke,
            };
            List<ChaosEvent> events = ChaosDirector.Draw(r, camp, _run.Rng);
            Log.Info("chaos", r.At + " chance " + ChaosDirector.Chance(r.At).ToString("0.00") + ": "
                              + (events.Count > 0 ? string.Join(", ", events.Select(e => e.ToString()).ToArray()) : "no event")
                              + (r.ChaosBoss ? ", boss next" : ""));
            var u = Lines.Narrator();
            var landed = new List<ChaosEvent>();
            foreach (ChaosEvent e in events)
            {
                switch (e)
                {
                    case ChaosEvent.BeastPack:
                        FamilyDef f = _run.Rng.Pick(packs);
                        r.ChaosPack = f.Id;
                        u.Clip(ChaosDirector.Sound(e, f)).Text(Phrases.Chaos(e, f.Many));
                        break;
                    case ChaosEvent.RisingDead:
                        r.ChaosRise = true;
                        u.Clip(ChaosDirector.Sound(e)).Text(Phrases.Chaos(e));
                        break;
                    case ChaosEvent.RiverAmbush:
                        r.ChaosBoard = true;
                        u.Clip(ChaosDirector.Sound(e)).Text(Phrases.Chaos(e));
                        break;
                    case ChaosEvent.ArrowStorm:
                    case ChaosEvent.FireballBarrage:
                        r.ChaosBarrage = e == ChaosEvent.ArrowStorm ? BarrageKind.Arrows : BarrageKind.Fire;
                        u.Clip(ChaosDirector.Sound(e)).Text(Phrases.Chaos(e));
                        break;
                    case ChaosEvent.SurpriseVolley:
                        r.ChaosVolley = true;
                        u.Clip(ChaosDirector.Sound(e)).Text(Phrases.Chaos(e));
                        break;
                    case ChaosEvent.BrokenWeapon:
                        // The wear break's own path, sounds and line; nothing to swap to: nothing said, nothing recorded.
                        if (!Snap(GearSlot.Weapon, u)) continue;
                        break;
                    case ChaosEvent.Windfall:
                        if (!Windfall(u)) continue;
                        break;
                    case ChaosEvent.Blessing:
                        Blessing(boons);
                        break;
                }
                landed.Add(e);
            }
            ChaosDirector.Record(r, camp, landed);
            if (u.Steps.Count == 0) return;
            _chaosText = string.Join(" ", u.Steps.Where(s => s.Text != null).Select(s => s.Text).ToArray());
            _run.S.Announcer.Say(_chaosLine = u);
        }

        private bool Windfall(Utterance u)
        {
            RunState r = _run.Run;
            GearItem g = ChaosDirector.Windfall(r.Kit, _run.Rng);
            ItemStats item = _run.S.Loadout.Find(g?.Asset);
            if (!item)
            {
                Log.Info("chaos", "windfall: no item in the game for " + (g?.Asset ?? "nothing"));
                return false;
            }
            Kit k = r.Kit;
            if (g.Slot == GearSlot.Weapon) k.Weapon = g.Asset;
            else if (g.Slot == GearSlot.Armour) k.Armour = g.Asset;
            else k.Shield = g.Asset;
            r.Kit = k;
            _run.S.Loadout.ApplyKit(r.Kit);
            var blade = item as WeaponMeleeStats;
            u.Clip(ChaosDirector.Sound(ChaosEvent.Windfall, item: g)).Sound(blade ? blade.draw : null)
             .Text(Phrases.Chaos(ChaosEvent.Windfall, Lines.NameOf(item)));
            return true;
        }

        // Left or Right between two gifts, as the gear offer's choice (Tab and Esc keep working); F3 says it again.
        private void Blessing(List<Boon> boons)
        {
            RunState r = _run.Run;
            Boon[] gifts = ChaosDirector.Blessing(boons, _run.Rng);
            var magic = ChaosDirector.MagicStep(r.FireSword, r.FireWall);
            bool flame = magic.HasValue && magic.Value.flame;
            int tier = magic.HasValue ? magic.Value.tier : 0, copper = ChaosDirector.Copper(r.At.Tier);
            string left = Phrases.Gift(gifts[0], copper, flame, tier), right = Phrases.Gift(gifts[1], copper, flame, tier);
            _chaosText = Phrases.Chaos(ChaosEvent.Blessing, left, right);
            _reminder = Phrases.GiftReminder(left, right);
            Func<bool, Utterance> side = isLeft =>
            {
                Boon b = gifts[isLeft ? 0 : 1];
                var u = new Utterance(isLeft ? Channel.Keep : Channel.Coins);
                if (b == Boon.Heal) u.Clip(Cue.ShopRestoreHealth);
                else if (b == Boon.SecondWind) u.Clip(Cue.Replay);
                else if (b == Boon.Magic) u.Clip(flame ? Cue.SpoilsFlame : Cue.SpoilsFireWall).Tier(tier);
                else if (!isLeft) u.Coin(copper);   // the coin voice plays at front right: the left side's text says it
                return u.Text(Phrases.GiftSide(isLeft, isLeft ? left : right));
            };
            _choice = AudioMenu.Choice(side(true), side(false), picked => Gift(gifts[picked == Side.Left ? 0 : 1], copper, flame, tier),
                             () => _run.S.Announcer.Interject(Lines.Narrator().Text(_chaosText)),
                             Lines.Narrator().Clip(ChaosDirector.Sound(ChaosEvent.Blessing)).Text(_chaosText), holdInput: false,
                             // Settles like the gear offer; a break said at this camp is heard before a pick can cut it.
                             canPick: () =>
                             {
                                 if (!_run.S.Announcer.Pending(_gearLine)) return _run.Settled(true);
                                 _run.NotYet();
                                 return false;
                             });
        }

        private void Gift(Boon b, int copper, bool flame, int tier)
        {
            RunState r = _run.Run;
            var u = new Utterance(Channel.Coins).Clip(Cue.MenuAccept);
            switch (b)
            {
                case Boon.Heal: PlayerAdapter.SetHitPoints(PlayerManager.Player.MaxHitPoints); break;
                case Boon.SecondWind: r.SecondWind = true; break;
                case Boon.Magic:
                    // As a spoils pick: the spell's tier and its relic's.
                    if (flame) { r.FireSword = tier; r.HitMana = Math.Min(r.HitMana + 1, RunRules.MaxMagicTier); }
                    else { r.FireWall = tier; r.BlockMana = Math.Min(r.BlockMana + 1, RunRules.MaxMagicTier); }
                    _run.S.Loadout.ApplyMagic(r.FireSword, r.FireWall, r.HitMana, r.BlockMana);
                    break;
                default:
                    _run.Deposit(copper);
                    u.Coin(copper);
                    if (_run.TakeOverflow()) u.PurseFull();
                    break;
            }
            Log.Info("chaos", "blessing: " + b);
            _chaosText = null;   // taken: F3 no longer offers it
            SayNowKeeping(u.Text(Phrases.GiftTaken(b, copper, flame, tier)));
            SayReadyAgain();
        }

        private ItemStats SlotItem(GearSlot s) => _run.S.Loadout.Find(s == GearSlot.Weapon ? _run.Run.Kit.Weapon : _run.Run.Kit.Armour);

        /// <summary>F3 in camp: this camp's Chaos event line(s) again; null when none (or a Blessing already taken).</summary>
        internal string ChaosText => _chaosText;

        /// <summary>F3 in camp: "Your X is worn." for the weapon and armour (never the shield); null with wear off.</summary>
        internal string Condition()
        {
            if (_run.Roulette) return null;
            return Phrases.Condition(Lines.NameOf(SlotItem(GearSlot.Weapon)), Wear.ConditionOf(_run.Run, GearSlot.Weapon)) + " "
                   + Phrases.Condition(Lines.NameOf(SlotItem(GearSlot.Armour)), Wear.ConditionOf(_run.Run, GearSlot.Armour));
        }

        // DESIGN §7: only slots that differ are spoken; the sting tells the archetype before the item's own name.
        private void Offer()
        {
            RunState r = _run.Run;
            var offer = GearRoller.Offer(r.At, r.Kit, _run.Rng);
            ItemStats weapon = _run.S.Loadout.Find(offer.weapon), armour = _run.S.Loadout.Find(offer.armour);
            r.NextOfferWeapon = weapon ? offer.weapon : null;
            r.NextOfferArmour = armour ? offer.armour : null;
            if (r.NextOfferWeapon == null && r.NextOfferArmour == null) return;

            var u = new Utterance(Channel.Coins);
            if (weapon) u.Clip(Gear.Find(offer.weapon).Sting).Item(weapon);
            if (armour) u.Clip(Gear.Find(offer.armour).Sting).Item(armour);
            string offered = Names(weapon, armour);
            if (_run.Roulette)
            {
                Take();   // forced: stings and titles only, no choice
                _run.S.Announcer.Say(u.Text(Phrases.Forced(offered)));
                return;
            }
            // Only the slots on offer: what you would give up.
            string yours = Names(weapon ? _run.S.Loadout.Find(r.Kit.Weapon) : null, armour ? _run.S.Loadout.Find(r.Kit.Armour) : null);
            // No input grab: Tab (your current kit, to compare) and Esc must work while the offer waits (DESIGN §7).
            _reminder = Phrases.OfferReminder(offered);
            _choice = AudioMenu.Choice(new Utterance(Channel.Keep).Text(Phrases.KeepSide(yours)),
                             u.Text(Phrases.TakeSide(offered)), Pick, Details,
                             Lines.Narrator().Clip(Gear.Find(weapon ? offer.weapon : offer.armour).Sting)
                                  .Text(Phrases.OfferPrompt(offered)), holdInput: false,
                             // Arrows are the fight's attack and turn keys: a press carried over from the wave must not
                             // take gear unheard, so they settle like Enter (CampSettleSeconds), answering "not yet".
                             canPick: () => _run.Settled(true));
        }

        private static string Names(ItemStats weapon, ItemStats armour) =>
            weapon && armour ? Lines.NameOf(weapon) + " and the " + Lines.NameOf(armour)
            : weapon ? Lines.NameOf(weapon) : Lines.NameOf(armour);

        // The Ready line follows the confirmation whether it was still queued, cut by this pick or already said:
        // the camp must never fall silent without saying what comes next.
        private void Pick(Side side)
        {
            if (side == Side.Left)
            {
                SayNowKeeping(new Utterance(Channel.Keep).Clip(Cue.MenuMove).Text(Phrases.Kept()));
                SayReadyAgain();
                return;
            }
            RunState r = _run.Run;
            string taken = Names(_run.S.Loadout.Find(r.NextOfferWeapon), _run.S.Loadout.Find(r.NextOfferArmour));
            bool newWeapon = r.NextOfferWeapon != null;
            Take();
            // The new weapon's own draw sound: feel the new kit. An armour-only take keeps the old weapon, so no draw.
            var weapon = newWeapon ? _run.S.Loadout.Find(r.Kit.Weapon) as WeaponMeleeStats : null;
            SayNowKeeping(new Utterance(Channel.Coins).Clip(Cue.MenuAccept).Sound(weapon ? weapon.draw : null).Text(Phrases.Taken(taken)));
            SayReadyAgain();
        }

        // The offer now comes first, so the reward, purse-full, creaking and Ready lines (with the once-per-run hint) may still be
        // unsaid; SayNow would cut or purge them with its channel. They follow the line instead, in their order. The
        // reward comes back as words only: its coin sounds again, right after a take, would sound like a second
        // payment or like paying for the gear.
        private void SayNowKeeping(Utterance u)
        {
            Announcer a = _run.S.Announcer;
            var unsaid = new List<Utterance>();
            foreach (Utterance w in new[] { _chaosLine, _rewardLine, _purseLine, _warning, _ready })
                if (a.Pending(w)) unsaid.Add(w);
            a.SayNow(u);
            foreach (Utterance w in unsaid)
            {
                a.Drop(w);
                a.Say(w == _rewardLine ? _rewardLine = new Utterance(Channel.Coins).Text(_rewardText) : w);
            }
        }

        private void SayReadyAgain()
        {
            _run.S.Announcer.Drop(_ready);
            _run.S.Announcer.Say(_ready);
        }

        private void Take()
        {
            RunState r = _run.Run;
            r.Kit = new Kit(r.NextOfferWeapon ?? r.Kit.Weapon, r.NextOfferArmour ?? r.Kit.Armour, r.Kit.Shield, r.Kit.Bow);
            r.NextOfferWeapon = r.NextOfferArmour = null;
            _run.S.Loadout.ApplyKit(r.Kit);
        }

        /// <summary>F3 / R3 hold: the offered items' stat chains, weapon first, as the campaign shop reads them.</summary>
        private void Details()
        {
            var u = new Utterance(Channel.Coins);
            var text = new List<string>();
            RunState r = _run.Run;
            ItemStats w = _run.S.Loadout.Find(r.NextOfferWeapon), ar = _run.S.Loadout.Find(r.NextOfferArmour);
            if (w || ar) text.Add("On offer: " + Names(w, ar) + ". Right arrow takes it, left keeps yours.");
            foreach (string asset in new[] { _run.Run.NextOfferWeapon, _run.Run.NextOfferArmour })
            {
                ItemStats item = _run.S.Loadout.Find(asset);
                if (!item) continue;
                text.Add(Lines.StatsOf(item));
                u.StatSounds(item);
            }
            string worn = Condition();   // what you would give up, and how worn it is
            if (worn != null) text.Add(worn);
            _run.S.Announcer.Interject(u.Text(string.Join(" ", text.ToArray())));
        }

        public void Tick(float dt, bool fresh)
        {
            // Ready without choosing means keep: leaving the camp closes the offer untouched. Enter counts after
            // RunController.CampSettleSeconds, not after the speech: with NVDA the press itself cuts the line. F4 always counts.
            // An offer heard to its end: one Enter keeps your gear and starts the wave (playtest: "you double press enter").
            // Only an Enter that would cut an offer still being said reminds of it first (an earlier playtest: gear skipped unheard).
            if (!fresh && (_run.ReadyTapped() || ConfirmedPastOffer()))
            {
                // A break, a Chaos event or the creaking warning is said once only: Enter and F4 answer "not yet" until it is heard,
                // so no fight starts with a weapon never named (the break camp has no offer to hold the first Enter).
                Announcer a = _run.S.Announcer;
                if (a.Pending(_gearLine) || a.Pending(_warning) || a.Pending(_chaosLine))
                {
                    _run.NotYet();
                    return;
                }
                _run.Fire(RunTrigger.Ready);
                return;
            }
            if (_counting) Breather(dt);
        }

        private bool ConfirmedPastOffer()
        {
            if (!_run.Confirmed()) return false;
            // A wear break still being said (a Chaos Blessing can share its camp): no reminder, whose SayNow would cut it;
            // Tick answers "not yet" and the reminder waits for the next Enter.
            if (_choice == null || !_choice.IsOpen || _choice.Heard || _enterWarned || _run.S.Announcer.Pending(_gearLine)) return true;
            _enterWarned = true;
            _choice.DropOwnLines();   // the reminder says the keys; the sides still queued would say them twice
            SayNowKeeping(new Utterance(Channel.Narrator).Clip(Cue.MenuEnd)
                .Text(_reminder));
            return false;
        }

        // Opt-in (DESIGN §14): "ten seconds" at 10 s, a click on each of the last 3 s, then Ready. The first tick
        // always counts as entering its second, so a countdown that starts at 10 (or 3) still announces it.
        private void Breather(float dt)
        {
            _breather -= dt;
            int whole = Mathf.CeilToInt(_breather);
            if (whole != _whole)
            {
                _whole = whole;
                if (whole == 10) _run.S.Announcer.Say(Lines.Narrator().Line(Cue.BreatherTenSeconds));
                else if (whole >= 1 && whole <= 3) _run.S.Announcer.Earcon(Cue.MenuMove, Channel.Narrator);
            }
            if (_breather > 0f) return;
            _counting = false;
            _run.Fire(RunTrigger.Ready);
        }
    }
}
