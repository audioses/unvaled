using System;
using System.Collections.Generic;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// DESIGN §8.3: after the spoils, before travel. Every purchase is confirmed twice; the list is rebuilt after one
    /// because its entries change (the next shield, second wind held, stocked gear bought). MILESTONE-3 §2.3: one weapon
    /// and one armour a visit, at their own cost; what broke since the last shop comes back as a buy-back.
    /// </summary>
    internal sealed class Quartermaster
    {
        private readonly RunController _run;
        private string _weapon, _armour;
        private bool _backWeapon, _backArmour;

        public Quartermaster(RunController run) { _run = run; }

        public void Open()
        {
            RunState r = _run.Run;
            _weapon = _armour = null;
            _backWeapon = _backArmour = false;
            if (!_run.Roulette)   // Roulette forces a new set before every wave: gear bought here would not last
            {
                var stock = GearRoller.Stock(r.At, r.Kit, r.BrokeWeapon, r.BrokeArmour, _run.Rng);
                // Only what the game can load is stocked, so the log and the opening line match the list.
                _weapon = _run.S.Loadout.Find(stock.weapon) ? stock.weapon : null;
                _armour = _run.S.Loadout.Find(stock.armour) ? stock.armour : null;
                _backWeapon = _weapon != null && _weapon == r.BrokeWeapon;
                _backArmour = _armour != null && _armour == r.BrokeArmour;
            }
            Log.Info("shop", r.At + " purse=" + r.Wallet.Purse + " weapon=" + (_weapon ?? "none") + (_backWeapon ? " (buy-back)" : "")
                             + " armour=" + (_armour ?? "none") + (_backArmour ? " (buy-back)" : ""));
            r.BrokeWeapon = r.BrokeArmour = null;   // "since the last shop": one visit to buy it back
            Utterance open = Lines.Narrator().Clip(Cue.ShopEnter).Coin(r.Wallet.Purse, Cue.CopperYouHave).Text(Phrases.ShopOpen(r.Wallet.Purse));
            if (_backWeapon) open.Text(Phrases.SmithHas(Lines.NameOf(_run.S.Loadout.Find(_weapon))));
            if (_backArmour) open.Text(Phrases.SmithHas(Lines.NameOf(_run.S.Loadout.Find(_armour))));
            Show(0, open.Text(_run.FirstHint(RunPhase.Shop)));
        }

        private void Show(int index, Utterance title)
        {
            RunState r = _run.Run;
            var entries = new List<MenuEntry>();
            int heal = Prices.Heal(r.At.Tier);
            entries.Add(Buyable(Lines.Narrator().Clip(Cue.ShopRestoreHealth), Priced("Restore health", heal), heal, false, entries.Count,
                                () => PlayerAdapter.SetHitPoints(PlayerManager.Player.MaxHitPoints)));

            string next = GearRoller.NextShield(r.Kit.Shield);
            ItemStats shield = _run.S.Loadout.Find(next);
            if (shield)
            {
                GearItem g = Gear.Find(next);
                entries.Add(Buyable(Lines.Narrator().Clip(g.Sting).Item(shield), Priced(Lines.NameOf(shield), g.Cost), g.Cost, true, entries.Count, () =>
                {
                    r.Kit = new Kit(r.Kit.Weapon, r.Kit.Armour, next, r.Kit.Bow);
                    _run.S.Loadout.ApplyKit(r.Kit);
                }));
            }
            // Playtest: "a way to upgrade shield and bow". The next bow, as the shield's ladder; only with volleys, where it shoots.
            string bowNext = r.Volleys ? GearRoller.NextBow(r.Kit.Bow) : null;
            ItemStats bow = _run.S.Loadout.Find(bowNext);
            if (bow)
            {
                int cost = Array.Find(Gear.BowLadder, b => b.Asset == bowNext).Cost;
                entries.Add(Buyable(Lines.Narrator().Clip(Cue.BowSting).Item(bow), Priced(Lines.NameOf(bow), cost), cost, true, entries.Count, () =>
                {
                    r.Kit = new Kit(r.Kit.Weapon, r.Kit.Armour, r.Kit.Shield, bowNext);
                    _run.S.Loadout.ApplyKit(r.Kit);
                }));
            }
            foreach (GearSlot slot in new[] { GearSlot.Weapon, GearSlot.Armour })
            {
                bool weapon = slot == GearSlot.Weapon;
                string asset = weapon ? _weapon : _armour;
                ItemStats item = _run.S.Loadout.Find(asset);
                if (!item || asset == (weapon ? r.Kit.Weapon : r.Kit.Armour)) continue;   // not loaded, or bought
                GearItem g = Gear.Find(asset);
                string name = Lines.NameOf(item);
                bool back = weapon ? _backWeapon : _backArmour;
                int cost = Prices.Gear(g.Cost, back);
                entries.Add(Buyable(Lines.Narrator().Clip(g.Sting).Item(item),
                                    back ? Phrases.BuyBack(name, cost) : Priced(name, cost),
                                    cost, true, entries.Count, () =>
                {
                    // At once, as the shield does: the shop runs in Cinema. A new item restarts its wear (RunState.Kit).
                    r.Kit = weapon ? new Kit(asset, r.Kit.Armour, r.Kit.Shield, r.Kit.Bow) : new Kit(r.Kit.Weapon, asset, r.Kit.Shield, r.Kit.Bow);
                    _run.S.Loadout.ApplyKit(r.Kit);
                }, () => Details(item, slot)));
            }
            if (!r.SecondWind)   // hold at most one
                entries.Add(Buyable(Lines.Narrator().Clip(Cue.Replay), Priced("Second wind: survive one deadly blow", Prices.SecondWind), Prices.SecondWind,
                                    false, entries.Count, () => r.SecondWind = true));

            entries.Add(new MenuEntry { Label = Lines.Narrator().Clip(Cue.MenuBack).Text("Leave the shop."), OnConfirm = Leave });
            AudioMenu.List(title, entries, Leave, index);
        }

        private MenuEntry Buyable(Utterance label, string text, int price, bool item, int index, Action apply, Action details = null) => new MenuEntry
        {
            Label = label.Coin(price).Text(text),
            ConfirmTwice = true,
            OnConfirm = () => Buy(price, item, index, apply),
            OnDetails = details,
        };

        private static string Priced(string name, int price) => name + ", " + Phrases.Copper(price) + ".";

        // F3 on stocked gear: its stat chain, as a camp offer reads it, then how worn the item it would replace is.
        private void Details(ItemStats item, GearSlot slot)
        {
            RunState r = _run.Run;
            ItemStats held = _run.S.Loadout.Find(slot == GearSlot.Weapon ? r.Kit.Weapon : r.Kit.Armour);
            _run.S.Announcer.Interject(new Utterance(Channel.Coins).StatSounds(item)
                .Text(Lines.StatsOf(item) + " " + Phrases.Condition(Lines.NameOf(held), Wear.ConditionOf(r, slot))));
        }

        private void Buy(int price, bool item, int index, Action apply)
        {
            if (!_run.Run.Wallet.TrySpend(price))
            {
                _run.S.Announcer.SayNow(Lines.Narrator().Clip(Cue.ShopNotEnough).Text(Phrases.CantAfford(_run.Run.Wallet.Purse)));
                return;
            }
            apply();
            _run.SyncCoin();
            Utterance done = Lines.Narrator().Clip(Cue.CoinExchangeMedium);
            if (item) done.Clip(Cue.ShopItemGained);
            Show(index, done.Text(Phrases.Bought(_run.Run.Wallet.Purse)));
        }

        private void Leave()
        {
            _run.S.Announcer.SayNow(Lines.Narrator().Clip(Cue.ShopLeave).Text(Phrases.ShopLeave()));
            _run.LeaveShop();
        }
    }
}
