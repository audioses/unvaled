using System;
using System.Collections.Generic;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Infra;

namespace Unvaled.Services
{
    internal sealed class MenuEntry
    {
        public Utterance Label { get; set; }
        public Action OnConfirm { get; set; }
        /// <summary>First confirm speaks the shop's "confirm?" line; the second one runs OnConfirm (DESIGN §8.3).</summary>
        public bool ConfirmTwice { get; set; }
        /// <summary>F3 on this entry (a stocked item's stats); null = F3 repeats the last line.</summary>
        public Action OnDetails { get; set; }
    }

    internal enum Side { Left, Right }

    /// <summary>
    /// The mod's audio-only menus (audio-ui §7 option A). While open a menu holds InputPriority.MessageBox, so the
    /// game's menus, pause menu and player states ignore input; an arena choice may opt out. One menu is open at a time.
    /// </summary>
    internal sealed class AudioMenu
    {
        private enum Kind { List, Choice }

        private static Announcer _say;
        private static InputService _input;
        private static AudioMenu _open;
        private static readonly List<AudioMenu> Releasing = new List<AudioMenu>();

        private Kind _kind;
        private IReadOnlyList<MenuEntry> _entries;
        private Action _onBack;
        private Utterance _prompt, _left, _right;
        private Action<Side> _onPick;
        private Action _onDetails;
        private Func<bool> _canPick;
        private bool _enterRepeats;

        private int _index;
        private bool _confirmArmed;
        private float _lastVertical;
        private int _openedFrame, _closedFrame;
        private bool _holding;
        private GameObject _savedSelection;

        public bool IsOpen { get; private set; }

        public static AudioMenu Current => _open;

        internal static void Init(Announcer say, InputService input)
        {
            _say = say;
            _input = input;
        }

        public static AudioMenu List(Cue title, IReadOnlyList<MenuEntry> entries, Action onBack) =>
            List(new Utterance(Channel.Narrator).Clip(title), entries, onBack);

        /// <summary>
        /// A vertical list opening on entry <paramref name="start"/>. The title and first label are queued, not cut
        /// in: a menu opened from another menu's confirm lets that confirm line finish first.
        /// </summary>
        public static AudioMenu List(Utterance title, IReadOnlyList<MenuEntry> entries, Action onBack, int start = 0)
        {
            if (entries == null || entries.Count == 0) throw new ArgumentException("a menu needs entries", nameof(entries));
            var m = new AudioMenu { _kind = Kind.List, _entries = entries, _onBack = onBack, _index = Math.Max(0, Math.Min(start, entries.Count - 1)) };
            Open(m, true);
            _say.Say(new Utterance(title.Channel).Then(title).Then(entries[m._index].Label));
            return m;
        }

        /// <summary>
        /// Left plays at FrontLeft, right at FrontRight, after the optional prompt; ChooseLeft/ChooseRight pick and
        /// close. Queued like <see cref="List(Utterance, IReadOnlyList{MenuEntry}, Action, int)"/>.
        /// <paramref name="holdInput"/> false leaves the game's input alone (an arena choice in Cinema control, where
        /// Tab and Esc must keep working); the choice then listens only while game input is free.
        /// <paramref name="enterRepeats"/>: MenuConfirm says the options again, where Enter means nothing else.
        /// <paramref name="onBack"/>: Escape or Back goes there (a setup step's previous step); without it they say "not yet".
        /// <paramref name="canPick"/>: asked on each arrow press; false ignores the press (it gives its own "not yet").
        /// </summary>
        public static AudioMenu Choice(Utterance left, Utterance right, Action<Side> onPick, Action onDetails = null,
                                       Utterance prompt = null, bool holdInput = true, bool enterRepeats = false, Action onBack = null,
                                       Func<bool> canPick = null)
        {
            var m = new AudioMenu
            {
                _kind = Kind.Choice, _prompt = prompt, _left = left, _right = right, _onPick = onPick, _onDetails = onDetails,
                _enterRepeats = enterRepeats, _onBack = onBack, _canPick = canPick,
            };
            Open(m, holdInput);
            if (prompt != null) _say.Say(prompt);
            _say.Say(left);
            _say.Say(right);
            return m;
        }

        /// <summary>
        /// The priority is released one frame later, so the closing press cannot leak into the game. A choice's
        /// prompt and sides still queued are dropped: they would offer keys that no longer answer.
        /// </summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_kind == Kind.Choice) DropOwnLines();
            _closedFrame = Time.frameCount;
            Releasing.Add(this);
            if (_open == this) _open = null;
        }

        /// <summary>Plugin.Update. Releases input priority even when the open menu's tick throws.</summary>
        internal static void TickAll()
        {
            for (int i = Releasing.Count - 1; i >= 0; i--)
            {
                if (Time.frameCount <= Releasing[i]._closedFrame) continue;
                Releasing[i].Release();
                Releasing.RemoveAt(i);
            }
            AudioMenu m = _open;
            if (m == null || Time.frameCount == m._openedFrame) return;   // the opening press is not ours
            if (!m._holding && !_input.GameInputFree) return;             // pause, Tab or a game message box has the keys
            try { m.Tick(); }
            catch
            {
                m.Close();
                ReleaseAllNow();
                throw;
            }
        }

        /// <summary>FailSafe and shutdown: close everything and give input back immediately.</summary>
        internal static void ForceCloseAll()
        {
            _open?.Close();
            ReleaseAllNow();
        }

