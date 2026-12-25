using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Unvaled.Infra;

namespace Unvaled.Services
{
    internal enum ModAction { OpenMenu, Status, Progress, Details, Ready, ChooseLeft, ChooseRight, SkipCutscene }

    /// <summary>
    /// The mod's own Input System actions (the game has no legacy Input calls; critic §2.11), with a tap/hold split
    /// for gamepad buttons that two actions share (DESIGN §3): L3 tap = Status, L3 hold = Progress; R3 tap = Ready,
    /// R3 hold = Details. Gestures are raw; callers gate with <see cref="GameInputFree"/> or their own context.
    /// </summary>
    internal sealed class InputService : IDisposable
    {
        private enum Gesture { Tap, Hold, TapAndHold }

        private sealed class Slot
        {
            public ModAction Action;
            public Gesture Gesture;
            public InputAction Input;
            public bool Down, Shared, HoldFired, Tapped, Held;
            public float DownTime;
        }

        private readonly ModConfig _cfg;
        private readonly Dictionary<ModAction, Slot> _slots = new Dictionary<ModAction, Slot>();

        public InputService(ModConfig cfg) { _cfg = cfg; }

        /// <summary>Released before the hold time on a shared control, or pressed on a control no other action uses.</summary>
        public bool Tapped(ModAction a)
        {
            Slot s;
            return _slots.TryGetValue(a, out s) && s.Tapped;
        }

        /// <summary>Fires once when the hold time is reached (or on press, for a hold action on its own control).</summary>
        public bool Held(ModAction a)
        {
            Slot s;
            return _slots.TryGetValue(a, out s) && s.Held;
        }

        /// <summary>The action's current or last press came from a control another action also uses (L3, R3).</summary>
        public bool Shared(ModAction a)
        {
            Slot s;
            return _slots.TryGetValue(a, out s) && s.Shared;
        }

        /// <summary>Arena actions: no menu, message box or pause open, no character menu, no level loading.</summary>
        public bool GameInputFree =>
            InputManager.PriorityActive(InputPriority.Game) && !MenuPause.Paused && !SceneController.LevelLoading && !MenuCharacter.Opened;

        /// <summary>Plugin.Update. Actions are created lazily: the Input System is not ready when plugins load.</summary>
        public void Tick()
        {
            if (_slots.Count == 0) Build();
            float now = Time.unscaledTime;   // input is real time; pause freezes Time.time
            foreach (Slot s in _slots.Values) Track(s, now);
        }

        private void Track(Slot s, float now)
        {
            s.Tapped = s.Held = false;
            bool down = s.Input.ReadValue<float>() > 0.5f;
            bool pressed = s.Input.triggered || (down && !s.Down);

            if (pressed && !s.Down)
            {
                s.Down = true;
                s.DownTime = now;
                s.HoldFired = false;
                s.Shared = IsShared(s, s.Input.activeControl);
                bool immediate = s.Gesture != Gesture.TapAndHold && !s.Shared;
                if (immediate)
                {
                    if (s.Gesture == Gesture.Tap) s.Tapped = true;
                    else s.Held = true;
                    s.HoldFired = true;   // nothing more from this press
                }
            }
            if (!s.Down) return;

            if (!s.HoldFired && now - s.DownTime >= HoldTime(s))
            {
                s.HoldFired = true;
                if (s.Gesture != Gesture.Tap) s.Held = true;
            }
            if (!down && !pressed)
            {
                s.Down = false;
                if (!s.HoldFired && s.Gesture != Gesture.Hold) s.Tapped = true;
            }
        }

        private float HoldTime(Slot s) =>
            s.Action == ModAction.SkipCutscene ? _cfg.HoldToSkipSceneSeconds.Value : _cfg.HoldSeconds.Value;

        // Shared = another action is bound to the same physical control (e.g. L3 for Status and Progress).
        private bool IsShared(Slot s, InputControl c)
        {
            if (c == null) return false;
            foreach (Slot o in _slots.Values)
                if (o != s && o.Input.controls.Contains(c)) return true;
            return false;
        }

        private void Build()
        {
            foreach (ModAction a in Enum.GetValues(typeof(ModAction)))
            {
                var entry = _cfg.Bindings[a];
                InputAction ia = Create(a, entry.Value);
                if (ia.controls.Count == 0 && Invalid(entry.Value))
                {
                    Log.Warn("input", a + ": '" + entry.Value + "' resolves to no control; using the default '" + entry.DefaultValue + "'");
                    ia.Dispose();
                    ia = Create(a, (string)entry.DefaultValue);
                }
                else if (ia.controls.Count == 0)
                    Log.Warn("input", a + ": '" + entry.Value + "' has no device connected yet; kept, it works once the device appears");
                _slots[a] = new Slot { Action = a, Gesture = GestureOf(a), Input = ia };
                Log.Info("input", a + " = " + string.Join(", ", ia.controls.Select(c => c.path).ToArray()));
            }
        }

        private static IEnumerable<string> Paths(string spec) => (spec ?? "").Split(';').Select(p => p.Trim()).Where(p => p.Length > 0);

        private static InputAction Create(ModAction a, string spec)
        {
            var ia = new InputAction("Unvaled/" + a, InputActionType.Button);
            foreach (string path in Paths(spec)) ia.AddBinding(path);
            ia.Enable();
            return ia;
        }

        // A binding with no controls is only wrong when it names an unknown device layout, or every device it names
        // is connected; otherwise the pad may simply be off, and the Input System binds it when it connects.
        private static bool Invalid(string spec)
        {
            foreach (string path in Paths(spec))
            {
                string layout = InputControlPath.TryGetDeviceLayout(path);
                if (layout == null || !InputSystem.ListLayouts().Contains(layout, StringComparer.OrdinalIgnoreCase)) return true;
                if (!InputSystem.devices.Any(d => InputControlPath.MatchesPrefix("<" + layout + ">", d))) return false;
            }
            return true;
        }

        private static Gesture GestureOf(ModAction a)
        {
            switch (a)
            {
                case ModAction.Progress:
                case ModAction.Details:
                    return Gesture.Hold;
                case ModAction.SkipCutscene:
                    return Gesture.TapAndHold;
                default:
                    return Gesture.Tap;
            }
        }

        public void Dispose()
        {
            foreach (Slot s in _slots.Values)
            {
                s.Input.Disable();
                s.Input.Dispose();
            }
            _slots.Clear();
        }
    }
}
