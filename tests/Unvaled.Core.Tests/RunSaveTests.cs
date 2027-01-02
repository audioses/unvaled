using System.Collections;
using System.Reflection;
using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

/// <summary>A run saved at a camp or shop comes back whole, or not at all.</summary>
public class RunSaveTests
{
    private static RunSave Sample()
    {
        string[] rotation = { Arenas.Training.Scene, Arenas.Wolves.Scene, Arenas.Pit.Scene };
        var s = new RunSave
        {
            Dice = ulong.MaxValue, HitPoints = 37, WaveEndHpPercent = 61, Shop = true, Start = RunRules.Start(1, 1, 3), LastOmen = "fog", Pressure = PressureMode.Off, SetPieces = false,
            StartKit = new Kit("Weapon_Hammer_Tier_3_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER"),
            Run = new RunState
            {
                Id = 638000000000000000, Seed = 7, Difficulty = RecordBook.Hard, EasiestDifficulty = RecordBook.Easy,
                At = new RunAddress(2, 3, 4, 3, RunRules.WavesPerRound), Rotation = rotation, Wallet = new Wallet(150, 2400), Streak = new Streak(5),
                Kit = new Kit("Weapon_Axe_Tier_5_PLAYER", "Armour_Heavy_Tier_4_PLAYER", "Shield_Metal_Tier_4_PLAYER", "Weapon_Bow_Tier_2_PLAYER"),
                FireSword = 2, FireWall = 1, HitMana = 3, BlockMana = 1, Magic = MagicTrack.Both, MagicTag = "both3+chaos", Volleys = true,
                SecondWind = true, HpCarry = 9, WaveDamaged = true, LastBlockTime = 12f, NextOfferWeapon = "w", NextOfferArmour = "a",
                WeaponWaves = 6, ArmourWaves = 11, BrokeWeapon = "bw", BrokeArmour = "ba", BossesUsed = new List<string> { "guardian", "baker" },
                Chaos = true, Rush = true, WeaponBranch = "battle axe", ChaosLast = new List<ChaosEvent> { ChaosEvent.Blessing, ChaosEvent.BeastPack },
                ChaosGearAt = -3, ChaosPack = "wolves", ChaosVolley = true, ChaosBoss = true, ChaosRise = true, ChaosBoard = true,
                ChaosBarrage = BarrageKind.Fire, SetPiecesOffered = new List<SetPiece> { SetPiece.Bakery, SetPiece.Hunt },
            },
        };
        return s;
    }

    [Fact]
    public void EveryFieldOfTheRunComesBack()
    {
        RunSave s = Sample();
        RunSave back = RunSave.Parse(s.ToText().Replace("\n", "\r\n"))!;
        Assert.Equal(s.ToText(), back.ToText());
        foreach (FieldInfo f in typeof(RunSave).GetFields().Where(f => f.Name != nameof(RunSave.Run))) Assert.Equal(f.GetValue(s), f.GetValue(back));
        var blank = new RunState();
        foreach (FieldInfo f in typeof(RunState).GetFields())
        {
            if (f.Name == nameof(RunState.LastBlockTime)) continue;   // the old session's clock
            object? was = f.GetValue(s.Run), now = f.GetValue(back.Run);
            // A field added later and forgotten in RunSave fails here: in the sample, or in the copy.
            if (was is Wallet w) Assert.Equal((w.Purse, w.Earned), (back.Run.Wallet.Purse, back.Run.Wallet.Earned));
            else if (was is Streak k) Assert.Equal(k.Kills, back.Run.Streak.Kills);
            else
            {
                Assert.False(Equals(was, f.GetValue(blank)) || was is ICollection { Count: 0 }, f.Name + " is not set in the sample");
                Assert.Equal(was, now);
            }
        }
        Assert.Equal(s.Run.Kit, back.Run.Kit);
    }

    [Fact]
    public void AFreshRunComesBackWithItsNullsAndEmptyLists()
    {
        RunSave s = Sample();
        s.LastOmen = null;
        s.Run.NextOfferWeapon = s.Run.BrokeArmour = s.Run.ChaosPack = s.Run.WeaponBranch = null;
        s.Run.MagicTag = "";
        s.Run.BossesUsed.Clear();
        s.Run.ChaosLast.Clear();
        RunSave back = RunSave.Parse(s.ToText())!;
        Assert.Null(back.LastOmen);
        Assert.Null(back.Run.NextOfferWeapon);
        Assert.Null(back.Run.ChaosPack);
        Assert.Equal("", back.Run.MagicTag);
        Assert.Empty(back.Run.BossesUsed);
        Assert.Empty(back.Run.ChaosLast);
    }

    [Fact]
    public void TheDiceGoOnWhereTheyWere()
    {
        var dice = new Rng(99);
        dice.Next(6);
        var again = new Rng(dice.State);
        for (int i = 0; i < 20; i++) Assert.Equal(dice.Next(1000), again.Next(1000));
    }

    [Fact]
    public void WhatCannotBeContinuedIsNoSave()
    {
        string text = Sample().ToText();
        Assert.NotNull(RunSave.Parse(text));
        Assert.NotNull(RunSave.Parse(text.Replace("\nend", "\nfromANewerVersion\t1\nend")));
        RunSave older = RunSave.Parse(text.Replace("setPieces\tFalse\n", "").Replace("chaosBoard\tTrue\n", ""))!;
        Assert.True(older.SetPieces);   // a value this version added: its default
        Assert.False(older.Run.ChaosBoard);
        for (int i = text.Length - 2; i > 0; i -= 7) Assert.Null(RunSave.Parse(text[..i]));   // cut short
        Assert.Null(RunSave.Parse(""));
        Assert.Null(RunSave.Parse("Unvaled records 1\n"));
        foreach (string line in text.Split('\n').Where(l => l.StartsWith("dice") || l.StartsWith("kit") || l.StartsWith("rotation") || l.StartsWith("at\t") || l.StartsWith("hitPoints")))
            Assert.Null(RunSave.Parse(text.Replace(line + "\n", "")));   // no run without these
        Assert.Null(RunSave.Parse(text.Replace(Arenas.Wolves.Scene, "CH99_gone")));
        Assert.Null(RunSave.Parse(text.Replace("at\t2,3,4,3,4", "at\t2,4,4,3,4")));
        Assert.Null(RunSave.Parse(text.Replace("purse\t150", "purse\t99999")));
        Assert.Null(RunSave.Parse(text.Replace("purse\t150", "purse\tx")));
        Assert.Null(RunSave.Parse(text.Replace("difficulty\t2", "difficulty\t9")));
    }

    [Fact]
    public void TheMenuSaysWhereTheRunIs()
    {
        RunSave s = Sample();
        Assert.Equal("Continue: chaos, hard, tier 2, round 3 of 3, wave 4 of 4, shop.", Phrases.Continue(s));
        s.Shop = s.Run.Chaos = false;
        Assert.Equal("Continue: hard, tier 2, round 3 of 3, wave 4 of 4.", Phrases.Continue(s));
    }
}
