using System.Collections.Generic;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// Deviation 147: the Guardian's and the General's side swipes make no sound of their own. In the story a scene event
    /// (Event_SwingFromLeft and _SwingFromRight) plays one when the first swipe winds up; an arena runs no scene events, so
    /// this plays it, on the player's head as there.
    /// </summary>
    internal sealed class SwipeSounds
    {
        private readonly RunController _run;
        private readonly Dictionary<BaseEnemy, SoundEvent> _swiping = new Dictionary<BaseEnemy, SoundEvent>();
        private int _fromLeft;

        public SwipeSounds(RunController run) { _run = run; }

        public void Reset()
        {
            _swiping.Clear();
            _fromLeft = FromLeft;
        }

        // The weapon goes to the player's left and swings right: the game counts that as "Right".
        private static int FromLeft => PlayerManager.ReactionCount(PlayerManager.eReactEvent.EnemyBeginSideSwipeAttackRight);

        public void Tick(IEnumerable<Foe> foes)
        {
            int count = FromLeft;
            bool left = count != _fromLeft;
            _fromLeft = count;
            foreach (Foe f in foes)
            {
                BaseEnemy e = f.Enemy;
                if (!e) continue;
                bool on = EnemyAdapter.SideSwiping(e);
                if (_swiping.TryGetValue(e, out SoundEvent se) == on) continue;
                if (on)
                {
                    string name = Bosses.SwipeSound(e.WeaponStats.name, left);
                    if (name == null) continue;   // its weapon has a swing sound
                    _swiping[e] = se = _run.S.Catalog.Get(name);
                    SoundManager.PlaySound(se, e.GetInstanceID(), PlayerManager.Player.SoundSource(Player.eSoundSources.Head));
                    Log.Info("wave", "side swipe: " + f.Name + " from the " + (left ? "left" : "right") + ", " + name);
                }
                else
                {
                    _swiping.Remove(e);
                    if (e.Dead) SoundManager.StopSound(se, e.GetInstanceID(), Stage.FadeSeconds);   // the swing still to come never will
                }
            }
        }
    }
}
