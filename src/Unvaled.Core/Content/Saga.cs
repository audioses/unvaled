using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The run as one story (playtest: "an ever ending story"): a thread chosen at the start returns at each new tier, each
    /// arrival leaves the last place (or set piece) behind, each camp follows from the wave just fought, and a set piece is
    /// announced as the road's next turn instead of offered. One short line each, from the game's own places and foes.
    /// Its own Rng, so the story never shifts a fight's rolls.
    /// </summary>
    public sealed class Saga
    {
        private sealed class Land
        {
            public string Id, Place, Foes, Leader, From;
            public Land(string id, string place, string foes, string leader, string from)
            {
                Id = id; Place = place; Foes = foes; Leader = leader; From = from;
            }
        }

        private sealed class Thread
        {
            public string Id, Opening;
            public string[] Progress;
        }

        private static readonly Land[] Lands =
        {
            new Land("training", "the Training Grounds", "the fighters", "the captain", "from the crowd"),
            new Land("wolves", "Wolf Hollow", "the wolves", "the alpha", "out of the dark"),
            new Land("yard", "the Soldiers' Yard", "the soldiers", "the knight", "through the smoke"),
            new Land("ridge", "Clansman Ridge", "the raiders", "the clan chief", "down the slopes"),
            new Land("nether", "the Nether Den", "the nether wolves", "the pack leader", "out of the dark"),
            new Land("bandits", "the Bandit Camp", "the bandits", "the bandit leader", "from the trees"),
            new Land("pit", "the Pit", "the General's men", "the General", "from the crowd"),
        };

        private static readonly Land Elsewhere = new Land("", "the last fight", "the enemy", "their champion", "from ahead");

        private static readonly Thread[] Threads =
        {
            new Thread
            {
                Id = "horn", Opening = "Far off, the General's war horn. Every fight brings you closer to him.",
                Progress = new[] { "The horn again, nearer now.", "You can smell his army's campfires.", "His banners crack in the wind ahead." },
            },
            new Thread
            {
                Id = "greely", Opening = "Greely is under siege. Every camp you break buys the town another day.",
                Progress = new[] { "A rider from Greely: the gates still hold.", "Smoke over Greely, but its bells still ring.", "Greely's bells ring for you tonight." },
            },
            new Thread
            {
                Id = "relic", Opening = "Greely's relic is gone, and the thief's trail runs through every camp in the Vale.",
                Progress = new[] { "A trader swears the relic passed this way.", "You hear it hum, faintly, somewhere ahead.", "The thief knows you're coming." },
            },
            new Thread
            {
                Id = "shepherd", Opening = "The Shepherd went ahead to scout and never came back. Follow his trail.",
                Progress = new[] { "His crook, dropped in the mud. He came this way.", "Someone saw an old man taken east, under guard.", "Close now. You hear his voice on the wind, or think you do." },
            },
        };

        private static readonly string[] Onward =
        {
            "You leave {P} behind.", "The road from {P} runs on.", "{P} is behind you now.", "From {P}, the tracks lead on.",
        };

        private static readonly string[] Regroup =
        {
            "{F} fall back, but more are coming {W}.", "Catch your breath. {F} are regrouping.", "{F} are down. You hear more {W}.",
            "{F} didn't expect this. They send more.", "Quiet, for a moment. Then {F} again, {W}.",
        };

        private static readonly string[] Hurt = { "You're bleeding, and {F} can smell it.", "Your arms are heavy. {F} won't wait." };
        private static readonly string[] Clean = { "Not a scratch on you. {F} start to hesitate.", "Clean work. Even {F} saw that." };
        private static readonly string[] Champion = { "{L} has seen enough, and comes for you.", "{F} part. {L} steps forward." };
        private static readonly string[] Boss = { "The ground trembles. Something worse than {F} is coming.", "{F} scatter. They know what comes next." };

        private readonly Rng _rng;
        private readonly Thread _thread;
        private readonly Dictionary<string[], int> _last = new Dictionary<string[], int>();
        private Land _here;

        public Saga(ulong seed)
        {
            _rng = new Rng(seed ^ 0x5A6A5A6A5A6A5A6AUL);
            _thread = Threads[_rng.Next(Threads.Length)];
        }

        public string ThreadId => _thread.Id;

        /// <summary>The arrival's lead: the run's thread first, else the last place (or set piece) left behind, and at a new tier the thread again.</summary>
        public string Arrive(string arenaId, bool first, int tier, bool newTier, SetPiece? after)
        {
            Land from = _here;
            _here = LandOf(arenaId);
            if (first || from == null) return _thread.Opening;
            string road = after.HasValue ? After(after.Value) + ", you take the road on." : Fill(Pick(Onward), from);
            return newTier ? road + " " + Progress(tier) : road;
        }

        /// <summary>The camp's line before the Ready line, following the wave just fought.</summary>
        public string Camp(string arenaId, int nextWave, int waves, bool boss, int hpPercent, bool perfect)
        {
            Land l = _here = LandOf(arenaId);
            string[] pool = boss ? Boss : nextWave >= waves ? Champion : hpPercent < 35 ? Hurt : perfect ? Clean : Regroup;
            return Fill(Pick(pool), l);
        }

        /// <summary>The set piece as the road's next turn (it is no longer offered), from where the tier ended.</summary>
        public string Lead(SetPiece piece, string arenaId)
        {
            string p = LandOf(arenaId).Place;
            switch (piece)
            {
                case SetPiece.RiverRaid: return Cap("Past " + p + " the road meets the river, and pirates are rowing for the ferry.");
                case SetPiece.Pursuit: return Cap("On the road out of " + p + ", wolves pick up your scent.");
                case SetPiece.Bakery: return Cap("Smoke on the road from " + p + ". A bakery burns, and its baker wants a fight.");
                case SetPiece.Shaman: return Cap("Beyond " + p + ", a shaman waits on the path, fire in his hands.");
                case SetPiece.SleepingCamp: return Cap("Night falls past " + p + ". Raiders sleep round a fire ahead.");
                default: return Cap("The road from " + p + " runs into the forest. Time to hunt for supper.");
            }
        }

        private static string After(SetPiece piece)
        {
            switch (piece)
            {
                case SetPiece.RiverRaid: return "Still soaked from the river";
                case SetPiece.Pursuit: return "Still out of breath from the chase";
                case SetPiece.Bakery: return "Still smelling of the bakery's smoke";
                case SetPiece.Shaman: return "The shaman's fire still ringing in your ears";
                case SetPiece.SleepingCamp: return "The raiders' camp silent behind you";
                default: return "With fresh meat in your pack";
            }
        }

        // Tier 2 brings the first step of the thread; past the last, it keeps its last.
        private string Progress(int tier) => _thread.Progress[System.Math.Min(System.Math.Max(tier - 2, 0), _thread.Progress.Length - 1)];

        // Never the same line twice in a row from one pool.
        private string Pick(string[] pool)
        {
            int last;
            int i = _rng.Next(pool.Length);
            if (pool.Length > 1 && _last.TryGetValue(pool, out last) && i == last) i = (i + 1 + _rng.Next(pool.Length - 1)) % pool.Length;
            _last[pool] = i;
            return pool[i];
        }

        private static Land LandOf(string arenaId) => Lands.FirstOrDefault(l => l.Id == arenaId) ?? Elsewhere;

        private static string Fill(string line, Land l) =>
            Cap(line.Replace("{P}", l.Place).Replace("{F}", l.Foes).Replace("{L}", l.Leader).Replace("{W}", l.From));

        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
