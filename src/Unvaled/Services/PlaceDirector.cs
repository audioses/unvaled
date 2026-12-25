using System;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// Deviation 129: a sound place laid over the loaded arena. Its ambience loop replaces the level's own AMB_ loops, and
    /// its reverb room goes on every game sound: AudioWrapper sets a sound's aux sends from the room triggers it stands
    /// in, each Update, so the place sets them again each LateUpdate and wins. Music, beds, menu clips and the mod's
    /// own channels stay dry. Deviation 138: its ground replaces the level's LocationType, so every step, fall and drop
    /// (the player's and the enemies') is heard on it.
    /// </summary>
    internal sealed class PlaceDirector
    {
        private const int BedGo = 0x7A1100F0;   // clear of Channels.GoId's range
        private const float FadeSeconds = 3f;   // whole seconds only (AudioWrapper casts the fade to int)

        private readonly SoundCatalog _catalog;
        private readonly AkAuxSendArray _wet = new AkAuxSendArray(), _dry = new AkAuxSendArray();
        private SoundEvent _bed;
        private uint _room;
        private LocationType _levelGround;   // the arena's own, back on Clear

        public PlaceDirector(SoundCatalog catalog) { _catalog = catalog; }

        public PlaceDef Current { get; private set; }

        /// <summary>Crossfades to <paramref name="p"/>'s loop; its room comes in now, or later through <see cref="SwitchRoom"/>.</summary>
        public void Enter(PlaceDef p, bool roomNow = true)
        {
            if (p == null) { Clear(); return; }
            StopLevelBeds();
            if (Current == null) _levelGround = GameManager.LocationType;
            GameManager.LocationType = (LocationType)(int)p.Ground;
            SoundEvent next = _catalog.Get(p.Bed);
            if (_bed) SoundManager.StopSound(_bed, BedGo, FadeSeconds);
            SoundManager.PlaySound(next, BedGo, PlayerManager.Player.SoundSource(Player.eSoundSources.Head));
            _bed = next;
            Current = p;
            if (roomNow) SwitchRoom();
            Log.Info("place", p.Id + ": " + p.Bed + " in " + p.Room + " on " + p.Ground);
        }

        /// <summary>The current place's reverb from now.</summary>
        public void SwitchRoom() => _room = Current != null ? AkSoundEngine.GetIDFromString(Current.Room) : 0u;

        public void Clear()
        {
            if (_bed) SoundManager.StopSound(_bed, BedGo, FadeSeconds);
            _bed = null;
            if (_room != 0u)
                foreach (AudioWrapper w in AudioAdapter.Wrappers())
                    if (w) _dry.SetValues(w.gameObject);   // pooled wrappers must not keep the place's reverb
            _room = 0u;
            if (Current != null)
            {
                GameManager.LocationType = _levelGround;
                Log.Info("place", "left " + Current.Id);
            }
            Current = null;
        }

        /// <summary>Plugin.LateUpdate: the room on every sounding game wrapper, after their own Update set theirs.</summary>
        public void LateTick()
        {
            if (Current != null) GameManager.LocationType = (LocationType)(int)Current.Ground;   // a template load restores the level's
            if (_room == 0u) return;
            _wet.Reset();
            _wet.Add(_room, 1f);
            foreach (AudioWrapper w in AudioAdapter.Wrappers())
            {
                if (!w || !w.gameObject.activeSelf) continue;
                (Wet(w) ? _wet : _dry).SetValues(w.gameObject);
            }
        }

        private static bool Wet(AudioWrapper w)
        {
            if (!w.SoundEvent || (w.goID >= Channels.GoId(0) && w.goID <= BedGo)) return false;
            string n = w.SoundEvent.name;
            return !n.StartsWith("MUSIC_", StringComparison.Ordinal) && !n.StartsWith("AMB_", StringComparison.Ordinal)
                   && !n.StartsWith("VO_menu", StringComparison.Ordinal) && !n.StartsWith("STINGER", StringComparison.Ordinal);
        }

        // The level's own ambience loops; the arena's scripts that would restart them are off (as its music's).
        private static void StopLevelBeds()
        {
            foreach (AudioWrapper w in AudioAdapter.Wrappers())
                if (w && w.IsSoundPlaying() && w.goID != BedGo && w.SoundEvent && w.SoundEvent.name.StartsWith("AMB_", StringComparison.Ordinal)
                    && !w.SoundEvent.name.StartsWith("AMB_crowd", StringComparison.Ordinal))
                    w.StopSound(FadeSeconds);
        }
    }
}
