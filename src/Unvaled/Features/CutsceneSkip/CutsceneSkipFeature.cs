using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;
using Object = UnityEngine.Object;

namespace Unvaled.Features.CutsceneSkip
{
    /// <summary>
    /// Story-mode cutscene skip (DESIGN §13, ARCHITECTURE §12, deviation 99). A polling driver with no patches: tap skips
    /// the current dialogue line, hold fast-forwards a Cinema scene until a choice, a shop, an unknown event or the
    /// player gets control back. Every press outside a scene answers MenuEnd and logs why.
    /// Every event of a manager still runs in its original order, so the scene-end save matches an unskipped playthrough.
    /// </summary>
    internal sealed class CutsceneSkipFeature : Feature
    {
        private const float RefreshSeconds = 0.25f;

        private readonly ModServices _s;
        private readonly List<BaseEventLogic> _events = new List<BaseEventLogic>();
        // Event-manager GameObjects met during this fast-forward, and those it collapses (the scene's).
        private readonly HashSet<GameObject> _seen = new HashSet<GameObject>();
        private readonly HashSet<GameObject> _scene = new HashSet<GameObject>();
        private bool _fastForward;
        private float _refresh;

        public CutsceneSkipFeature(ModServices s) { _s = s; }

        public override string Id => "cutsceneskip";

        // The event-script members plus the wrapper pool (StopByGoId).
        public override string[] RequiredMembers
        {
            get
            {
                GameAccess.Validate();
                return GameAccess.Missing.Where(k => GameAccess.IsCutsceneKey(k) || k == "SoundManager._soundWrappers").ToArray();
            }
        }

        protected internal override MethodBase[] PatchedTargets => new MethodBase[0];

        protected internal override void Patch(Harmony h) { }

        public override void Tick(float dt)
        {
            TrackKey();
            bool tap = _s.Input.Tapped(ModAction.SkipCutscene), hold = _s.Input.Held(ModAction.SkipCutscene);
            // A Gauntlet run owns the key for its own scenes, with its own feedback; the log line shows a guard left armed.
            // A level session is story play: the skip works there (Deviation 120).
            if (SaveGuard.Owner == GuardOwner.Gauntlet)
            {
                if (_fastForward) End(null);
                else if (tap || hold) Log.Info(Id, "skip key ignored: an arena run is active");
                return;
            }
            if (!_s.Config.CutsceneSkip.Value)
            {
                if (_fastForward) End(null);
                else if (tap || hold) Log.Info(Id, "skip key ignored: Features.CutsceneSkip is off");
                return;
            }
            if (!_fastForward && !tap && !hold) return;
            // Enter is also a skip key (playtest: F8 is hard to reach), but a choice, a confirmation or a shop answers
            // Enter itself: there the press is the game's, and only F8 skips.
            if (!_fastForward && EnterDown() && (GameWantsEnter() || !InputManager.PriorityActive(InputPriority.Game)))
            {
                Log.Info(Id, "Enter left to the game: a choice, confirmation, shop or menu has it");
                return;
            }

            string outside = Outside();
            if (outside != null)
            {
                // A scene load ends a fast-forward silently (the load stops every sound anyway).
                if (_fastForward) End(SceneController.LevelLoading ? null : outside);
                else Ignore(outside);
                return;
            }
            // Pause, the character menu or a game message box only suspend; events are frozen meanwhile too.
            string busy = dt <= 0f || MenuPause.Paused ? "the game is paused"
                : MenuCharacter.Opened ? "the character menu is open"
                : !InputManager.PriorityActive(InputPriority.Game) ? "a game menu or message box has the input" : null;
            if (busy != null)
            {
                if (tap || hold) Ignore(busy);
                return;
            }

            if (_fastForward) FastForward(dt);
            else if (hold && PlayerManager.ControlType == ControlType.Cinema) Begin();
            else SkipLines(whole: hold);   // while the player has control, a hold skips the current dialogue blocks, not the level's script
        }

