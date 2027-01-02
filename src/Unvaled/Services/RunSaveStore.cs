using System;
using System.IO;
using System.Text;
using Unvaled.Core;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>The one saved run (Core.RunSave), in its own file beside the records. Failures are logged, never thrown into a run.</summary>
    internal sealed class RunSaveStore
    {
        private readonly string _path;

        public RunSaveStore(string path) { _path = path; }

        /// <summary>Null: no saved run, or one that cannot be continued (the file is left alone until the next save).</summary>
        public RunSave Load()
        {
            try
            {
                if (!File.Exists(_path)) return null;
                RunSave s = RunSave.Parse(File.ReadAllText(_path, Encoding.UTF8));
                if (s == null) Log.Warn("runsave", _path + " holds no run this version can continue");
                return s;
            }
            catch (Exception ex)
            {
                Log.Error("runsave", "cannot read " + _path + ": " + ex.Message);
                return null;
            }
        }

        public void Save(RunSave s)
        {
            try { RecordStore.Write(_path, s.ToText()); }
            catch (Exception ex) { Log.Error("runsave", "cannot write " + _path + ": " + ex.Message); }
        }

        /// <summary>The run is over. Only its own save goes: a run that died before its first camp leaves the older one.</summary>
        public void Delete(long run)
        {
            if (Load()?.Run.Id != run) return;
            try { File.Delete(_path); }
            catch (Exception ex) { Log.Error("runsave", "cannot delete " + _path + ": " + ex.Message); }
        }
    }
}
