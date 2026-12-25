using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>ARCHITECTURE §14.2: content that would be silent, unsafe or unfair fails the build.</summary>
public class ContentLinterTests
{
    // Scenes vetted for v1 (DESIGN §6), with their build indices.
    private static readonly Dictionary<string, int> AllowedScenes = new()
    {
        ["Player_Equipment_DEMO"] = 102, ["CH02_06a_combat_wolves"] = 23, ["CH06_03_combat_stores"] = 86,
        ["CH03_10_combat_clansman"] = 49, ["CH07_04_prize"] = 92, ["Open_Combat_DEMO"] = 105, ["CH03_08b_combat_bandits"] = 46,
    };

    // Never an arena: 39 iron cart, 72 Greely hub, 80 flee-armour road, 89 sneak, 90 scripted no-damage battle.
    private static readonly string[] DeniedScenes =
        { "CH03_04d_quest_iron_cart", "CH05_02_hub_greely", "CH05_05a_path_road", "CH06_06_sneak", "CH07_01_combat_battle" };

    // Every melee weapon, armour and shield with an ItemDescription (player.md §2); the character menu crashes on the rest.
    private static readonly HashSet<string> DescribedItems = new()
    {
        "Weapon_Sword_Tier_1_PLAYER", "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_3_heavy_PLAYER", "Weapon_Sword_Tier_4_PLAYER",
        "Weapon_Sword_Tier_4_light_PLAYER", "Weapon_Sword_Tier_5_PLAYER", "Weapon_Sword_Tier_6_PLAYER", "Weapon_Sword_Tier_6_light_PLAYER",
        "Weapon_Axe_Tier_3_PLAYER", "Weapon_Axe_Tier_5_PLAYER", "Weapon_Axe_Tier_6_PLAYER", "Weapon_Hammer_Tier_3_PLAYER", "Weapon_Hammer_Tier_6_PLAYER",
        "Armour_Light_Tier_0_PLAYER", "Armour_Light_Tier_1_PLAYER", "Armour_Light_Tier_5_PLAYER", "Armour_Heavy_Tier_2_PLAYER",
        "Armour_Heavy_Tier_3_PLAYER", "Armour_Heavy_Tier_4_PLAYER", "Armour_Heavy_Tier_5_PLAYER",
        "Shield_Wood_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER", "Shield_Wood_Tier_3_PLAYER", "Shield_Metal_Tier_4_PLAYER", "Shield_Wood_Tier_5_PLAYER",
    };

    private static void AssertHasClip(Cue cue, string owner) =>
        Assert.True(Clips.Default.ContainsKey(cue), $"{owner}: cue {cue} has no default clip");

    [Fact]
    public void EveryCueHasADefaultClip()
    {
        foreach (Cue c in Enum.GetValues<Cue>()) AssertHasClip(c, "Cue enum");
        Assert.Equal(Enum.GetValues<Cue>().Length, Clips.Default.Count);
    }

    [Fact]
    public void EveryKnownClipIsInAPersistentBank()
    {
        Assert.True(PersistentEvents.Count > 1000, "persistent-events.txt looks truncated");
        var missing = Clips.Known.Where(e => !PersistentEvents.Contains(e)).OrderBy(e => e).ToList();
        Assert.True(missing.Count == 0, "Not in a persistent bank: " + string.Join(", ", missing));
    }

    // NEXT-MILESTONE §3.1: the player's own cast shouts (PlayerVoiceSet) would sound like a real cast.
    [Fact]
    public void NoClipIsThePlayersCastShout()
    {
        var shouts = Clips.Known.Where(e => e.StartsWith("VO_prompt_player_cast_") && e != "VO_prompt_player_cast_need_mana").ToList();
        Assert.True(shouts.Count == 0, "Cast shouts: " + string.Join(", ", shouts));
    }

    [Fact]
    public void EveryOmenHasACueAndFairTuning()
    {
        Assert.Equal(Omens.All.Length, Omens.All.Select(o => o.Id).Distinct().Count());
        foreach (var o in Omens.All)
        {
            AssertHasClip(o.Announce, "omen " + o.Id);
            if (o.Apply != null)
            {
                AssertFair(o.Apply, "omen " + o.Id);
                // A taunt knob is only fair where the taunt can be heard (DESIGN §5.3, Braggarts).
                var tuned = Authored();
                o.Apply(tuned);
                if (tuned.TauntChance != Authored().TauntChance || tuned.MaxTaunts != Authored().MaxTaunts)
                    Assert.True((o.Requires & Capability.TauntVoice) != 0, $"omen {o.Id} changes taunts without requiring a taunt voice");
            }
            Assert.True(o.SpreadDeg == 0 || Math.Abs(o.SpreadDeg) < SpawnRing.MaxAbsBearingDeg);
        }
    }

