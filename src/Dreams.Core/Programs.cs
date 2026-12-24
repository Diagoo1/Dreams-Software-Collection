using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Dreams.Core
{
    public sealed class InstalledProgram
    {
        /// <summary>Where it is listed: the place and the key.</summary>
        public string Id;
        public string Name, Publisher = "", Version = "";
        public long Bytes;
        /// <summary>As Windows notes it, or null: many programs leave it out.</summary>
        public DateTime? Date;
        /// <summary>A file with a picture, and which one of the pictures in it.</summary>
        public string IconFile = "";
        public int IconIndex;
        public string File, Arguments;
    }

    /// <summary>
    /// The list that Windows itself shows. A program is removed by its own uninstaller, in its own window, and Windows asks for rights if it
    /// needs them. The copy of this app with rights never runs these commands: any program of the user can write into this list.
    /// </summary>
    public sealed class Programs
    {
        private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        private static readonly Regex Code = new Regex(@"^\{[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\}$");

        public static Programs Real { get; } = new Programs();
        // The tests put their own place here
        public Func<bool, RegistryView, RegistryKey> Root = (machine, view) => RegistryKey.OpenBaseKey(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, view);

        private static IEnumerable<(string Name, bool Machine, RegistryView View)> Places()
        {
            yield return ("machine", true, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32);
            if (Environment.Is64BitOperatingSystem) yield return ("machine32", true, RegistryView.Registry32);
            yield return ("user", false, RegistryView.Default);
        }

        public List<InstalledProgram> Read()
        {
            var all = new List<InstalledProgram>();
            foreach (var place in Places())
                using (var root = Root(place.Machine, place.View))
                using (var list = root.OpenSubKey(Key))
                    foreach (string name in list?.GetSubKeyNames() ?? new string[0])
                        try
                        {
                            using (var k = list.OpenSubKey(name)) if (k != null && Take(k, name) is InstalledProgram p) { p.Id = place.Name + "\n" + name; all.Add(p); }
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { } // it is going at this moment, or closed to this user
            return all.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public bool Exists(string id)
        {
            var parts = id.Split(new[] { '\n' }, 2);
            var place = Places().First(p => p.Name == parts[0]);
            using (var root = Root(place.Machine, place.View)) using (var k = root.OpenSubKey(Key + "\\" + parts[1])) return k?.GetValue("DisplayName") != null;
        }

        private static InstalledProgram Take(RegistryKey k, string key)
        {
            string Text(string name) => (k.GetValue(name) as string)?.Trim() ?? "";
            bool Is(string name) => k.GetValue(name) is int n && n == 1;
            string title = Text("DisplayName");
            // The same things that Windows leaves out of its own list
            if (title.Length == 0 || Is("SystemComponent") || Is("NoRemove") || Text("ParentKeyName").Length > 0 || Regex.IsMatch(Text("ReleaseType"), "Update|Hotfix")) return null;
            var p = new InstalledProgram { Name = title, Publisher = Text("Publisher"), Version = Text("DisplayVersion") };
            if (Is("WindowsInstaller") && Code.IsMatch(key)) (p.File, p.Arguments) = (Msi, "/x " + key);
            else
            {
                (p.File, p.Arguments) = Split(Text("UninstallString"));
                if (p.File.Length == 0) return null;
                if (Path.GetFileNameWithoutExtension(p.File).Equals("msiexec", StringComparison.OrdinalIgnoreCase))
                    (p.File, p.Arguments) = (Msi, Regex.Replace(p.Arguments, @"^\s*/i", "/x", RegexOptions.IgnoreCase)); // /I would only offer to change it
            }
            if (k.GetValue("EstimatedSize") is int size && size != 0) p.Bytes = (uint)size * 1024L;
            if (DateTime.TryParseExact(Text("InstallDate"), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date)) p.Date = date;
            string icon = Environment.ExpandEnvironmentVariables(Text("DisplayIcon")).Trim('"', ' ');
            int comma = icon.LastIndexOf(',');
            if (comma > 0 && int.TryParse(icon.Substring(comma + 1), out int index)) { p.IconIndex = index; icon = icon.Substring(0, comma); }
            p.IconFile = icon.Trim('"', ' ');
            return p;
        }

        private static string Msi => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe");

        /// <summary>A command line in two: the program, and what is said to it.</summary>
        public static (string File, string Arguments) Split(string command)
        {
            command = Environment.ExpandEnvironmentVariables(command).Trim();
            string file = Startup.FileOf(command);
            if (command.StartsWith("\"")) { int end = command.IndexOf('"', 1); return (file, end > 0 ? command.Substring(end + 1).Trim() : ""); }
            int length = command.StartsWith(file, StringComparison.OrdinalIgnoreCase) ? file.Length : file.Length - 4; // written without its .exe
            return (file, length < command.Length ? command.Substring(length).Trim() : "");
        }

        /// <summary>Opens the uninstaller of the program. False if the user said no to Windows. What came of it, Exists tells later.</summary>
        public bool Remove(InstalledProgram p, out Process process)
        {
            process = null;
            var start = new ProcessStartInfo(p.File, p.Arguments) { UseShellExecute = true };
            if (Path.IsPathRooted(p.File)) start.WorkingDirectory = Path.GetDirectoryName(p.File);
            try { process = Process.Start(start); return true; }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return false; }
        }
    }
}
