using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// A run as it stood when a camp or a shop opened, before anything was rolled there: BepInEx/config/Unvaled.run.txt,
    /// one "name, tab, value" line each (never the game save). The dice are in it, so continuing gives the same offer,
    /// break or stock again: leaving and coming back never rerolls.
    /// </summary>
    public sealed class RunSave
    {
        private const string Header = "Unvaled run 1", End = "end";

        public RunState Run = new RunState();
        public ulong Dice;
        public int HitPoints, WaveEndHpPercent;
        /// <summary>At the shop after a champion, not a camp.</summary>
        public bool Shop;
        public RunAddress Start;
        public string LastOmen;
        /// <summary>The setup's own gear, for Again after the run.</summary>
        public Kit StartKit;
        /// <summary>The setup's picks that live in the config, where another run's setup may change them meanwhile.</summary>
        public PressureMode Pressure;
        public bool SetPieces = true;

        public string ToText()
        {
            var lines = new Lines { Values = new Dictionary<string, string>(), Writing = true };
            Fields(lines);
            return Header + "\n" + string.Join("\n", lines.Values.Select(v => v.Key + "\t" + v.Value)) + "\n" + End + "\n";
        }

        /// <summary>Null when the text is no run this version can go on with (damaged, cut short, or an arena it does not know).</summary>
        public static RunSave Parse(string text)
        {
            string[] lines = (text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0 || lines[0] != Header || lines[lines.Length - 1] != End) return null;
            var values = new Dictionary<string, string>();
            foreach (string[] f in lines.Skip(1).Select(l => l.Split(new[] { '\t' }, 2)))
                if (f.Length == 2) values[f[0]] = f[1];
            var s = new RunSave();
            try { s.Fields(new Lines { Values = values }); }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is ArgumentException) { return null; }
            return s.Usable ? s : null;
        }

        private bool Usable
        {
            get
            {
                RunAddress at = Run.At;
                return Run.Rotation?.Length > 0 && Run.Rotation.All(a => Arenas.ByScene(a) != null)
                    && at.Tier >= 1 && at.Round >= 1 && at.Round <= Run.Rotation.Length && at.RoundsPerTier == Run.Rotation.Length
                    && at.Wave >= 1 && at.Wave <= at.WavesPerRound && at.WavesPerRound == RunRules.WavesPerRound
                    && HitPoints > 0 && Dice != 0 && Kitted(Run.Kit) && Kitted(StartKit)
                    && Enum.IsDefined(typeof(MagicTrack), Run.Magic) && Menus.ForDifficulty(Run.Difficulty)?.Difficulty == Run.Difficulty;
            }
        }

        private static bool Kitted(Kit k) => !new[] { k.Weapon, k.Armour, k.Shield, k.Bow }.Any(string.IsNullOrEmpty);

        // Each value once, for both ways, so reading and writing cannot drift apart. RunSaveTests checks that every field of
        // RunState is here; LastBlockTime (the session's clock) is the one left out.
        private void Fields(Lines f)
        {
            RunState r = Run;
            f.Of("id", ref r.Id, Long);
            f.Of("seed", ref r.Seed, ULong);
            f.Of("dice", ref Dice, ULong);
            f.Of("difficulty", ref r.Difficulty, Int);
            f.Of("easiestDifficulty", ref r.EasiestDifficulty, Int);
            f.Of("at", ref r.At, Address, Write);
            f.Of("start", ref Start, Address, Write);
            f.Of("shop", ref Shop, bool.Parse);
            f.Of("rotation", ref r.Rotation, v => List(v, s => s).ToArray(), v => string.Join(",", v));
            f.Of("hitPoints", ref HitPoints, Int);
            f.Of("hpCarry", ref r.HpCarry, Int);
            f.Of("waveEndHp", ref WaveEndHpPercent, Int);
            f.Of("waveDamaged", ref r.WaveDamaged, bool.Parse);
            int purse = r.Wallet.Purse, kills = r.Streak.Kills;
            long earned = r.Wallet.Earned;
            f.Of("purse", ref purse, Int);
            f.Of("earned", ref earned, Long);
            f.Of("streak", ref kills, Int);
            Kit kit = r.Kit;
            f.Of("kit", ref kit, KitOf, Write);
            f.Of("startKit", ref StartKit, KitOf, Write);
            if (!f.Writing)
            {
                r.Wallet = new Wallet(purse, earned);
                r.Streak = new Streak(kills);
                r.Kit = kit;   // before the waves held: a new kit restarts them
            }
            f.Of("weaponWaves", ref r.WeaponWaves, Int);
            f.Of("armourWaves", ref r.ArmourWaves, Int);
            f.Of("fireSword", ref r.FireSword, Int);
            f.Of("fireWall", ref r.FireWall, Int);
            f.Of("hitMana", ref r.HitMana, Int);
            f.Of("blockMana", ref r.BlockMana, Int);
            f.Of("magic", ref r.Magic, EnumOf<MagicTrack>);
            f.Text("magicTag", ref r.MagicTag);
            f.Of("volleys", ref r.Volleys, bool.Parse);
            f.Of("secondWind", ref r.SecondWind, bool.Parse);
            f.Text("nextWeapon", ref r.NextOfferWeapon);
            f.Text("nextArmour", ref r.NextOfferArmour);
            f.Text("brokeWeapon", ref r.BrokeWeapon);
            f.Text("brokeArmour", ref r.BrokeArmour);
            f.Of("bossesUsed", ref r.BossesUsed, v => List(v, s => s), v => string.Join(",", v));
            f.Of("chaos", ref r.Chaos, bool.Parse);
            f.Of("rush", ref r.Rush, bool.Parse);
            f.Text("weaponBranch", ref r.WeaponBranch);
            f.Of("chaosLast", ref r.ChaosLast, v => List(v, EnumOf<ChaosEvent>), v => string.Join(",", v));
            f.Of("chaosGearAt", ref r.ChaosGearAt, Int);
            f.Text("chaosPack", ref r.ChaosPack);
            f.Of("chaosVolley", ref r.ChaosVolley, bool.Parse);
            f.Of("chaosBoss", ref r.ChaosBoss, bool.Parse);
            f.Of("chaosRise", ref r.ChaosRise, bool.Parse);
            f.Of("chaosBoard", ref r.ChaosBoard, bool.Parse);
            f.Of("chaosBarrage", ref r.ChaosBarrage, EnumOf<BarrageKind>);
            f.Of("setPiecesOffered", ref r.SetPiecesOffered, v => List(v, EnumOf<SetPiece>), v => string.Join(",", v));
            f.Text("lastOmen", ref LastOmen);
            f.Of("pressure", ref Pressure, EnumOf<PressureMode>);
            f.Of("setPieces", ref SetPieces, bool.Parse);
        }

        private static int Int(string v) => int.Parse(v, CultureInfo.InvariantCulture);

        private static long Long(string v) => long.Parse(v, CultureInfo.InvariantCulture);

        private static ulong ULong(string v) => ulong.Parse(v, CultureInfo.InvariantCulture);

        private static T EnumOf<T>(string v) => (T)Enum.Parse(typeof(T), v);

        private static List<T> List<T>(string v, Func<string, T> item) => v.Length == 0 ? new List<T>() : v.Split(',').Select(item).ToList();

        private static RunAddress Address(string v)
        {
            List<int> n = List(v, Int);
            if (n.Count != 5) throw new FormatException(v);
            return new RunAddress(n[0], n[1], n[2], n[3], n[4]);
        }

        private static string Write(RunAddress a) => string.Join(",", new[] { a.Tier, a.Round, a.Wave, a.RoundsPerTier, a.WavesPerRound });

        private static Kit KitOf(string v)
        {
            List<string> k = List(v, s => s);
            if (k.Count != 4) throw new FormatException(v);
            return new Kit(k[0], k[1], k[2], k[3]);
        }

        private static string Write(Kit k) => string.Join(",", new[] { k.Weapon, k.Armour, k.Shield, k.Bow });

        private sealed class Lines
        {
            public Dictionary<string, string> Values;
            public bool Writing;

            /// <summary>A missing line (the run is from before this value existed) keeps the default; <see cref="Usable"/> has
            /// the last word, and a file cut short has no End.</summary>
            public void Of<T>(string name, ref T value, Func<string, T> read, Func<T, string> write = null)
            {
                if (Writing) Values[name] = write != null ? write(value) : Convert.ToString(value, CultureInfo.InvariantCulture);
                else if (Values.TryGetValue(name, out string v)) value = read(v);
            }

            /// <summary>A text that may be null: then it has no line.</summary>
            public void Text(string name, ref string value)
            {
                if (!Writing) value = Values.TryGetValue(name, out string v) ? v : null;
                else if (value != null) Values[name] = value;
            }
        }
    }
}
