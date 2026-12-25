using System;
using System.Collections.Generic;
using System.IO;
using System.Speech.Synthesis;
using System.Text;
using Unvaled.Core;

namespace ValeSpeech
{
    /// <summary>
    /// Speaks for the Unvaled plugin through SAPI. Reads SpeechProtocol commands from stdin, answers "DONE id"
    /// when a line has been spoken or cut, and exits when stdin closes (the game quit or crashed).
    /// </summary>
    internal static class Program
    {
        private static readonly object Gate = new object();
        private static TextWriter _out;

        private static int Main()
        {
            var utf8 = new UTF8Encoding(false);
            _out = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true };
            var input = new StreamReader(Console.OpenStandardInput(), utf8);
            SpeechSynthesizer synth;
            try
            {
                synth = new SpeechSynthesizer();
                if (synth.GetInstalledVoices().Count == 0)
                {
                    Reply(SpeechProtocol.ErrVerb + " no SAPI voice is installed");
                    return 3;
                }
                UseEnglishVoice(synth);
                synth.SetOutputToDefaultAudioDevice();
            }
            catch (Exception ex)
            {
                Reply(SpeechProtocol.ErrVerb + " " + ex.GetType().Name + ": " + ex.Message.Replace('\r', ' ').Replace('\n', ' '));
                return 2;
            }

            var ids = new Dictionary<Prompt, int>();
            synth.SpeakCompleted += (s, e) =>
            {
                int id;
                lock (Gate)
                {
                    if (!ids.TryGetValue(e.Prompt, out id)) return;
                    ids.Remove(e.Prompt);
                }
                Reply(SpeechProtocol.Done(id));
            };

            using (synth)
            {
                string line;
                while ((line = input.ReadLine()) != null)
                {
                    string verb, text;
                    int n;
                    if (!SpeechProtocol.TryParse(line, out verb, out n, out text)) continue;
                    if (verb == SpeechProtocol.SayVerb)
                    {
                        var p = new Prompt(text);   // plain text: never parsed as SSML
                        lock (Gate) ids[p] = n;
                        synth.SpeakAsync(p);
                    }
                    else if (verb == SpeechProtocol.StopVerb) synth.SpeakAsyncCancelAll();
                    else if (verb == SpeechProtocol.RateVerb) synth.Rate = SpeechProtocol.ClampRate(n);
                }
                synth.SpeakAsyncCancelAll();
            }
            return 0;
        }

        // Every line is English: a Turkish or German default voice would read it by its own rules. A broken voice keeps the default.
        private static void UseEnglishVoice(SpeechSynthesizer synth)
        {
            if (synth.Voice.Culture.TwoLetterISOLanguageName == "en") return;
            foreach (InstalledVoice v in synth.GetInstalledVoices())
            {
                if (!v.Enabled || v.VoiceInfo.Culture.TwoLetterISOLanguageName != "en") continue;
                try { synth.SelectVoice(v.VoiceInfo.Name); return; }
                catch (Exception) { }
            }
        }

        // The game can die without closing us first: a write to its gone pipe must not crash the helper (WER dialog).
        private static void Reply(string line)
        {
            try
            {
                lock (Gate) _out.WriteLine(line);
            }
            catch (Exception) { }
        }
    }
}
