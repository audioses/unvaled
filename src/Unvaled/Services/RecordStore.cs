using System;
using System.Globalization;
using System.IO;
using System.Text;
using Unvaled.Core;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// Personal bests in their own text file, never in the game save (DESIGN §9.3). Writes are atomic. A file
    /// that cannot be read in full never blocks a run: it is kept under its own .bak name before the next save replaces it.
    /// </summary>
    internal sealed class RecordStore
    {
        private readonly string _path;
        private bool _keepOld;

        public RecordStore(string path) { _path = path; }

        public RecordBook Load()
        {
            if (!File.Exists(_path)) return new RecordBook();
            try
            {
                int skipped;
                RecordBook b = RecordBook.Parse(File.ReadAllText(_path, Encoding.UTF8), out skipped);
                _keepOld = skipped > 0;
                if (_keepOld) Log.Warn("records", skipped + " unreadable lines in " + _path + "; a .bak is kept at the next save");
                return b;
            }
            catch (Exception ex)
            {
                Log.Error("records", "cannot read " + _path + " (" + ex.Message + "); starting fresh, a .bak is kept at the next save");
                _keepOld = true;
                return new RecordBook();
            }
        }

        /// <summary>Write to .tmp, then swap it in. Failures are logged, never thrown into a run.</summary>
        public void Save(RecordBook b)
        {
            try
            {
                // A copy that fails (the file is still locked) leaves the old file as it is; the next save tries again.
                if (_keepOld && File.Exists(_path)) File.Copy(_path, _path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".bak");
                _keepOld = false;
                Write(_path, b.ToText());
            }
            catch (Exception ex)
            {
                Log.Error("records", "cannot write " + _path + ": " + ex.Message);
            }
        }

        internal static void Write(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, Encoding.UTF8);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
