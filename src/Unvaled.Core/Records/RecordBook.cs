using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// Personal bests per difficulty plus recent runs, stored as BepInEx/config/Unvaled.records.txt (never in the
    /// game save), one tab-separated line each. Not Unity's JsonUtility: in the game it wrote a plugin's own classes
    /// as nothing, so no best was ever kept (deviation 145).
    /// </summary>
    public sealed class RecordBook
    {
        public const int RecentLimit = 20;

        // CombatManager.Difficulties order (game source): Normal = 0, Easy = 1, Hard = 2.
        public const int Normal = 0, Easy = 1, Hard = 2;

        private const string Header = "Unvaled records 1";

        public DifficultyBest[] best = new DifficultyBest[0];
        public RunEntry[] recent = new RunEntry[0];

        /// <summary>The end of a run still in progress, written at every round clear, and every new tier of a rush, for crash safety (DESIGN §9.3).</summary>
        public const string Checkpoint = "checkpoint";

        /// <summary>
        /// Records a finished (left, or checkpointed) run; true when it is a new best for that difficulty. A run's later
        /// entry replaces its own earlier one, so one run is one line in <see cref="recent"/>. <paramref name="run"/>
        /// tells runs apart: a fixed Gameplay.Seed gives every run the same seed. <paramref name="magic"/> (MagicTraining.Tag)
        /// keeps trained runs' bests apart from earned-magic ones.
        /// </summary>
        public bool Submit(int difficulty, Depth d, long copper, ulong seed, string end, long run = 0, string magic = "")
        {
            magic = magic ?? "";
            var entry = new RunEntry { difficulty = difficulty, depth = d, copper = copper, seed = seed, end = end, run = run, magic = magic };
            var runs = new List<RunEntry>(recent ?? new RunEntry[0]);
            RunEntry last = runs.LastOrDefault();
            if (run != 0) runs.RemoveAll(r => r.run == run);   // a run that was left and continued stays one line
            else if (last != null && last.run == run && last.seed == seed && last.end == Checkpoint) runs.Remove(last);
            runs.Add(entry);
            if (runs.Count > RecentLimit) runs.RemoveRange(0, runs.Count - RecentLimit);
            recent = runs.ToArray();

            var list = new List<DifficultyBest>(best ?? new DifficultyBest[0]);
            DifficultyBest current = list.FirstOrDefault(b => b != null && b.difficulty == difficulty && (b.magic ?? "") == magic);
            if (current != null && !(d > current.depth || (d.Equals(current.depth) && copper > current.copper))) return false;

            list.Remove(current);
            list.Add(new DifficultyBest { difficulty = difficulty, depth = d, copper = copper, seed = seed, magic = magic });
            best = list.Where(b => b != null).OrderBy(b => b.difficulty).ThenBy(b => b.magic ?? "", StringComparer.Ordinal).ToArray();
            return true;
        }

        public string ToText()
        {
            var lines = new List<string> { Header };
            foreach (DifficultyBest b in best ?? new DifficultyBest[0]) lines.Add(Line("best", b.difficulty, b.depth, b.copper, b.seed, b.magic));
            foreach (RunEntry r in recent ?? new RunEntry[0]) lines.Add(Line("run", r.difficulty, r.depth, r.copper, r.seed, r.magic, r.end, r.run));
            return string.Join("\n", lines) + "\n";
        }

        /// <summary>
        /// Reads <see cref="ToText"/>'s lines. One it cannot read (damaged, or from a newer version) is left out and
        /// counted in <paramref name="skipped"/>; a text without the header is no records file: FormatException.
        /// </summary>
        public static RecordBook Parse(string text, out int skipped)
        {
            skipped = 0;
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0 || lines[0] != Header) throw new FormatException("not a records file");
            var bests = new List<DifficultyBest>();
            var runs = new List<RunEntry>();
            foreach (string line in lines.Skip(1))
            {
                string[] f = line.Split('\t');
                bool isBest = f[0] == "best" && (f.Length == 7 || f.Length == 8);   // 7: an editor trimmed the empty tag's tab
                int difficulty, tier, round, wave;
                long copper, run = 0;
                ulong seed;
                if (!isBest && !(f[0] == "run" && f.Length == 10 && Number(f[9], out run))
                    || !Number(f[1], out difficulty) || !Number(f[2], out tier) || !Number(f[3], out round) || !Number(f[4], out wave)
                    || !Number(f[5], out copper) || !ulong.TryParse(f[6], NumberStyles.None, CultureInfo.InvariantCulture, out seed))
                {
                    skipped++;
                    continue;
                }
                var depth = new Depth(tier, round, wave);
                if (isBest) bests.Add(new DifficultyBest { difficulty = difficulty, depth = depth, copper = copper, seed = seed, magic = f.Length > 7 ? f[7] : "" });
                else runs.Add(new RunEntry { difficulty = difficulty, depth = depth, copper = copper, seed = seed, magic = f[7], end = f[8], run = run });
            }
            return new RecordBook { best = bests.ToArray(), recent = runs.ToArray() };
        }

        private static string Line(string kind, int difficulty, Depth d, long copper, ulong seed, string magic, params object[] more) =>
            string.Join("\t", new object[] { kind, difficulty, d.Tier, d.Round, d.Wave, copper, seed, magic ?? "" }.Concat(more)
                                  .Select(o => Convert.ToString(o, CultureInfo.InvariantCulture)));

        private static bool Number(string s, out long n) => long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);

        private static bool Number(string s, out int n) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);

        public Depth? Best(int difficulty, string magic = "")
        {
            magic = magic ?? "";
            DifficultyBest b = best?.FirstOrDefault(x => x != null && x.difficulty == difficulty && (x.magic ?? "") == magic);
            return b == null ? (Depth?)null : b.depth;
        }

        /// <summary>Whether this run (by its seed) set the standing best.</summary>
        public bool Holds(int difficulty, ulong seed, string magic) =>
            best?.Any(x => x != null && x.difficulty == difficulty && x.seed == seed && (x.magic ?? "") == (magic ?? "")) == true;

        /// <summary>DESIGN §9.3: a run whose difficulty changed is filed under the easiest one that was active.</summary>
        public static int Easiest(int a, int b) => Rank(a) <= Rank(b) ? a : b;

        private static int Rank(int difficulty) => difficulty == Easy ? 0 : difficulty == Normal ? 1 : 2;
    }

    public sealed class DifficultyBest
    {
        public int difficulty;
        public Depth depth;
        public long copper;
        public ulong seed;
        public string magic;   // MagicTraining.Tag; "" or missing = earned magic
    }

    public sealed class RunEntry
    {
        public int difficulty;
        public Depth depth;
        public long copper;
        public ulong seed;
        public string end;   // "death", "quit", "failsafe" or "checkpoint"
        public long run;     // the run's id (its start time in UTC ticks)
        public string magic; // MagicTraining.Tag; "" or missing = earned magic
    }
}
