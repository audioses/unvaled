using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unvaled.Core;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// DESIGN §4.5: the frozen opening group announces itself from where it stands, left to right, 0.5 s apart, in
    /// its own voices. Elites add their trait signature; the champion comes last and barks twice. At most 8 s.
    /// </summary>
    internal sealed class RollCall
    {
        public const float MaxSoundSeconds = 4f;

        private readonly RunController _run;
        private BaseEnemy _speaker;
        private SoundEvent _sound;

        public RollCall(RunController run) { _run = run; }

        /// <param name="championSecondBark">false after the champion's entrance scene, whose signature it would repeat.</param>
        public IEnumerator Run(IReadOnlyList<Foe> opening, bool championSecondBark = true)
        {
            var budget = new RollCallBudget();
            int championSecond = championSecondBark && opening.Any(f => f.Order.Champion) ? 1 : 0;
            for (int i = 0; i < opening.Count && !budget.Exhausted; i++)
            {
                Foe f = opening[i];
                if (!f.Alive) continue;
                BaseEnemy e = f.Enemy;
                VoiceSet v = e.VoiceSet;
                int owed = opening.Count - 1 - i;

                SoundEvent bark = FirstOf(v.found, v.discover, v.taunt);
                float start = budget.Elapsed;
                yield return Play(e, bark ? bark : Draw(e), budget);
                budget.Barked(budget.Elapsed - start);

                TraitDef trait = f.Order.TraitId != null ? Traits.ById(f.Order.TraitId) : null;
                if (trait != null)
                {
                    List<SoundEvent> signature = trait.Signature.Select(c => SoundFor(e, c)).Where(s => (bool)s).ToList();
                    // Signatures rank below every first bark and below the champion's second one.
                    if (budget.Allows(signature.Count, owed + championSecond))
                        foreach (SoundEvent s in signature) yield return Play(e, s, budget);
                }
                if (f.Order.Champion && championSecondBark && v.taunt && bark != v.taunt && budget.Allows(1, 0))
                    yield return Play(e, v.taunt, budget);
                if (i < opening.Count - 1) yield return Gap(budget);
            }
            _speaker = null;
        }

        /// <summary>Ready skipped the briefing: cut the bark in progress.</summary>
        public void Stop()
        {
            if (_speaker && _sound) SoundManager.StopSound(_sound, _speaker.GetInstanceID());
            _speaker = null;
        }

        // Played as the enemy's own sound, from its head, like Talk does.
        private IEnumerator Play(BaseEnemy e, SoundEvent se, RollCallBudget budget)
        {
            if (!se || !e || e.Dead) yield break;
            int id = e.GetInstanceID();
            _speaker = e;
            _sound = se;
            SoundManager.PlaySound(se, id, e.Head);
            for (float t = 0f; t < MaxSoundSeconds; t += _run.R.Dt)
            {
                yield return null;
                budget.Tick(_run.R.Dt);
                if (budget.Exhausted)
                {
                    Stop();
                    yield break;
                }
                if (!e || !SoundManager.IsSoundPlaying(se, id)) break;
            }
            _speaker = null;
        }

        private IEnumerator Gap(RollCallBudget budget)
        {
            for (float t = 0f; t < RollCallBudget.Gap && !budget.Exhausted; t += _run.R.Dt)
            {
                yield return null;
                budget.Tick(_run.R.Dt);
            }
        }

        private static SoundEvent Draw(BaseEnemy e) => e.WeaponStats ? e.WeaponStats.draw : null;

        private static SoundEvent FirstOf(params SoundEvent[] candidates) => candidates.FirstOrDefault(s => (bool)s);

        /// <summary>One sound slot of a trait signature, taken from the enemy's own weapon, armour or voice.</summary>
        private static SoundEvent SoundFor(BaseEnemy e, Capability c)
        {
            VoiceSet v = e.VoiceSet;
            switch (c)
            {
                case Capability.Parry: return e.WeaponStats ? e.WeaponStats.parry : null;
                case Capability.CounterVoice: return v.counterAttack;
                case Capability.ChargeVoice: return v.charge;
                case Capability.ArmourImpacts: return e.armourSet.MeleeImpacts?.FirstOrDefault(s => (bool)s);
                case Capability.ChangePosition: return e.armourSet.changePosition;
                case Capability.PreComboVoice: return v.preComboAttack;
                case Capability.TauntVoice: return v.taunt;
                default: return null;
            }
        }
    }
}
