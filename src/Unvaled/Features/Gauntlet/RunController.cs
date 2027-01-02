using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;
using Object = UnityEngine.Object;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// The only orchestrator (ARCHITECTURE §3): drives RunMachine and runs every phase's side effects (§5–§8).
    /// Services never reach into each other; the run's parts (WaveRunner, Camp, ...) report back here.
    /// </summary>
    internal sealed class RunController
    {
        public const float LevelReadyDelay = 1f, ArrivalAmbience = 1f, ExitSpeechWait = 3f, ClinkSpacing = 0.15f;
        /// <summary>MenuConfirm counts this long after a phase starts: a key mashed as it began cannot skip it unheard.</summary>
        public const float SettleSeconds = 1f;
        /// <summary>Longer in Camp: Space and RT are also the flame keys, so a cast spammed as a wave ends must not start the next.</summary>
        public const float CampSettleSeconds = 3f;
        /// <summary>After a champion entrance ends, a skip key this soon was meant for the entrance, not the briefing.</summary>
        public const float SceneSkipGrace = 0.5f;

        internal readonly ModServices S;
        internal readonly Routines R = new Routines();
        internal readonly WaveRunner Wave;
        internal readonly Threats Threats;
        internal readonly SetupPicks Setup = new SetupPicks();
        internal readonly LevelSession Levels;

        private readonly RunMachine _m = new RunMachine();
        private readonly HintBook _hints;
        private readonly SceneBook _sceneBook = new SceneBook();
        private int _opening = Environment.TickCount & 0xFFFF;   // which opening plays next; never the run's Rng (it would shift the fights)
        private readonly ScenePlayer _scene;
        private readonly RollCall _rollCall;
        private readonly Camp _camp;
        private readonly Spoils _spoils;
        private readonly Quartermaster _shop;
        private readonly RunSummary _summary;
        private readonly GauntletMenu _menu;
        private readonly HuntRound _hunt;
        private readonly PursuitRound _pursuit;
        private readonly RiverRaidRound _raid;
        private readonly BakeryRound _bakery;
        private readonly ShamanDuelRound _shaman;
        private readonly SleepingCampRound _sleeping;

        private RunSnapshot _snapshot;
        private RecordBook _records;
        private RunAddress _start;
        private PracticeTarget _practice;   // this run's Practice target; null: a normal run
        private string _lastOmen, _end;
        private bool _firstRound, _newTier, _recorded, _newBest, _overflow, _gameLoad, _menuLoadRequested, _championStalled, _loadInputHeld;
        // MILESTONE-4 §3a: the set piece taken at this tier's end (null: none), then the one the Hunt phase plays.
        private SetPiece? _setPieceNext, _setPiece;
        private bool _secondWindSpent;   // said at the next camp or champion line, never in the fight (MILESTONE-3 §2.4)
        private bool _wasFree, _confirm, _skipKey, _trainingStart, _fullManaOwed, _volleyOn, _bowLatched;
        private HuntingPlayerState _bow;   // the volley's Hunting state while it lasts (its Draw sound is keyed to it)
        private Utterance _volleyLine, _bowLine;
        // MILESTONE-4 §3a: families whose own hint clip (FamilyDef.Hint) was said this StartRun.
        private readonly HashSet<string> _familyHints = new HashSet<string>();
        private int _enteredFrame;
        /// <summary>HP as the last wave ended, before any camp, champion or travel heal: the break mercy's "below 35%" (§6.2).</summary>
        internal int WaveEndHpPercent = 100;
        private float _invincibleLeft, _phaseTime;
        private DeathContext _lastHit, _death;
        private Utterance _readout;
        private ModAction _readoutAction;
        private ScenePlan _entrance;   // this champion wave's entrance, when it plays
        private RunSave _resume;       // the saved run being continued, until its camp or shop opens

        public RunController(ModServices s)
        {
            S = s;
            _hints = new HintBook(s.Config.HintsHeard.Value, heard => s.Config.HintsHeard.Value = heard);
            Wave = new WaveRunner(this);
            Threats = new Threats(this);
            _rollCall = new RollCall(this);
            _scene = new ScenePlayer(this);
            _camp = new Camp(this);
            _spoils = new Spoils(this);
            _shop = new Quartermaster(this);
            _summary = new RunSummary(this);
            _menu = new GauntletMenu(this);
            _hunt = new HuntRound(this);
            _pursuit = new PursuitRound(this);
            _raid = new RiverRaidRound(this);
            _bakery = new BakeryRound(this);
            _shaman = new ShamanDuelRound(this);
            _sleeping = new SleepingCampRound(this);
            Levels = new LevelSession(s);
            _m.Changed += OnChanged;
        }

        internal RunState Run { get; private set; }
        internal ArenaDef Arena { get; private set; }
        internal Rng Rng { get; private set; }
        /// <summary>The run as one story: arrivals, camps and set pieces each add a line (playtest: "an ever ending story").</summary>
        internal Saga Saga { get; private set; }
        internal OmenDef Omen { get; private set; }
        internal RunAddress StartAt => _start;
        /// <summary>A Practice run: no personal best is submitted or spoken.</summary>
        internal bool Practicing => _practice != null;
        /// <summary>Run time from Time.deltaTime: it stops in pause, like every mod timer.</summary>
        internal float Clock { get; private set; }
        /// <summary>A Chaos run is never Roulette (MILESTONE-3 §3.2: no free gear in camp, wear on, Normal copper).</summary>
        internal bool Roulette => S.Config.Armoury.Value == ArmouryMode.Roulette && (Run == null || !Run.Chaos);
        internal RecordBook Records => _records ?? (_records = S.Records.Load());
        internal int ConfiguredRounds => ConfiguredArenas.Length;
        private string[] ConfiguredArenas => ArenaRotation.Build(S.Config.ArenaList, false, new Rng(1), null);

        // Run.Active: armed at StartRun, disarmed once the main menu has loaded (ARCHITECTURE §5). A level session's guard
        // is not a run (Deviation 120).
        private static bool Active => SaveGuard.Owner == GuardOwner.Gauntlet;

        // ---------------------------------------------------------------- tick

        public void Tick(float dt)
        {
            Levels.Tick(dt);
            if (!Active)
            {
                if (_m.Phase == RunPhase.Idle) _menu.TickIdle();
                else if (_m.Phase == RunPhase.Setup) _menu.TickSetup();
                return;
            }
            // A stuck run is worse than an aborted one: any failure ends it through the fail-safe at once.
            try { TickRun(dt); }
            catch (Exception ex)
            {
                Log.Error("gauntlet/" + _m.Phase, ex);
                if (_m.Phase == RunPhase.Exiting) LoadMenuNow();
                else FailSafe.Trip("gauntlet tick: " + ex.GetType().Name);
            }
        }

        private void TickRun(float dt)
        {
            // MenuConfirm (Enter, Space, A) counts only when the arena had the keys on the previous frame too: the
            // Enter that closes the pause menu or a game message box must not also start a wave.
            bool free = ArenaInputFree();
            _confirm = free && _wasFree && InputManager.MenuConfirm.triggered;
            // Read raw, not through MenuConfirm: that has no keypad Enter, and a held Space or RT keeps it from firing again.
            _skipKey = free && _wasFree && SkipKeyPressed();
            _wasFree = free;
            Clock += dt;
            _phaseTime += dt;
            RunPhase phase = _m.Phase;
            R.Tick(dt);
            if (_m.Phase != phase || Run == null || !InArena(phase)) return;

            Run.EasiestDifficulty = RecordBook.Easiest(Run.EasiestDifficulty, (int)CombatManager.Difficulty);
            TickSecondWind(dt);
            bool fresh = Time.frameCount == _enteredFrame;
            bool inScene = _scene.Playing;   // before a skip ends it: the L3 tap that skips is also Status's tap
            switch (phase)
            {
                // Deviation 142: Enter ends the arrival line too, once the scene (and a late press meant for it) is over.
                case RunPhase.Arrival:
                    if (_scene.Playing || _scene.SinceEnd < SceneSkipGrace) { if (SceneSkipPressed()) _scene.Skip(); }
                    else if (!fresh && (ReadyTapped() || SkipConfirmed()))
                    {
                        if (_arrivalHint != null && S.Announcer.Drop(_arrivalHint)) _hints.Owe(RunPhase.Arrival.ToString());   // cut unheard: said next time
                        S.Announcer.StopAll();
                        LeaveArrival();
                    }
                    break;
                case RunPhase.Camp: _camp.Tick(dt, fresh); break;
                // During the champion's entrance a skip ends the entrance only; the roll call follows.
                case RunPhase.Briefing:
                    // An entrance now ends with its last sound (deviation 90): a press meant for it that lands just after
                    // must not skip the roll call too (deviation 97).
                    if (_scene.Playing || _scene.SinceEnd < SceneSkipGrace) { if (SceneSkipPressed()) _scene.Skip(); }
                    else if (!fresh && (ReadyTapped() || SkipConfirmed())) SkipBriefing();
                    break;
                case RunPhase.Fighting:
                    HoldBowUntilReleased();
                    BowStance.Tick();
                    Wave.Tick(dt);
                    break;
                case RunPhase.Hunt when Pursuing:
                    _pursuit.Tick(dt, fresh);
                    break;
                case RunPhase.Hunt when Raiding:
                    _raid.Tick(dt, fresh);
                    break;
                case RunPhase.Hunt when Baking:
                    _bakery.Tick(dt, fresh);
                    break;
                case RunPhase.Hunt when Dueling:
                    _shaman.Tick(dt, fresh);
                    break;
                case RunPhase.Hunt when Sneaking:
                    _sleeping.Tick(dt, fresh);
                    break;
                case RunPhase.Hunt:
                    _hunt.Tick(dt, fresh);
                    break;
                // Enter only once the summary's choice is open (RunSummary.AfterDeathSeconds in).
                case RunPhase.Summary:
                    if (!fresh && (ReadyTapped() || (Confirmed() && AudioMenu.Current != null))) Fire(RunTrigger.Retry);
                    break;
            }
            if (_m.Phase != phase || phase == RunPhase.Summary) return;
            if (!inScene) Readouts(phase);
            else if (_scene.Playing && SceneReadoutPressed()) S.Announcer.PlayOneShot(S.Catalog.Get(Cue.MenuEnd), Channel.Narrator);
        }

        // In a scene L3 (Status and Progress on the pad) means skip, so no readout answers it; F1, F2, F3 and an R3
        // hold get "not yet" instead of silence.
        private bool SceneReadoutPressed() =>
            ArenaInputFree()
            && ((S.Input.Tapped(ModAction.Status) && !S.Input.Shared(ModAction.Status))
                || (S.Input.Held(ModAction.Progress) && !S.Input.Shared(ModAction.Progress))
                || S.Input.Held(ModAction.Details));

        /// <summary>
        /// NEXT-MILESTONE §4.3: Enter / A, F4 / R3 tap, or F8 / L3 (tap or hold) ends a scene. No settle wait: only a press
        /// on the scene's first frame is ignored. Never Space, RT or RB (deviation 80).
        /// </summary>
        private bool SceneSkipPressed() =>
            !_scene.JustStarted && ArenaInputFree()
            && (_skipKey || S.Input.Tapped(ModAction.Ready) || S.Input.Tapped(ModAction.SkipCutscene) || S.Input.Held(ModAction.SkipCutscene));

        // Deviation 80: Space, RT and RB are also MenuConfirm, but they draw the bow and cast the flame, so only Enter
        // (either one) or A among the confirm keys skips a scene, a briefing or the hunt's intro. A is no combat key.
        private static bool SkipKeyPressed()
        {
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            UnityEngine.InputSystem.Gamepad g = UnityEngine.InputSystem.Gamepad.current;
            return (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                   || (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        private static bool InArena(RunPhase p) => p != RunPhase.Idle && p != RunPhase.Setup && p != RunPhase.Loading && p != RunPhase.Exiting;

        /// <summary>DESIGN §3: no pause, character menu, foreign message box or load; the mod's own menu is fine.</summary>
        internal bool ArenaInputFree() =>
            !MenuPause.Paused && !SceneController.LevelLoading && !MenuCharacter.Opened
            && (InputManager.PriorityActive(InputPriority.Game) || AudioMenu.Current != null);

        internal bool ReadyTapped() => S.Input.Tapped(ModAction.Ready) && ArenaInputFree();

        /// <summary>
        /// MenuConfirm this frame, with the arena holding the keys on this frame and the last, once the phase has run
        /// SettleSeconds. Not after its speech: NVDA cuts its speech on the very key press. An earlier press answers
        /// with the end-of-list sound ("not yet") instead of nothing.
        /// </summary>
        internal bool Confirmed() => Settled(_confirm);

        /// <summary><see cref="Confirmed"/> by Enter or A only: what may skip a briefing or the hunt's intro (deviation 80).</summary>
        internal bool SkipConfirmed() => Settled(_skipKey);

        /// <summary>A press: true once the phase has settled, else the end-of-list sound ("not yet") and false.</summary>
        internal bool Settled(bool pressed)
        {
            if (!pressed) return false;
            if (_phaseTime >= (_m.Phase == RunPhase.Camp ? CampSettleSeconds : SettleSeconds)) return true;
            NotYet();
            return false;
        }

        /// <summary>The end-of-list sound: a press that does not count yet.</summary>
        internal void NotYet() => S.Announcer.PlayOneShot(S.Catalog.Get(Cue.MenuEnd), Channel.Narrator);

        /// <summary>A phase's controls hint the first time ever it is asked for (HintBook); null afterwards.</summary>
        // The plain hint even in a volley: the bow keys have their own once-ever line (EnterFighting).
        internal string FirstHint(RunPhase phase) => _hints.First(phase) ? Phrases.Hint(phase, S.Config.Scenes.Value != SceneMode.Off, !Roulette) : null;

        // During a volley F3 teaches the bow, not the sword, and in a fight it adds the spells held; in the hunt, the
        // sword while a boar's charge has it out.
        private string Hint(RunPhase phase) =>
            phase == RunPhase.Fighting && Wave.Volleying ? Phrases.VolleyKeys
            : phase == RunPhase.Fighting && (Run.FireSword > 0 || Run.FireWall > 0)
                ? Phrases.Hint(phase) + " " + Phrases.SpellKeys(Run.FireSword > 0, Run.FireWall > 0)
            : phase == RunPhase.Hunt && (Dueling || Sneaking) && PlayerManager.ControlType == ControlType.Hunting ? Phrases.BowPieceKeys
            : phase == RunPhase.Hunt && (Pursuing || Raiding || Baking || Dueling || Sneaking) ? Phrases.PursuitKeys
            : phase == RunPhase.Hunt && PlayerManager.ControlType == ControlType.Combat ? Phrases.HuntSwordKeys
            : Phrases.Hint(phase, S.Config.Scenes.Value != SceneMode.Off, !Roulette);

        // F1 / F2 / F3 outside menus (menus handle F3 themselves). On demand, so they may cut in mid-fight.
        private void Readouts(RunPhase phase)
        {
            if (!ArenaInputFree()) return;
            if (S.Input.Tapped(ModAction.Status)) Readout(ModAction.Status, () => StatusLine(phase));
            else if (S.Input.Held(ModAction.Progress)) Readout(ModAction.Progress, () => ProgressLine(phase));
            else if (AudioMenu.Current == null && S.Input.Held(ModAction.Details)) RepeatWithHint(phase);
        }

        // F3 outside menus: the last line again, then what the keys do here unless that line already said it.
        private void RepeatWithHint(RunPhase phase)
        {
            // Playtest: F3 said too much. It repeats the last line; the keys live in the README and the once-per-run hints.
            // Only with nothing said yet does it give the phase's keys.
            Utterance last = S.Announcer.Last;
            if (last != null) { S.Announcer.Repeat(); return; }
            string hint = Hint(phase);
            if (hint != null) S.Announcer.Interject(Lines.Narrator().Text(hint));
        }

        // DESIGN §4.6: pressing the same readout again cuts it off, so a wind-up can be heard in silence.
        private void Readout(ModAction a, Func<Utterance> line)
        {
            if (_readoutAction == a && S.Announcer.StopIfPlaying(_readout)) return;
            _readoutAction = a;
            _readout = line();
            S.Announcer.Interject(_readout);
        }

        // Text everywhere, fights included (player's choice: NVDA is more consistent, even if a swing key cuts it).
        private static bool InWave(RunPhase phase) => phase == RunPhase.Briefing || phase == RunPhase.Fighting;

        private Utterance StatusLine(RunPhase phase)
        {
            Player p = PlayerManager.Player;
            int percent = RunRules.Percent(p.HitPoints, p.MaxHitPoints);
            if (phase == RunPhase.Hunt) return Lines.Narrator().Clips(NumberSpeech.Percent(percent)).Text(Phrases.Status(percent, null) + " " + SetPieceStatus);
            int? left = InWave(phase) && !Run.Rush ? Wave.EnemiesLeft : (int?)null;   // a rush never runs out
            // Mana exists only in Combat control (the game zeroes it on entering and leaving it). Text only: no clip says it.
            int? mana = phase == RunPhase.Fighting && !Wave.Volleying && (Run.FireSword > 0 || Run.FireWall > 0) ? p.Mana : (int?)null;
            Utterance u = Lines.Narrator().Clips(NumberSpeech.Percent(percent));
            if (left.HasValue) u.Clips(NumberSpeech.Number(left.Value));
            return u.Text(Phrases.Status(percent, left, mana, p.MaxMana));
        }

        // Second wind held: its shop sound (Replay) closes the line, so it is heard in a fight too.
        private Utterance ProgressLine(RunPhase phase)
        {
            // In the hunt the address is already the next tier's first wave: say the hunt's own state instead.
            if (phase == RunPhase.Hunt)
                return Lines.Narrator().Coin(Run.Wallet.Purse, Cue.CopperYouHave).Text(SetPieceStatus + " " + Phrases.Copper(Run.Wallet.Purse) + ".");
            RunAddress at = Run.At;
            if (Run.Rush)
                return Lines.Narrator().Tier(at.Tier).Coin(Run.Wallet.Purse, Cue.CopperYouHave)
                            .Text(Phrases.RushProgress(at.Tier, Wave.Kills, Run.Wallet.Purse) + (Run.SecondWind ? " Second wind ready." : ""));
            Utterance u = Lines.Narrator().Tier(at.Tier).Round(at.Round, at.RoundsPerTier).Wave(at.Wave).Coin(Run.Wallet.Purse, Cue.CopperYouHave);
            if (Run.SecondWind) u.Clip(Cue.Replay);
            return u.Text(Phrases.Progress(at, Run.Wallet.Purse) + (Run.SecondWind ? " Second wind ready." : ""));
        }

        // The Hunt phase plays the set piece taken at the shop: The Pursuit, the River raid, the Bakery, the Shaman duel, the
        // Sleeping camp, or The Hunt.
        private bool Pursuing => _setPiece == SetPiece.Pursuit;
        private bool Raiding => _setPiece == SetPiece.RiverRaid;
        private bool Baking => _setPiece == SetPiece.Bakery;
        private bool Dueling => _setPiece == SetPiece.Shaman;
        private bool Sneaking => _setPiece == SetPiece.SleepingCamp;

        private string SetPieceStatus => Pursuing ? _pursuit.Status : Raiding ? _raid.Status : Baking ? _bakery.Status
            : Dueling ? _shaman.Status : Sneaking ? _sleeping.Status : _hunt.Status;

        // Key hints and the Shepherd's set-piece hint clips: each once ever (HintBook, Gameplay.HintsHeard); F3 and the README keep them.
        internal bool FirstShamanHint() => _hints.First("shaman");
        internal string FirstBowPieceKeys() => _hints.First("bowpiece") ? Phrases.BowPieceKeys : null;
        internal bool FirstRaidHint() => _hints.First("raid");
        internal bool FirstBakeryHint() => _hints.First("bakery");
        /// <summary>A set piece's full rules the first time ever, then only its name (playtest: the player knows them).</summary>
        internal string Intro(SetPiece piece, Func<string> rules) => _hints.First("rules-" + piece) ? rules() : Phrases.PieceStart(piece);
        internal string FirstPursuitKeys() => _hints.First("pursuit") ? Phrases.PursuitKeys : null;

        private void TickSecondWind(float dt)
        {
            if (_invincibleLeft <= 0f) return;
            _invincibleLeft -= dt;
            if (_invincibleLeft <= 0f) PlayerManager.Player.Invincible = false;
        }

        // ---------------------------------------------------------------- transitions

        internal bool Fire(RunTrigger t)
        {
            if (_m.TryFire(t)) return true;
            Log.Warn("run", t + " ignored in " + _m.Phase);
            return false;
        }

        /// <summary>From the setup chain. Failing to start trips the fail-safe, which already owns the run.</summary>
        internal void StartRun(RunSave saved = null)
        {
            _resume = saved;
            try { Fire(RunTrigger.StartRun); }
            catch (Exception ex)
            {
                Log.Error("run", ex);
                FailSafe.Trip("start: " + ex.GetType().Name);
            }
        }

        private void OnChanged(RunPhase from, RunPhase to, RunTrigger trigger)
        {
            _enteredFrame = Time.frameCount;
            Log.Info("run", from + " -> " + to + " on " + trigger);
            _phaseTime = 0f;
            R.StopAll();
            _scene.Stop();   // its routine just went: sounds, the walk and the champion end here
            // Quit or Again: no summary line may still be spoken by NVDA over the reload or the menu load.
            if (from == RunPhase.Summary) S.Announcer.StopAll();
            AudioMenu.Current?.Close();
            if (from == RunPhase.Briefing) _rollCall.Stop();
            if (from == RunPhase.Hunt)
            {
                _hunt.Stop();   // its prey live in Init: no unload would clear them
                _pursuit.Stop();
                _raid.Stop();
                _bakery.Stop();
                _shaman.Stop();
                _sleeping.Stop();
            }
            if (from == RunPhase.Loading) ReleaseLoadInput();
            switch (to)
            {
                case RunPhase.Idle: EnterIdle(from); break;
                case RunPhase.Setup: _menu.OpenTop(); break;
                case RunPhase.Loading: EnterLoading(trigger); break;
                case RunPhase.Arrival: R.Start(Arrive()); break;
                case RunPhase.Camp: EnterCamp(trigger); break;
                case RunPhase.Briefing: EnterBriefing(); break;
                case RunPhase.Fighting: EnterFighting(); break;
                case RunPhase.Spoils: EnterSpoils(); break;
                case RunPhase.Shop: EnterShop(); break;
                case RunPhase.Summary: EnterSummary(); break;
                case RunPhase.Exiting: EnterExiting(trigger); break;
                case RunPhase.Hunt:
                    if (Pursuing) _pursuit.Enter();
                    else if (Raiding) _raid.Enter();
                    else if (Baking) _bakery.Enter();
                    else if (Dueling) _shaman.Enter();
                    else if (Sneaking) _sleeping.Enter();
                    else _hunt.Enter();
                    break;
            }
        }

        private void EnterIdle(RunPhase from)
        {
            if (from != RunPhase.Exiting) return;
            SaveGuard.Disarm();
            FailSafe.Disarm();
            S.Announcer.CombatQuiet = null;
            Log.Context = null;
            Run = null;
            Arena = null;
            Omen = null;
            _menuLoadRequested = false;
            Log.Info("run", "back in the main menu, campaign untouched");
        }

        private void EnterLoading(RunTrigger trigger)
        {
            bool reloadForSummary = trigger == RunTrigger.PlayerDied;   // DeathSummary=AfterReload
            switch (trigger)
            {
                case RunTrigger.StartRun:
                    _snapshot = RunSnapshot.Take();
                    SaveGuard.Arm(GuardOwner.Gauntlet);
                    FailSafe.Arm(Abort);
                    S.Announcer.CombatQuiet = () => _m.Phase != RunPhase.Fighting || Wave.Quiet;
                    Log.Context = () => _m.Phase + (Run != null ? " " + Run.At : "");
                    _sceneBook.Reset();   // likewise: Again goes straight back to the fight
                    _familyHints.Clear();
                    if (_resume != null) Resume();
                    else NewRun();
                    HoldLoadInput();
                    break;
                case RunTrigger.Retry:
                    NewRun();
                    break;
                case RunTrigger.ShopClosed:
                    Run.HpCarry = PlayerManager.Player.HitPoints;
                    string here = Run.Rotation[Run.At.Round - 1];
                    Run.At = RunRules.NextRound(Run.At, out _newTier);
                    // MILESTONE-3 §3.2: a Chaos round is any configured arena but the one just fought; "round R of N" still counts.
                    if (Run.Chaos) Run.Rotation[Run.At.Round - 1] = ChaosDirector.NextArena(ConfiguredArenas, here, Rng);
                    _firstRound = false;
                    // A set piece plays in the hunt scene first; HuntDone then loads the arena (HpCarry kept).
                    _setPiece = _setPieceNext;
                    _m.PendingHunt = _setPiece != null;
                    _setPieceNext = null;
                    break;
            }
            string scene = reloadForSummary ? SceneController.CurrentLevel : _m.PendingHunt ? Hunt.Scene : Run.Rotation[Run.At.Round - 1];
            Arena = Arenas.ByScene(scene);
            S.Templates.Arena = Arena;
            S.Templates.Frozen = S.Config.RollCall.Value;
            S.Templates.SideSwipes = S.Bestiary.Templates.SideSwipes;   // the run's value, set where the bestiary is built
            S.Music.Stop();
            S.Music.Crowd(false);
            if (_gameLoad) return;   // the game already started this load (an unexpected reload)
            R.Start(LoadArena(scene, !reloadForSummary, trigger == RunTrigger.StartRun));
        }

        private void NewRun()
        {
            ModConfig c = S.Config;
            ulong seed = c.Seed.Value != 0 ? c.Seed.Value : unchecked((ulong)DateTime.UtcNow.Ticks * 0x9E3779B97F4A7C15UL);
            Rng = new Rng(seed);
            Saga = new Saga(seed);
            var errors = new List<string>();
            _practice = Setup.Practice;   // Again repeats it
            string[] rotation = Practice.Rotation(_practice, ArenaRotation.Build(c.ArenaList, c.ShuffleMiddleArenas.Value, Rng, errors));
            foreach (string e in errors) Log.Warn("run", e);
            if (rotation.Length == 0) throw new InvalidOperationException("no usable arena in Gameplay.Arenas");
            int round = Math.Max(1, Array.IndexOf(rotation, c.StartArena.Value) + 1);
            // Deviation 123: Rush fights in one arena, Debug.StartArena's or the rotation's first.
            bool rush = c.Rush.Value && !Setup.Chaos && _practice == null;
            if (rush) rotation = new[] { rotation[round - 1] };

            if (Setup.Difficulty < 0) Setup.Difficulty = (int)CombatManager.Difficulty;
            // The game's own difficulty for this run only; the exit's ConvertSaveToGame restores the saved one.
            CombatManager.Difficulty = (CombatManager.Difficulties)Setup.Difficulty;
            Run = new RunState
            {
                Id = DateTime.UtcNow.Ticks,
                Seed = seed,
                Difficulty = Setup.Difficulty,
                EasiestDifficulty = Setup.Difficulty,
                At = _practice != null ? Practice.Start(_practice, Setup.PracticeTier, rotation)
                     : rush ? Core.Rush.Start(c.StartTier.Value) : RunRules.Start(c.StartTier.Value, round, rotation.Length),
                Rotation = rotation,
                Kit = Setup.Kit,
                WeaponBranch = Setup.Branch,
                Volleys = Setup.Volleys && !rush,   // Deviation 123: no briefing between batches to open with the bow
                Chaos = Setup.Chaos && _practice == null,   // Chaos would swap the practised arena out
                Rush = rush,
                BossesUsed = Practice.BossesUsed(_practice),
                LastBlockTime = float.NegativeInfinity,
            };
            // Pushed to the player by PrepareArena's ApplyMagic on every load.
            MagicTraining.Apply(Run, Setup.Magic, Setup.MagicTier);
            if (Run.Chaos) Run.MagicTag += ChaosDirector.TagSuffix;   // MILESTONE-3 §3.1: Chaos keeps its own bests
            if (Run.Rush) Run.MagicTag += Core.Rush.TagSuffix;
            _trainingStart = MagicTraining.Trains(Setup.Magic);
            _start = Run.At;
            // A practised set piece plays first, in the hunt scene; HuntDone then loads the tier's first arena.
            _setPiece = _practice?.Kind == PracticeKind.SetPiece ? _practice.Piece : (SetPiece?)null;
            _m.PendingHunt = _setPiece != null;
            ClearSession();
            Log.Info("run", "seed " + seed + ", difficulty " + CombatManager.Difficulty + ", " + S.Config.Armoury.Value
                            + ", magic " + Run.Magic + (MagicTraining.Trains(Run.Magic) ? " tier " + Setup.MagicTier : "")
                            + ", volleys " + (Run.Volleys ? "on" : "off") + (Run.Chaos ? ", chaos" : "") + (Run.Rush ? ", rush" : "")
                            + (_practice != null ? ", practice: " + _practice.Name + " at " + Run.At : "")
                            + ", rotation " + string.Join(" > ", rotation));
        }

        private void ClearSession()
        {
            _firstRound = true;
            _setPieceNext = null;
            _newTier = _recorded = _newBest = _overflow = _championStalled = _secondWindSpent = false;
            _lastOmen = _end = null;
            _lastHit = _death = default(DeathContext);
            Clock = 0f;
        }

        // Deviation 151: the saved run in NewRun's place. Its arena loads and is announced as a run's first, then its camp or
        // shop opens as it was. The setup's picks become the run's own, so Again after it starts the same kind.
        private void Resume()
        {
            Run = _resume.Run;
            Run.LastBlockTime = float.NegativeInfinity;
            Rng = new Rng(_resume.Dice);
            Saga = new Saga(Run.Seed);
            _practice = Setup.Practice = null;
            S.Config.Rush.Value = false;
            S.Config.Pressure.Value = _resume.Pressure;
            S.Config.SetPieces.Value = _resume.SetPieces;
            Setup.Difficulty = Run.Difficulty;
            Setup.Kit = _resume.StartKit;
            Setup.Branch = Run.WeaponBranch;
            int tier;
            Setup.Magic = MagicTraining.Picked(Run.MagicTag, out tier);
            Setup.MagicTier = tier;
            Setup.Volleys = Run.Volleys;
            Setup.Chaos = Run.Chaos;
            CombatManager.Difficulty = (CombatManager.Difficulties)Run.Difficulty;
            _start = _resume.Start;
            _setPiece = null;
            _m.PendingHunt = _trainingStart = false;
            ClearSession();
            _lastOmen = _resume.LastOmen;
            WaveEndHpPercent = _resume.WaveEndHpPercent;
            _newBest = S.Config.Seed.Value == 0 && Records.Holds(Run.EasiestDifficulty, Run.Seed, Run.MagicTag);   // leaving it may have set the best already
            Log.Info("run", "continued: seed " + Run.Seed + " at " + Run.At + (_resume.Shop ? " (shop)" : " (camp)") + ", difficulty " + CombatManager.Difficulty
                            + (Run.Chaos ? ", chaos" : "") + ", rotation " + string.Join(" > ", Run.Rotation));
        }

        // Every camp and shop, before it rolls anything: the run is saved, or a continued one takes up its dice (the arrival
        // drew from them). Practice keeps nothing and a rush never rests. Only death ends a saved run.
        private void Rest(bool shop)
        {
            if (_resume != null)
            {
                Rng = new Rng(_resume.Dice);
                _resume = null;
                return;
            }
            if (Practicing || Run.Rush) return;
            Run.Difficulty = (int)CombatManager.Difficulty;   // it can be changed in the pause menu
            S.SavedRun.Save(new RunSave
            {
                Run = Run, Dice = Rng.State, HitPoints = PlayerManager.Player.HitPoints, WaveEndHpPercent = WaveEndHpPercent, Shop = shop,
                Start = _start, LastOmen = _lastOmen, StartKit = Setup.Kit,
                Pressure = S.Config.Pressure.Value, SetPieces = S.Config.SetPieces.Value,
            });
        }

        private IEnumerator LoadArena(string scene, bool transition, bool bestiary)
        {
            if (transition) MusicManager.StartTransition(MusicTransitionList.MUSIC_transition_victory);
            // Once per StartRun, while the load music fades in (Deviation 142; every scene it opens is silent); Again keeps
            // it, the exit destroys it.
            if (bestiary)
            {
                S.Bestiary.Templates.SideSwipes = S.Templates.SideSwipes = S.Config.BossSideSwipes.Value;
                S.Bestiary.Templates.CastSound = S.Catalog.Get(Cue.FireCast);
                yield return S.Bestiary.Build(S.Config.BestiaryScenes);
            }
            if (transition) yield return R.Until(() => MusicManager.TransitionOutComplete);
            while (!S.Arena.TryLoad(scene)) yield return null;
            ReleaseLoadInput();
        }

        // Between the Unvaled menu closing and the arena load starting, the main menu is still live under the
        // music transition: a second confirm would press its focused button (Continue, New Game) mid-run.
        private void HoldLoadInput()
        {
            if (_loadInputHeld) return;
            _loadInputHeld = true;
            InputManager.SetInputPriority(InputPriority.MessageBox);
        }

        private void ReleaseLoadInput()
        {
            if (!_loadInputHeld) return;
            _loadInputHeld = false;
            InputManager.UnsetInputPriority(InputPriority.MessageBox);
        }

        private IEnumerator Arrive()
        {
            CombatManager.CombatTransitionAudio = true;
            S.Music.StopLevelMusic();
            if (Arena.CrowdBed) S.Music.Crowd(true);
            // Deviation 129: this visit's sound place (an arena's own, or any in a rush); none keeps the level's ambience.
            S.Places.Enter(Places.Pick(Places.For(Arena.Id, Run.Rush), S.Places.Current, Rng));
            RunAddress at = Run.At;
            // A new tier plays its own scene instead of the arena's: both would pass the 20 s cap.
            ScenePlan scene = _newTier ? Scenes.Tier(at.Tier) : Scenes.Arrival(Arena.Id, Run.Rush, _opening);
            // Not due in a run's first round: Again, which goes straight back with the fight-master's short greeting.
            bool due = _sceneBook.Due(scene, S.Config.Scenes.Value);
            if (due && _firstRound) _opening++;   // once a run: counting every arrival could come round to the same opening
            if (!due) scene = _firstRound && !Run.Rush && S.Config.Scenes.Value != SceneMode.Off ? Scenes.Return(Arena.Id) : null;
            // The arena's own ambience alone first, its identity: the scene's opening seconds, or a plain wait.
            if (scene != null) yield return _scene.Play(scene);
            else yield return R.Wait(ArrivalAmbience);

            // Deviation 142: a rush says nothing here (their shouts do); only the first hint ever.
            if (Run.Rush)
            {
                SayArrivalHint();
                yield return R.Until(() => !S.Announcer.Busy);
                LeaveArrival();
                yield break;
            }
            // The tier scene said the tier (its text, and its clip unless skipped before it ended); its text leads the round line.
            bool tierScene = scene != null && scene.Kind == SceneKind.Tier;
            Utterance u = Lines.Narrator().Clip(Cue.RoundEarcon);
            bool tier = RunRules.SpeaksTier(at, _firstRound);
            if (tier && (!tierScene || !Scenes.TierClipHeard(at.Tier, _scene.Elapsed))) u.Tier(at.Tier);
            // The tier scene's text leads; an arrival's place leads the round line and its description follows.
            S.Announcer.Say(u.RoundNumber(at.Round, at.RoundsPerTier)
                             .Text(tierScene ? scene.Text : null)
                             .Text(_firstRound && Run.Chaos ? Phrases.ChaosArrival : null)
                             .Text(Saga.Arrive(Arena.Id, _firstRound, at.Tier, _newTier, _setPiece))
                             .Text(Phrases.Arrival(tier && !tierScene ? at.Tier : (int?)null, at.Round, at.RoundsPerTier, scene?.Place))
                             .Text(tierScene ? null : scene?.Text));
            SayArrivalHint();
            yield return R.Until(() => !S.Announcer.Busy);
            LeaveArrival();
        }

        private Utterance _arrivalHint;

        // Its own line, so a skip that cuts it can owe it.
        private void SayArrivalHint()
        {
            string hint = FirstHint(RunPhase.Arrival);
            _arrivalHint = hint != null ? Lines.Narrator().Text(hint) : null;
            if (hint != null) S.Announcer.Say(_arrivalHint);
        }

        // Deviation 142 (playtest: "the waiting between start and game is too much"): a run's first camp has no offer, no
        // wear and no reward, only a wait for Enter, so it goes on to the briefing (Chaos rolls no event there either).
        private void LeaveArrival() => Fire(_resume?.Shop == true ? RunTrigger.SpoilsChosen : Run.At.Equals(_start) ? RunTrigger.Ready : RunTrigger.ArrivalDone);

        private void EnterCamp(RunTrigger trigger)
        {
            Player p = PlayerManager.Player;
            if (trigger == RunTrigger.WaveCleared)
            {
                EndCombat();
                Run.At = RunRules.NextWave(Run.At);
                PlayerAdapter.SetHitPoints(RunRules.Heal(p.HitPoints, p.MaxHitPoints, RunRules.CampHeal));
            }
            p.StopHeartbeat();
            S.Music.Play(_newTier && Run.At.Wave == 1 ? Cue.MusicNewTier : Cue.MusicCamp);
            _newTier = false;
            Rest(false);
            _camp.Enter();
        }

        private void EnterBriefing()
        {
            S.Announcer.StopAll();
            ISet<EnemyRole> roles = S.Templates.Roles;
            bool hasMagic = Run.FireSword > 0 || Run.FireWall > 0;
            // MILESTONE-3 §3: the camp's Beast pack, Surprise volley, wave-4 boss or Rising dead is this plan's, once.
            var chaos = new ChaosWave
            {
                On = Run.Chaos, Pack = Run.ChaosPack, Volley = Run.ChaosVolley, Boss = Run.ChaosBoss, Rise = Run.ChaosRise, Board = Run.ChaosBoard,
                Barrage = Run.ChaosBarrage,
            };
            Run.ChaosPack = null;
            Run.ChaosVolley = Run.ChaosBoss = Run.ChaosRise = Run.ChaosBoard = false;
            Run.ChaosBarrage = BarrageKind.None;
            WavePlan plan = Run.Rush ? RushPlan()
                : WaveRecipe.Plan(Arena, Run.At, roles, ValidTraits(roles), _lastOmen, hasMagic, Rng, Run.Volleys,
                                  S.Bestiary.Templates.Families, Run.BossesUsed, chaos);
            if (plan.Boss != null && !Run.Rush) Run.BossesUsed.Add(plan.Boss);
            if (plan.Volley && !VolleyPossible(plan)) plan.Volley = false;
            Omen = plan.OmenId != null ? Omens.ById(plan.OmenId) : null;
            if (Omen != null) _lastOmen = Omen.Id;
            Run.WaveDamaged = false;
            _lastHit = default(DeathContext);
            Threats.Reset();
            Log.Info("wave", "plan " + Run.At + ": " + plan.Opening.Length + " opening + " + plan.Queue.Length + " queued, cap " + plan.AliveCap
                              + (Omen != null ? ", omen " + Omen.Id : "") + (plan.Barrage != BarrageKind.None ? ", barrage " + plan.Barrage : "")
                              + ", pressure " + Threats.Level + ": "
                              + string.Join(", ", plan.Opening.Concat(plan.Queue).Select(o => o.Role + (o.TraitId != null ? "/" + o.TraitId : "")
                                                                                            + (o.Family != null ? "/" + o.Family : "")
                                                                                            + (o.Boss != null ? " (boss)" : "")).ToArray()));
            // The champion walks in before the roll call (frozen opening only): spawned further out, walked to its spot.
            // A beast champion has no entrance: the arena's drums text and signature name its own champion, so it stays owed.
            ScenePlan entrance = Scenes.Champion(Arena.Id);
            // A volley's champion walks in under the bow instead; the entrance stays owed.
            // Deviation 142: a rush has no roll call; its first ones run in at once.
            bool rollCall = S.Config.RollCall.Value && !Run.Rush;
            _entrance = rollCall && !plan.Volley && plan.Opening.Any(o => o.Champion && o.Family == null)
                        && _sceneBook.Due(entrance, S.Config.Scenes.Value)
                ? entrance : null;
            Wave.Prepare(plan, Omen, rollCall, _entrance != null);
            R.Start(Brief());
        }

        /// <summary>
        /// Deviation 123: a Rush batch at Run.At (Core.Rush.Plan), its boss marked used. WaveRunner asks for the next
        /// one, after <see cref="Core.Rush.Next"/>, whenever its queue runs dry.
        /// </summary>
        internal WavePlan RushPlan()
        {
            ISet<EnemyRole> roles = S.Templates.Roles;
            WavePlan plan = Core.Rush.Plan(Arena, Run.At, roles, ValidTraits(roles), Run.FireSword > 0 || Run.FireWall > 0, Rng,
                                           S.Bestiary.Templates.Families, Run.BossesUsed,
                                           BarrageRunner.Source(this, BarrageKind.Arrows) != null, BarrageRunner.Source(this, BarrageKind.Fire) != null);
            if (plan.Boss != null) Run.BossesUsed.Add(plan.Boss);
            Log.Info("wave", "rush batch " + Run.At + ": " + plan.Total + ", cap " + plan.AliveCap
                              + (plan.Boss != null ? ", boss " + plan.Boss : "") + (plan.Barrage != BarrageKind.None ? ", barrage " + plan.Barrage : ""));
            return plan;
        }

        // Hunting control without a bow NREs on the first draw; a role whose every template is a shade cannot be shot.
        private bool VolleyPossible(WavePlan plan) => VolleyPossible(plan.Opening.Concat(plan.Queue).Select(o => o.Role));

        /// <summary>The camp's Surprise volley gate (MILESTONE-3 §3.3): the briefing's check over any plain role of this arena,
        /// so the camp never promises a volley the briefing drops.</summary>
        internal bool VolleyPossible() => VolleyPossible(S.Templates.Roles.Where(r => r != EnemyRole.Champion));

        private bool VolleyPossible(IEnumerable<EnemyRole> roles)
        {
            WeaponRangedStatsPlayer bow = PlayerManager.Player.WeaponRangedStats;
            if (!bow || bow.name != Run.Kit.Bow)
            {
                Log.Warn("wave", "the kit's bow is not in hand (" + (bow ? bow.name : "none") + "): no volley");
                return false;
            }
            bool shadesOnly = roles.Any(r => S.Templates.ForRole(r).All(t => Volley.Excluded(t.Key)));
            if (shadesOnly) Log.Info("wave", "only shades fit a volley order: no volley");
            return !shadesOnly;
        }

        // A trait is valid when a template it could land on has every sound it needs: elites are basic-role
        // orders, the arena's champion trait goes on the champion.
        private ISet<string> ValidTraits(ISet<EnemyRole> roles)
        {
            IReadOnlyList<Template> elites = S.Templates.ForRole(WaveRecipe.Resolve(EnemyRole.Basic, roles));
            IReadOnlyList<Template> champions = S.Templates.ForRole(WaveRecipe.Resolve(EnemyRole.Champion, roles));
            var valid = new HashSet<string>();
            foreach (TraitDef t in Traits.All)
            {
                Func<Template, bool> has = x => (x.Caps & t.Requires) == t.Requires;
                if (elites.Any(has) || (t.Id == Arena.ChampionTrait && champions.Any(has))) valid.Add(t.Id);
            }
            return valid;
        }

        private IEnumerator Brief()
        {
            RunAddress at = Run.At;
            // Playtest: no counts, names or positions (the original game has none); the voices tell who is where.
            Utterance wave = Lines.Narrator().Clip(Cue.WaveEarcon).Wave(at.Wave).Text(Phrases.Wave(at.Wave, at.WavesPerRound));
            if (!Run.Rush) S.Announcer.Say(wave);   // Deviation 123: no waves to count
            // NEXT-MILESTONE §1.2: a mixed wave names both families, so the Shepherd calls out at most two.
            FamilyDef guest = Bestiary.ById(Wave.GuestFamily);
            BossDef boss = Bosses.ById(Wave.Boss);
            var shepherd = new Utterance(Channel.Shepherd);   // the corner-man, over the left shoulder
            // MILESTONE-3 §1.2: a boss gets its family callout, then its own hint clip and line, kept short (Enter skips it).
            if (boss != null) shepherd.Clip(Bestiary.ById(boss.Id).Callout).Line(boss.Hint);
            else
            {
                if (at.Wave == 1 || at.IsChampionWave || guest != null) shepherd.Line(Arena.FamilyCallout);
                if (guest != null && guest.Callout != Arena.FamilyCallout) shepherd.Line(guest.Callout);   // one "Soldiers." for the Yard's deserters
                // MILESTONE-4 §3a: a new enemy's own recorded hint (the shade's), once a run, as the story plays it.
                if (guest?.Hint != null && _familyHints.Add(guest.Id)) shepherd.Line(guest.Hint.Value);
                if (Omen != null) shepherd.Line(Omen.Announce);
                // A beast champion: the arena's hint is about its own champion; bears shrug off light hits.
                if (at.IsChampionWave) shepherd.Line(guest != null ? Cue.HintHeavy : Arena.ChampionHint);
            }
            if (!Run.Rush) S.Announcer.Say(shepherd);
            if (Wave.Volley)
            {
                // The bow's keys the first time ever; a skip that cuts them leaves them to the fight's first line.
                bool keys = _hints.First("volley");
                Utterance volley = new Utterance(Channel.Shepherd).Clip(Cue.VolleyCall).Text(Phrases.Volley(keys));
                S.Announcer.Say(volley);
                _volleyLine = keys ? volley : null;
            }
            if (!Run.Rush) S.Announcer.Say(Lines.Narrator().Text(FirstHint(RunPhase.Briefing)));
            if (Wave.Frozen) R.Start(Wave.SpawnOpening());
            yield return R.Until(() => !S.Announcer.Busy && Wave.OpeningSpawned);
            if (Wave.Frozen)
            {
                // §1.4b: a staged boss's first body surfaces beside the player once the speech is idle, not under it.
                if (Wave.Surface()) yield return R.Wait(WaveRunner.SurfaceHeard);
            }
            yield return null;   // the last clone runs Start before it barks (and before it can walk)
            Foe champion = _entrance != null ? Wave.Opening.FirstOrDefault(f => f.Order.Champion && f.Alive) : null;
            if (champion != null)
            {
                ScenePlan entrance = _entrance;
                _entrance = null;   // walked in (or snapped to its spot): a briefing skip now has nothing to fix
                yield return _scene.Play(entrance, champion.Enemy, ChampionSpot(champion.Bearing));
                S.Announcer.Say(Lines.Narrator().Text(entrance.Text));
                yield return R.Until(() => !S.Announcer.Busy);
            }
            // After the entrance the champion barks once: its signature was the scene's.
            if (Wave.Frozen) yield return _rollCall.Run(Wave.Opening, champion == null);
            // Spell keys last, after everything else the briefing says; never before a volley, where Space draws the
            // bow. A skip (Enter, A, F4) before this line leaves the keys to the next briefing.
            if (!Wave.Volley && SaySpellKeys()) yield return R.Until(() => !S.Announcer.Busy);
            // The last thing before they move, so it covers no wind-up; Enter skips it with the rest.
            // A one-shot, not a line: F3 must still repeat the briefing.
            string go = at.IsChampionWave && !Run.Rush && !Wave.Volley && S.Config.Scenes.Value != SceneMode.Off ? Scenes.ChampionStart(Arena.Id) : null;
            if (go != null)
            {
                yield return R.Until(() => !S.Announcer.Busy);   // a readout pressed in the roll call ends first
                S.Announcer.PlayOneShot(S.Catalog.Get(go), Channel.Narrator);
                yield return R.Wait(Scenes.ChampionStartSeconds);
            }
            Fire(RunTrigger.BriefingDone);
        }

        /// <summary>The keys of each spell held, the first time ever it is owned; false when there is nothing new to say.</summary>
        internal bool SaySpellKeys()
        {
            bool flame = Run.FireSword > 0 && !_hints.Heard("flame"), wall = Run.FireWall > 0 && !_hints.Heard("wall");
            if (!flame && !wall) return false;
            Utterance keys = Lines.Narrator();
            if (!_hints.Heard("flame") && !_hints.Heard("wall")) keys.Text(Phrases.ManaIntro).Clip(Cue.ManaFull);   // the game's own sound, heard once
            S.Announcer.Say(keys.Text(Phrases.SpellKeys(flame, wall)));
            if (flame) _hints.First("flame");
            if (wall) _hints.First("wall");
            return true;
        }

        /// <summary>Deviation 142: a rush's tier step pays the spoils (<see cref="Spoils.OpenRush"/>).</summary>
        internal void RushSpoils() => _spoils.OpenRush();

        // Where the roll call's champion stands (WaveRunner.ChampionDistance on its bearing), as Spawner places it.
        private static Vector3 ChampionSpot(float bearing)
        {
            Transform p = PlayerManager.Player.transform;
            Vector3 forward = Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized;
            return p.position + Quaternion.Euler(0f, bearing, 0f) * forward * WaveRunner.ChampionDistance;
        }

        private void SkipBriefing()
        {
            if (_volleyLine != null && S.Announcer.Drop(_volleyLine)) _hints.Owe("volley");
            S.Announcer.StopAll();
            Wave.SpawnRemainingOpening();
            Wave.Surface();   // skipped before the first body was heard surfacing
            if (_entrance != null)
            {
                // Skipped before the champion walked in: it fights from its roll-call spot, and the entrance stays owed.
                Foe champion = Wave.Opening.FirstOrDefault(f => f.Order.Champion && f.Alive);
                if (champion != null) EnemyAdapter.Place(champion.Enemy, ChampionSpot(champion.Bearing));
                _sceneBook.Forget(_entrance);
                _entrance = null;
            }
            Fire(RunTrigger.BriefingDone);
        }

        private void EnterFighting()
        {
            // A training run's first wave starts full, so the briefing's keys can be tried at once (with the sword).
            _fullManaOwed = (Omen != null && Omen.FullManaAtStart) || _trainingStart;
            _trainingStart = false;
            bool volley = Wave.Volley;
            if (volley) StartVolley();
            else StartMelee();
            S.Spawner.ReleaseAll();
            Wave.Fight();
            _volleyLine = null;
            // The game's nock says "bow ready" (deviation 93); only keys a briefing skip left owed are said, as their own
            // line so the sword coming out can drop them unsaid (EndVolley).
            if (volley && _hints.First("volley"))
            {
                S.Announcer.Say(_bowLine = Lines.Narrator().Text(Phrases.VolleyKeys));
            }
            S.Announcer.Say(Lines.Narrator().Text(FirstHint(RunPhase.Fighting)));   // both wait for the speech gate
        }

        // NEXT-MILESTONE §2: held in place in Hunting control, turning with the game's own Hunting turn (BowStance);
        // the game's nock means "bow ready".
        private void StartVolley()
        {
            _volleyOn = true;
            BowStance.Begin();
            PlayerManager.SwitchControlType(ControlType.Hunting);
            _bow = PlayerManager.Player.CurrentState as HuntingPlayerState;
            // A Space, RT or RB still held from readying the camp (they are Confirm there) must not draw.
            _bowLatched = true;
            PlayerAdapter.HoldBow(_bow);
        }

        // The bow stays held until the draw key reads up once; Hunting reads it held, not pressed.
        private void HoldBowUntilReleased()
        {
            if (!_bowLatched) return;
            if (_volleyOn && InputManager.PlayerRangedFire.ReadValue<float>() > 0f) PlayerAdapter.HoldBow(_bow);
            else _bowLatched = false;
        }

        /// <summary>
        /// The sword, at once or (from WaveRunner) when a volley ends. The game's own combat start (weapon draw,
        /// transition sound and combat mix) means "fight", or after a volley "sword now".
        /// </summary>
        internal void StartMelee()
        {
            bool volley = EndVolley(ControlType.Combat);
            if (!volley) PlayerManager.SwitchControlType(ControlType.Combat);
            PlayerAdapter.ClearFireWallQueue();   // also covers a wall cast as the player died, before Again
            // The game's weapon draw and combat sound say "sword now" (deviation 93); the drawn arrow's creak stops.
            if (volley) PlayerAdapter.HoldSwordUntilReleased();   // the aim key held for the arrow must not swing the sword
            if (!_fullManaOwed) return;
            _fullManaOwed = false;
            R.Start(FullManaNextFrame());
        }

        // Leaves a volley: the Draw creak stops (HuntingPlayerState.ExitState is empty) and the player may move again.
        // A death has already switched to Cinema; otherwise Hunting goes to <paramref name="to"/>. false: no volley was on.
        private bool EndVolley(ControlType to)
        {
            if (!_volleyOn) return false;
            _volleyOn = _bowLatched = false;
            // Keys not yet said are owed to the next volley.
            if (S.Announcer.Drop(_bowLine)) _hints.Owe("volley");
            _bowLine = null;
            PlayerAdapter.StopBowDraw(_bow);
            _bow = null;
            BowStance.End();
            if (PlayerManager.ControlType == ControlType.Hunting) PlayerManager.SwitchControlType(to);
            return true;
        }

        // Combat start zeroes mana, so the Kindled blessing (and a training start) lands a frame later.
        private IEnumerator FullManaNextFrame()
        {
            yield return null;
            PlayerManager.Player.GiveFullMana();
        }

        /// <summary>
        /// Paired with EnterFighting's Combat switch; the sheath and combat-end transition mean "safe". A wave cleared
        /// inside its volley goes straight from Hunting to Cinema (no sword was drawn to sheathe).
        /// </summary>
        private void EndCombat()
        {
            Wave.Stop();
            if (EndVolley(ControlType.Cinema) || PlayerManager.ControlType != ControlType.Combat) return;
            PlayerAdapter.ClearFireWallQueue();   // a wall cast in the last second would burn the next wave's first enemies
            PlayerManager.SwitchControlType(ControlType.Cinema);
        }

        /// <summary>From WaveRunner when every enemy is down (or the stall watchdog cleared the wave).</summary>
        internal void OnWaveOver(bool stalled)
        {
            if (!Roulette) Wear.Add(Run, Run.At);   // MILESTONE-3 §6.2: wear is off in Roulette
            Player p = PlayerManager.Player;
            WaveEndHpPercent = RunRules.Percent(p.HitPoints, p.MaxHitPoints);
            if (Run.At.IsChampionWave)
            {
                _championStalled = stalled;   // DESIGN §10.8: a stalled wave clears without its clear bonus
                Fire(RunTrigger.ChampionCleared);
                return;
            }
            bool perfect = !stalled && !Run.WaveDamaged;
            int reward = stalled ? 0 : Rewards.WaveClear(Run.At.Wave, perfect, Run.At.Tier, Roulette);
            if (reward > 0) Deposit(reward);
            if (Arena.CrowdBed) S.Music.CrowdReact(Cue.CrowdCheer);
            _camp.SetReward(reward, perfect);
            Fire(RunTrigger.WaveCleared);
        }

        private void EnterSpoils()
        {
            EndCombat();
            Player p = PlayerManager.Player;
            S.Music.Play(Cue.MusicChampionEnd);
            S.Announcer.PlayOneShot(S.Catalog.Get(Cue.BossDefeat), Channel.Music);
            PlayerAdapter.SetHitPoints(RunRules.Heal(p.HitPoints, p.MaxHitPoints, RunRules.ChampionHeal));
            p.StopHeartbeat();
            bool purseFull = false;
            if (!_championStalled)
            {
                // DESIGN §11: champion kills cheer in every arena; the Pit's own crowd gets the final cheer.
                S.Music.CrowdReact(Arena.CrowdBed ? Cue.CrowdCheerFinal : Cue.PerfectCheer);
                // MILESTONE-3 §1.2: a boss adds its bonus to the round clear, and its name replaces "Champion down!".
                BossDef boss = Bosses.ById(Wave.Boss);
                int reward = Rewards.RoundClear(Run.At.Tier, Roulette) + (boss != null ? Rewards.BossBonus(Run.At.Tier, Roulette) : 0);
                Deposit(reward);
                Utterance u = new Utterance(Channel.Coins).Coin(reward)
                    .Text(boss != null ? Phrases.BossDown(boss.Name, reward) : Phrases.ChampionDown(reward));
                if (TakeSecondWindSpent()) u.Text(Phrases.SecondWindSpent);
                purseFull = TakeOverflow();
                if (purseFull) u.PurseFull();
                S.Announcer.Say(u);
                // Its own line, after the reward: in the reward's line live speech would replace it, and a key that cuts it
                // must not take the copper's words along.
                S.Announcer.Say(Lines.Narrator().Clips(Scenes.ChampionWon(Arena.Id, _opening + Run.At.Tier)));
            }
            else if (TakeSecondWindSpent()) S.Announcer.Say(new Utterance(Channel.Coins).Text(Phrases.SecondWindSpent));
            _championStalled = false;
            // No magic: no spoils at all (NEXT-MILESTONE §3.4). Magic at its top tier: the loot is paid without a choice.
            if (Run.Magic == MagicTrack.None || !_spoils.Open(purseFull)) R.Start(SkipSpoils());
        }

        private IEnumerator SkipSpoils()
        {
            yield return null;   // not from inside this phase's own transition
            Fire(RunTrigger.SpoilsChosen);
        }

        private void EnterShop()
        {
            Checkpoint();
            if (_resume != null) S.Music.Play(Cue.MusicCamp);   // straight from the arrival: no champion's music to go on
            Rest(true);
            _shop.Open();
        }

        /// <summary>
        /// Crash safety (DESIGN §9.3): a round clear, or a rush's new tier, is on disk before anything else can go wrong.
        /// Practice keeps no records.
        /// </summary>
        internal void Checkpoint()
        {
            if (Practicing || _recorded) return;
            _newBest |= Records.Submit(Run.EasiestDifficulty, Score, Run.Wallet.Earned, Run.Seed, RecordBook.Checkpoint, Run.Id, Run.MagicTag);
            S.Records.Save(Records);
        }

        private void EnterSummary()
        {
            Wave.Stop();
            EndVolley(ControlType.Cinema);   // the death already left Hunting; the draw and the hold remain
            S.Music.Stop();
            S.Music.Crowd(false);
            bool newBest = Record("death");
            Depth? best = newBest ? (Depth?)null : Records.Best(Run.EasiestDifficulty, Run.MagicTag);
            R.Start(_summary.Speak(DeathTips.Classify(_death), Score, best));
        }

        private void EnterExiting(RunTrigger trigger)
        {
            Wave.Stop();
            Step("volley", () => EndVolley(ControlType.Cinema));   // a quit or a fail-safe inside a volley
            Record(_end ?? (trigger == RunTrigger.Abort ? "failsafe" : "quit"));
            S.Music.Stop();
            S.Music.Crowd(false);
            // Nothing may keep fighting while the exit's last line plays. The weapon copies and template caches
            // are dropped by the LoadScene prefix as the menu load starts (§8 step 5).
            Step("despawn", () => S.Spawner.DespawnLive());
            Step("revert", () => _snapshot?.Restore());
            Step("bestiary", S.Bestiary.Destroy);
            _invincibleLeft = 0f;
            if (!_gameLoad) R.Start(LoadMenu());
        }

        private IEnumerator LoadMenu()
        {
            // Sounds stop when a load starts: let the quit line or the error sting finish first.
            yield return R.Until(() => !S.Announcer.Busy, ExitSpeechWait);
            yield return R.Until(() => !SceneController.LevelLoading);
            LoadMenuNow();
        }

        private void LoadMenuNow()
        {
            if (_menuLoadRequested || SceneController.LevelLoading) return;
            _menuLoadRequested = true;
            // As the game's own quit does: a trip under the pause or character menu must not leave timeScale at 0
            // and the UI priority held in the main menu. Both are no-ops when closed.
            MenuPause.CloseMenu();
            MenuCharacter.CloseMenu();
            GameManager.LoadMainMenu();
        }

        /// <summary>FailSafe's abort: everything else (menus, speech, sting) is FailSafe's own job.</summary>
        private void Abort(string reason)
        {
            _end = _end ?? "failsafe";
            if (_m.Phase == RunPhase.Exiting) LoadMenuNow();
            else _m.TryFire(RunTrigger.Abort);
        }

        private bool Record(string end)
        {
            if (_recorded || Run == null) return false;
            _recorded = true;
            if (Practicing)
            {
                Log.Info("records", end + " at " + Run.At + ", practice: not recorded");
                return false;
            }
            // A checkpoint may already hold this very score: the run's best is still new.
            bool best = Records.Submit(Run.EasiestDifficulty, Score, Run.Wallet.Earned, Run.Seed, end, Run.Id, Run.MagicTag) || _newBest;
            S.Records.Save(Records);
            Log.Info("records", end + " at " + Run.At + ", " + Run.Wallet.Earned + " copper earned" + (best ? ", new best" : ""));
            return best;
        }

        /// <summary>The run's score: how deep it went, or (Deviation 123) a rush's kills.</summary>
        private Depth Score => Run.Rush ? Core.Rush.Score(Wave.Kills) : Depth.Of(Run.At);

        private static void Step(string what, Action a)
        {
            try { a(); }
            catch (Exception ex) { Log.Error("run/" + what, ex); }
        }

        // ---------------------------------------------------------------- economy

        internal void Deposit(int amount)
        {
            if (Run.Wallet.Deposit(amount).Overflowed) _overflow = true;
            SyncCoin();
        }

        /// <summary>Whether a deposit overflowed since the last call: the purse-full cue is owed (DESIGN §8.4).</summary>
        internal bool TakeOverflow()
        {
            bool o = _overflow;
            _overflow = false;
            return o;
        }

        /// <summary>Whether a second wind was spent since the last call: its line is owed (MILESTONE-3 §2.4).</summary>
        internal bool TakeSecondWindSpent()
        {
            bool s = _secondWindSpent;
            _secondWindSpent = false;
            return s;
        }

        /// <summary>The character menu (Tab) then speaks the run's purse; the exit restores the real coin.</summary>
        internal void SyncCoin() => PlayerManager.Player.Coin = Run.Wallet.Purse;

        internal void OnKill(Foe f)
        {
            Log.Info("wave", "kill: " + f.Name + " (" + f.Order.Role + "), " + Wave.EnemiesLeft + " left");
            Run.Streak.OnKill();
            KillKind kind = f.Order.Champion ? KillKind.Champion : f.Order.TraitId != null ? KillKind.Elite : KillKind.Normal;
            Deposit(Rewards.Kill(kind, Run.Streak.Tier, Run.At.Tier, Roulette));
            Clinks(Run.Streak.Tier);
        }

        /// <summary>Showboat or Riposte.</summary>
        internal void OnSkillBonus()
        {
            Deposit(Rewards.SkillBonus(Run.At.Tier, Roulette));
            Clinks(1);
            if (Arena.CrowdBed) S.Announcer.Earcon(Cue.CrowdCheer, Channel.Crowd);
        }

        /// <summary>A kill in a set piece (The Hunt, The Pursuit): the plain kill reward and one clink. Returns the copper.</summary>
        internal int HuntKill()
        {
            int pay = HuntRound.Pay(Run.At.Tier, Roulette);
            Deposit(pay);
            Clinks(1);
            return pay;
        }

        /// <summary>
        /// The Quartermaster's leave. At a tier's end the story takes the road through a set piece (MILESTONE-4 §3a; playtest:
        /// picked for you, no offer): its sound and the Saga's line, then the shop closes.
        /// </summary>
        internal void LeaveShop()
        {
            SetPiece? piece = S.Config.SetPieces.Value && Hunt.Offered(Run.At) ? SetPieces.Next(Run.SetPiecesOffered, AvailableSetPieces(), Rng) : null;
            _setPieceNext = piece;
            if (piece != null) S.Announcer.SayNow(Lines.Narrator().Clip(Sting(piece.Value)).Text(Saga.Lead(piece.Value, Arena.Id)));
            Fire(RunTrigger.ShopClosed);
        }

        private static Cue Sting(SetPiece piece)
        {
            switch (piece)
            {
                case SetPiece.Pursuit: return Cue.PursuitPrompt;
                case SetPiece.RiverRaid: return Cue.RaidPrompt;
                case SetPiece.Bakery: return Cue.FamilyBaker;
                case SetPiece.Shaman: return Cue.ShamanPrompt;
                case SetPiece.SleepingCamp: return SleepingCamp.Prompt;
                default: return Cue.BowSting;
            }
        }

        // The River raid needs captured pirates, The Pursuit wolves, the Bakery the Baker, the Shaman duel the fire caster, the
        // Sleeping camp the camp raiders; The Hunt can be switched off on its own (Gameplay.Hunt).
        private List<SetPiece> AvailableSetPieces()
        {
            var pieces = new List<SetPiece>();
            if (RiverRaid.FamilyOf(S.Bestiary.Templates.Families) != null) pieces.Add(SetPiece.RiverRaid);
            if (Pursuit.Family(S.Bestiary.Templates.Families) != null) pieces.Add(SetPiece.Pursuit);
            if (Bakery.FamilyOf(S.Bestiary.Templates.Families) != null) pieces.Add(SetPiece.Bakery);
            if (ShamanDuel.FamilyOf(S.Bestiary.Templates.Families) != null) pieces.Add(SetPiece.Shaman);
            if (SleepingCamp.FamilyOf(S.Bestiary.Templates.Families) != null) pieces.Add(SetPiece.SleepingCamp);
            if (S.Config.Hunt.Value) pieces.Add(SetPiece.Hunt);
            return pieces;
        }

        // The streak is never spoken: it is heard as the number of clinks.
        private void Clinks(int count)
        {
            int first = Rng.Next(Clips.CoinClinks.Length);
            for (int i = 0; i < count; i++)
                S.Announcer.Earcon(Clips.CoinClinks[(first + i) % Clips.CoinClinks.Length], Channel.Coins, 3f, i * ClinkSpacing);
        }

        // ---------------------------------------------------------------- patch entry points

        /// <summary>Patches 3 and 4. Reload passes the current level: it bypasses LoadScene.</summary>
        internal void OnLoadStarting(string target, bool reload)
        {
            if (SceneController.LevelLoading) return;   // the game drops this call
            S.Arena.OnLoadStarting(target);
            S.Places.Clear();   // the place belongs to the arena being left
            try
            {
                Levels.OnLoadStarting(target);
                if (!Active) return;
                if (reload && _m.Phase == RunPhase.Fighting)
                {
                    // PlayDeathSequence ran after all (patch 7 failed): summarize once the arena is back.
                    _gameLoad = true;
                    NoteDeath();
                    _m.PendingSummary = true;
                    Fire(RunTrigger.PlayerDied);
                }
                else if (!S.Arena.IsArena(target) && _m.Phase != RunPhase.Exiting)
                {
                    // Pause → Quit, or anything else leaving the arena: one exit door, the load proceeds.
                    _gameLoad = true;
                    Fire(RunTrigger.Quit);
                }
            }
            finally
            {
                // After the Quit above: Exiting despawns the live clones before their weapon copies are destroyed.
                S.Templates.Clear();
                S.Spawner.Clear();
            }
        }

        /// <summary>Patch 5: after the game's player reset, while LevelLoading is still true.</summary>
        internal void OnLevelLoaded()
        {
            _gameLoad = false;
            Levels.OnLevelLoaded();
            if (!Active) return;
            string scene = SceneController.CurrentLevel;
            if (_m.Phase == RunPhase.Exiting)
            {
                if (scene == GameManager.MainMenuScene) Fire(RunTrigger.MenuLoaded);
                else
                {
                    _menuLoadRequested = false;   // an arena load overtook the exit
                    R.Start(LoadMenu());
                }
                return;
            }
            if (_m.Phase != RunPhase.Loading || !S.Arena.IsArena(scene))
                throw new InvalidOperationException("unexpected level " + scene + " while " + _m.Phase);
            PrepareArena(scene);
            R.Start(LevelReadyAfterMixer(scene));
        }

        // ARCHITECTURE §6.3, in order.
        private void PrepareArena(string scene)
        {
            S.Arena.OnLevelLoaded();
            Scene s = SceneManager.GetSceneByName(scene);
            int late = S.Templates.CaptureNeverStarted(s);
            int strays = SweepStrays(s);
            Player p = PlayerManager.Player;
            S.Loadout.EnableAbilities();
            // Before any Combat switch: CombatEnd dereferences WeaponStats.sheath unguarded (critic §2.1).
            S.Loadout.ApplyKit(Run.Kit);
            S.Loadout.ApplyMagic(Run.FireSword, Run.FireWall, Run.HitMana, Run.BlockMana);
            // The hunt keeps the carry for the arena after it: the hunt's HP is the game's fresh one and is not carried on.
            if (_m.PendingHunt) Log.Info("hunt", "hunt scene loaded; HP carry " + Run.HpCarry + " kept for the next arena");
            else
            {
                if (Run.HpCarry > 0) PlayerAdapter.SetHitPoints(RunRules.Heal(Run.HpCarry, p.MaxHitPoints, RunRules.TravelHeal));
                Run.HpCarry = 0;
            }
            if (_resume != null) PlayerAdapter.SetHitPoints(_resume.HitPoints);
            if (_invincibleLeft > 0f)
            {
                _invincibleLeft = 0f;
                p.Invincible = false;
            }
            SyncCoin();
            Log.Info("arena", scene + ": " + late + " late templates, " + strays + " strays removed, roles "
                              + string.Join(", ", S.Templates.Roles.Select(r => r.ToString()).ToArray()));
        }

        // Anything registered in the arena that is not a mod clone (the capture prefix missed it, or failed).
        private int SweepStrays(Scene s)
        {
            int n = 0;
            foreach (BaseEnemy e in CombatAdapter.Enemies())
            {
                if (!e || e.gameObject.scene != s || S.Spawner.Live.Contains(e)) continue;
                CombatManager.RemoveFromCombat(e, false);
                Object.Destroy(e.gameObject);
                n++;
            }
            return n;
        }

        // MusicManager resets the mixer to Base about 0.5 s after the load (critic §2.1); start after it.
        private IEnumerator LevelReadyAfterMixer(string scene)
        {
            yield return R.Wait(LevelReadyDelay);
            if (!_m.PendingSummary && !_m.PendingHunt && S.Templates.Roles.Count == 0)
                throw new InvalidOperationException("no usable enemy template in " + scene);
            Fire(RunTrigger.LevelReady);
        }

        /// <summary>Patch 6: scene originals become templates before they join combat; mod clones pass once.</summary>
        internal bool OnCharacterStart(BaseEnemy e)
        {
            if (S.Spawner.ConsumeOwnMarker(e)) return true;
            // Backstop: a bestiary source scene's enemy that started before it was made inert never joins combat.
            if (Active && S.Bestiary.IsLoading(e.gameObject.scene))
            {
                S.Bestiary.Templates.Capture(e);
                Object.Destroy(e.gameObject);
                Log.Warn("bestiary", e.name + " started before its scene was made inert; captured and removed");
                return false;
            }
            if (!Active || e.gameObject.scene.name != S.Arena.PendingScene) return true;
            S.Templates.Capture(e);
            Object.Destroy(e.gameObject);
            return false;
        }

        /// <summary>Patch 7: the game's reload after death is replaced by the summary.</summary>
        internal bool OnDeathSequence()
        {
            if (!Active) return true;
            if (_m.Phase != RunPhase.Fighting)
            {
                if (_m.Phase != RunPhase.Exiting) FailSafe.Trip("death outside a wave (" + _m.Phase + ")");
                return false;
            }
            NoteDeath();
            _m.PendingSummary = S.Config.DeathSummary.Value == DeathSummaryMode.AfterReload;
            Fire(RunTrigger.PlayerDied);
            return false;
        }

        /// <summary>The lethal hit, seconds before the game's death sequence: quitting in between must not bring the run back.</summary>
        internal void OnDead()
        {
            if (!Practicing && !Run.Rush) S.SavedRun.Delete(Run.Id);
        }

        private void NoteDeath()
        {
            OnDead();   // a death no wave tick saw
            _death = _lastHit;
            _death.SecondsSinceLastBlock = Clock - Run.LastBlockTime;
        }

        /// <summary>Patch 8: streak and perfect-wave tracking; Second Wind on the lethal hit; the hit log.</summary>
        internal bool OnPlayerDamaged(Player p, int damage, bool critical)
        {
            bool untouchable = p.Invincible;
            bool applies = PlayerDamaged(p, damage);
            if (Active) Threats.OnDamaged(p, damage, critical, untouchable, applies);
            return applies;
        }

        private bool PlayerDamaged(Player p, int damage)
        {
            if (Active && _m.Phase == RunPhase.Hunt)
                return Pursuing ? _pursuit.OnDamaged(p, damage) : Raiding ? _raid.OnDamaged(p, damage)
                    : Baking ? _bakery.OnDamaged(p, damage) : Dueling ? _shaman.OnDamaged(p, damage)
                    : Sneaking ? _sleeping.OnDamaged(p, damage) : _hunt.OnDamaged(p, damage);
            if (!Active || _m.Phase != RunPhase.Fighting || damage <= 0 || p.Invincible || p.Dead) return true;
            Run.Streak.OnDamaged();
            Run.WaveDamaged = true;
            if (p.HitPoints - damage > 0 || !Run.SecondWind) return true;

            Run.SecondWind = false;
            PlayerAdapter.SetHitPoints(RunRules.Fraction(p.MaxHitPoints, RunRules.SecondWindHp));
            p.Invincible = true;
            _invincibleLeft = RunRules.SecondWindInvulnerableSeconds;
            // Sound only in the fight (deviation 93's rule); the camp or champion line names it afterwards.
            S.Announcer.PlayOneShot(S.Catalog.Get(Cue.Replay), Channel.Narrator);
            _secondWindSpent = true;
            if (Arena.CrowdBed) S.Music.CrowdReact(Cue.CrowdCheer);
            Log.Info("run", "second wind");
            return false;
        }

        /// <summary>Patch 9: what hit the player last, for the death tip.</summary>
        internal void OnPlayerHit(Weapon weapon)
        {
            if (Active && weapon) Threats.OnHit(weapon);
            if (!Active || _m.Phase != RunPhase.Fighting || !weapon) return;
            var attacker = weapon.Owner as BaseEnemy;
            _lastHit = new DeathContext
            {
                Projectile = weapon is WeaponProjectile,
                AttackerCharging = attacker && attacker.GetCharging(),
                AttackerCountering = attacker && EnemyAdapter.WasCountering(attacker),
            };
        }

        /// <summary>Patch 12: a ranged wind-up waits until no other attack or thrown weapon is live (Deviation 83).</summary>
        internal bool OnRangedAttack(BaseEnemy e) => !Active || Threats.MayDraw(e);

        /// <summary>Patch 13: an enemy's thrown weapon leaves only when it can be shielded (Deviation 83).</summary>
        internal bool OnShootProjectile(Vector3 pos, Character owner, WeaponRangedStats stats)
        {
            var e = owner as BaseEnemy;
            return !Active || !e || !stats || Threats.MayRelease(pos, e, stats);
        }

        /// <summary>Patch 16: one charge at a time, never into another live attack; a held-back one waits its turn, then walks in (Deviations 88, 130).</summary>
        internal bool OnCharge(BaseEnemy e, CombatManager.eSlot slot) => !Active || Threats.MayCharge(e, slot);

        /// <summary>Patch 15: a dropped charge-throw's shout is muted (Deviation 84).</summary>
        internal bool OnTalk(Character c) => !Active || Threats.MayTalk(c);

        /// <summary>Patch 14: what the shield stopped, for the log.</summary>
        internal void OnShield(Collider col)
        {
            if (Active && col) Threats.OnShield(col);
        }

        /// <summary>Patch 10: Showboat and Riposte.</summary>
        internal void OnEnemyDamaged(BaseEnemy e, bool critical)
        {
            if (Active && _m.Phase == RunPhase.Fighting) Wave.OnEnemyDamaged(e, critical);
        }

        /// <summary>
        /// Patch 11: no Reinforcements spawn during a run, except the hunt scene's own prey while The Hunt's clock runs.
        /// Its Update runs from scene activation, frames before OnLevelLoaded, and its unparented spawn lands in Init,
        /// where neither the capture prefix nor the sweep looks (HuntRound stops it, which destroys what it spawned).
        /// </summary>
        internal bool BlocksSpawners(Reinforcements r) => Active && !(r && r.gameObject.scene.name == Hunt.Scene && _hunt.Lets(r));

        /// <summary>Contingency C: every scene script of the arena stays frozen while a run is active.</summary>

        internal bool BlocksEvent(BaseEventLogic e)
        {
            if (!Active) return false;
            string level = SceneController.CurrentLevel;
            return S.Arena.IsArena(level) && e.gameObject.scene.name == level;
        }
    }
}
