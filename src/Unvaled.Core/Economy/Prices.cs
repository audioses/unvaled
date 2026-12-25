using System;

namespace Unvaled.Core
{
    /// <summary>Quartermaster prices (DESIGN §8.3). Shield prices are the items' own costs (Gear).</summary>
    public static class Prices
    {
        public const int SecondWind = 150;

        public static int Heal(int tier) => Math.Min(40 + 10 * (tier - 1), 90);

        /// <summary>Playtest: your old item costs double, so the shop nudges you toward something new.</summary>
        public const int BuyBackMul = 2;

        public static int Gear(int cost, bool buyBack) => buyBack ? cost * BuyBackMul : cost;
    }
}