        // A tap is read on release, so the key is remembered at its press: the last of Enter and F8 pressed is the one.
        private bool _byEnter;

        private void TrackKey()
        {
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return;
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) _byEnter = true;
            else if (k.f8Key.wasPressedThisFrame) _byEnter = false;
        }

        private bool EnterDown() => _byEnter;

        private static bool GameWantsEnter() =>
            Object.FindObjectsOfType<BaseEventLogic>().Any(e => e.enabled && (e is EventChoice || e is EventConfirmation || e is EventShop)
                                                            && SequencerAdapter.InUpdateState(e));

        /// <summary>null where the skip may act; otherwise why it does not (said in the log).</summary>
        private string Outside()
        {
            if (SceneController.LevelLoading) return "a level is loading";
            string level = SceneController.CurrentLevel;
            if (string.IsNullOrEmpty(level) || level == GameManager.MainMenuScene) return "not in a story level";
            if (_s.Config.CutsceneScopeSetting.Value == CutsceneScope.CineScenesOnly && level.IndexOf("_cine_", StringComparison.OrdinalIgnoreCase) < 0)
                return "Cutscene.Scope is CineScenesOnly and " + level + " is not a cutscene level";
            // ProcessPlayerDeath switches to Cinema; nothing of the scene's is left to skip until the reload.
            Player p = PlayerManager.Player;
            if (p && p.Dead) return "the player is dead in " + level;
            // Story lines also play while the player walks or fights (Player mutes its wall-bump voice while
            // GameManager.SequencerPlaying); those get the line skip only, never a fast-forward.
            ControlType control = PlayerManager.ControlType;
            if (control == ControlType.Cinema) return null;
            if (!_fastForward && (control == ControlType.Locomotion || control == ControlType.Combat || control == ControlType.Hunting))
                return null;
            return "control is " + control + " in " + level;
        }

        private void Ignore(string reason)
        {
            // Enter is pressed for many things; only F8 (the skip-only key) answers "nothing to skip" with a sound.
            if (!_byEnter) Play(Cue.MenuEnd);
            Log.Info(Id, "skip key ignored: " + reason);
        }

        /// <summary>
        /// Tap: the current line of every playing sequencer, choice or confirmation. whole: all of each sequencer's
        /// remaining lines (one step of its event manager; a later sequencer step still plays).
        /// </summary>
        private void SkipLines(bool whole)
        {
            int skipped = 0;
            foreach (BaseEventLogic e in Object.FindObjectsOfType<BaseEventLogic>())
            {
                if (!e.enabled || !SequencerAdapter.InUpdateState(e)) continue;
                var seq = e as EventAudioSequencer;
                if (seq != null)
                {
                    if (!SequencerAdapter.IsPlaying(seq)) continue;
                    if (whole) SequencerAdapter.Complete(seq);
                    else SequencerAdapter.SkipLine(seq);
                    skipped++;
                }
                else if ((e is EventChoice || e is EventConfirmation) && SequencerAdapter.StopVoice(e)) skipped++;
            }
            string where = " (control " + PlayerManager.ControlType + " in " + SceneController.CurrentLevel + ")";
            if (skipped == 0)
            {
                Ignore("no dialogue line is playing" + where);
                return;
            }
            Play(whole ? Cue.MenuAccept : Cue.MenuMove);
            Log.Info(Id, (whole ? "skipped the rest of the current dialogue block" : "skipped the current line") + where);
        }

        private void Begin()
        {
            _seen.Clear();
            _scene.Clear();
            Refresh(first: true);
            Player p = PlayerManager.Player;
            if (_scene.Count == 0 && !(p && p.CinemaMove.Request))
            {
                _events.Clear();
                Ignore("nothing to fast-forward (control Cinema in " + SceneController.CurrentLevel + ")");
                return;
            }
            _fastForward = true;
            _refresh = RefreshSeconds;
            Play(Cue.MenuAccept);
            Log.Info(Id, "fast-forward " + SceneController.CurrentLevel + " (" + _scene.Count + " event managers)");
        }

