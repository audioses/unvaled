using System;
using System.Collections.Generic;

namespace Unvaled.Core
{
    /// <summary>xorshift64*: seeded, identical in tests and in game, independent of UnityEngine.Random.</summary>
    public sealed class Rng
    {
        private ulong _state;

        public Rng(ulong seed)
        {
            // xorshift has an all-zero fixed point.
            _state = seed != 0 ? seed : 0x9E3779B97F4A7C15UL;
        }

        /// <summary>A new Rng with this seed goes on where this one is (a saved run).</summary>
        public ulong State => _state;

        private ulong NextULong()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1DUL;
        }

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)((NextULong() >> 32) % (ulong)maxExclusive);
        }

        /// <summary>Uniform in [0, 1).</summary>
        public float NextFloat()
        {
            return (NextULong() >> 40) * (1f / (1 << 24));
        }

        public T Pick<T>(IReadOnlyList<T> xs)
        {
            if (xs == null || xs.Count == 0) throw new ArgumentException("Nothing to pick from.", nameof(xs));
            return xs[Next(xs.Count)];
        }

        public void Shuffle<T>(IList<T> xs)
        {
            for (int i = xs.Count - 1; i > 0; i--)
            {
                int j = Next(i + 1);
                T t = xs[i]; xs[i] = xs[j]; xs[j] = t;
            }
        }
    }
}
