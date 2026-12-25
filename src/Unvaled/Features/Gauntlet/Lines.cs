using System.Collections.Generic;
using Unvaled.Core;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// The spoken progress numbers (DESIGN §2, §9.4). An unspeakable number adds nothing rather than a wrong clip;
    /// the surrounding earcons still mark the place.
    /// </summary>
    internal static class Lines
    {
        public static Utterance Narrator() => new Utterance(Channel.Narrator);

        public static Utterance Tier(this Utterance u, int tier) => u.Clips(NumberSpeech.Tier(tier));

        /// <summary>"R of five": the open-map earcon, then the round over the rotation length.</summary>
        public static Utterance Round(this Utterance u, int round, int rounds) => u.Clip(Cue.RoundEarcon).RoundNumber(round, rounds);

        /// <summary>"R of five" alone (on arrival the tier clip sits between the earcon and the number).</summary>
        public static Utterance RoundNumber(this Utterance u, int round, int rounds) =>
            u.Clips(NumberSpeech.Number(round)).Clips(Of(rounds));

        /// <summary>"W of four", without its earcon (the briefing adds it).</summary>
        public static Utterance Wave(this Utterance u, int wave) =>
            u.Clips(NumberSpeech.Number(wave)).Clips(Of(RunRules.WavesPerRound));

        public static Utterance Depth(this Utterance u, Depth d, int rounds) => u.Tier(d.Tier).Round(d.Round, rounds).Wave(d.Wave);

        /// <summary>DESIGN §8.4: the purse is full, so the overflow is lost; never silently.</summary>
        public static Utterance PurseFull(this Utterance u) =>
            u.Coin(Wallet.Cap, Cue.CopperYouHave).Clip(Cue.MenuEnd).Text("Your purse is full at " + Phrases.Copper(Wallet.Cap) + ". The rest is lost, so go spend some.");

        /// <summary>A cue and its text (Phrases.Of), for cues picked at run time.</summary>
        public static Utterance Line(this Utterance u, Cue c) => u.Clip(c).Text(Phrases.Of(c));

        /// <summary>The item's own display name (ItemDescription.Text[0], what the character menu shows).</summary>
        public static string NameOf(ItemStats item)
        {
            if (!item) return "nothing";
            string[] t = item.ItemDescription != null ? item.ItemDescription.Text : null;
            return t != null && t.Length > 0 && !string.IsNullOrEmpty(t[0]) ? t[0].Trim() : item.name;
        }

        /// <summary>The item's stat lines as text ("Damage: high."), as the character menu lists them.</summary>
        public static string StatsOf(ItemStats item)
        {
            var parts = new List<string>();
            if (item && item.ItemStatDescriptions != null)
                foreach (ItemStats.Description d in item.ItemStatDescriptions)
                {
                    if (d?.Text == null || d.Text.Length == 0 || string.IsNullOrEmpty(d.Text[0])) continue;
                    parts.Add(d.Text[0].Trim() + (d.Text.Length > 1 && !string.IsNullOrEmpty(d.Text[1]) ? ": " + d.Text[1].Trim() : "") + ".");
                }
            return NameOf(item) + ". " + (parts.Count > 0 ? string.Join(" ", parts.ToArray()) : "No stats listed.");
        }

        /// <summary>The item's stat chain clips (ItemStatDescriptions' Audio), as the campaign shop plays them.</summary>
        public static Utterance StatSounds(this Utterance u, ItemStats item)
        {
            if (item && item.ItemStatDescriptions != null)
                foreach (ItemStats.Description d in item.ItemStatDescriptions)
                    if (d?.Audio != null)
                        foreach (SoundEvent se in d.Audio) u.Sound(se);
            return u;
        }

        private static string[] Of(int n)
        {
            string e = NumberSpeech.OfN(n);
            return e == null ? null : new[] { e };
        }
    }
}
