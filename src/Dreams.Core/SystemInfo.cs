using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Dreams.Core
{
    /// <summary>Facts about the computer. Everything here works from Windows 7 on and needs no rights.</summary>
    public static class SystemInfo
    {
        public static string Processor { get; set; } = Clean(Read(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString"));
        public static string Graphics { get; } = ReadGraphics();
        public static string Windows { get; } = ReadWindows();
        public static string Board { get; set; } = ReadBoard();

        public static string User { get; set; } = Environment.UserName;

        // The pictures of the app show a sample computer, not somebody's own
        public static Func<(ulong Used, ulong Total)> AskMemory;
        public static Func<(string Name, ulong Used, ulong Total)> AskDisk;
        public static TimeSpan Uptime => TimeSpan.FromMilliseconds(GetTickCount64());

        public static (ulong Used, ulong Total) Memory()
        {
            if (AskMemory != null) return AskMemory();
            var m = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            return GlobalMemoryStatusEx(ref m) ? (m.TotalPhys - m.AvailPhys, m.TotalPhys) : (0, 0);
        }

        public static (string Name, ulong Used, ulong Total) SystemDisk()
        {
            if (AskDisk != null) return AskDisk();
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            return (drive.Name.TrimEnd('\\'), (ulong)(drive.TotalSize - drive.TotalFreeSpace), (ulong)drive.TotalSize);
        }

        private static string ReadWindows()
        {
            const string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            string name = Read(key, "ProductName"), build = Read(key, "CurrentBuildNumber");
            // Windows 11 still calls itself Windows 10 here
            if (int.TryParse(build, out int number) && number >= 22000) name = name.Replace("Windows 10", "Windows 11");
            string version = First(Read(key, "DisplayVersion"), Read(key, "ReleaseId"), Read(key, "CSDVersion").Replace("Service Pack ", "SP"));
            return $"{name} {version} · {(Environment.Is64BitOperatingSystem ? "64" : "32")}-bit".Replace("  ", " ");
        }

        private static string ReadBoard()
        {
            const string key = @"HARDWARE\DESCRIPTION\System\BIOS";
            string maker = Read(key, "SystemManufacturer"), model = Read(key, "SystemProductName");
            // "ASUSTeK COMPUTER INC." and "ASUS TUF Gaming" are the same name twice
            bool named = maker.Length >= 3 && model.StartsWith(maker.Substring(0, Math.Min(4, maker.Length)), StringComparison.OrdinalIgnoreCase);
            model = System.Text.RegularExpressions.Regex.Replace(model, @"(\S+)_\1$", "$1"); // "FX608JMR_FX608JMR"
            return Clean(named ? model : maker + " " + model);
        }

        private static string ReadGraphics()
        {
            var d = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
            var names = new System.Collections.Generic.List<string>();
            for (uint i = 0; EnumDisplayDevices(null, i, ref d, 0); i++)
            {
                string name = Clean(d.Text).Replace(" Laptop GPU", "");
                if ((d.State & 8) == 0 && name.Length > 0 && !names.Contains(name)) names.Add(name); // 8: only a mirror of another
            }
            return string.Join(" + ", names);
        }

        private static string Read(string path, string name)
        {
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
            using (var key = root.OpenSubKey(path)) return key?.GetValue(name)?.ToString() ?? "";
        }

        private static string First(params string[] values) => Array.Find(values, v => v.Length > 0) ?? "";
        internal static string Clean(string text) => System.Text.RegularExpressions.Regex.Replace(text.Replace("(R)", "").Replace("(TM)", ""), @"\s+", " ").Trim();

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public int State;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [DllImport("kernel32.dll")] private static extern ulong GetTickCount64();
        [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice display, uint flags);
    }

    /// <summary>How busy the processor was between two calls, 0 to 100.</summary>
    public sealed class ProcessorLoad
    {
        private long _idle, _all;

        public ProcessorLoad() => Next();

        public double Next()
        {
            if (!GetSystemTimes(out long idle, out long kernel, out long user)) return 0;
            long all = kernel + user, i = idle - _idle, a = all - _all; // kernel time already contains idle time
            (_idle, _all) = (idle, all);
            return a <= 0 ? 0 : Math.Max(0, Math.Min(100, 100.0 * (a - i) / a));
        }

        [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    }
}
