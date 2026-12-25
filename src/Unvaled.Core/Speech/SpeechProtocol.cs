using System.Globalization;

namespace Unvaled.Core
{
    /// <summary>
    /// The line protocol between the plugin and ValeSpeech.exe (the SAPI helper), one command per line, UTF-8.
    /// Plugin to helper: "SAY id text", "STOP", "RATE n". Helper to plugin: "DONE id" (spoken or cut), "ERR message".
    /// </summary>
    public static class SpeechProtocol
    {
        public const string SayVerb = "SAY", StopVerb = "STOP", RateVerb = "RATE", DoneVerb = "DONE", ErrVerb = "ERR";

        public static string Say(int id, string text) =>
            SayVerb + " " + id.ToString(CultureInfo.InvariantCulture) + " " + (text ?? "").Replace('\r', ' ').Replace('\n', ' ');

        public static string Rate(int rate) => RateVerb + " " + ClampRate(rate).ToString(CultureInfo.InvariantCulture);

        public static string Done(int id) => DoneVerb + " " + id.ToString(CultureInfo.InvariantCulture);

        public static int ClampRate(int rate) => rate < -10 ? -10 : rate > 10 ? 10 : rate;

        /// <summary>
        /// "VERB" or "VERB n" or "VERB n text". False for an empty line or a number that does not parse;
        /// <paramref name="text"/> is "" when there is none.
        /// </summary>
        public static bool TryParse(string line, out string verb, out int number, out string text)
        {
            verb = null;
            number = 0;
            text = "";
            if (string.IsNullOrEmpty(line)) return false;
            int sp = line.IndexOf(' ');
            verb = sp < 0 ? line : line.Substring(0, sp);
            if (verb.Length == 0) return false;
            if (sp < 0) return true;
            string rest = line.Substring(sp + 1);
            if (verb == ErrVerb)
            {
                text = rest;
                return true;
            }
            int sp2 = rest.IndexOf(' ');
            if (sp2 >= 0) text = rest.Substring(sp2 + 1);
            return int.TryParse(sp2 < 0 ? rest : rest.Substring(0, sp2), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
        }
    }
}
