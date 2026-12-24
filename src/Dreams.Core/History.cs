using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Dreams.Core
{
    public enum ChangeKind { Startup, Tweak, Clean, Installed, Removed, Dns, NetReset, Care }

    public sealed class Change
    {
        public string Id = Guid.NewGuid().ToString("N");
        public DateTime When = DateTime.UtcNow;
        public ChangeKind Kind;
        /// <summary>What was changed, for the program; and its name, for people.</summary>
        public string Target = "", Name = "";
        public string Before = "", After = "";
        public bool Undone;
    }

    /// <summary>Everything the app changed, one line each. Lines are only ever added, so a crash can spoil the last one at most.</summary>
    public sealed class History
    {
        public static History Mine { get; set; } = new History(Path.Combine(Log.Folder, "history.txt"));
        private readonly string _file;
        public History(string file) => _file = file;

        public void Add(Change c) => Write("change", c.Id, c.When.Ticks.ToString(), c.Kind.ToString(), c.Target, c.Name, c.Before, c.After);
        public void MarkUndone(string id) => Write("undone", id);

        /// <summary>The newest first. A line that cannot be read is passed over.</summary>
        public List<Change> Read()
        {
            var all = new List<Change>();
            if (!File.Exists(_file)) return all;
            foreach (string line in File.ReadAllLines(_file))
            {
                var p = line.Split('\t').Select(Uri.UnescapeDataString).ToArray();
                if (p.Length == 2 && p[0] == "undone") { foreach (var c in all) if (c.Id == p[1]) c.Undone = true; }
                else if (p.Length == 8 && p[0] == "change" && long.TryParse(p[2], out long ticks) && ticks > 0 && ticks < DateTime.MaxValue.Ticks && Enum.TryParse(p[3], out ChangeKind kind))
                    all.Add(new Change { Id = p[1], When = new DateTime(ticks, DateTimeKind.Utc), Kind = kind, Target = p[4], Name = p[5], Before = p[6], After = p[7] });
            }
            all.Reverse();
            return all;
        }

        private void Write(params string[] parts)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file));
            // A line that was cut off by a crash must not swallow this one
            bool cut = false;
            if (File.Exists(_file)) using (var s = File.OpenRead(_file)) if (s.Length > 0) { s.Seek(-1, SeekOrigin.End); cut = s.ReadByte() != '\n'; }
            File.AppendAllText(_file, (cut ? "\r\n" : "") + string.Join("\t", parts.Select(Uri.EscapeDataString)) + "\r\n");
        }
    }
}
