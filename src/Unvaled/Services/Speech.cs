using System;
using System.Diagnostics;
using System.IO;
using Unvaled.Core;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>One live speech output. Never throws: a failure sets <see cref="Failure"/> and the service drops it.</summary>
    internal interface ISpeechBackend : IDisposable
    {
        /// <summary>False when the line could not be handed over (then <see cref="Failure"/> says why).</summary>
        bool Speak(int id, string text);

        void Stop();

        bool Done(int id);

        /// <summary>Non-null once the backend is unusable; read from the main thread, set from any.</summary>
        string Failure { get; }
    }

    internal static class SpeechClock
    {
        private static readonly Stopwatch Watch = Stopwatch.StartNew();

        public static double Now => Watch.Elapsed.TotalSeconds;
    }

    /// <summary>
    /// Says text for lines the game has no clip for (Speech.Output). The backend is chosen at startup and again
    /// whenever Speech.Output changes, NVDA goes away, or (Auto, Nvda) NVDA is found running again. Main thread only.
    /// </summary>
    internal sealed class Speech : IDisposable
    {
        public const string SapiExe = "ValeSpeech.exe";
        /// <summary>How often a line looks for NVDA while it is not the backend (testIfRunning is a local RPC).</summary>
        public const double NvdaProbeSeconds = 5;

        private readonly ModConfig _cfg;
        private readonly string _dir;
        private ISpeechBackend _backend;
        private SpeechBackendKind _kind;
        private int _nextId;
        private double _nextProbe;

        public Speech(ModConfig cfg, string pluginDir)
        {
            _cfg = cfg;
            _dir = pluginDir;
            cfg.SpeechOutput.SettingChanged += (s, e) => Choose();
            Choose();
        }

        public bool Live => _backend != null;

        /// <summary>Speech.ReplaceVoiceClips with a live backend: text replaces the narrator clips it carries.</summary>
        public bool ReplacesClips => _backend != null && _cfg.ReplaceVoiceClips.Value;

        public void Choose()
        {
            Drop();
            SpeechOutput want = _cfg.SpeechOutput.Value;
            bool nvda = want != SpeechOutput.Off && want != SpeechOutput.Sapi && NvdaBackend.Running(_dir);
            string exe = Path.Combine(_dir, SapiExe);
            string reason;
            _kind = LiveSpeech.Choose(want, nvda, File.Exists(exe), out reason);
            if (_kind == SpeechBackendKind.Nvda) _backend = new NvdaBackend();
            else if (_kind == SpeechBackendKind.Sapi) _backend = new SapiBackend(exe, () => _cfg.SapiRate.Value);
            Log.Info("speech", _kind == SpeechBackendKind.Off ? "off: " + reason
                : _kind == SpeechBackendKind.Nvda ? "nvda" + (((NvdaBackend)_backend).Ssml ? "" : " (speakText: this NVDA has no speakSsml)")
                : "sapi");
        }

        /// <summary>The line's id for <see cref="Done"/>; 0 when nothing is spoken (no backend, empty text, failure).</summary>
        public int Speak(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            ProbeNvda();
            if (_backend != null) Failed();   // a lost backend is replaced (or dropped) before this line, not instead of it
            if (_backend == null) return 0;
            int id = ++_nextId;
            if (_backend.Speak(id, text)) return id;
            Failed();
            return 0;
        }

        public bool Done(int id) => _backend == null || Failed() || _backend.Done(id);

        /// <summary>Cuts whatever is being said, like a screen reader on a new menu line.</summary>
        public void Stop() => _backend?.Stop();

        public void Dispose() => Drop();

        // NVDA started after the game, or restarted after a crash: switch back to it instead of staying on SAPI or
        // silent for the rest of the session.
        private void ProbeNvda()
        {
            SpeechOutput want = _cfg.SpeechOutput.Value;
            if (_kind == SpeechBackendKind.Nvda || (want != SpeechOutput.Auto && want != SpeechOutput.Nvda)) return;
            double now = SpeechClock.Now;
            if (now < _nextProbe) return;
            _nextProbe = now + NvdaProbeSeconds;
            if (NvdaBackend.Running(_dir)) Choose();
        }

        private void Drop()
        {
            ISpeechBackend b = _backend;
            _backend = null;
            if (b == null) return;
            try { b.Dispose(); }
            catch (Exception ex) { Log.Warn("speech", "dispose: " + ex.Message); }
        }

        // One warning per failure. A lost NVDA is chosen again (Auto falls back to SAPI); a failed SAPI helper stays
        // off until Speech.Output changes, so a broken install cannot restart it on every line.
        private bool Failed()
        {
            string f = _backend.Failure;
            if (f == null) return false;
            Log.Warn("speech", f);
            if (_kind == SpeechBackendKind.Nvda) Choose();
            else
            {
                Drop();
                Log.Info("speech", "off: sapi failed");
            }
            return true;
        }
    }
}
