namespace Unvaled.Core
{
    /// <summary>One entry of the setup chain's difficulty list (DESIGN §4.2).</summary>
    public sealed class DifficultyOption
    {
        public int Difficulty;
        public Cue Label, Confirm;
        /// <summary>Spoken by live speech in place of the clips.</summary>
        public string Name;
    }

    /// <summary>One entry of the setup chain's magic step (NEXT-MILESTONE §3.1).</summary>
    public sealed class MagicOption
    {
        public MagicTrack Track;
        /// <summary>Persistent clips only: the spoils' own spell names; loot for Earn, the accept sound for none.</summary>
        public Cue[] Labels;
        public string Name;
    }

    /// <summary>Menu data the plugin builds its audio menus from (other menu labels are plain cues).</summary>
    public static class Menus
    {
        /// <summary>Casual is the game's Easy: the accessibility on-ramp, listed first.</summary>
        public static readonly DifficultyOption[] Difficulties =
        {
            new DifficultyOption { Difficulty = RecordBook.Easy, Label = Cue.DifficultyCasual, Confirm = Cue.DifficultyCasualConfirm, Name = "casual" },
            new DifficultyOption { Difficulty = RecordBook.Normal, Label = Cue.DifficultyNormal, Confirm = Cue.DifficultyNormalConfirm, Name = "normal" },
            new DifficultyOption { Difficulty = RecordBook.Hard, Label = Cue.DifficultyHard, Confirm = Cue.DifficultyHardConfirm, Name = "hard" },
        };

        /// <summary>Earn (as before) is first and the default.</summary>
        public static readonly MagicOption[] Magic =
        {
            new MagicOption { Track = MagicTrack.Earn, Labels = new[] { Cue.SpoilsLoot }, Name = "earn magic as spoils" },
            new MagicOption { Track = MagicTrack.Flame, Labels = new[] { Cue.SpoilsFlame }, Name = "flame sword training" },
            new MagicOption { Track = MagicTrack.Wall, Labels = new[] { Cue.SpoilsFireWall }, Name = "fire wall training" },
            new MagicOption { Track = MagicTrack.Both, Labels = new[] { Cue.SpoilsFlame, Cue.SpoilsFireWall }, Name = "flame sword and fire wall training" },
            // Not MenuEnd: that is the list-edge bump and the "not yet" reply.
            new MagicOption { Track = MagicTrack.None, Labels = new[] { Cue.MenuAccept }, Name = "no magic" },
        };

        public static MagicOption ForTrack(MagicTrack t)
        {
            foreach (MagicOption o in Magic)
                if (o.Track == t) return o;
            return Magic[0];
        }

        /// <summary>The option for a game difficulty; Normal for an unknown value.</summary>
        public static DifficultyOption ForDifficulty(int difficulty)
        {
            foreach (DifficultyOption o in Difficulties)
                if (o.Difficulty == difficulty) return o;
            return Difficulties[1];
        }
    }
}
