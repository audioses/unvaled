using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    public enum PracticeKind { Arena, SetPiece, Boss }

    /// <summary>One entry of the Unvaled menu's Practice list.</summary>
    public sealed class PracticeTarget
    {
        public PracticeKind Kind;
        /// <summary>The arena's scene, the set piece or the boss id (Bosses.All), by <see cref="Kind"/>; the General, the
        /// Pit's own champion, is a Boss with a scene and no id.</summary>
        public string Scene, Boss;
        public SetPiece Piece;
        /// <summary>Its menu label, also the log's "practice: ..." ("Arena: Wolf Hollow").</summary>
        public string Name;
    }

    /// <summary>Practice: a run that starts at one arena, set piece or boss, at a picked tier, and keeps no records.</summary>
    public static class Practice
    {
        public const int MaxTier = 5;

        /// <summary>Every arena that <paramref name="loadable"/> says the game has, then every set piece, then every boss (the General with the Pit).</summary>
        public static List<PracticeTarget> Targets(Func<string, bool> loadable) =>
            Arenas.All.Where(a => loadable(a.Scene))
                  .Select(a => new PracticeTarget { Kind = PracticeKind.Arena, Scene = a.Scene, Name = Label("Arena", Scenes.Arrival(a.Id)?.Place ?? a.Id) })
                  .Concat(SetPieces.Rotation.Select(p => new PracticeTarget { Kind = PracticeKind.SetPiece, Piece = p, Name = Label("Set piece", NameOf(p)) }))
                  .Concat(new[] { Arenas.Pit.Scene }.Where(loadable).Select(s => new PracticeTarget { Kind = PracticeKind.Boss, Scene = s, Name = Label("Boss", "The General") }))
                  .Concat(Bosses.All.Select(b => new PracticeTarget { Kind = PracticeKind.Boss, Boss = b.Id, Name = Label("Boss", b.Name) }))
                  .ToList();

        /// <summary>1 to 5; a boss only from its first tier (every boss can be the tier's last champion there, so none needs Chaos). The
        /// General only at Tier 1: from Tier 2 a boss takes his place.</summary>
        public static int[] Tiers(PracticeTarget t)
        {
            if (t.Kind == PracticeKind.Boss && t.Boss == null) return new[] { 1 };
            int from = t.Kind == PracticeKind.Boss ? Bosses.ById(t.Boss).MinTier : 1;
            return Enumerable.Range(from, MaxTier - from + 1).ToArray();
        }

        /// <summary>An arena missing from the rotation joins it before the last arena, so the tier still ends where its boss is.</summary>
        public static string[] Rotation(PracticeTarget t, string[] rotation)
        {
            if (t?.Scene == null || rotation.Contains(t.Scene)) return rotation;
            List<string> r = rotation.ToList();
            r.Insert(Math.Max(0, r.Count - 1), t.Scene);
            return r.ToArray();
        }

        /// <summary>
        /// An arena: its round, wave 1. A set piece: round 1, wave 1 (the piece plays first, "before tier N"). A boss: the
        /// tier's last round, wave 4 (<see cref="Bosses.Due"/>); the General: the Pit's round, wave 4. <paramref name="rotation"/> is <see cref="Rotation"/>'s.
        /// </summary>
        public static RunAddress Start(PracticeTarget t, int tier, string[] rotation)
        {
            int rounds = rotation.Length;
            switch (t.Kind)
            {
                case PracticeKind.Arena: return RunRules.Start(tier, Array.IndexOf(rotation, t.Scene) + 1, rounds);
                case PracticeKind.Boss: return new RunAddress(tier, t.Scene != null ? Array.IndexOf(rotation, t.Scene) + 1 : rounds, RunRules.WavesPerRound, rounds, RunRules.WavesPerRound);
                default: return RunRules.Start(tier, 1, rounds);
            }
        }

        /// <summary>The run's starting BossesUsed: for a boss, every other one, so Bosses.Choose has only it fresh.</summary>
        public static List<string> BossesUsed(PracticeTarget t) =>
            t?.Boss != null ? Bosses.All.Where(b => b.Id != t.Boss).Select(b => b.Id).ToList() : new List<string>();

        public static string NameOf(SetPiece p)
        {
            switch (p)
            {
                case SetPiece.RiverRaid: return "River raid";
                case SetPiece.Pursuit: return "Pursuit";
                case SetPiece.Bakery: return "Burning Bakery";
                case SetPiece.Shaman: return "Shaman duel";
                case SetPiece.SleepingCamp: return "Sleeping camp";
                default: return "Hunt";
            }
        }

        // "Boss: the Guardian", not "Boss: The Guardian".
        private static string Label(string kind, string name) =>
            kind + ": " + (name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name.Substring(4) : name);
    }
}
