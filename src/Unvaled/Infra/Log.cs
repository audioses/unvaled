using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace Unvaled.Infra
{
    /// <summary>
    /// The BepInEx log with a "[site/phase T R W]" prefix on every line (ARCHITECTURE §14.1). Sighted helpers follow
    /// a run through this log, so it is the mod's only visual output.
    /// </summary>
    internal static class Log
    {
        private static ManualLogSource _src;
        private static readonly Dictionary<string, float> LastOnce = new Dictionary<string, float>();

        public static bool Verbose { get; set; }

        /// <summary>Set by the run owner: "phase T1 R2 W3", or null outside a run.</summary>
        public static Func<string> Context { get; set; }

        public static void Init(ManualLogSource src) => _src = src;

        public static void Info(string site, string msg) => Write(LogLevel.Info, site, msg);
        public static void Warn(string site, string msg) => Write(LogLevel.Warning, site, msg);
        public static void Error(string site, string msg) => Write(LogLevel.Error, site, msg);
        public static void Error(string site, Exception ex) => Write(LogLevel.Error, site, ex.ToString());

        public static void Debug(string site, string msg)
        {
            if (Verbose) Write(LogLevel.Info, site, msg);
        }

        /// <summary>A warning at most once per key every <paramref name="seconds"/> (pool pressure and the like).</summary>
        public static void WarnOnce(string key, string site, string msg, float seconds = 30f)
        {
            float now = Time.realtimeSinceStartup;
            float last;
            if (LastOnce.TryGetValue(key, out last) && now - last < seconds) return;
            LastOnce[key] = now;
            Warn(site, msg);
        }

        private static void Write(LogLevel level, string site, string msg)
        {
            string ctx = null;
            try { ctx = Context?.Invoke(); } catch { /* the prefix must never cost the line */ }
            string line = "[" + site + (string.IsNullOrEmpty(ctx) ? "" : "/" + ctx) + "] " + msg;
            if (_src != null) _src.Log(level, line);
            else UnityEngine.Debug.Log("[Unvaled] " + line);
        }
    }
}
