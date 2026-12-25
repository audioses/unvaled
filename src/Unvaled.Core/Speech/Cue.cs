namespace Unvaled.Core
{
    /// <summary>
    /// Every sound the mod posts, by meaning. Clips.Default maps each to its DESIGN-doc Wwise event, and the
    /// Audio.ClipOverrides config can remap any of them without a rebuild. Numbers come from NumberSpeech instead.
    /// </summary>
    public enum Cue
    {
        // Menus (DESIGN §4.1, §13)
        MenuMove, MenuEnd, MenuAccept,
        GauntletTitle, MenuStart, MenuPersonalBest, MenuBack,

        // Setup chain (§4.2)
        DifficultyPrompt, DifficultyCasual, DifficultyNormal, DifficultyHard,
        DifficultyCasualConfirm, DifficultyNormalConfirm, DifficultyHardConfirm,
        WeaponPrompt, LightBlade, LightBladeSelected, Hammer, HammerSelected,
        ShieldPrompt, LightShield, LightShieldSelected, HeavyShield, HeavyShieldSelected,
        ArmourPrompt, Leather, LeatherSelected, Plate, PlateSelected,
        ReadyPrompt,

        // Progress earcons (§2)
        RoundEarcon, WaveEarcon,

        // Coins and purse (§4.4, §4.6, §8)
        CoinExchangeMedium, CoinExchangeLarge,
        CoinClink1, CoinClink2, CoinClink3, CoinClink4, CoinClink5,
        CopperYouHave,

        // Offer stings (§4.4, §8.3)
        StingBladeLight, StingBladeHeavy, StingBlunt,
        StingLeather, StingChain, StingPlate,
        StingShieldWood, StingShieldMetal,

        // Shepherd: family callouts and champion hints (§6)
        FamilyWarriors, FamilyWolves, FamilySoldiers, FamilyRaiders,
        FamilyBear, FamilyNetherWolves, FamilyNetherBear, FamilyGuardian, FamilyUndead, HintHeavy,
        HintAttack, HintCombos, HintShield, HintAvoidArrows, CoachSideSwipe,

        // Omens (§5.3)
        OmenSurrounded, OmenVolley, OmenBraggarts, OmenIron, OmenKindled,

        // Crowd and stingers (§4.6–4.9, §11)
        CrowdBed, CrowdCheer, CrowdJeer, PerfectCheer, CrowdCheerFinal,
        FinalStinger, BossDefeat,

        // Music (§11)
        MusicCamp, MusicWave, MusicWave3, MusicChampion, MusicChampionEnd, MusicNewTier,
        MusicCalm, MusicCalmDrums, MusicDrums, MusicDark, MusicDrumsFinal, MusicBoss,

        // Spoils (§4.8)
        SpoilsFlame, SpoilsFireWall, SpoilsLoot,

        // Magic training (NEXT-MILESTONE §3)
        MagicPrompt, NeedMana, ManaFull,

        // Bow volley openings (NEXT-MILESTONE §2)
        BowPrompt, BowSting, VolleyCall,
        ArrowMissLeft, ArrowMissRight, ArrowMissClose, ArrowMissWide,

        // The Hunt bonus round (NEXT-MILESTONE §5)
        HuntPrompt, HuntIntro, HuntEnd,

        // Quartermaster (§8.3)
        ShopEnter, ShopConfirm, ShopItemGained, ShopNotEnough, ShopLeave, ShopRestoreHealth,

        // Death summary (§4.9, §9.1)
        TipPatterns, TipAvoid, TipMoveQuick, TipShield, TipCareful,
        Replay, Again, Quit,

        // Breather countdown (§14)
        BreatherTenSeconds,

        // Breaking gear (MILESTONE-3 §2.1): the snap at camp entry
        GearSnap,

        // Bosses (MILESTONE-3 §1.2): a boss's own hint in the briefing's champion slot; the Swamp Thing's family callout
        HintNetherBear, HintGuardian, HintSwampThing, FamilyCreatures,

        // Chaos events (MILESTONE-3 §3.4): the Surprise volley's bow draw and the Blessing's relic
        BowDraw, Blessing,

        // MILESTONE-4 Slice 1: the Undead Uncle's hint, and the Rising dead event's ground spawn
        HintUndead, RisingDead,

        // MILESTONE-4 Slice 2: the enemy bow's draw and the fire cast (Arrow storm, Fireball barrage, the fire caster), and
        // the Shepherd's block-arrows hint at an arrow storm's first volley
        ArrowDraw, FireCast, HintBlockArrows,

        // MILESTONE-4 Slice 3: the shade's callout and the Shepherd's shade hint
        FamilyShade, HintShade,

        // MILESTONE-4 Slice 4: The Pursuit's offer (a nether wolf's howl)
        PursuitPrompt,

        // MILESTONE-4 Slice 5: the River raid's offer and the Chaos River ambush (a boat hitting the ferry), and the pirates' callout
        RaidPrompt, FamilyBandits,

        // MILESTONE-4 Slice 6: the Baker's own taunt (the Bakery's offer, his boss callout), his boss hint, and the Shepherd's
        // two recorded Bakery hints
        FamilyBaker, HintBaker, HintFin, HintAvoidFire,

        // MILESTONE-4 Slice 7: the Shaman duel's offer (the shaman's relic) and the Shepherd's shaman hint; the Sleeping camp's
        // offer (a raider's camp idle)
        ShamanPrompt, HintShaman, CampPrompt,
    }
}
