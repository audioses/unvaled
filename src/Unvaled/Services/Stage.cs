using System;
using System.Collections.Generic;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Object = UnityEngine.Object;

namespace Unvaled.Services
{
    /// <summary>
    /// Plays scene beats (NEXT-MILESTONE §4.4) from their own emitters: placed or sliding relative to the player's
    /// facing when the beat starts, or on the player's narrator or shoulder source, or on a champion. Emitters live
    /// under the arena root, so the unload cleans up what StopAll did not. Knows nothing about runs.
    /// </summary>
    internal sealed class Stage
    {
        /// <summary>Whole seconds: AudioWrapper casts the fade to int before multiplying by 1000.</summary>
        public const float FadeSeconds = 1f;

        private sealed class Voice
        {
            public Beat Beat;
            public SoundEvent Sound;
            public GameObject Emitter;
            public Vector3 Origin, Forward;
            public float Age;
            public int GoId;
        }

        private readonly SoundCatalog _catalog;
        private readonly ArenaService _arena;
        private readonly Func<int> _minFree;
        private readonly List<Voice> _voices = new List<Voice>();

        public Stage(SoundCatalog catalog, ArenaService arena, Func<int> minFree)
        {
            _catalog = catalog;
            _arena = arena;
            _minFree = minFree;
        }

        public bool Busy => _voices.Count > 0;

        /// <summary>
        /// Starts <paramref name="b"/>; false when it is dropped: fewer than Audio.MinFreeWrappers voices free (telegraphs
        /// come first), no sound (a champion without a taunt), or no arena root.
        /// </summary>
        /// <param name="vital">The only cue of something the player must react to (a boss surfacing beside them): never dropped for voices.</param>
        public bool Play(Beat b, BaseEnemy champion = null, bool vital = false)
        {
            SoundEvent se = b.Event != null ? _catalog.Get(b.Event, SoundCatalog.IsNarratorEvent(b.Event))
                : champion && champion.VoiceSet ? champion.VoiceSet.taunt : null;
            string name = b.Event ?? "champion taunt";
            int free = AudioAdapter.FreeWrappers();
            Transform root = _arena.Root;
            if (!se || !root || (!vital && free < _minFree()) || (b.Source == BeatSource.Champion && !champion))
            {
                (vital ? (Action<string, string>)Log.Warn : Log.Info)("stage", "beat dropped: " + name + (se ? "" : " (no sound)") + (root ? "" : " (no arena root)") + ", " + free + " voices free");
                return false;
            }
            Transform player = PlayerManager.Player.SoundSource(Player.eSoundSources.Head);
            var v = new Voice
            {
                Beat = b,
                Sound = se,
                Emitter = new GameObject("VG_Stage " + name),
                Origin = player.position,
                Forward = Vector3.ProjectOnPlane(PlayerManager.Player.transform.forward, Vector3.up).normalized,
            };
            v.GoId = v.Emitter.GetInstanceID();   // unique like the game's own ids; no clash with the channels'
            v.Emitter.transform.SetParent(root, false);
            Transform follow = v.Emitter.transform;
            switch (b.Source)
            {
                case BeatSource.Narrator: follow = Channels.Emitter(Channel.Narrator); break;
                case BeatSource.Shepherd: follow = Channels.Emitter(Channel.Shepherd); break;
                case BeatSource.Champion: follow = champion.Head; break;
                default: Move(v, 0f); break;
            }
            SoundManager.PlaySound(se, v.GoId, follow, true, true);
            _voices.Add(v);
            return true;
        }

        /// <summary>Slides moving emitters; a beat that reached its MaxSeconds fades out, one that ended is let go.</summary>
        public void Tick(float dt)
        {
            for (int i = _voices.Count - 1; i >= 0; i--)
            {
                Voice v = _voices[i];
                v.Age += dt;
                if (v.Beat.Source == BeatSource.Moving) Move(v, Mathf.Clamp01(v.Age / v.Beat.MaxSeconds));
                bool playing = SoundManager.IsSoundPlaying(v.Sound, v.GoId);
                if (playing && v.Age < v.Beat.MaxSeconds) continue;
                if (playing) SoundManager.StopSound(v.Sound, v.GoId, FadeSeconds);
                Release(v);
                _voices.RemoveAt(i);
            }
        }

        /// <summary>A skip or a phase change: every scene sound fades out at once.</summary>
        public void StopAll()
        {
            foreach (Voice v in _voices)
            {
                SoundManager.StopSound(v.Sound, v.GoId, FadeSeconds);
                Release(v);
            }
            _voices.Clear();
        }

        // The wrapper stops following a destroyed transform and fades where it last was.
        private static void Release(Voice v)
        {
            if (v.Emitter) Object.Destroy(v.Emitter);
        }

        private static void Move(Voice v, float t)
        {
            Beat b = v.Beat;
            float bearing = b.Source == BeatSource.Moving ? Mathf.LerpAngle(b.Bearing, b.ToBearing, t) : b.Bearing;
            float distance = b.Source == BeatSource.Moving ? Mathf.Lerp(b.Distance, b.ToDistance, t) : b.Distance;
            v.Emitter.transform.position = v.Origin + Quaternion.Euler(0f, bearing, 0f) * v.Forward * distance;
        }
    }
}