        private void End(string reason)
        {
            _fastForward = false;
            _events.Clear();
            _seen.Clear();
            _scene.Clear();
            if (reason == null) return;
            Play(Cue.MenuEnd);
            Log.Info(Id, "fast-forward stopped: " + reason);
        }

        private void FastForward(float dt)
        {
            _refresh -= dt;
            if (_refresh <= 0f)
            {
                Refresh(first: false);
                _refresh = RefreshSeconds;
            }

            // Check every live event before touching any, so nothing is collapsed on the frame a gate appears.
            foreach (BaseEventLogic e in _events)
            {
                if (!Running(e) || SkipPolicy.Classify(e.GetType().Name) != SkipAction.Halt) continue;
                End("halted at " + e.GetType().Name + " on " + e.name);
                return;
            }
            // An EventMovePlayer that does not wait completes at once and the walk goes on; the scene's control switch
            // (CinemaPlayerState.ExitState) would cancel it halfway, so any walk is finished whatever started it.
            FinishPlayerMove();
            foreach (BaseEventLogic e in _events)
                if (Running(e) && _scene.Contains(e.gameObject)) Apply(e, SkipPolicy.Classify(e.GetType().Name));
        }

        /// <summary>
        /// A manager running when the hold starts joins the scene unless it is parked at a gameplay gate (rumours,
        /// trigger zones); one first seen later was enabled meanwhile, by the scene. Looping managers never join.
        /// </summary>
        private void Refresh(bool first)
        {
            string level = SceneController.CurrentLevel;
            _events.Clear();
            _events.AddRange(Object.FindObjectsOfType<BaseEventLogic>().Where(e => e.enabled && e.gameObject.scene.name == level));
            foreach (BaseEventLogic e in _events)
                if (_seen.Add(e.gameObject) && !SequencerAdapter.Looping(e)
                    && (!first || SkipPolicy.Classify(e.GetType().Name) != SkipAction.Gate))
                    _scene.Add(e.gameObject);
        }

        // EventManager disables a step when it completes; a destroyed one is Unity-null.
        private static bool Running(BaseEventLogic e) => e && e.enabled;

        private static void Apply(BaseEventLogic e, SkipAction action)
        {
            // flow.md §7: every wait collapses, not only EventDelay's; the delay is only read before EventStart.
            SequencerAdapter.ZeroDelay(e);
            if (!SequencerAdapter.InUpdateState(e)) return;

            // MovePlayer needs nothing here: FastForward finishes every walk.
            switch (action)
            {
                case SkipAction.Sequencer:
                    var seq = (EventAudioSequencer)e;
                    if (SequencerAdapter.IsPlaying(seq)) SequencerAdapter.Complete(seq);
                    break;
                case SkipAction.MoveNpc:
                    SequencerAdapter.FinishNpcMove(e);
                    break;
                case SkipAction.StopSound:
                    var repeating = e as EventControlRepeatingSound;
                    if (repeating != null) SequencerAdapter.StopRepeatingSound(repeating);
                    else AudioAdapter.StopByGoId(e.GetInstanceID());   // EventPlayHeroSound plays on its own instance id
                    break;
            }
        }

        // The walk CinemaPlayerState would finish, ending facing the way it was walking; Request=false lets a waiting
        // EventMovePlayer complete.
        private static void FinishPlayerMove()
        {
            Player p = PlayerManager.Player;
            if (!p) return;
            Player.CinemaMoveRequest move = p.CinemaMove;
            if (!move.Request || !move.Destination) return;
            Vector3 to = move.Destination.position;
            Vector3 dir = to - p.transform.position;
            dir.y = 0f;
            p.Teleport(to, dir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir) : p.transform.rotation);
            move.Request = false;
        }

        private void Play(Cue cue) => _s.Announcer.PlayOneShot(_s.Catalog.Get(cue), Channel.Narrator);
    }
}
