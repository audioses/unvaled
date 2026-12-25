using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>The endless arena mode (DESIGN §2–§12). Requires the save guard; RunController drives everything.</summary>
    internal sealed class GauntletFeature : Feature
    {
        private readonly ModServices _s;
        private readonly RunController _run;
        private MethodBase[] _targets = new MethodBase[0];

        public GauntletFeature(ModServices s)
        {
            _s = s;
            _run = new RunController(s);
        }

        public override string Id => "gauntlet";

        public override string[] Requires => new[] { "saveguard" };

        // Every handle GameAccess resolves except the cutscene skipper's own (sequencer and event-logic members) and the
        // main menu item's (patch 17 is skipped without them); patch C's target only counts when the contingency is on.
        public override string[] RequiredMembers
        {
            get
            {
                GameAccess.Validate();
                return GameAccess.Missing.Where(k => !IsCutsceneOnly(k) && !GameAccess.IsMainMenuKey(k)).ToArray();
            }
        }

        private bool IsCutsceneOnly(string key)
        {
            if (key == "BaseEventLogic.Update") return !_s.Config.HardEventKillSwitch.Value;
            return GameAccess.IsCutsceneKey(key);
        }

        protected internal override MethodBase[] PatchedTargets => _targets;

        protected internal override void Patch(Harmony h)
        {
            GauntletPatches.Run = _run;
            _targets = GauntletPatches.Apply(h, _s.Config.HardEventKillSwitch.Value);
        }

        public override void Tick(float dt) => _run.Tick(dt);
    }
}