        private static void ReleaseAllNow()
        {
            foreach (AudioMenu r in Releasing) r.Release();
            Releasing.Clear();
        }

        private static void Open(AudioMenu m, bool hold)
        {
            _open?.Close();
            m.IsOpen = true;
            m._openedFrame = Time.frameCount;
            if (hold)
            {
                InputManager.SetInputPriority(InputPriority.MessageBox);
                m._holding = true;
                // As MessageBox does: park the uGUI selection so arrow keys cannot silently move the menu behind us.
                m._savedSelection = GameManager.MenuSelection;
                GameManager.MenuSelection = null;
            }
            _open = m;
        }

        private void Release()
        {
            if (!_holding) return;
            _holding = false;
            InputManager.UnsetInputPriority(InputPriority.MessageBox);
            GameObject saved = _savedSelection;
            _savedSelection = null;
            // In a chain the next menu opened while this one still parked the selection (it saved null): hand the
            // game's selection on, so it comes back only when the last menu of the chain closes.
            if (_open != null && _open._holding)
            {
                if (!_open._savedSelection) _open._savedSelection = saved;
            }
            else if (saved && saved.activeInHierarchy) GameManager.MenuSelection = saved;
        }

        private void Tick()
        {
            if (_kind == Kind.List) TickList();
            else TickChoice();
        }

        private void TickList()
        {
            // MenuVertical is a 1D composite; up is assumed positive (to be confirmed in game, critic §3.7).
            float v = InputManager.MenuVertical.ReadValue<float>();
            bool edge = Mathf.Abs(v) > 0.5f && Mathf.Abs(_lastVertical) <= 0.5f;
            _lastVertical = v;
            if (edge) Move(v > 0f ? -1 : 1);
            else if (InputManager.MenuConfirm.triggered) Confirm();
            else if (BackPressed())
            {
                if (_confirmArmed)
                {
                    // A purchase waiting for its second Enter: Escape cancels it, as a screen reader user expects.
                    _confirmArmed = false;
                    _say.SayNow(new Utterance(Channel.Narrator).Clip(Cue.MenuBack).Text("Cancelled."));
                }
                else if (_onBack != null) _onBack();
                else Close();
            }
            else if (_input.Held(ModAction.Details))
            {
                if (_entries[_index].OnDetails != null) _entries[_index].OnDetails();
                else _say.Repeat();
            }
        }

        /// <summary>
        /// MenuCancel (Alt, right mouse, B) or Escape / Start. Escape is the game's pause key; while a menu holds
        /// MessageBox the pause menu ignores it, so it is free to mean Back here.
        /// </summary>
        internal static bool BackPressed() => InputManager.MenuCancel.triggered || InputManager.MenuPause.triggered;

        private void Move(int delta)
        {
            int next = _index + delta;
            if (next < 0 || next >= _entries.Count)
            {
                _say.SayNow(new Utterance(Channel.Narrator).Clip(Cue.MenuEnd));
                return;
            }
            _index = next;
            _confirmArmed = false;
            _say.SayNow(new Utterance(Channel.Narrator).Clip(Cue.MenuMove).Then(_entries[_index].Label));
        }

        private void Confirm()
        {
            MenuEntry e = _entries[_index];
            if (e.ConfirmTwice && !_confirmArmed)
            {
                _confirmArmed = true;
                _say.SayNow(new Utterance(Channel.Narrator).Clip(Cue.ShopConfirm).Text(Phrases.Of(Cue.ShopConfirm)));
                return;
            }
            _confirmArmed = false;
            if (!e.ConfirmTwice) _say.SayNow(new Utterance(Channel.Narrator).Clip(Cue.MenuAccept));
            e.OnConfirm?.Invoke();
        }

        private void TickChoice()
        {
            bool left = _input.Tapped(ModAction.ChooseLeft), right = !left && _input.Tapped(ModAction.ChooseRight);
            if ((left || right) && _canPick != null && !_canPick()) return;
            if (left) Pick(Side.Left);
            else if (right) Pick(Side.Right);
            else if (_input.Held(ModAction.Details))
            {
                if (_onDetails != null) _onDetails();
                else SpeakChoice();
            }
            else if (_enterRepeats && InputManager.MenuConfirm.triggered) SpeakChoice();
            else if (_holding && BackPressed() && _onBack != null) _onBack();
            else if (_holding && BackPressed())
            {
                // Escape or Back cannot leave this choice: "not yet", then the choice again, not silence.
                DropOwnLines();
                _say.SayNow(new Utterance(Channel.Narrator).Clip(Cue.MenuEnd));
                if (_prompt != null) _say.Say(_prompt);
                _say.Say(_left);
                _say.Say(_right);
            }
        }

        private void Pick(Side side)
        {
            Close();
            _onPick?.Invoke(side);
        }

        private void SpeakChoice()
        {
            DropOwnLines();
            _say.SayNow(_prompt ?? _left);
            if (_prompt != null) _say.Say(_left);
            _say.Say(_right);
        }

        /// <summary>A choice whose prompt and sides have all been said (none still queued or playing).</summary>
        internal bool Heard => !_say.Pending(_prompt) && !_say.Pending(_left) && !_say.Pending(_right);

        /// <summary>The prompt and sides still queued or playing, dropped (a reminder that says the keys itself).</summary>
        internal void DropOwnLines()
        {
            _say.Drop(_prompt);
            _say.Drop(_left);
            _say.Drop(_right);
        }
    }
}
