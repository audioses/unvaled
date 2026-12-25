using System;
using System.Collections.Generic;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;

namespace Unvaled.Services
{
    /// <summary>
    /// Runtime SoundEvents by Wwise event name. AudioWrapper posts SoundEvent.name, so a fresh instance with the
    /// right name plays any event in a loaded bank (audio-ui §1). One instance per name, because
    /// SoundManager.IsSoundPlaying/StopSound compare by reference.
    /// </summary>
    internal sealed class SoundCatalog
    {
        private readonly Dictionary<string, SoundEvent> _cache = new Dictionary<string, SoundEvent>(StringComparer.Ordinal);
        private readonly Dictionary<Cue, string> _overrides;

        public SoundCatalog(Dictionary<Cue, string> overrides)
        {
            _overrides = overrides ?? new Dictionary<Cue, string>();
        }

        /// <summary>The event a cue plays: the Audio.ClipOverrides entry, else Clips.Default.</summary>
        public string EventFor(Cue cue)
        {
            string ev;
            if (_overrides.TryGetValue(cue, out ev)) return ev;
            return Clips.Default.TryGetValue(cue, out ev) ? ev : null;
        }

        public SoundEvent Get(Cue cue)
        {
            string ev = EventFor(cue);
            return ev == null ? null : Get(ev, IsNarratorEvent(ev));
        }

        public SoundEvent Get(string wwiseEvent, bool narrator = false)
        {
            if (string.IsNullOrEmpty(wwiseEvent)) return null;
            SoundEvent se;
            if (!_cache.TryGetValue(wwiseEvent, out se) || !se)
            {
                se = ScriptableObject.CreateInstance<SoundEvent>();
                se.name = wwiseEvent;
                se.hideFlags = HideFlags.HideAndDontSave;   // survives scene loads and UnloadUnusedAssets
                _cache[wwiseEvent] = se;
            }
            if (narrator && !se.IsNarrator) AudioAdapter.SetNarrator(se);
            return se;
        }

        /// <summary>Spoken lines carry the input-mode switch; setting it on a line without variants is harmless.</summary>
        public static bool IsNarratorEvent(string ev) => ev.StartsWith("VO_", StringComparison.Ordinal);
    }
}
