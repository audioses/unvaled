using System;
using System.Collections.Generic;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>Each channel has a fixed goID (no clash with Unity instance ids) and emitter (ARCHITECTURE §11).</summary>
    internal enum Channel { Narrator, Shepherd, Coins, Keep, Music, Crowd, Magic }

    internal static class Channels
    {
        public static int GoId(Channel c) => 0x7A110001 + (int)c;

        public static Transform Emitter(Channel c)
        {
            Player.eSoundSources src;
            switch (c)
            {
                case Channel.Narrator: src = Player.eSoundSources.FrontCenter; break;
                case Channel.Shepherd: src = Player.eSoundSources.LeftShoulder; break;
                case Channel.Coins: src = Player.eSoundSources.FrontRight; break;
                case Channel.Keep: src = Player.eSoundSources.FrontLeft; break;
                case Channel.Magic: src = Player.eSoundSources.Body; break;   // where the game plays its own mana sounds
                default: src = Player.eSoundSources.Head; break;
            }
            return PlayerManager.Player.SoundSource(src);
        }
    }

    /// <summary>
    /// A spoken line built by features: clips, coin amounts, item names, gaps and live-speech text, played in order on
    /// one channel.
    /// </summary>
    internal sealed class Utterance
    {
        internal enum Kind { Cue, Event, Sound, Coin, Gap, Text }

        internal struct Step
        {
            public Kind Kind;
            public Cue Cue;
            public string Event;
            public SoundEvent Sound;
            public int Amount;
            public Cue? Context;
            public float Seconds;
            public string Text;
            /// <summary>Belongs to a line that carries text: a narrator (VO_) clip is skipped while speech replaces clips.</summary>
            public bool Covered;
        }

        internal readonly List<Step> Steps = new List<Step>();
        private bool _hasText;

        public Utterance(Channel ch) { Channel = ch; }

        public Channel Channel { get; }

        public Utterance Clip(Cue c) => Add(new Step { Kind = Kind.Cue, Cue = c });

        /// <summary>Event names, e.g. from NumberSpeech. null (an unspeakable number) adds nothing.</summary>
        public Utterance Clips(string[] events)
        {
            if (events != null)
                foreach (string e in events) Add(new Step { Kind = Kind.Event, Event = e });
            return this;
        }

        /// <summary>
        /// The game's coin voice (CoinPlayback, FrontRight whatever the channel); optional context clip first. In a line
        /// with text it is replaced like a narrator clip, so the amount belongs in the text.
        /// </summary>
        public Utterance Coin(int amount, Cue? context = null) => Add(new Step { Kind = Kind.Coin, Amount = amount, Context = context });

        /// <summary>The item's own title clip (ItemDescription.Audio[0]), as the campaign shop says it.</summary>
        public Utterance Item(ItemStats item)
        {
            SoundEvent title = item && item.ItemDescription != null && item.ItemDescription.Audio != null && item.ItemDescription.Audio.Length > 0
                ? item.ItemDescription.Audio[0] : null;
            if (title) Add(new Step { Kind = Kind.Sound, Sound = title });
            else Log.Warn("announcer", "item without a title clip: " + (item ? item.name : "null"));
            return this;
        }

        /// <summary>A game sound asset (weapon draw, stat chain line); null is skipped.</summary>
        public Utterance Sound(SoundEvent se) => se ? Add(new Step { Kind = Kind.Sound, Sound = se }) : this;

        public Utterance Gap(float s) => Add(new Step { Kind = Kind.Gap, Seconds = s });

        /// <summary>
        /// Live speech (Speech.Output), in order with the clips; the line stays busy until it has been said. While a
        /// backend is live and Speech.ReplaceVoiceClips is on, the narrator (VO_) clips and coin voices this utterance
        /// holds, added before or after this call, are skipped: the text says them. Stings and earcons still play, and
        /// with no backend the clips play and the text is skipped. Steps taken over by <see cref="Then"/> keep their
        /// own state. null or empty adds nothing.
        /// </summary>
        public Utterance Text(string text)
        {
            if (string.IsNullOrEmpty(text)) return this;
            _hasText = true;
            for (int i = 0; i < Steps.Count; i++)
            {
                Step s = Steps[i];
                s.Covered = true;
                Steps[i] = s;
            }
            return Add(new Step { Kind = Kind.Text, Text = text });
        }

        /// <summary>Whether one of its text steps holds <paramref name="text"/> (F3 must not say a hint twice).</summary>
        public bool Says(string text)
        {
            foreach (Step s in Steps)
                if (s.Kind == Kind.Text && s.Text.Contains(text)) return true;
            return false;
        }

        /// <summary>Appends another utterance's steps (its channel is ignored).</summary>
        public Utterance Then(Utterance other)
        {
            if (other != null) Steps.AddRange(other.Steps);
            return this;
        }

        private Utterance Add(Step s)
        {
            s.Covered = _hasText;
            Steps.Add(s);
            return this;
        }
    }

    /// <summary>
    /// The mod's voice. Queued speech waits for the speech gate (no enemy winding up or swinging, DESIGN pillar 2);
    /// on-demand readouts ignore it. Ticked from Plugin.Update with Time.deltaTime, so it freezes in pause; no queued
    /// line starts under the pause or character menu.
    /// </summary>
    internal sealed class Announcer
    {
        public const int MinFreeForCrowd = 6;

        private sealed class Playback
        {
            public Utterance U;
            public int Next;
            public SoundEvent Sound;   // waiting for this to end on U's channel
            public bool Coin;          // waiting for CoinPlayback
            public int Speech;         // waiting for this live-speech line
            public float Gap;
            public bool OnDemand;      // a readout: cutting it does not put it back in the queue
        }

        private sealed class PendingEarcon
        {
            public Cue Cue;
            public Channel Channel;
            public float MaxWait, Waited, Delay;
        }

        private readonly SoundCatalog _catalog;
        private readonly Speech _speech;
        private readonly List<Utterance> _queue = new List<Utterance>();
        private readonly List<PendingEarcon> _earcons = new List<PendingEarcon>();
        private readonly List<KeyValuePair<SoundEvent, int>> _oneShots = new List<KeyValuePair<SoundEvent, int>>();
        private Playback _current;
        private Utterance _last;

        public Announcer(SoundCatalog catalog, Speech speech)
        {
            _catalog = catalog;
            _speech = speech;
        }

        /// <summary>Set by the wave driver: true when no live enemy is telegraphing or attacking. null = always quiet.</summary>
        public Func<bool> CombatQuiet { get; set; }

        public bool Busy => _current != null || _queue.Count > 0 || _earcons.Count > 0;

        /// <param name="next">Ahead of everything queued (F3's hint right after the line it repeats).</param>
        public void Say(Utterance u, bool next = false)
        {
            if (u == null || u.Steps.Count == 0) return;
            if (next) _queue.Insert(0, u);
            else _queue.Add(u);
        }

        /// <summary>
        /// A menu's own line: cuts whatever is speaking, live speech included, drops queued lines of its channel
        /// (a menu move must not be followed by the stale label it replaced) and plays now, gate or not.
        /// </summary>
        public void SayNow(Utterance u)
        {
            if (u == null) return;
            StopCurrent();
            _speech.Stop();
            _queue.RemoveAll(q => q.Channel == u.Channel);
            Begin(u, false);
        }

        /// <summary>
        /// On demand (F1, F2, F3, an offer's stats): cuts the line playing, which then plays again from its start,
        /// and leaves the queue alone, so a readout never loses the Enter prompt, an offer side or a once-per-run hint.
        /// A cut readout is not played again.
        /// </summary>
        public void Interject(Utterance u)
        {
            if (u == null) return;
            Playback cut = _current;
            StopCurrent();
            _speech.Stop();
            if (cut != null && !cut.OnDemand && cut.U != u) _queue.Insert(0, cut.U);
            Begin(u, true);
        }

        /// <summary>
        /// Takes <paramref name="u"/> out of the queue and stops it if it is playing (a closed choice's lines); true
        /// when it was queued or playing, so not yet fully said.
        /// </summary>
        public bool Drop(Utterance u)
        {
            if (u == null) return false;
            int queued = _queue.RemoveAll(q => q == u);
            return StopIfPlaying(u) || queued > 0;
        }

        /// <summary>
        /// A single cue that waits for the speech gate and is dropped after <paramref name="maxWait"/> seconds of
        /// waiting. <paramref name="delay"/> spaces a series (one coin clink per streak tier) so it is heard as a count.
        /// </summary>
        public void Earcon(Cue cue, Channel ch, float maxWait = 3f, float delay = 0f)
        {
            _earcons.Add(new PendingEarcon { Cue = cue, Channel = ch, MaxWait = maxWait, Delay = delay });
        }

        /// <summary>true while <paramref name="u"/> is queued or playing, so not yet fully said (Drop without the drop).</summary>
        public bool Pending(Utterance u) => u != null && ((_current != null && _current.U == u) || _queue.Contains(u));

        /// <summary>Stops <paramref name="u"/> if it is the utterance playing now; true when it was.</summary>
        public bool StopIfPlaying(Utterance u)
        {
            if (u == null || _current == null || _current.U != u) return false;
            StopCurrent();
            return true;
        }

        /// <summary>The utterance begun last (F3 repeats it).</summary>
        public Utterance Last => _last;

        public void Repeat() => Interject(_last);

        public void StopAll()
        {
            StopCurrent();
            _speech.Stop();
            _queue.Clear();
            _earcons.Clear();
            foreach (KeyValuePair<SoundEvent, int> s in _oneShots) SoundManager.StopSound(s.Key, s.Value);
            _oneShots.Clear();
        }

        public void Tick(float dt)
        {
            // The game's own menus narrate themselves; queued lines wait (and frozen time freezes earcons) under them.
            bool quiet = GateOpen() && !MenuPause.Paused && !MenuCharacter.Opened;
            TickEarcons(dt, quiet);
            _oneShots.RemoveAll(s => !SoundManager.IsSoundPlaying(s.Key, s.Value));

            if (_current == null && _queue.Count > 0 && quiet)
            {
                Utterance next = _queue[0];
                _queue.RemoveAt(0);
                Begin(next, false);
            }
            if (_current != null) Advance(dt);
        }

        private bool GateOpen() => CombatQuiet == null || CombatQuiet();

        private void Begin(Utterance u, bool onDemand)
        {
            _last = u;
            _current = new Playback { U = u, OnDemand = onDemand };
            Advance(0f);
        }

        // A failing utterance is dropped before the exception reaches Guard, so it cannot fail again every frame.
        private void Advance(float dt)
        {
            try { Step(dt); }
            catch
            {
                _current = null;
                throw;
            }
        }

        // Starts steps until one has to be waited for, or the utterance ends.
        private void Step(float dt)
        {
            Playback p = _current;
            if (p.Sound != null)
            {
                if (SoundManager.IsSoundPlaying(p.Sound, Channels.GoId(p.U.Channel))) return;
                p.Sound = null;
            }
            if (p.Coin)
            {
                if (PlayerManager.CoinPlayback.Playing) return;
                p.Coin = false;
            }
            if (p.Speech != 0)
            {
                if (!_speech.Done(p.Speech)) return;
                p.Speech = 0;
            }
            if (p.Gap > 0f)
            {
                p.Gap -= dt;
                if (p.Gap > 0f) return;
            }
            while (p.Next < p.U.Steps.Count)
            {
                Utterance.Step s = p.U.Steps[p.Next++];
                if (Start(p, s)) return;
            }
            _current = null;
        }

        /// <summary>true when the step is now in progress and must be waited for.</summary>
        private bool Start(Playback p, Utterance.Step s)
        {
            switch (s.Kind)
            {
                case Utterance.Kind.Gap:
                    p.Gap = s.Seconds;
                    return p.Gap > 0f;
                case Utterance.Kind.Coin:
                    if (ClipReplaced(s)) return false;   // the text says the amount
                    if (!NumberSpeech.CoinSpeakable(s.Amount))
                    {
                        Log.Warn("announcer", "coin amount " + s.Amount + " cannot be spoken correctly; skipped");
                        return false;
                    }
                    PlayerManager.CoinPlayback.PlayCoin(s.Amount, s.Context.HasValue ? _catalog.Get(s.Context.Value) : null);
                    p.Coin = true;
                    return true;
                case Utterance.Kind.Text:
                    // Text runs (a menu title and its first label) go out as one line: each line ends with the
                    // backend's end-of-speech report, which can lag the voice.
                    string text = s.Text;
                    List<Utterance.Step> steps = p.U.Steps;
                    while (p.Next < steps.Count && (steps[p.Next].Kind == Utterance.Kind.Text || ClipReplaced(steps[p.Next])))
                    {
                        Utterance.Step t = steps[p.Next++];
                        if (t.Kind == Utterance.Kind.Text) text += " " + t.Text;
                    }
                    p.Speech = _speech.Speak(text);
                    return p.Speech != 0;
                default:
                    SoundEvent se = Resolve(s);
                    if (!se || ClipReplaced(s)) return false;
                    int go = Channels.GoId(p.U.Channel);
                    SoundManager.PlaySound(se, go, Channels.Emitter(p.U.Channel));
                    p.Sound = se;
                    return true;
            }
        }

        private SoundEvent Resolve(Utterance.Step s) =>
            s.Kind == Utterance.Kind.Cue ? _catalog.Get(s.Cue)
            : s.Kind == Utterance.Kind.Event ? _catalog.Get(s.Event, SoundCatalog.IsNarratorEvent(s.Event))
            : s.Kind == Utterance.Kind.Sound ? s.Sound
            : null;

        /// <summary>A narrator clip or coin voice of a line whose text is spoken instead (Speech.ReplaceVoiceClips).</summary>
        private bool ClipReplaced(Utterance.Step s)
        {
            if (!s.Covered || !_speech.ReplacesClips) return false;
            if (s.Kind == Utterance.Kind.Coin) return true;
            SoundEvent se = Resolve(s);
            return se && SoundCatalog.IsNarratorEvent(se.name);
        }

        private void StopCurrent()
        {
            Playback p = _current;
            _current = null;
            if (p == null) return;
            if (p.Sound != null) SoundManager.StopSound(p.Sound, Channels.GoId(p.U.Channel));
            if (p.Coin) PlayerManager.CoinPlayback.Stop();
            if (p.Speech != 0) _speech.Stop();
        }

        // Returns true from the predicate when the earcon is played or dropped.
        private void TickEarcons(float dt, bool quiet)
        {
            _earcons.RemoveAll(e =>
            {
                if (!quiet)
                {
                    e.Waited += dt;
                    return e.Waited > e.MaxWait;
                }
                // The spacing runs only while the gate is open, so a series held by the gate still plays spaced
                // out instead of all at once when it opens.
                if (e.Delay > 0f)
                {
                    e.Delay -= dt;
                    return false;
                }
                if (e.Channel != Channel.Crowd || AudioAdapter.FreeWrappers() >= MinFreeForCrowd)
                    PlayOneShot(_catalog.Get(e.Cue), e.Channel);
                return true;
            });
        }

        /// <summary>Fire-and-forget on a channel; StopAll still stops it.</summary>
        internal void PlayOneShot(SoundEvent se, Channel ch)
        {
            if (!se) return;
            int go = Channels.GoId(ch);
            SoundManager.PlaySound(se, go, Channels.Emitter(ch));
            _oneShots.Add(new KeyValuePair<SoundEvent, int>(se, go));
        }
    }
}
