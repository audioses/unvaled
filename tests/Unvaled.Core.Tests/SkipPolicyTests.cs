using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class SkipPolicyTests
{
    private const SkipAction P = SkipAction.PassThrough, H = SkipAction.Halt, G = SkipAction.Gate;

    // All 74 BaseEventLogic subclasses in the decompile (direct and indirect, e.g. EventStoryFlagAudioSequencer):
    // flow.md §3 plus the two flaming-sword events it does not list.
    private const int DecompiledEventClasses = 74;

    public static IEnumerable<object[]> Pinned() => new (string, SkipAction)[]
    {
        ("EventDelay", SkipAction.Collapse),
        ("EventAudioSequencer", SkipAction.Sequencer), ("EventStoryFlagAudioSequencer", SkipAction.Sequencer),
        ("EventMovePlayer", SkipAction.MovePlayer),
        ("EventMoveNPC", SkipAction.MoveNpc), ("EventMoveNPCToPlayer", SkipAction.MoveNpc),
        ("EventPlayHeroSound", SkipAction.StopSound), ("EventControlRepeatingSound", SkipAction.StopSound),

        ("EventChoice", H), ("EventConfirmation", H), ("EventShop", H),

        // Gameplay gates: left alone, so a hub's waiting trigger zones do not stop a fast-forward at once.
        ("EventSquadComplete", G), ("EventReinformentsComplete", G), ("EventWaitForCharacterDeath", G), ("EventTriggerCheck", G),
        ("EventReactToPlayer", G), ("EventDetectPlayerExhaustion", G), ("EventStateHitCounter", G), ("EventSequencePuzzle", G),

        ("EventSceneEnd", P), ("EventManualSave", P), ("EventStoryFlagSetFlag", P), ("EventGiveCoin", P), ("EventGiveItem", P),
        ("EventOverrideItem", P), ("EventMagicAbilityIncreaseTier", P), ("EventMagicAbilityOverrideTier", P),
        ("EventRelicIncreaseTier", P), ("EventRelicOverrideTier", P), ("EventSetDifficulty", P), ("EventSetPlayerGender", P),
        ("EventSetPremonitionStage", P), ("EventSetAward", P), ("EventForceFailState", P), ("EventMultiFlagEnableOrDisableObject", P),
        ("EventResetPlayerHealth", P), ("EventGiveFullMana", P), ("EventPlayerStateChange", P), ("EventSwitchPlayerControls", P),
        ("EventSetCombatTransitionAudio", P), ("EventSetHuntingTransitionAudio", P), ("EventSetSoundState", P),
        ("EventTransitionSnapshot", P), ("EventControlEnvironmentSound", P), ("EventControlForceFeedback", P), ("EventShakeCamera", P),
        ("EventFadeOutLevelParticles", P), ("EventAnimationPlayer", P), ("EventSetEnemyBehaviour", P), ("EventSetEnemyCounter", P),
        ("EventSetUncleFlags", P), ("EventTeleportPlayer", P), ("EventTeleportCharacter", P), ("EventTeleportObject", P),
        ("EventTeleportToMeleeSlot", P), ("EventReinformentsStop", P), ("EventIncreaseTaskCompleteCount", P), ("EventUnityEvent", P),
        ("EventSetAllowEngagement", P), ("EventResetMeleePositions", P), ("EventForceFlamingSword", P), ("EventForceFlamingSwordSounds", P),
        ("EventStoryFlagSetObjectActive", P), ("EventEnableDisableBasedOnConditions", P), ("EventEnableDisableBasedOnIfElseConditions", P),
        ("EventQuestCompleteBrancher", P), ("EventDifficultyBrancher", P), ("EventItemsSetObjectActive", P), ("EventPremonition", P),
        ("EventEnableDisableObjects", P), ("EventEnableDisableComponents", P),
        ("EventMoveMover", P), ("EventMoveEnemy", P), ("EventForceEnemyAttack", P),
    }.Select(p => new object[] { p.Item1, p.Item2 });

    [Theory, MemberData(nameof(Pinned))]
    public void Classification(string type, SkipAction expected) => Assert.Equal(expected, SkipPolicy.Classify(type));

    [Theory]
    [InlineData("EventSomethingNew")]
    [InlineData("")]
    [InlineData(null)]
    public void UnknownHalts(string? type) => Assert.Equal(SkipAction.Halt, SkipPolicy.Classify(type!));

    // A class added to the table without a pin here (or a pin dropped) fails, so every classification is reviewed.
    [Fact]
    public void PinsCoverExactlyTheTableAndEveryDecompiledClass()
    {
        var pinned = Pinned().Select(p => (string)p[0]).ToList();
        Assert.Equal(DecompiledEventClasses, pinned.Distinct().Count());
        Assert.Equal(pinned.Count, pinned.Distinct().Count());
        Assert.Equal(pinned.OrderBy(n => n, StringComparer.Ordinal), SkipPolicy.Classified.OrderBy(n => n, StringComparer.Ordinal));
    }
}
