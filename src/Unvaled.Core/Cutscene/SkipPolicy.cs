using System.Collections.Generic;

namespace Unvaled.Core
{
    public enum SkipAction { Collapse, Sequencer, MovePlayer, MoveNpc, StopSound, Halt, PassThrough, Gate }

    /// <summary>
    /// ARCHITECTURE §12: what cutscene fast-forward does with each BaseEventLogic subclass (flow.md §3).
    /// Anything not listed — including types added by a game patch — halts, because skipping blind could skip a gate.
    /// </summary>
    public static class SkipPolicy
    {
        private static readonly Dictionary<string, SkipAction> Table = Build();

        /// <summary>Every type name with an explicit classification (the test pins exactly this set).</summary>
        internal static ICollection<string> Classified => Table.Keys;

        public static SkipAction Classify(string eventTypeName)
        {
            SkipAction a;
            return eventTypeName != null && Table.TryGetValue(eventTypeName, out a) ? a : SkipAction.Halt;
        }

        private static Dictionary<string, SkipAction> Build()
        {
            var t = new Dictionary<string, SkipAction>
            {
                // Waits on time or audio: safe to shorten.
                { "EventDelay", SkipAction.Collapse },
                { "EventAudioSequencer", SkipAction.Sequencer },
                { "EventStoryFlagAudioSequencer", SkipAction.Sequencer },
                { "EventMovePlayer", SkipAction.MovePlayer },
                { "EventMoveNPC", SkipAction.MoveNpc },
                { "EventMoveNPCToPlayer", SkipAction.MoveNpc },
                { "EventPlayHeroSound", SkipAction.StopSound },
                { "EventControlRepeatingSound", SkipAction.StopSound },

                // The game asks the player: fast-forward stops here.
                { "EventChoice", SkipAction.Halt },
                { "EventConfirmation", SkipAction.Halt },
                { "EventShop", SkipAction.Halt },
            };

            // Gameplay gates are left alone, not halted on: hubs keep trigger zones and listeners waiting in parallel
            // event managers all level long, and a gate needs the player in control, so the scene leaves Cinema first.
            // A manager parked at a gate when the hold starts is not part of the scene and is never collapsed.
            foreach (string name in new[]
            {
                "EventSquadComplete", "EventReinformentsComplete", "EventWaitForCharacterDeath", "EventTriggerCheck",
                "EventReactToPlayer", "EventDetectPlayerExhaustion", "EventStateHitCounter", "EventSequencePuzzle",
            })
                t.Add(name, SkipAction.Gate);

            // State changes, branches and short scripted actions run as written so the save matches an unskipped run.
            // EventMoveMover/MoveEnemy/ForceEnemyAttack wait on world objects that finish by themselves.
            foreach (string name in new[]
            {
                "EventSceneEnd", "EventManualSave", "EventStoryFlagSetFlag", "EventGiveCoin", "EventGiveItem", "EventOverrideItem",
                "EventMagicAbilityIncreaseTier", "EventMagicAbilityOverrideTier", "EventRelicIncreaseTier", "EventRelicOverrideTier",
                "EventSetDifficulty", "EventSetPlayerGender", "EventSetPremonitionStage", "EventSetAward", "EventForceFailState",
                "EventMultiFlagEnableOrDisableObject", "EventResetPlayerHealth", "EventGiveFullMana", "EventPlayerStateChange",
                "EventSwitchPlayerControls", "EventSetCombatTransitionAudio", "EventSetHuntingTransitionAudio", "EventSetSoundState",
                "EventTransitionSnapshot", "EventControlEnvironmentSound", "EventControlForceFeedback", "EventShakeCamera",
                "EventFadeOutLevelParticles", "EventAnimationPlayer", "EventSetEnemyBehaviour", "EventSetEnemyCounter",
                "EventSetUncleFlags", "EventTeleportPlayer", "EventTeleportCharacter", "EventTeleportObject",
                "EventTeleportToMeleeSlot", "EventReinformentsStop", "EventIncreaseTaskCompleteCount", "EventUnityEvent",
                "EventSetAllowEngagement", "EventResetMeleePositions", "EventForceFlamingSword", "EventForceFlamingSwordSounds",
                "EventStoryFlagSetObjectActive", "EventEnableDisableBasedOnConditions", "EventEnableDisableBasedOnIfElseConditions",
                "EventQuestCompleteBrancher", "EventDifficultyBrancher", "EventItemsSetObjectActive", "EventPremonition",
                "EventEnableDisableObjects", "EventEnableDisableComponents",
                "EventMoveMover", "EventMoveEnemy", "EventForceEnemyAttack",
            })
                t.Add(name, SkipAction.PassThrough);
            return t;
        }
    }
}
