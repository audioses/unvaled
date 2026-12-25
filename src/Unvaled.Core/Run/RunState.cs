using System.Collections.Generic;

namespace Unvaled.Core
{
    /// <summary>The whole run as plain data. Owned by RunController; nothing here touches the game.</summary>
    public sealed class RunState
    {
        /// <summary>Tells runs apart in the records (a fixed seed repeats); the start time in UTC ticks.</summary>
        public long Id;
        public ulong Seed;
        public int Difficulty, EasiestDifficulty;
        public RunAddress At;
        public string[] Rotation;
        public Wallet Wallet = new Wallet();
        public Streak Streak = new Streak();
        /// <summary>A new weapon or armour restarts that slot's wear count, wherever the kit changes (MILESTONE-3 §6.2).</summary>
        public Kit Kit
        {
            get => _kit;
            set
            {
                if (value.Weapon != _kit.Weapon) WeaponWaves = 0;
                if (value.Armour != _kit.Armour) ArmourWaves = 0;
                _kit = value;
            }
        }
        private Kit _kit;
        public int FireSword, FireWall, HitMana, BlockMana;
        /// <summary>The setup's magic step (MagicTraining.Apply) and the records tag it files the run under.</summary>
        public MagicTrack Magic;
        public string MagicTag = "";
        /// <summary>The setup's bow step: wave 1 of rounds 2 and up opens with a bow volley (NEXT-MILESTONE §2).</summary>
        public bool Volleys;
        public bool SecondWind;
        public int HpCarry;
        public bool WaveDamaged;
        public float LastBlockTime;
        public string NextOfferWeapon, NextOfferArmour;   // rolled at camp entry; null = slot unchanged
        /// <summary>MILESTONE-3 §6.2 (Wear): waves cleared with the weapon and armour now held.</summary>
        public int WeaponWaves, ArmourWaves;
        /// <summary>MILESTONE-3 §2.3: what broke since the last shop (asset; null = nothing), stocked there for buy-back.</summary>
        public string BrokeWeapon, BrokeArmour;
        /// <summary>MILESTONE-3 §1.5: boss ids fought this run, so none repeats until the pool runs out.</summary>
        public List<string> BossesUsed = new List<string>();
        /// <summary>MILESTONE-3 §3: a Chaos run (the menu's "Chaos run"; Again keeps it).</summary>
        public bool Chaos;
        /// <summary>Deviation 123: a Rush run (the menu's "Rush"; Again keeps it): one endless fight, the address climbing per batch.</summary>
        public bool Rush;
        /// <summary>Deviation 136: the weapon starter's name, whose branch the Rush's step-ups climb.</summary>
        public string WeaponBranch;
        /// <summary>ChaosDirector: the last camp's events that fired (none repeats next time), and the camp of the last gear event.</summary>
        public List<ChaosEvent> ChaosLast = new List<ChaosEvent>();
        public int ChaosGearAt = ChaosDirector.NoGearYet;
        /// <summary>The next wave's Beast pack family (null = none), Surprise volley, wave-4 boss (§3.2) and Rising dead (MILESTONE-4), for its plan.</summary>
        public string ChaosPack;
        public bool ChaosVolley, ChaosBoss, ChaosRise, ChaosBoard;
        /// <summary>MILESTONE-4 §3: the next wave's Arrow storm or Fireball barrage (None = neither).</summary>
        public BarrageKind ChaosBarrage;
        /// <summary>MILESTONE-4 §3a: the set pieces offered in this lap of the rotation (SetPieces.Next).</summary>
        public List<SetPiece> SetPiecesOffered = new List<SetPiece>();
    }
}
