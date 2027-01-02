using System;

namespace Unvaled.Core
{
    public struct DepositResult
    {
        public int Credited;
        public bool Overflowed;
    }

    /// <summary>The run's purse. It caps at 1995, the most the game's coin voice can say (critic C7).</summary>
    public sealed class Wallet
    {
        public const int Cap = 1995;

        public Wallet() { }

        /// <summary>A saved run's purse.</summary>
        public Wallet(int purse, long earned)
        {
            if (purse < 0 || purse > Cap || earned < 0) throw new ArgumentOutOfRangeException(nameof(purse));
            Purse = purse;
            Earned = earned;
        }

        public int Purse { get; private set; }

        /// <summary>Everything the run earned, overflow included: the score tie-breaker.</summary>
        public long Earned { get; private set; }

        public DepositResult Deposit(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            int credited = Math.Min(amount, Cap - Purse);
            Purse += credited;
            Earned += amount;
            return new DepositResult { Credited = credited, Overflowed = credited < amount };
        }

        public bool TrySpend(int price)
        {
            if (price < 0) throw new ArgumentOutOfRangeException(nameof(price));
            if (price > Purse) return false;
            Purse -= price;
            return true;
        }
    }
}
