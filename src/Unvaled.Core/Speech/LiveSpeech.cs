using System;
using System.Text;

namespace Unvaled.Core
{
    /// <summary>Speech.Output: which live speech the mod uses for lines the game has no clip for.</summary>
    public enum SpeechOutput { Auto, Nvda, Sapi, Off }

    public enum SpeechBackendKind { Off, Nvda, Sapi }

    /// <summary>The pure rules of live speech: backend choice, the SSML NVDA gets, and how long a line takes.</summary>
    public static class LiveSpeech
    {
        public const string MarkPrefix = "vg-";

        /// <summary>Auto: NVDA when it runs, else SAPI when the helper is installed. A named backend never falls back.</summary>
        public static SpeechBackendKind Choose(SpeechOutput want, bool nvdaRunning, bool sapiInstalled, out string reason)
        {
            reason = null;
            switch (want)
            {
                case SpeechOutput.Off:
                    reason = "Speech.Output is Off";
                    return SpeechBackendKind.Off;
                case SpeechOutput.Nvda:
                    if (nvdaRunning) return SpeechBackendKind.Nvda;
                    reason = "NVDA is not running";
                    return SpeechBackendKind.Off;
                case SpeechOutput.Sapi:
                    if (sapiInstalled) return SpeechBackendKind.Sapi;
                    reason = "ValeSpeech.exe is missing";
                    return SpeechBackendKind.Off;
                default:
                    if (nvdaRunning) return SpeechBackendKind.Nvda;
                    if (sapiInstalled) return SpeechBackendKind.Sapi;
                    reason = "NVDA is not running and ValeSpeech.exe is missing";
                    return SpeechBackendKind.Off;
            }
        }

        /// <summary>The text with a trailing mark, so NVDA reports when the line has been spoken.</summary>
        public static string Ssml(string text, int id) => "<speak>" + Escape(text) + "<mark name=\"" + MarkName(id) + "\"/></speak>";

        public static string MarkName(int id) => MarkPrefix + id;

        public static bool TryParseMark(string mark, out int id)
        {
            id = 0;
            return mark != null && mark.StartsWith(MarkPrefix, StringComparison.Ordinal)
                && int.TryParse(mark.Substring(MarkPrefix.Length), System.Globalization.NumberStyles.None,
                                System.Globalization.CultureInfo.InvariantCulture, out id);
        }

        /// <summary>XML-escapes the text and drops characters XML 1.0 cannot carry (control characters).</summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length + 16);
            foreach (char c in text)
            {
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    // Quotes need no escape in element text, and the playtest heard NVDA drop &apos; ("That's" lost its ').
                    case '\t': case '\n': case '\r': sb.Append(' '); break;
                    default:
                        if (c >= ' ' && c != '￾' && c != '￿') sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Seconds a line takes at <paramref name="rate"/> (SAPI's -10..10; 0 for NVDA, whose rate we cannot read):
        /// about 14 characters a second at rate 0, three times faster or slower at the ends of the range.
        /// </summary>
        public static double EstimateSeconds(string text, int rate = 0)
        {
            int n = text == null ? 0 : text.Length;
            double perSecond = 14.0 * Math.Pow(3.0, Math.Max(-10, Math.Min(10, rate)) / 10.0);
            return Math.Min(60.0, 0.4 + n / perSecond);
        }
    }

    /// <summary>
    /// When the line a backend is speaking has finished. Backends report from their own threads, the game asks
    /// from the main thread. Only the latest line is tracked: a newer one supersedes it.
    /// </summary>
    public sealed class SpeechTracker
    {
        private readonly object _lock = new object();
        private int _line, _finished;
        private double _due;

        /// <summary>A new line; it counts as finished at <paramref name="dueAt"/> whatever the backend reports.</summary>
        public void Begin(int id, double dueAt)
        {
            lock (_lock)
            {
                _line = id;
                _due = dueAt;
            }
        }

        public void Finished(int id)
        {
            lock (_lock)
            {
                if (id > _finished) _finished = id;
            }
        }

        /// <summary>The backend cannot report the end of this line (cut, or no marks): bring its deadline forward.</summary>
        public void DueBy(int id, double dueAt)
        {
            lock (_lock)
            {
                if (id == _line && dueAt < _due) _due = dueAt;
            }
        }

        /// <summary>The backend is gone: nothing it was saying will report back.</summary>
        public void FinishAll()
        {
            lock (_lock) _finished = Math.Max(_finished, _line);
        }

        public bool IsDone(int id, double now)
        {
            lock (_lock) return id != _line || _finished >= id || now >= _due;
        }
    }
}
