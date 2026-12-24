using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Dreams.Core
{
    /// <summary>The places Windows starts programs from when someone signs in.</summary>
    public enum StartupSource { UserRun, MachineRun, MachineRun32, UserFolder, CommonFolder }

    public sealed class StartupItem
    {
        public StartupSource Source;
        /// <summary>The name in the registry, or the name of the file.</summary>
        public string Key;
        public string Command = "", File = "", Name = "", Publisher = "";
        public bool IsOn;
        public bool NeedsAdmin => Source != StartupSource.UserRun && Source != StartupSource.UserFolder;
        public string Id => Source + "\n" + Key;
    }

    /// <summary>
    /// Turns startup programs on and off without deleting anything. Windows 8 and later keep a mark for each one, the same mark as Task Manager.
    /// Windows 7 has no such mark: there the entry is put aside and brought back.
    /// </summary>
    public sealed class Startup
    {
        private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        public static Startup Machine { get; } = new Startup();

        // The tests put their own places here
        public Func<bool, RegistryView, RegistryKey> Root = (machine, view) => RegistryKey.OpenBaseKey(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, view);
        public string Prefix = "";
        public string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup), CommonFolder = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);
        public string UserAside = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dreams startup aside"), CommonAside = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Dreams startup aside");
        public bool HasMarks = Environment.OSVersion.Version >= new Version(6, 2);
        private const string Aside = @"Software\Dreams startup aside";

        public List<StartupItem> Read()
        {
            var all = new List<StartupItem>();
            foreach (StartupSource source in Enum.GetValues(typeof(StartupSource)))
                try { Read(source, all); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { Log.Error("Startup " + source, ex); }
            return all;
        }

        /// <summary>Only something that is in the list now can be changed, and the result is read back.</summary>
        public void Set(string id, bool on)
        {
            var item = Find(id) ?? throw new InvalidOperationException("This startup item is no longer there.");
            if (item.IsOn == on) return;
            if (HasMarks) Mark(item, on);
            else if (IsFolder(item.Source)) MoveFile(item, on);
            else MoveValue(item, on);
            if (Find(id)?.IsOn != on) throw new InvalidOperationException("Windows did not keep the change.");
        }

        public StartupItem Find(string id) => Read().FirstOrDefault(i => i.Id == id);

        private static bool IsFolder(StartupSource s) => s == StartupSource.UserFolder || s == StartupSource.CommonFolder;
        private static bool IsMachine(StartupSource s) => s != StartupSource.UserRun && s != StartupSource.UserFolder;
        private static RegistryView View(StartupSource s) => Environment.Is64BitOperatingSystem && s != StartupSource.MachineRun32 ? RegistryView.Registry64 : RegistryView.Registry32;
        private string FolderOf(StartupSource s, bool aside) => s == StartupSource.UserFolder ? aside ? UserAside : UserFolder : aside ? CommonAside : CommonFolder;

        private RegistryKey Open(StartupSource s, string path, bool write)
        {
            using (var root = Root(IsMachine(s), View(s))) return write ? root.CreateSubKey(Prefix + path) : root.OpenSubKey(Prefix + path);
        }

        private void Read(StartupSource source, List<StartupItem> all)
        {
            if (source == StartupSource.MachineRun32 && !Environment.Is64BitOperatingSystem) return;
            var found = new List<StartupItem>();
            foreach (bool aside in new[] { false, true })
            {
                if (aside && HasMarks) continue;
                if (IsFolder(source))
                {
                    string folder = FolderOf(source, aside);
                    if (!Directory.Exists(folder)) continue;
                    foreach (string file in Directory.GetFiles(folder))
                        if (!Path.GetFileName(file).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) found.Add(new StartupItem { Source = source, Key = Path.GetFileName(file), Command = file, IsOn = !aside });
                }
                else
                    using (var key = Open(source, aside ? AsideOf(source) : Run, false))
                        foreach (string name in key?.GetValueNames() ?? new string[0])
                            if (name.Length > 0 && key.GetValue(name) is string command && command.Length > 0) found.Add(new StartupItem { Source = source, Key = name, Command = command, IsOn = !aside });
            }
            if (HasMarks && found.Count > 0)
                using (var marks = OpenMarks(source, false))
                    foreach (var item in found) item.IsOn = !(marks?.GetValue(item.Key) is byte[] mark && mark.Length > 0 && (mark[0] & 1) == 1);
            foreach (var item in found) Describe(item);
            all.AddRange(found);
        }

        // Windows keeps the marks of both kinds of programs in the 64-bit part
        private RegistryKey OpenMarks(StartupSource s, bool write)
        {
            string path = Prefix + Approved + (IsFolder(s) ? "StartupFolder" : s == StartupSource.MachineRun32 ? "Run32" : "Run");
            using (var root = Root(IsMachine(s), Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32)) return write ? root.CreateSubKey(path) : root.OpenSubKey(path);
        }

        private void Mark(StartupItem item, bool on)
        {
            var mark = new byte[12];
            mark[0] = (byte)(on ? 2 : 3);
            if (!on) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(mark, 4);
            using (var marks = OpenMarks(item.Source, true)) marks.SetValue(item.Key, mark, RegistryValueKind.Binary);
        }

        private static string AsideOf(StartupSource s) => Aside + "\\" + s;

        private void MoveValue(StartupItem item, bool on)
        {
            using (var from = Open(item.Source, on ? AsideOf(item.Source) : Run, true))
            using (var to = Open(item.Source, on ? Run : AsideOf(item.Source), true))
            {
                if (to.GetValue(item.Key) != null) throw new InvalidOperationException("Another entry with this name is already there.");
                to.SetValue(item.Key, from.GetValue(item.Key, null, RegistryValueOptions.DoNotExpandEnvironmentNames), from.GetValueKind(item.Key));
                from.DeleteValue(item.Key); // only after the copy is written
            }
        }

        private void MoveFile(StartupItem item, bool on)
        {
            Directory.CreateDirectory(FolderOf(item.Source, !on));
            File.Move(Path.Combine(FolderOf(item.Source, on), item.Key), Path.Combine(FolderOf(item.Source, !on), item.Key));
        }

        private static void Describe(StartupItem item)
        {
            item.File = IsFolder(item.Source) ? Shortcut.Target(item.Command) ?? item.Command : FileOf(item.Command);
            item.Name = IsFolder(item.Source) ? Path.GetFileNameWithoutExtension(item.Key) : item.Key;
            try
            {
                if (!File.Exists(item.File) || !item.File.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return;
                var facts = FileVersionInfo.GetVersionInfo(item.File);
                item.Publisher = facts.CompanyName?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(facts.FileDescription)) item.Name = facts.FileDescription.Trim();
            }
            catch (IOException) { } // the program is being replaced at this moment; its key is name enough
        }

        /// <summary>The program inside a command line, with or without quotes.</summary>
        public static string FileOf(string command)
        {
            command = Environment.ExpandEnvironmentVariables(command).Trim();
            if (command.StartsWith("\"")) { int end = command.IndexOf('"', 1); return end > 0 ? command.Substring(1, end - 1) : command.Trim('"'); }
            for (int space = command.IndexOf(' '); space > 0; space = command.IndexOf(' ', space + 1))
            {
                string part = command.Substring(0, space);
                if (File.Exists(part)) return part;
                if (File.Exists(part + ".exe")) return part + ".exe";
            }
            if (File.Exists(command)) return command;
            int exe = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return exe > 0 ? command.Substring(0, exe + 4) : command;
        }
    }
}
