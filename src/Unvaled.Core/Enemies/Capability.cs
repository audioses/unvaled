using System;

namespace Unvaled.Core
{
    /// <summary>What a captured template can do, decided from its own sounds and data (a trait needs its sounds).</summary>
    [Flags]
    public enum Capability
    {
        None = 0, Parry = 1, CounterVoice = 2, ChargeVoice = 4, ArmourImpacts = 8, ChangePosition = 16,
        ComboPatterns = 32, FastPreAttack = 64, PreComboVoice = 128, TauntVoice = 256, FoundVoice = 512, DiscoverVoice = 1024,
        RangedStats = 2048, SideSwipeSounds = 4096
    }
}
