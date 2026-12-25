using System;

namespace Unvaled.Infra
{
    /// <summary>
    /// Wraps every patch body (ARCHITECTURE §8): a Gauntlet patch that throws lets the game's own code run and trips
    /// the fail-safe. The save-guard prefixes do not use this; they fail closed instead.
    /// </summary>
    internal static class Guard
    {
        /// <summary>A bool prefix. On error it returns <paramref name="onError"/> (true = run the original).</summary>
        public static bool Prefix(string site, Func<bool> body, bool onError = true, bool trip = true)
        {
            try { return body(); }
            catch (Exception ex) { Fail(site, ex, trip); return onError; }
        }

        /// <summary>A void prefix, postfix or tick body.</summary>
        public static void Run(string site, Action body, bool trip = true)
        {
            try { body(); }
            catch (Exception ex) { Fail(site, ex, trip); }
        }

        private static void Fail(string site, Exception ex, bool trip)
        {
            try
            {
                Log.Error(site, ex);
                if (trip) FailSafe.Trip(site + ": " + ex.GetType().Name);
            }
            catch { /* a guard never throws into game code */ }
        }
    }
}
