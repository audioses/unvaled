using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>MILESTONE-4 §2, §3 and §4 item 2: the Arrow storm, the Fireball barrage and the fire caster.</summary>
public class BarrageTests
{
    private static readonly HashSet<string> Captured = Bestiary.All.Select(f => f.Id).ToHashSet();

    private static ChaosCamp Camp(RunAddress at) => new() { At = at, Start = At(1, 1, 1), HpPercent = 100 };

    [Fact]
    public void BothEventsAreFightEventsGatedByWhatWasCaptured()
    {
        var r = new RunState();
        foreach (ChaosEvent e in new[] { ChaosEvent.ArrowStorm, ChaosEvent.FireballBarrage })
            Assert.Equal(ChaosKind.Fight, ChaosDirector.KindOf(e));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.ArrowStorm, r, Camp(At(2, 1, 2))));   // no bow template, or a boss next
        Assert.Equal(8, ChaosDirector.Weight(ChaosEvent.ArrowStorm, r, Camp(At(2, 1, 2)) with { Arrows = true }));
        Assert.Equal(8, ChaosDirector.Weight(ChaosEvent.ArrowStorm, r, Camp(At(1, 2, 4)) with { Arrows = true }));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.ArrowStorm, r, Camp(At(1, 1, 2)) with { Arrows = true }));   // T1 R1
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.FireballBarrage, r, Camp(At(3, 1, 2))));   // no fire caster
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.FireballBarrage, r, Camp(At(1, 3, 2)) with { Fire = true }));   // casters from T2
        Assert.Equal(6, ChaosDirector.Weight(ChaosEvent.FireballBarrage, r, Camp(At(2, 1, 4)) with { Fire = true }));
        r.ChaosLast = new List<ChaosEvent> { ChaosEvent.ArrowStorm };
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.ArrowStorm, r, Camp(At(2, 1, 3)) with { Arrows = true }));   // never twice in a row
    }

    [Fact]
    public void CampLinesAndSoundsArePersistentShortFacts()
    {
        Assert.Equal("Next wave: arrow storm.", Phrases.Chaos(ChaosEvent.ArrowStorm));
        Assert.Equal("Next wave: fireballs from both sides.", Phrases.Chaos(ChaosEvent.FireballBarrage));
        Assert.Equal("SFX_combat_draw_bow", Clips.Default[ChaosDirector.Sound(ChaosEvent.ArrowStorm)]);
        Assert.Equal("SFX_combat_firespell_cast", Clips.Default[ChaosDirector.Sound(ChaosEvent.FireballBarrage)]);
        Assert.Equal("VO_hint_player_block_arrows", Clips.Default[Cue.HintBlockArrows]);
        foreach (Cue c in new[] { Cue.ArrowDraw, Cue.FireCast, Cue.HintBlockArrows })
            Assert.Contains(Clips.Default[c], PersistentEvents);
        Assert.DoesNotContain("SFX_action_fin_firespell_cast", PersistentEvents);   // Fin's cast: scene 78's bank only
        Assert.Null(Phrases.Of(Cue.HintBlockArrows));   // the clip alone: no mod speech in a fight
    }

    [Fact]
    public void TheCampsBarrageReachesThePlanOnce()
    {
        var chaos = new ChaosWave { On = true, Barrage = BarrageKind.Fire };
        WavePlan p = WaveRecipe.Plan(Arenas.Yard, At(2, 2, 3), AllRoles, AllTraits, null, true, new Rng(5), false, Captured, null, chaos);
        Assert.Equal(BarrageKind.Fire, p.Barrage);
        Assert.Equal(BarrageKind.None, WaveRecipe.Plan(Arenas.Yard, At(2, 2, 3), AllRoles, AllTraits, null, true, new Rng(5)).Barrage);
    }

    [Fact]
    public void VolleysAreThreeToFiveShotsFromOneBearingOrBothFlanks()
    {
        var rng = new Rng(11);
        bool sawThree = false, sawFive = false;
        for (int i = 0; i < 200; i++)
        {
            float[] arrows = Barrage.Volley(BarrageKind.Arrows, rng);
            Assert.InRange(arrows.Length, Barrage.MinShots, Barrage.MaxShots);
            Assert.Single(arrows.Distinct());
            Assert.InRange(Math.Abs(arrows[0]), 0f, 90f);   // the front half: a short turn to block
            sawThree |= arrows.Length == 3;
            sawFive |= arrows.Length == 5;

            float[] fire = Barrage.Volley(BarrageKind.Fire, rng);
            Assert.InRange(fire.Length, Barrage.MinShots, Barrage.MaxShots);
            for (int s = 0; s < fire.Length; s++)
            {
                Assert.Equal(Barrage.FlankDeg, Math.Abs(fire[s]));
                if (s > 0) Assert.Equal(-fire[s - 1], fire[s]);   // alternating flanks
            }
        }
        Assert.True(sawThree && sawFive);
    }

    [Fact]
    public void EveryShotGivesTheWarningAndTheGapBetweenShotsFromOneSide()
    {
        // Weapon_Bow 10 m/s, the fireballs 6 m/s (sharedassets21, 78, 88).
        Assert.True(Barrage.Fair(10f));
        Assert.True(Barrage.Fair(6f));
        Assert.False(Barrage.Fair(0f));
        Assert.True(Barrage.WindUp + Fairness.Flight(Barrage.Distance, 10f) >= Fairness.ProjectileWarning);
        float landed = 3f + Fairness.Flight(Barrage.Distance, 10f);
        Assert.True(Fairness.NextProjectileAt(PressureLevel.Learning, 3f, Barrage.Distance, 10f) - landed >= 1f);
        Assert.True(Fairness.NextProjectileAt(PressureLevel.Pressure, 3f, Barrage.Distance, 10f) - landed >= 0.5f);
        var rng = new Rng(5);
        float[] arrows = Barrage.Volley(BarrageKind.Arrows, rng), fire = Barrage.Volley(BarrageKind.Fire, rng);
        foreach (PressureLevel level in new[] { PressureLevel.Learning, PressureLevel.Pressure })
        {
            // An arrow storm comes from one bearing: the next arrow never leaves while one is in the air.
            var inAir = new[] { new Threat(arrows[0], 0, 5f) };
            Assert.False(Fairness.MayWindUp(level, 4f, new Threat(arrows[1]), inAir));
        }
        // A fire volley alternates flanks 100 degrees apart: at Pressure the other flank may cast with one in the air.
        var fireball = new[] { new Threat(fire[0], 0, 5f) };
        Assert.False(Fairness.MayWindUp(PressureLevel.Learning, 4f, new Threat(fire[1]), fireball));
        Assert.True(Fairness.MayWindUp(PressureLevel.Pressure, 4f, new Threat(fire[1]), fireball));
    }

    [Fact]
    public void TheFireCasterIsTheShamansEmitterAndARangedGuestNeverAPack()
    {
        FamilyDef f = Bestiary.ById(Bestiary.FireFamily)!;
        Assert.Same(f, Bestiary.ByKey("FireAttack|Weapon_Sword_Worn|Armour_Cloth"));
        Assert.Null(Bestiary.ByKey("FireAttack|Weapon_Undead|Armour_Cloth"));
        Assert.True(f.Guest && f.Ranged && !f.Champion);
        Assert.Contains(Clips.Default[f.Callout], PersistentEvents);
        Assert.Equal("fire caster", Phrases.EnemyName("FireAttack|Weapon_Sword_Worn|Armour_Cloth", EnemyRole.Ranged));
        Assert.True(Bestiary.CasterCasts > 0);
        foreach (ArenaDef a in Arenas.All)
            Assert.DoesNotContain(ChaosDirector.Packs(a, Captured, 5), x => x.Ranged);
    }

    [Fact]
    public void ACasterGuestIsRangedFromTierTwoAndNeverPastTwoRanged()
    {
        bool seen = false;
        foreach (ArenaDef a in Arenas.All)
        foreach (int t in new[] { 1, 2, 3, 5 })
        for (int round = 1; round <= 5; round++)
        foreach (int w in new[] { 2, 3 })
        for (ulong seed = 1; seed <= 12; seed++)
        {
            WavePlan p = WaveRecipe.Plan(a, At(t, round, w), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured);
            var all = p.Opening.Concat(p.Queue).ToList();
            var casters = all.Where(o => o.Family == Bestiary.FireFamily).ToList();
            Assert.True(all.Count(o => o.Role == EnemyRole.Ranged) <= WaveRecipe.MaxRanged, $"{a.Id} T{t} R{round} W{w} seed {seed}");
            if (casters.Count == 0) continue;
            seen = true;
            Assert.True(t >= Bestiary.GuestMinTier || round > 1);
            Assert.Contains(Bestiary.FireFamily, a.Guests);
            Assert.Single(casters);
            Assert.Equal(EnemyRole.Ranged, casters[0].Role);
            Assert.DoesNotContain(casters[0], p.Opening);   // walks in last, from its side
            Assert.Contains(p.GuestSide, new[] { -1, 1 });
        }
        Assert.True(seen);
    }

    [Fact]
    public void ACasterStandsFortyToSixtyDegreesOffCentreOnItsSide()
    {
        var rng = new Rng(4);
        for (int i = 0; i < 50; i++)
        {
            float right = SpawnRing.Flank(new[] { 0f }, rng, 1), left = SpawnRing.Flank(null!, rng, -1);
            Assert.InRange(right, 40f, 60f);
            Assert.InRange(left, -60f, -40f);
            Assert.InRange(Math.Abs(SpawnRing.Flank(new[] { 50f, -50f }, rng, 0)), 40f, 60f);
        }
        Assert.Equal(-60f, SpawnRing.Flank(new[] { -20f }, rng, -1));   // the one clear of an approach at -20
    }
}
