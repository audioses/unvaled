using System;

namespace Unvaled.Core
{
    /// <summary>The score (DESIGN §9.2): tier, then round, then wave reached.</summary>
    public struct Depth : IComparable<Depth>, IEquatable<Depth>
    {
        public int Tier, Round, Wave;

        public Depth(int tier, int round, int wave)
        {
            Tier = tier; Round = round; Wave = wave;
        }

        public static Depth Of(RunAddress a) => new Depth(a.Tier, a.Round, a.Wave);

        public int CompareTo(Depth o)
        {
            int c = Tier.CompareTo(o.Tier);
            if (c != 0) return c;
            c = Round.CompareTo(o.Round);
            return c != 0 ? c : Wave.CompareTo(o.Wave);
        }

        public bool Equals(Depth o) => CompareTo(o) == 0;
        public override bool Equals(object obj) => obj is Depth && Equals((Depth)obj);
        public override int GetHashCode() => (Tier * 397 + Round) * 397 + Wave;

        public static bool operator >(Depth a, Depth b) => a.CompareTo(b) > 0;
        public static bool operator <(Depth a, Depth b) => a.CompareTo(b) < 0;

        public override string ToString() => "T" + Tier + " R" + Round + " W" + Wave;
    }
}
