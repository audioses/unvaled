using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Unvaled.Core;

namespace Unvaled.Services
{
    /// <summary>
    /// NVDA through its controller client (lib/nvda, deployed beside the plugin). speakSsml runs synchronously on a
    /// worker thread: NVDA reports marks only while the client's call is in progress (an RPC callback), and the call
    /// returns when the line is spoken or cut. Older NVDA without speakSsml gets speakText and a length estimate.
    /// </summary>
    internal sealed class NvdaBackend : ISpeechBackend
    {
        private const string Dll = "nvdaControllerClient.dll";
        private const int ErrorCancelled = 1223;
        private const int SymbolLevelUnchanged = -1, PriorityNormal = 0;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        [DllImport(Dll)]
        private static extern int nvdaController_testIfRunning();

        [DllImport(Dll, CharSet = CharSet.Unicode)]
        private static extern int nvdaController_speakText(string text);

        [DllImport(Dll)]
        private static extern int nvdaController_cancelSpeech();

        [DllImport(Dll, CharSet = CharSet.Unicode)]
        private static extern int nvdaController_speakSsml(string ssml, int symbolLevel, int priority, [MarshalAs(UnmanagedType.U1)] bool asynchronous);

        [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
        private delegate int MarkReached(string mark);

        [DllImport(Dll)]
        private static extern int nvdaController_setOnSsmlMarkReachedCallback(MarkReached callback);

        // Static so the native side never calls a collected delegate.
        private static readonly MarkReached OnMark = mark =>
        {
            int id;
            if (LiveSpeech.TryParseMark(mark, out id)) _current?.Finished(id);
            return 0;
        };

        private static bool _loadTried, _loaded;
        private static volatile SpeechTracker _current;

        private readonly SpeechTracker _t = new SpeechTracker();
        private volatile string _failure;

        public NvdaBackend()
        {
            _current = _t;
            try
            {
                // An empty asynchronous speakSsml says nothing; it fails only on an NVDA too old to have it.
                Ssml = nvdaController_speakSsml("<speak></speak>", SymbolLevelUnchanged, PriorityNormal, true) == 0
                       && nvdaController_setOnSsmlMarkReachedCallback(OnMark) == 0;
            }
            catch (Exception)
            {
                Ssml = false;
            }
        }

        /// <summary>False on an NVDA older than 2024.1: lines go through speakText.</summary>
        public bool Ssml { get; }

        public string Failure => _failure;

        /// <summary>
        /// Mono's DllImport does not search the BepInEx plugin folder, so the client is loaded by full path first;
        /// the DllImports then bind to the module already in the process.
        /// </summary>
        public static bool Running(string pluginDir)
        {
            try
            {
                if (!_loadTried)
                {
                    _loadTried = true;
                    _loaded = IntPtr.Size == 8 && LoadLibraryW(Path.Combine(pluginDir, Dll)) != IntPtr.Zero;
                }
                return _loaded && nvdaController_testIfRunning() == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool Speak(int id, string text)
        {
            double now = SpeechClock.Now, estimate = LiveSpeech.EstimateSeconds(text);
            _t.Begin(id, now + 3 * estimate + 5);   // a safety net: a hung call cannot hold the announcer forever
            var worker = new Thread(() => Run(id, text, now + estimate)) { IsBackground = true, Name = "vg-nvda" };
            worker.Start();
            return true;
        }

        private void Run(int id, string text, double estimatedEnd)
        {
            try
            {
                int rc = Ssml
                    ? nvdaController_speakSsml(LiveSpeech.Ssml(text, id), SymbolLevelUnchanged, PriorityNormal, false)
                    : nvdaController_speakText(text);
                // Spoken, or cut (by us, by a key press in NVDA, or by a cancel racing ahead of this line): over now,
                // so the next line starts at once instead of after the cut line's length in silence.
                if ((rc == 0 && Ssml) || rc == ErrorCancelled) _t.Finished(id);
                else if (rc == 0) _t.DueBy(id, estimatedEnd);   // speakText: no end report, the length estimate
                else Fail("NVDA call failed (error " + rc + ")");
            }
            catch (Exception ex)
            {
                Fail("NVDA call failed: " + ex.Message);
            }
        }

        private void Fail(string why)
        {
            _t.FinishAll();
            if (_failure == null) _failure = why;
        }

        public void Stop()
        {
            try { nvdaController_cancelSpeech(); }
            catch (Exception ex) { _failure = "NVDA cancel failed: " + ex.Message; }
        }

        public bool Done(int id) => _t.IsDone(id, SpeechClock.Now);

        /// <summary>A backend dropped mid-line (Speech.Output changed, game quit) must not keep NVDA talking.</summary>
        public void Dispose()
        {
            if (_current == _t) _current = null;
            try { nvdaController_cancelSpeech(); }
            catch (Exception) { }   // NVDA gone or the client never loaded: nothing to cut
        }
    }
}
