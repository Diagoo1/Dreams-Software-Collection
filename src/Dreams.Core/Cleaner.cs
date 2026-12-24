using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Dreams.Core
{
    public enum CleanSection { Windows, Browsers, Programs, Games, Privacy, Yours }

    /// <summary>One folder. Only what is in it can go, never the folder itself.</summary>
    public sealed class CleanPlace
    {
        public string Folder, Pattern = "*";
        /// <summary>Also what is in the folders below.</summary>
        public bool Deep = true;
        /// <summary>What was made or written after this much time ago stays.</summary>
        public TimeSpan Age;
        /// <summary>Each thing in the folder goes as a whole or not at all: a program may be running from a temporary folder.</summary>
        public bool Whole;
    }

    public sealed class CleanJob
    {
        public string Id;
        public CleanSection Section;
        public bool Machine, Suggested;
        /// <summary>Name of the program and of its process; its files are left alone while it runs.</summary>
        public string Program, Process;
        internal Func<Cleaner, IEnumerable<CleanPlace>> Places;
    }

    public sealed class CleanResult
    {
        public long Bytes;
        public int Files, Left;
        /// <summary>A place could not be looked into without rights.</summary>
        public bool Hidden;
        /// <summary>The program is open, or Windows waits for a restart.</summary>
        public bool Busy;
        public string Pack() => Bytes + " " + Files + " " + Left + " " + (Hidden ? 1 : 0) + " " + (Busy ? 1 : 0);
        public static CleanResult Unpack(string text) { var p = text.Split(' ').Select(long.Parse).ToArray(); return new CleanResult { Bytes = p[0], Files = (int)p[1], Left = (int)p[2], Hidden = p[3] == 1, Busy = p[4] == 1 }; }
    }

    /// <summary>
    /// Deletes what Windows and programs make again by themselves, from a fixed list of places. Links are never followed. Every file is
    /// opened first, asked where it really is, and deleted through that same handle: ordinary users can write into C:\Windows\Temp,
    /// and one of them could otherwise put a link in the way and have an administrator delete something else.
    /// Left out on purpose: event logs, Prefetch, cookies, passwords, and anything found only by its name.
    /// </summary>
    public sealed class Cleaner
    {
        private static readonly TimeSpan Day = TimeSpan.FromDays(1);

        public static readonly CleanJob[] All =
        {
            new CleanJob { Id = "Temp", Suggested = true, Places = c => new[] { new CleanPlace { Folder = c.Local + @"\Temp", Age = Day, Whole = true } } },
            new CleanJob { Id = "Crashes", Suggested = true, Places = c => new[] { In(c.Local + @"\CrashDumps", "*.dmp"), In(c.Local + @"\Microsoft\Windows\WER\ReportArchive"), In(c.Local + @"\Microsoft\Windows\WER\ReportQueue") } },
            new CleanJob { Id = "Thumbnails", Places = c => new[] { Flat(c.Local + @"\Microsoft\Windows\Explorer", "thumbcache_*.db"), Flat(c.Local + @"\Microsoft\Windows\Explorer", "iconcache_*.db") } },
            new CleanJob { Id = "Shaders", Section = CleanSection.Games, Places = c => new[] { In(c.Local + @"\D3DSCache"), In(c.Local + @"\NVIDIA\DXCache"), In(c.Local + @"\NVIDIA\GLCache"), In(c.Local + @"\AMD\DxCache"), In(c.Local + @"\AMD\DxcCache") } },
            new CleanJob { Id = "WindowsTemp", Machine = true, Suggested = true, Places = c => new[] { new CleanPlace { Folder = c.Windows + @"\Temp", Age = Day, Whole = true } } },
            new CleanJob { Id = "Updates", Machine = true, Places = c => new[] { new CleanPlace { Folder = c.Windows + @"\SoftwareDistribution\Download", Age = TimeSpan.FromDays(10), Whole = true } } },
            new CleanJob { Id = "Reports", Machine = true, Suggested = true, Places = c => new[] { Flat(c.Windows, "MEMORY.DMP"), In(c.Windows + @"\Minidump", "*.dmp"), In(c.Windows + @"\LiveKernelReports", "*.dmp"), Flat(c.Windows + @"\Logs\CBS", "CbsPersist_*"), In(c.ProgramData + @"\Microsoft\Windows\WER\ReportArchive"), In(c.ProgramData + @"\Microsoft\Windows\WER\ReportQueue") } },

            Browser("Edge", "Microsoft Edge", "msedge", c => c.Local + @"\Microsoft\Edge\User Data"),
            Browser("Chrome", "Google Chrome", "chrome", c => c.Local + @"\Google\Chrome\User Data"),
            Browser("Brave", "Brave", "brave", c => c.Local + @"\BraveSoftware\Brave-Browser\User Data"),
            Browser("Vivaldi", "Vivaldi", "vivaldi", c => c.Local + @"\Vivaldi\User Data"),
            Browser("Opera", "Opera", "opera", c => c.Local + @"\Opera Software"),
            new CleanJob { Id = "Firefox", Section = CleanSection.Browsers, Program = "Mozilla Firefox", Process = "firefox", Places = c => Below(c.Local + @"\Mozilla\Firefox\Profiles").Select(p => In(p + @"\cache2")) },

            Program("Discord", "Discord", "discord", c => Chromium(c.Roaming + @"\discord")),
            Program("Slack", "Slack", "slack", c => Chromium(c.Roaming + @"\Slack")),
            Program("TeamsOld", "Microsoft Teams", "teams", c => Chromium(c.Roaming + @"\Microsoft\Teams")),
            Program("Code", "Visual Studio Code", "code", c => Chromium(c.Roaming + @"\Code").Concat(new[] { In(c.Roaming + @"\Code\CachedData"), In(c.Roaming + @"\Code\CachedExtensionVSIXs") })),
            Program("Acrobat", "Adobe Acrobat", "acrobat", c => Below(c.Local + @"\Adobe\Acrobat").Select(p => In(p + @"\Cache"))),
            Game("Steam", "Steam", "steam", c => new[] { In(c.Local + @"\Steam\htmlcache") }),
            Game("Epic", "Epic Games", "EpicGamesLauncher", c => Below(c.Local + @"\EpicGamesLauncher\Saved").Where(p => Path.GetFileName(p).StartsWith("webcache", StringComparison.OrdinalIgnoreCase)).Select(p => In(p))),

            new CleanJob { Id = "Recent", Section = CleanSection.Privacy, Places = c => new[] { Flat(c.Roaming + @"\Microsoft\Windows\Recent", "*.lnk") } },
            new CleanJob { Id = "Typed", Section = CleanSection.Privacy },
            new CleanJob { Id = "Bin", Section = CleanSection.Yours },
        };

        private static CleanPlace In(string folder, string pattern = "*") => new CleanPlace { Folder = folder, Pattern = pattern };
        private static CleanPlace Flat(string folder, string pattern) => new CleanPlace { Folder = folder, Pattern = pattern, Deep = false };
        private static CleanJob Browser(string id, string name, string process, Func<Cleaner, string> data) => new CleanJob
        {
            Id = id, Section = CleanSection.Browsers, Program = name, Process = process,
            Places = c => Below(data(c)).SelectMany(p => new[] { In(p + @"\Cache"), In(p + @"\Code Cache"), In(p + @"\GPUCache") }),
        };

        private static CleanJob Program(string id, string name, string process, Func<Cleaner, IEnumerable<CleanPlace>> places) => new CleanJob { Id = id, Section = CleanSection.Programs, Program = name, Process = process, Places = places };
        private static CleanJob Game(string id, string name, string process, Func<Cleaner, IEnumerable<CleanPlace>> places) { var job = Program(id, name, process, places); job.Section = CleanSection.Games; return job; }
        // Programs built like a browser keep their copies of pages in these three
        private static IEnumerable<CleanPlace> Chromium(string folder) => new[] { In(folder + @"\Cache"), In(folder + @"\Code Cache"), In(folder + @"\GPUCache") };

        private static string[] Below(string folder)
        {
            try { return Directory.Exists(folder) ? Directory.GetDirectories(folder) : new string[0]; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return new string[0]; }
        }

        public static Cleaner Real { get; } = new Cleaner();

        // The tests put their own places here. TEMP itself is not asked: people point it at all sorts of folders
        public string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        public string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        public string ProgramData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        public Func<string, bool> IsRunning = name => { var all = Process.GetProcessesByName(name); foreach (var p in all) p.Dispose(); return all.Length > 0; };
        public Func<bool> WaitsForRestart = () =>
        {
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
            using (var a = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
            using (var b = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")) return a != null || b != null;
        };
        public Func<CleanResult> AskBin = Bin.Ask;
        public Action EmptyBin = Bin.Empty;

        /// <summary>What was typed into the Run box and into the address line of Explorer.</summary>
        public Func<RegistryKey> TypedRoot = () => Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer", true);
        private CleanResult Typed(bool delete)
        {
            var result = new CleanResult();
            using (var root = TypedRoot())
                foreach (string name in new[] { "RunMRU", "TypedPaths" })
                    using (var key = root?.OpenSubKey(name, delete))
                        foreach (string value in key?.GetValueNames() ?? new string[0])
                        {
                            if (delete) key.DeleteValue(value, false);
                            if (value != "MRUList") result.Files++;
                        }
            return result;
        }

        public static CleanJob Get(string id) => Array.Find(All, j => j.Id == id) ?? throw new InvalidOperationException("Unknown place.");

        /// <summary>A program that is not on this computer has no place.</summary>
        public bool Exists(CleanJob job) => job.Program == null || job.Places(this).Any(p => Directory.Exists(p.Folder));

        /// <summary>Only looks.</summary>
        public CleanResult Scan(CleanJob job, CancellationToken stop = default) => Go(job, false, stop);

        /// <summary>Deletes, and says what is really gone.</summary>
        public CleanResult Clean(CleanJob job, CancellationToken stop = default, Action<long> gone = null) => Go(job, true, stop, gone);

        private CleanResult Go(CleanJob job, bool delete, CancellationToken stop, Action<long> gone = null)
        {
            if (job.Id == "Typed") return Typed(delete);
            if (job.Id == "Bin")
            {
                var bin = AskBin();
                if (!delete || bin.Files == 0) return bin;
                EmptyBin();
                var rest = AskBin();
                return new CleanResult { Bytes = Math.Max(0, bin.Bytes - rest.Bytes), Files = Math.Max(0, bin.Files - rest.Files), Left = rest.Files };
            }
            var result = new CleanResult { Busy = job.Process != null && IsRunning(job.Process) || job.Id == "Updates" && WaitsForRestart() };
            if (delete && result.Busy) return result;
            foreach (var place in job.Places(this)) if (Directory.Exists(place.Folder)) new Walk(place, result, delete, stop) { Gone = gone }.Run();
            return result;
        }

        /// <summary>One place, once through.</summary>
        private sealed class Walk
        {
            private readonly CleanPlace _place;
            private readonly CleanResult _result;
            private readonly bool _delete;
            private readonly CancellationToken _stop;
            private readonly DateTime _newest;
            private string _root;
            public Action<long> Gone;

            public Walk(CleanPlace place, CleanResult result, bool delete, CancellationToken stop)
            {
                (_place, _result, _delete, _stop) = (place, result, delete, stop);
                _newest = DateTime.UtcNow - place.Age;
            }

            public void Run()
            {
                _root = Files.RealFolder(_place.Folder);
                if (_root == null) return; // a link, or not to be opened
                if (!List(_root, out var top)) { _result.Hidden = true; return; }
                foreach (var entry in top)
                {
                    if (_stop.IsCancellationRequested) return;
                    if (_place.Whole) Thing(entry); else Each(entry);
                }
            }

            private static bool IsLink(FileSystemInfo e) => (e.Attributes & FileAttributes.ReparsePoint) != 0;
            private bool IsOld(FileSystemInfo e) => e.CreationTimeUtc <= _newest && e.LastWriteTimeUtc <= _newest;

            private static bool List(string folder, out List<FileSystemInfo> entries)
            {
                entries = null;
                try { entries = new DirectoryInfo(folder).EnumerateFileSystemInfos().ToList(); return true; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
            }

            private void Each(FileSystemInfo entry)
            {
                if (_stop.IsCancellationRequested || IsLink(entry)) return;
                if (entry is FileInfo file)
                {
                    if (!IsOld(file) || !Fits(file.Name)) return;
                    Take(file);
                }
                else if (_place.Deep && List(entry.FullName, out var below))
                {
                    foreach (var e in below) Each(e);
                    if (_delete && _place.Pattern == "*" && !_stop.IsCancellationRequested) Files.Remove(_root, entry.FullName, true); // goes only if it is empty now
                }
            }

            // Not left to Windows: it also matches the short 8.3 names
            private bool Fits(string name)
            {
                int star = _place.Pattern.IndexOf('*');
                if (star < 0) return name.Equals(_place.Pattern, StringComparison.OrdinalIgnoreCase);
                string a = _place.Pattern.Substring(0, star), b = _place.Pattern.Substring(star + 1);
                return name.Length >= a.Length + b.Length && name.StartsWith(a, StringComparison.OrdinalIgnoreCase) && name.EndsWith(b, StringComparison.OrdinalIgnoreCase);
            }

            private void Take(FileInfo file)
            {
                long size = file.Length;
                if (_delete && !Files.Remove(_root, file.FullName, false)) { _result.Left++; return; }
                _result.Bytes += size;
                Gone?.Invoke(size);
                _result.Files++;
            }

            private void Thing(FileSystemInfo entry)
            {
                var files = new List<FileInfo>();
                var folders = new List<string>();
                if (!Gather(entry, files, folders)) return;
                if (_delete && files.Any(f => Files.IsInUse(f.FullName))) { _result.Left += files.Count; return; }
                foreach (var f in files) { if (_stop.IsCancellationRequested) return; Take(f); }
                if (_delete) for (int i = folders.Count - 1; i >= 0; i--) Files.Remove(_root, folders[i], true);
            }

            /// <summary>False if anything in it is new, is a link, or cannot be seen.</summary>
            private bool Gather(FileSystemInfo entry, List<FileInfo> files, List<string> folders)
            {
                if (_stop.IsCancellationRequested || IsLink(entry) || !IsOld(entry)) return false;
                if (entry is FileInfo file) { files.Add(file); return true; }
                folders.Add(entry.FullName);
                return List(entry.FullName, out var below) && below.All(e => Gather(e, files, folders));
            }
        }

        private static class Bin
        {
            [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Info32 { public int Size; public long Bytes, Items; }
            [StructLayout(LayoutKind.Sequential)] private struct Info64 { public int Size; public long Bytes, Items; }
            [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)] private static extern int Query32(string root, ref Info32 info);
            [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)] private static extern int Query64(string root, ref Info64 info);
            [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHEmptyRecycleBinW(IntPtr window, string root, uint flags);

            public static CleanResult Ask()
            {
                long bytes, items; int code;
                // The header of Windows packs this only in 32-bit programs
                if (IntPtr.Size == 8) { var i = new Info64 { Size = Marshal.SizeOf(typeof(Info64)) }; code = Query64(null, ref i); (bytes, items) = (i.Bytes, i.Items); }
                else { var i = new Info32 { Size = Marshal.SizeOf(typeof(Info32)) }; code = Query32(null, ref i); (bytes, items) = (i.Bytes, i.Items); }
                return code == 0 ? new CleanResult { Bytes = bytes, Files = (int)Math.Min(int.MaxValue, items) } : new CleanResult();
            }

            public static void Empty()
            {
                int code = SHEmptyRecycleBinW(IntPtr.Zero, null, 1 | 2 | 4); // no question, no window, no sound: the app has asked
                if (code != 0) Marshal.ThrowExceptionForHR(code);
            }
        }
    }

    /// <summary>Files through handles.</summary>
    public static class Files
    {
        private const uint Delete = 0x10000, ReadAttributes = 0x80, WriteAttributes = 0x100, WriteData = 2, ReadData = 1;
        private const uint ShareAll = 7, OpenExisting = 3, Backup = 0x02000000, NotThroughLinks = 0x00200000;

        [StructLayout(LayoutKind.Sequential)] private struct Basic { public long Created, Read, Written, Changed; public uint Attributes; }

        /// <summary>The full real path of a folder (with \\?\ in front), or null if it is a link or cannot be opened.</summary>
        public static string RealFolder(string folder)
        {
            using (var h = CreateFileW(Long(folder), ReadAttributes, ShareAll, IntPtr.Zero, OpenExisting, Backup | NotThroughLinks, IntPtr.Zero))
            {
                if (h.IsInvalid || !GetFileInformationByHandleEx(h, 0, out Basic b, Marshal.SizeOf(typeof(Basic)))) return null;
                return (b.Attributes & (uint)FileAttributes.Directory) == 0 || (b.Attributes & (uint)FileAttributes.ReparsePoint) != 0 ? null : RealPath(h);
            }
        }

        /// <summary>Deletes one file or one empty folder, if it really is where its path says, under the root.</summary>
        public static bool Remove(string root, string path, bool folder)
        {
            using (var h = CreateFileW(Long(path), Delete | ReadAttributes | WriteAttributes, ShareAll, IntPtr.Zero, OpenExisting, NotThroughLinks | (folder ? Backup : 0), IntPtr.Zero))
            {
                if (h.IsInvalid) return false;
                string real = RealPath(h);
                if (real == null || !real.Equals(path, StringComparison.OrdinalIgnoreCase) || !real.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return false;
                byte yes = 1;
                if (SetDisposition(h, 4, ref yes, 1)) return true;
                if (Marshal.GetLastWin32Error() != 5 || !GetFileInformationByHandleEx(h, 0, out Basic b, Marshal.SizeOf(typeof(Basic))) || (b.Attributes & 1) == 0) return false;
                // Read-only: Windows wants that taken off first
                uint was = b.Attributes;
                b = new Basic { Attributes = 0x80 };
                if (!SetBasic(h, 0, ref b, Marshal.SizeOf(typeof(Basic)))) return false;
                if (SetDisposition(h, 4, ref yes, 1)) return true;
                b.Attributes = was;
                SetBasic(h, 0, ref b, Marshal.SizeOf(typeof(Basic)));
                return false;
            }
        }

        /// <summary>True if any program has the file open or runs from it.</summary>
        public static bool IsInUse(string path)
        {
            using (var h = CreateFileW(Long(path), Delete | WriteData, 0, IntPtr.Zero, OpenExisting, NotThroughLinks, IntPtr.Zero))
            {
                if (!h.IsInvalid) return false;
                if (Marshal.GetLastWin32Error() != 5) return true;
            }
            // Read-only files cannot be opened for writing at all
            using (var h = CreateFileW(Long(path), Delete | ReadData, 0, IntPtr.Zero, OpenExisting, NotThroughLinks, IntPtr.Zero)) return h.IsInvalid;
        }

        private static string Long(string path) => path.StartsWith(@"\\") ? path : @"\\?\" + path;

        private static string RealPath(SafeFileHandle h)
        {
            var text = new StringBuilder(1024);
            uint length = GetFinalPathNameByHandleW(h, text, (uint)text.Capacity, 0);
            if (length >= text.Capacity) { text = new StringBuilder((int)length + 1); length = GetFinalPathNameByHandleW(h, text, (uint)text.Capacity, 0); }
            return length == 0 ? null : text.ToString();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr like);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint size, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int kind, out Basic info, int size);
        [DllImport("kernel32.dll", EntryPoint = "SetFileInformationByHandle", SetLastError = true)] private static extern bool SetBasic(SafeFileHandle file, int kind, ref Basic info, int size);
        [DllImport("kernel32.dll", EntryPoint = "SetFileInformationByHandle", SetLastError = true)] private static extern bool SetDisposition(SafeFileHandle file, int kind, ref byte delete, int size);
    }
}
