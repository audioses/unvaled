using System;
using System.Collections.Generic;
using System.Linq;
using Unvaled.Core;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>The setup chain's picks, remembered for the session (DESIGN §4.2).</summary>
    internal sealed class SetupPicks
    {
        /// <summary>-1 until the chain first opens; then the game's own difficulty is the starting pick.</summary>
        public int Difficulty = -1;
        public Kit Kit = new Kit(Default(GearSlot.Weapon), Default(GearSlot.Armour), Default(GearSlot.Shield));
        public MagicTrack Magic = MagicTrack.Earn;
        public int MagicTier = MagicTraining.DefaultTier;
        /// <summary>NEXT-MILESTONE §2: on by default, the player asked for volley openings (§8.2).</summary>
        public bool Volleys = true;
        /// <summary>MILESTONE-3 §3.1: the top menu's "Chaos run" (Start clears it); Again and Personal best keep it.</summary>
        public bool Chaos;
        /// <summary>The top menu's Practice target and tier (null: a normal run; Start and Chaos run clear it, Again keeps it).</summary>
        public PracticeTarget Practice;
        public int PracticeTier = 1;
        /// <summary>Deviation 136: the weapon starter's name, whose branch a Rush climbs (null: the first holding the weapon).</summary>
        public string Branch;

        public void Set(GearSlot slot, string asset)
        {
            if (slot == GearSlot.Weapon) Kit.Weapon = asset;
            else if (slot == GearSlot.Armour) Kit.Armour = asset;
            else Kit.Shield = asset;
        }

        private static string Default(GearSlot s) => Gear.Setup.First(o => o.Slot == s).Asset;
    }

    /// <summary>
    /// DESIGN §4.1–4.2: F9 / R3 in the main menu opens the Unvaled menu; Start leads through difficulty, weapon,
    /// shield, armour, magic (and a training tier, NEXT-MILESTONE §3.1), bow (§2) to Go. Ready at any step of the chain starts the run with the current picks.
    /// </summary>
    internal sealed class GauntletMenu
    {
        private readonly RunController _run;
        private bool _inChain;

        public GauntletMenu(RunController run) { _run = run; }

        /// <summary>Main menu after "press any key", nothing else open, no load or save in progress.</summary>
        public static bool MainMenuFree() =>
            GameManager.GameState == GameManager.GameStates.InMainMenu && GameManager.ActiveUser != GameManager.USER_NONE
            && !SceneController.LevelLoading && !PlatformManager.Loading && !PlatformManager.Saving
            && InputManager.PriorityActive(InputPriority.UI) && AudioMenu.Current == null;

        public void TickIdle()
        {
            if (MainMenuFree() && _run.S.Input.Tapped(ModAction.OpenMenu)) _run.Fire(RunTrigger.OpenSetup);
        }

        public void TickSetup()
        {
            if (!_inChain) return;
            if (_run.S.Input.Tapped(ModAction.Ready)) Go();
        }

        /// <summary>The startup checks failed: the menu opens to the error sting and offers only Back.</summary>
        public static void TickDegraded(ModServices s)
        {
            if (!MainMenuFree() || !s.Input.Tapped(ModAction.OpenMenu)) return;
            Utterance title = Lines.Narrator();
            foreach (Cue c in Clips.ErrorSting) title.Clip(c);
            title.Text("Unvaled could not start. Details are in the BepInEx log.");
            AudioMenu.List(title, new List<MenuEntry> { Entry(Cue.MenuBack, "Back", CloseCurrent) }, CloseCurrent);
        }

        private static void CloseCurrent() => AudioMenu.Current?.Close();

        private static MenuEntry Entry(Cue label, string text, Action confirm) =>
            new MenuEntry { Label = Lines.Narrator().Clip(label).Text(text), OnConfirm = confirm };

        public void OpenTop()
        {
            _inChain = false;
            var entries = new List<MenuEntry>
            {
                Entry(Cue.MenuStart, "Start", () => Begin(false)),
                // MILESTONE-3 §3.1: no game clip names it, so its label is text only (as the Go step's).
                new MenuEntry { Label = Lines.Narrator().Text("Chaos run"), OnConfirm = () => Begin(true) },
                // Deviation 123: one endless fight, no waves; text only, as Chaos run.
                new MenuEntry { Label = Lines.Narrator().Text("Rush"), OnConfirm = () => Begin(false, true) },
                new MenuEntry { Label = Lines.Narrator().Text("Practice"), OnConfirm = PracticeStep },
                new MenuEntry { Label = Lines.Narrator().Text("Level select"), OnConfirm = ChapterStep },
                Entry(Cue.MenuPersonalBest, "Personal best", SpeakBest),
                Entry(Cue.MenuBack, "Back", Cancel),
            };
            RunSave saved = _run.S.SavedRun.Load();
            if (saved != null) entries.Insert(0, ContinueEntry(saved));
            AudioMenu.List(Lines.Narrator().Clip(Cue.GauntletTitle).Text("Unvaled."), entries, Cancel);
        }

        private MenuEntry ContinueEntry(RunSave saved) => new MenuEntry
        {
            Label = Lines.Narrator().Text(Phrases.Continue(saved)),
            OnConfirm = () =>
            {
                AudioMenu.Current?.Close();
                _run.StartRun(saved);
            },
        };

        // One saved run: a new one takes its place at its first camp, so the player is asked first. A rush saves nothing.
        private void Begin(bool chaos, bool rush = false)
        {
            RunSave saved = rush ? null : _run.S.SavedRun.Load();
            if (saved == null) { Setup(chaos, rush); return; }
            AudioMenu.List(Lines.Narrator().Text("A new run replaces your saved one."), new List<MenuEntry>
            {
                new MenuEntry { Label = Lines.Narrator().Text("New run"), OnConfirm = () => Setup(chaos, rush) },
                ContinueEntry(saved),
            }, OpenTop);
        }

        private void Setup(bool chaos, bool rush)
        {
            _run.Setup.Chaos = chaos;
            _run.S.Config.Rush.Value = rush;
            _run.Setup.Practice = null;
            DifficultyStep();
        }

        // Practice: one arena, set piece or boss at a picked tier, started at once with the setup chain's remembered picks.
        private void PracticeStep()
        {
            List<PracticeTarget> targets = Practice.Targets(UnityEngine.Application.CanStreamedLevelBeLoaded);
            AudioMenu.List(Lines.Narrator().Text("Pick a target."),
                           targets.Select(t => new MenuEntry { Label = Lines.Narrator().Text(t.Name), OnConfirm = () => PracticeTierStep(t) }).ToList(),
                           OpenTop, Math.Max(0, targets.FindIndex(t => t.Name == _run.Setup.Practice?.Name)));
        }

        private void PracticeTierStep(PracticeTarget target)
        {
            SetupPicks picks = _run.Setup;
            int[] tiers = Practice.Tiers(target);
            List<MenuEntry> entries = tiers.Select(tier => new MenuEntry
            {
                Label = Lines.Narrator().Tier(tier).Text("Tier " + tier + "."),
                OnConfirm = () =>
                {
                    picks.Practice = target;
                    picks.PracticeTier = tier;
                    Go();
                },
            }).ToList();
            AudioMenu.List(Lines.Narrator().Text("Pick a tier."), entries, PracticeStep, Math.Max(0, Array.IndexOf(tiers, picks.PracticeTier)));
        }

        // Level select (Deviation 120): a chapter, then a level, each with the game's own spoken label where it has one.
        private int _chapter = 1;
        private string _level, _levelWeapon, _levelArmour;   // the gear: null = the story's own

        private static Utterance Label(string clip, string text) => Lines.Narrator().Clips(clip == null ? null : new[] { clip }).Text(text);

        private void ChapterStep()
        {
            int[] chapters = StoryLevels.ChapterOrder;
            AudioMenu.List(Lines.Narrator().Text("Pick a chapter."),
                           chapters.Select(c => new MenuEntry { Label = Label(StoryLevels.ChapterClip(c), StoryLevels.ChapterName(c)), OnConfirm = () => LevelStep(c) }).ToList(),
                           OpenTop, Math.Max(0, Array.IndexOf(chapters, _chapter)));
        }

        private void LevelStep(int chapter)
        {
            _chapter = chapter;
            StoryLevel[] levels = StoryLevels.InChapter(chapter);
            AudioMenu.List(Lines.Narrator().Text("Pick a level."),
                           levels.Select(l => new MenuEntry { Label = Label(l.Clip, l.Name), OnConfirm = () => LevelGearStep(l) }).ToList(),
                           ChapterStep, Math.Max(0, Array.FindIndex(levels, l => l.Scene == _level)));
        }

        // Forum wish: a level with gear of your choice. The tutorials and chapter 1 set their own kit, so they start at once.
        private void LevelGearStep(StoryLevel level)
        {
            if (StoryLevels.Gear(level) == null) { Play(level); return; }
            _level = level.Scene;   // Escape goes back to it in its list
            GearList("weapon", StoryLevels.Weapons, _levelWeapon, () => LevelStep(_chapter), weapon =>
            {
                _levelWeapon = weapon;
                GearList("armour", StoryLevels.Armours, _levelArmour, () => LevelGearStep(level), armour =>
                {
                    _levelArmour = armour;
                    Play(level);
                });
            });
        }

        private void GearList(string what, string[] assets, string last, Action back, Action<string> pick)
        {
            var items = new List<ItemStats> { null };
            items.AddRange(assets.Select(a => _run.S.Loadout.Find(a)).Where(i => i));
            AudioMenu.List(Lines.Narrator().Text("Pick your " + what + "."),
                           items.Select(i => new MenuEntry
                           {
                               Label = i ? Lines.Narrator().Item(i).Text(Capitalize(Lines.NameOf(i)) + ".") : Lines.Narrator().Text("The story's " + what + "."),
                               OnConfirm = () => pick(i ? i.name : null),
                           }).ToList(),
                           back, Math.Max(0, items.FindIndex(i => i && i.name == last)));
        }

        private void Play(StoryLevel level)
        {
            _level = level.Scene;
            _run.Fire(RunTrigger.CancelSetup);   // closes this menu; the session holds the main menu's input while it loads
            _run.Levels.Start(level, _levelWeapon, _levelArmour);
        }

        private void Cancel()
        {
            _run.S.Announcer.SayNow(Lines.Narrator().Clip(Cue.MenuBack).Text("Unvaled menu closed."));
            _run.Fire(RunTrigger.CancelSetup);
        }

        private void DifficultyStep()
        {
            _inChain = true;
            SetupPicks picks = _run.Setup;
            if (picks.Difficulty < 0) picks.Difficulty = (int)CombatManager.Difficulty;
            DifficultyOption[] options = Menus.Difficulties;
            List<MenuEntry> entries = options.Select(o => Entry(o.Label, o.Name, () =>
            {
                picks.Difficulty = o.Difficulty;
                _run.S.Announcer.Say(Lines.Narrator().Clip(o.Confirm).Text(Capitalize(o.Name) + "."));
                WeaponStep();
            })).ToList();
            AudioMenu.List(Lines.Narrator().Clip(Cue.DifficultyPrompt).Text("Pick a difficulty."), entries, OpenTop, Array.IndexOf(options, Menus.ForDifficulty(picks.Difficulty)));
        }

        // Four starters (a Rush adds the short sword), so a list (up and down arrow, Enter), not a left/right choice.
        private void WeaponStep()
        {
            SetupOption[] options = Gear.Setup.Where(o => o.Slot == GearSlot.Weapon && (Rushing || !o.RushOnly)).ToArray();
            List<MenuEntry> entries = options.Select(o => Entry(o.Label, Capitalize(o.Name) + ".", () =>
            {
                _run.Setup.Set(GearSlot.Weapon, o.Asset);
                _run.Setup.Branch = o.Name;
                _run.S.Announcer.Say(Lines.Narrator().Clip(o.Selected).Text(Capitalize(o.Name) + "."));
                ShieldStep();
            })).ToList();
            int last = Array.FindIndex(options, o => o.Asset == _run.Setup.Kit.Weapon && o.Name == _run.Setup.Branch);
            if (last < 0) last = Array.FindIndex(options, o => o.Asset == _run.Setup.Kit.Weapon);
            AudioMenu.List(Lines.Narrator().Clip(Cue.WeaponPrompt).Text("Pick your weapon."), entries, DifficultyStep, Math.Max(0, last));
        }

        private void ShieldStep() => SlotStep(GearSlot.Shield, Cue.ShieldPrompt, "shield", ArmourStep, WeaponStep);

        private void ArmourStep() => SlotStep(GearSlot.Armour, Cue.ArmourPrompt, "armour", MagicStep, ShieldStep);

        // Gear.Setup lists each slot's left option first. Live speech is not spatial, so its text names the side.
        private void SlotStep(GearSlot slot, Cue prompt, string what, Action next, Action back)
        {
            SetupOption[] options = Gear.Setup.Where(o => o.Slot == slot).ToArray();
            AudioMenu.Choice(new Utterance(Channel.Keep).Clip(options[0].Label).Text("Left arrow, " + options[0].Name + "."),
                             new Utterance(Channel.Coins).Clip(options[1].Label).Text("Right arrow, " + options[1].Name + "."), side =>
            {
                SetupOption o = options[side == Side.Left ? 0 : 1];
                _run.Setup.Set(slot, o.Asset);
                _run.S.Announcer.Say(Lines.Narrator().Clip(o.Selected).Text(Capitalize(o.Name) + "."));
                next();
            }, prompt: Lines.Narrator().Clip(prompt).Text("Pick your " + what + "."), enterRepeats: true, onBack: back);
        }

        private void MagicStep()
        {
            SetupPicks picks = _run.Setup;
            List<MenuEntry> entries = Menus.Magic.Select(o =>
            {
                Func<Utterance> label = () =>
                {
                    Utterance u = Lines.Narrator();
                    foreach (Cue c in o.Labels) u.Clip(c);
                    return u;
                };
                return new MenuEntry
                {
                    Label = label().Text(Capitalize(o.Name) + "."),
                    OnConfirm = () =>
                    {
                        picks.Magic = o.Track;
                        _run.S.Announcer.Say(label().Text(Capitalize(o.Name) + "."));
                        if (MagicTraining.Trains(o.Track)) TierStep();
                        else AfterMagic();
                    },
                };
            }).ToList();
            AudioMenu.List(Lines.Narrator().Clip(Cue.MagicPrompt).Text("Pick your magic."), entries, ArmourStep,
                           Array.IndexOf(Menus.Magic, Menus.ForTrack(picks.Magic)));
        }

        // The trained spells and both relics start at this tier (NEXT-MILESTONE §3.2).
        private void TierStep()
        {
            SetupPicks picks = _run.Setup;
            bool flame = MagicTraining.HasFlame(picks.Magic);
            var entries = new List<MenuEntry>();
            for (int t = 1; t <= RunRules.MaxMagicTier; t++)
            {
                int tier = t;
                entries.Add(new MenuEntry
                {
                    Label = Lines.Narrator().Tier(tier).Text(Phrases.TrainingTier(tier, flame)),
                    OnConfirm = () =>
                    {
                        picks.MagicTier = tier;
                        _run.S.Announcer.Say(Lines.Narrator().Tier(tier).Text("Tier " + tier + "."));
                        AfterMagic();
                    },
                });
            }
            AudioMenu.List(Lines.Narrator().Clip(Cue.MagicPrompt).Text("Pick a training tier."), entries, MagicStep, picks.MagicTier - 1);
        }

        private static string Capitalize(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

        // Rush has no volley openings and no set pieces: its chain skips the bow and set-piece steps.
        private bool Rushing => _run.S.Config.Rush.Value;

        private void AfterMagic()
        {
            if (Rushing) PressureStep();
            else BowStep();
        }

        private void BeforeBow()
        {
            if (MagicTraining.Trains(_run.Setup.Magic)) TierStep();
            else MagicStep();
        }

        private void AfterPressure()
        {
            if (Rushing) GoStep();
            else SetPiecesStep();
        }

        // NEXT-MILESTONE §2: volley openings (default) or no bow at all.
        private void BowStep()
        {
            SetupPicks picks = _run.Setup;
            Func<bool, Cue, string, string, MenuEntry> entry = (on, label, name, detail) => new MenuEntry
            {
                Label = Lines.Narrator().Clip(label).Text(name + ". " + detail),
                OnConfirm = () =>
                {
                    picks.Volleys = on;
                    _run.S.Announcer.Say(Lines.Narrator().Clip(label).Text(name + "."));
                    PressureStep();
                },
            };
            AudioMenu.List(Lines.Narrator().Clip(Cue.BowPrompt).Text("Pick your bow."),
                           new List<MenuEntry>
                           {
                               entry(true, Cue.BowSting, "Volley openings", "The first wave in each arena opens with your bow, except in the first arena of each tier."),
                               entry(false, Cue.MenuAccept, "Bow off", "Sword only in the arenas."),
                           },
                           BeforeBow, picks.Volleys ? 0 : 1);
        }

        // Playtest: Gameplay.Pressure and Gameplay.SetPieces were config-only, so the player never found them. These steps
        // write the config entries, so the last pick is remembered as the other steps' are.
        private MenuEntry Option(string name, string detail, Action pick) => new MenuEntry
        {
            Label = Lines.Narrator().Text(name + ". " + detail),
            OnConfirm = () =>
            {
                pick();
                _run.S.Announcer.Say(Lines.Narrator().Clip(Cue.MenuAccept).Text(name + "."));
            },
        };

        private void PressureStep()
        {
            var cfg = _run.S.Config.Pressure;
            AudioMenu.List(Lines.Narrator().Text("Pick the pressure."),
                           new List<MenuEntry>
                           {
                               Option("Rising", "The game's own pace first. From tier 3, or tier 2 on hard, attacks come faster and from two sides at once.",
                                      () => { cfg.Value = PressureMode.Auto; AfterPressure(); }),
                               Option("Always", "Faster attacks from two sides at once, from the first wave.", () => { cfg.Value = PressureMode.Always; AfterPressure(); }),
                               Option("Calm", "The game's own pace all run.", () => { cfg.Value = PressureMode.Off; AfterPressure(); }),
                           },
                           Rushing ? (Action)BeforeBow : BowStep, cfg.Value == PressureMode.Always ? 1 : cfg.Value == PressureMode.Off ? 2 : 0);
        }

        private void SetPiecesStep()
        {
            var cfg = _run.S.Config.SetPieces;
            AudioMenu.List(Lines.Narrator().Text("Set pieces between tiers?"),
                           new List<MenuEntry>
                           {
                               Option("Set pieces on", "River raid, chase, bakery, shaman, sleeping camp or hunt, one picked for you.",
                                      () => { cfg.Value = true; GoStep(); }),
                               Option("Set pieces off", "Straight on to the next tier.", () => { cfg.Value = false; GoStep(); }),
                           },
                           PressureStep, cfg.Value ? 0 : 1);
        }

        private void GoStep()
        {
            AudioMenu.List(Lines.Narrator().Clip(Cue.ReadyPrompt).Text("All set."),
                           new List<MenuEntry> { new MenuEntry { Label = Lines.Narrator().Text("Enter starts the run, Escape goes back."), OnConfirm = Go } },
                           Rushing ? (Action)PressureStep : SetPiecesStep);
        }

        private void Go()
        {
            _inChain = false;
            AudioMenu.Current?.Close();
            _run.StartRun();
        }

        // DESIGN §4.1: the best for the last-used difficulty, named first so the number has a context.
        private void SpeakBest()
        {
            RecordBook book = _run.Records;
            RunEntry last = book.recent != null && book.recent.Length > 0 ? book.recent[book.recent.Length - 1] : null;
            int difficulty = last != null ? last.difficulty : _run.Setup.Difficulty >= 0 ? _run.Setup.Difficulty : (int)CombatManager.Difficulty;
            SetupPicks picks = _run.Setup;   // trained runs keep their own bests: read the ones for the magic picked now
            MagicTrack magic = picks.Magic;
            int magicTier = picks.MagicTier;
            bool chaos = picks.Chaos, rush = Rushing && !chaos;
            if (last != null && picks.Difficulty < 0)   // nothing picked since the game started: the last run's own kind
            {
                string tag = last.magic ?? "";
                magic = MagicTraining.Picked(tag, out magicTier);
                chaos = tag.EndsWith(ChaosDirector.TagSuffix, StringComparison.Ordinal);
                rush = tag.EndsWith(Rush.TagSuffix, StringComparison.Ordinal);
            }
            Depth? best = book.Best(difficulty, MagicTraining.Tag(magic, magicTier) + (chaos ? ChaosDirector.TagSuffix : rush ? Rush.TagSuffix : ""));
            DifficultyOption option = Menus.ForDifficulty(difficulty);
            string kind = Phrases.RecordKind(option.Name, magic, magicTier, chaos, rush);
            Utterance u = Lines.Narrator().Clip(option.Label);
            if (best.HasValue && rush) u.Text("Best on " + kind + ": " + Phrases.Count(Rush.Kills(best.Value), "kill", "kills") + ".");
            else if (best.HasValue)
            {
                Depth d = best.Value;
                u.Text("Best on " + kind + ": tier " + d.Tier + ", round " + d.Round + " of " + _run.ConfiguredRounds
                       + ", wave " + d.Wave + " of " + RunRules.WavesPerRound + ".").Depth(d, _run.ConfiguredRounds);
            }
            else u.Text("No record on " + kind + " yet.").Clip(Cue.MenuEnd);
            _run.S.Announcer.Say(u);
        }
    }
}
