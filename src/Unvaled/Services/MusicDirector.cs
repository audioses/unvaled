using System;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// The music ladder and the Pit crowd (DESIGN §11). There is no music state in this game: tracks are looping
    /// events swapped on the Music channel (audio-ui §5).
    /// </summary>
    internal sealed class MusicDirector
    {
        // AudioWrapper casts the fade to int before *1000, so only whole seconds fade at all.
        private const float FadeSeconds = 2f;
        private const string MixerGroup = "MainMixerSnapshots";

        private readonly SoundCatalog _catalog;
        private readonly Func<MusicMode> _mode;
        private SoundEvent _track, _bed;

        public MusicDirector(SoundCatalog catalog, Func<MusicMode> mode)
        {
            _catalog = catalog;
            _mode = mode;
        }

        public void Play(Cue track)
        {
            MusicMode mode = _mode();
            bool camp = track == Cue.MusicCamp || track == Cue.MusicNewTier;
            if (mode == MusicMode.Off || (mode == MusicMode.CampOnly && !camp))
            {
                Stop();
                return;
            }
            SoundEvent next = _catalog.Get(track);
            int go = Channels.GoId(Channel.Music);
            if (next == _track && SoundManager.IsSoundPlaying(next, go)) return;
            Stop();
            SoundManager.PlaySound(next, go, Channels.Emitter(Channel.Music));
            _track = next;
        }

        public void Stop()
        {
            if (_track != null) SoundManager.StopSound(_track, Channels.GoId(Channel.Music), FadeSeconds);
            _track = null;
        }

        /// <summary>Stops the level's own MUSIC_* wrappers; the arena's scripts that would restart them are off.</summary>
        public void StopLevelMusic()
        {
            int ours = Channels.GoId(Channel.Music);
            foreach (AudioWrapper w in AudioAdapter.Wrappers())
            {
                if (w && w.IsSoundPlaying() && w.goID != ours && w.SoundEvent
                    && w.SoundEvent.name.StartsWith("MUSIC_", StringComparison.Ordinal))
                    w.StopSound(FadeSeconds);
            }
        }

        /// <summary>The Pit's crowd bed. The scene's own crowd is driven by its (disabled) story scripts (critic C5).</summary>
        public void Crowd(bool bed)
        {
            int go = Channels.GoId(Channel.Crowd);
            if (bed)
            {
                SoundEvent se = _catalog.Get(Cue.CrowdBed);
                if (!SoundManager.IsSoundPlaying(se, go)) SoundManager.PlaySound(se, go, Channels.Emitter(Channel.Crowd));
                _bed = se;
            }
            else if (_bed != null)
            {
                SoundManager.StopSound(_bed, go, FadeSeconds);
                _bed = null;
            }
        }

        /// <summary>A one-shot cheer or jeer; dropped when the sound pool is tight, telegraphs come first.</summary>
        public void CrowdReact(Cue c)
        {
            if (AudioAdapter.FreeWrappers() < Announcer.MinFreeForCrowd) return;
            SoundManager.PlaySound(_catalog.Get(c), Channels.GoId(Channel.Crowd), Channels.Emitter(Channel.Crowd));
        }

        public void SetMixer(string snapshot)
        {
            AkSoundEngine.SetState(MixerGroup, snapshot);
            Log.Debug("music", "mixer " + snapshot);
        }
    }
}