    [Fact]
    public void EveryTraitHasASignatureItCanPlayAndFairTuning()
    {
        Assert.Equal(Traits.All.Length, Traits.All.Select(t => t.Id).Distinct().Count());
        foreach (var t in Traits.All)
        {
            Assert.NotNull(t.Apply);
            Assert.True(t.HpMul >= 1f, t.Id);
            Assert.NotEmpty(t.Signature);
            Assert.All(t.Signature, s => Assert.True((t.Requires & s) == s, $"trait {t.Id}: signature sound {s} is not required"));
            AssertFair(t.Apply, "trait " + t.Id);
        }
    }

    [Fact]
    public void TraitsNeverAddSideSwipes()
    {
        // Side swipes stay where the game authored them (DESIGN §5.2).
        Assert.All(Traits.All, t => Assert.Equal(Capability.None, t.Requires & Capability.SideSwipeSounds));
    }

    [Theory]
    [InlineData("SFX_effort_netherbear_preattack_quick", false)]   // Armour_Bear: a teleport would sound like a wind-up
    [InlineData("SFX_move_netherwolf_change_position", true)]
    [InlineData("SFX_move_turn_leather_LOUD", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void PhantomNeedsAMoveSoundNotAnAttack(string? sound, bool safe) => Assert.Equal(safe, Traits.PhantomSafe(sound!));

    [Fact]
    public void EveryArenaIsVettedVoicedAndConsistent()
    {
        Assert.Equal(Arenas.All.Length, Arenas.All.Select(a => a.Id).Distinct().Count());
        Assert.Equal(Arenas.All.Length, Arenas.All.Select(a => a.Scene).Distinct().Count());
        foreach (var a in Arenas.All)
        {
            Assert.True(AllowedScenes.ContainsKey(a.Scene), $"arena {a.Id}: {a.Scene} is not a vetted scene");
            Assert.DoesNotContain(a.Scene, DeniedScenes);
            Assert.DoesNotContain("_hub_", a.Scene);
            Assert.DoesNotContain("tutorial", a.Scene, StringComparison.OrdinalIgnoreCase);
            AssertHasClip(a.FamilyCallout, "arena " + a.Id);
            AssertHasClip(a.ChampionHint, "arena " + a.Id);
            Assert.NotEmpty(a.Roles);
            Assert.NotNull(a.RoleFor(a.ChampionKey));
            Assert.True(a.ChampionHpMul >= 1f);
            Assert.InRange(a.ChampionHitResist, 0, Fairness.MaxHitResist);
            Assert.True(a.ChampionTrait == null || Traits.ById(a.ChampionTrait) != null, $"arena {a.Id}: unknown champion trait");
            Assert.All(a.OmenDeny, id => Assert.NotNull(Omens.ById(id)));
            Assert.Equal(a.HasRanged, a.Id is "yard" or "ridge" or "bandits");
            Assert.True(a.ChampionFamily == null || Bestiary.ById(a.ChampionFamily) is { Guest: false, Champion: false }, $"arena {a.Id}: champion family");
        }
        Assert.Equal(new[] { "Player_Equipment_DEMO", "CH07_04_prize" }, new[] { Arenas.All[0].Scene, Arenas.All[^1].Scene });
    }

    [Fact]
    public void RoleRulesListSpecificPrefixesFirst()
    {
        foreach (var a in Arenas.All)
        for (int i = 0; i < a.Roles.Length; i++)
        for (int j = i + 1; j < a.Roles.Length; j++)
            Assert.False(a.Roles[j].KeyPrefix.StartsWith(a.Roles[i].KeyPrefix, StringComparison.Ordinal),
                $"arena {a.Id}: '{a.Roles[j].KeyPrefix}' is shadowed by the earlier '{a.Roles[i].KeyPrefix}'");
    }

    [Fact]
    public void EveryGearItemIsDescribedAndStung()
    {
        foreach (var g in Gear.All)
        {
            Assert.True(DescribedItems.Contains(g.Asset), $"{g.Asset} is not a described item");
            AssertHasClip(g.Sting, g.Asset);
            Assert.True(g.Cost > 0 && g.Cost % 5 == 0, $"{g.Asset}: cost {g.Cost}");
        }
        Assert.All(Gear.Weapons, g => Assert.Equal(GearSlot.Weapon, g.Slot));
        Assert.All(Gear.Armours, g => Assert.Equal(GearSlot.Armour, g.Slot));
        Assert.All(Gear.ShieldLadder, g => Assert.Equal(GearSlot.Shield, g.Slot));
        Assert.Equal(Gear.ShieldLadder.OrderBy(s => s.Cost), Gear.ShieldLadder);
    }

    [Fact]
    public void DifficultyListCoversEveryGameDifficultyCasualFirst()
    {
        Assert.Equal(new[] { RecordBook.Easy, RecordBook.Normal, RecordBook.Hard }, Menus.Difficulties.Select(o => o.Difficulty));
        foreach (var o in Menus.Difficulties)
        {
            AssertHasClip(o.Label, "difficulty " + o.Difficulty);
            AssertHasClip(o.Confirm, "difficulty " + o.Difficulty);
            Assert.Same(o, Menus.ForDifficulty(o.Difficulty));
        }
        Assert.Equal(RecordBook.Normal, Menus.ForDifficulty(42).Difficulty);
    }

    [Fact]
    public void EverySetupMenuEntryHasCuesAndAStockItem()
    {
        Assert.Equal(4, Gear.Setup.Count(o => o.Slot == GearSlot.Weapon && !o.RushOnly));   // a list: one starter of each kind
        Assert.Equal(5, Gear.Setup.Count(o => o.Slot == GearSlot.Weapon));                   // Deviation 136: a Rush adds the short sword
        // Every branch starts on its starter's weapon and climbs stock weapons, each dearer than the last.
        foreach (var o in Gear.Setup.Where(o => o.Slot == GearSlot.Weapon))
        {
            Assert.Equal(o.Asset, o.Branch[0]);
            var costs = o.Branch.Select(a => Gear.Find(a)!.Cost).ToList();
            Assert.Equal(costs.OrderBy(c => c).Distinct(), costs);
        }
        Assert.Equal(2, Gear.Setup.Count(o => o.Slot == GearSlot.Shield));   // binary, spatial choice
        Assert.Equal(2, Gear.Setup.Count(o => o.Slot == GearSlot.Armour));
        foreach (var o in Gear.Setup)
        {
            AssertHasClip(o.Label, "setup " + o.Asset);
            AssertHasClip(o.Selected, "setup " + o.Asset);
            var item = Gear.Find(o.Asset);
            Assert.NotNull(item);
            Assert.Equal(o.Slot, item!.Slot);
        }
    }

    [Fact]
    public void EveryPriceIsSpeakableCoin()
    {
        foreach (int t in Enumerable.Range(1, 50)) Assert.True(NumberSpeech.CoinSpeakable(Prices.Heal(t)));
        Assert.True(NumberSpeech.CoinSpeakable(Prices.SecondWind));
        Assert.All(Gear.ShieldLadder, s => Assert.True(NumberSpeech.CoinSpeakable(s.Cost)));
        Assert.All(Gear.BowLadder, b => Assert.True(NumberSpeech.CoinSpeakable(b.Cost)));
        foreach (int t in Enumerable.Range(1, 50))
        foreach (bool roulette in new[] { false, true })
        {
            Assert.Equal(0, Rewards.RoundClear(t, roulette) % 5);
            Assert.Equal(0, Rewards.WaveClear(4, true, t, roulette) % 5);
            Assert.Equal(0, Rewards.Kill(KillKind.Elite, 3, t, roulette) % 5);
        }
    }

    private static void AssertFair(Action<EnemyTuning> apply, string owner)
    {
        var authored = Authored();
        var requested = authored.Clone();
        apply(requested);
        // At Pressure, the loosest level: Learning clamps Crazed's cooldown further by design (Deviation 116).
        var clamped = Fairness.Clamp(authored, requested, PressureLevel.Pressure);
        foreach (var f in typeof(EnemyTuning).GetFields())
            Assert.True(Equals(f.GetValue(requested), f.GetValue(clamped)),
                $"{owner}: {f.Name} = {f.GetValue(requested)} is outside Fairness (clamped to {f.GetValue(clamped)})");
    }
}
