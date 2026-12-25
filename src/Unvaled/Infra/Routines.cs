using System;
using System.Collections;
using System.Collections.Generic;

namespace Unvaled.Infra
{
    /// <summary>
    /// Coroutines stepped from a feature tick with Time.deltaTime (ARCHITECTURE §5: mod timers freeze in pause and
    /// in the character menu). A routine may yield null (next frame) or another IEnumerator (run it to the end first).
    /// Exceptions surface in <see cref="Tick"/>, inside the caller's guard, never in a Unity coroutine.
    /// </summary>
    internal sealed class Routines
    {
        private readonly List<Stack<IEnumerator>> _running = new List<Stack<IEnumerator>>();
        private int _generation;

        /// <summary>This frame's deltaTime, for waits.</summary>
        public float Dt { get; private set; }

        public void Start(IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            _running.Add(stack);
        }

        /// <summary>Safe to call from inside a running routine: the rest of this frame's routines are skipped.</summary>
        public void StopAll()
        {
            _running.Clear();
            _generation++;
        }

        public void Tick(float dt)
        {
            Dt = dt;
            int generation = _generation;
            foreach (Stack<IEnumerator> s in _running.ToArray())
            {
                if (generation != _generation) return;
                Step(s, generation);
            }
            _running.RemoveAll(s => s.Count == 0);
        }

        private void Step(Stack<IEnumerator> s, int generation)
        {
            while (s.Count > 0)
            {
                IEnumerator top = s.Peek();
                bool more = top.MoveNext();
                if (generation != _generation) return;   // the routine stopped everything (a phase change)
                if (!more)
                {
                    s.Pop();   // finished: its caller resumes this frame
                    continue;
                }
                var nested = top.Current as IEnumerator;
                if (nested == null) return;
                s.Push(nested);
            }
        }

        public IEnumerator Wait(float seconds)
        {
            for (float left = seconds; left > 0f; left -= Dt) yield return null;
        }

        public IEnumerator Until(Func<bool> done)
        {
            while (!done()) yield return null;
        }

        /// <summary>Until <paramref name="done"/> or <paramref name="maxSeconds"/>, whichever comes first.</summary>
        public IEnumerator Until(Func<bool> done, float maxSeconds)
        {
            for (float t = 0f; !done() && t < maxSeconds; t += Dt) yield return null;
        }
    }
}
