namespace Unvaled.Core
{
    /// <summary>Where the run is. All four counters are 1-based.</summary>
    public struct RunAddress
    {
        public int Tier, Round, Wave;
        public int RoundsPerTier, WavesPerRound;

        public RunAddress(int tier, int round, int wave, int roundsPerTier, int wavesPerRound)
        {
            Tier = tier; Round = round; Wave = wave; RoundsPerTier = roundsPerTier; WavesPerRound = wavesPerRound;
        }

        public bool IsChampionWave => Wave == WavesPerRound;
        public int WaveIndexInTier => (Round - 1) * WavesPerRound + (Wave - 1);

        public override string ToString() => "T" + Tier + " R" + Round + " W" + Wave;
    }
}
