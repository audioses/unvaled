using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Unvaled.Core;

namespace Unvaled.Services
{
    /// <summary>
    /// SAPI through ValeSpeech.exe, started on the first line and spoken to over stdin (SpeechProtocol). A reader
    /// thread turns its "DONE id" replies into finished lines. Any failure, at start or later, sets Failure.
    /// </summary>
    internal sealed class SapiBackend : ISpeechBackend
    {
        private readonly string _exe;
        private readonly Func<int> _rate;
        private readonly SpeechTracker _t = new SpeechTracker();
        private Process _p;
        private StreamWriter _in;
        private int _sentRate = int.MinValue;
        private volatile string _failure, _lastError;
        private volatile bool _disposed;

        public SapiBackend(string exe, Func<int> rate)
        {
            _exe = exe;
            _rate = rate;
        }

        public string Failure => _failure;

        public bool Speak(int id, string text)
        {
            if (!Started()) return false;
            int rate = SpeechProtocol.ClampRate(_rate());
            if (rate != _sentRate && Send(SpeechProtocol.Rate(rate))) _sentRate = rate;
            _t.Begin(id, SpeechClock.Now + 3 * LiveSpeech.EstimateSeconds(text, rate) + 5);
            return Send(SpeechProtocol.Say(id, text));
        }

        public void Stop()
        {
            if (_p != null && _failure == null) Send(SpeechProtocol.StopVerb);
        }

        public bool Done(int id) => _t.IsDone(id, SpeechClock.Now);

        public void Dispose()
        {
            _disposed = true;
            try { _in?.Close(); } catch (Exception) { /* the helper exits on its own when stdin closes */ }
            try
            {
                if (_p != null && !_p.HasExited) _p.Kill();
            }
            catch (Exception) { /* already gone */ }
        }

        private bool Started()
        {
            if (_p != null) return _failure == null;
            try
            {
                var psi = new ProcessStartInfo(_exe)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    WorkingDirectory = Path.GetDirectoryName(_exe),
                };
                _p = Process.Start(psi);
                var utf8 = new UTF8Encoding(false);
                _in = new StreamWriter(_p.StandardInput.BaseStream, utf8) { AutoFlush = true };
                var reader = new StreamReader(_p.StandardOutput.BaseStream, utf8);
                new Thread(() => Read(reader)) { IsBackground = true, Name = "vg-sapi" }.Start();
                return true;
            }
            catch (Exception ex)
            {
                _failure = "sapi: ValeSpeech.exe could not start: " + ex.Message;
                return false;
            }
        }

        private void Read(StreamReader reader)
        {
            try
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string verb, text;
                    int id;
                    if (!SpeechProtocol.TryParse(line, out verb, out id, out text)) continue;
                    if (verb == SpeechProtocol.DoneVerb) _t.Finished(id);
                    else if (verb == SpeechProtocol.ErrVerb) _lastError = text;
                }
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
            }
            _t.FinishAll();
            if (!_disposed && _failure == null)
                _failure = "sapi: ValeSpeech.exe stopped" + (_lastError != null ? ": " + _lastError : "");
        }

        private bool Send(string line)
        {
            try
            {
                _in.WriteLine(line);
                return true;
            }
            catch (Exception ex)
            {
                if (_failure == null) _failure = "sapi: ValeSpeech.exe is not listening: " + ex.Message;
                return false;
            }
        }
    }
}
