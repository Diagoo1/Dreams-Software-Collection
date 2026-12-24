using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Dreams.Core
{
    /// <summary>Longer work on Windows itself, done by its own tools.</summary>
    public enum CareJob { Components, Repair, Drives }

    /// <summary>
    /// Runs a fixed list of commands of Windows, one job at a time, and tells how far it is. Nothing from outside gets into a command.
    /// It runs in the copy with administrator rights; the window asks it from time to time.
    /// </summary>
    public sealed class Care
    {
        public static Care Real { get; } = new Care();

        // The tests put their own here
        public int Build = Environment.OSVersion.Version.Build;
        public bool NeedsAdmin = true;
        public Func<CareJob, (string File, string Arguments)[]> Commands;

        private readonly object _lock = new object();
        private string _state = "";
        private Task _task;

        public Care() => Commands = Steps;

        /// <summary>The clean-up of the component store came with Windows 8.1, the repair of it with Windows 8. Windows 7 has the check of its files.</summary>
        public bool Fits(CareJob job) => Build >= (job == CareJob.Components ? 9600 : job == CareJob.Drives ? 9200 : 7601);

        public (string File, string Arguments)[] Steps(CareJob job)
        {
            var sfc = ("sfc.exe", "/scannow");
            switch (job)
            {
                case CareJob.Components: return new[] { ("Dism.exe", "/Online /Cleanup-Image /StartComponentCleanup /NoRestart") };
                // First the store from which files are repaired, then the files
                case CareJob.Repair: return Build >= 9200 ? new[] { ("Dism.exe", "/Online /Cleanup-Image /RestoreHealth /NoRestart"), sfc } : new[] { sfc };
                case CareJob.Drives: return new[] { ("defrag.exe", "/C /O /U") }; // by the kind of the drive: TRIM for an SSD, defragmentation for a hard disk
            }
            throw new InvalidOperationException("Unknown job.");
        }

        /// <summary>Windows has begun something that only a restart ends. Its tools refuse to work until then.</summary>
        public static bool RestartWaiting()
        {
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
                using (var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")) return key != null;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException) { return false; }
        }

        public void Begin(string id)
        {
            if (!Enum.TryParse(id, out CareJob job) || !Enum.IsDefined(typeof(CareJob), job) || !Fits(job)) throw new InvalidOperationException("Not for this Windows.");
            lock (_lock)
            {
                if (_task?.IsCompleted == false) throw new InvalidOperationException("Something else is still running.");
                _state = "r 0";
                _task = Task.Run(() => Run(Commands(job)));
            }
        }

        /// <summary>"r 42": running, how far. "d": done. "s": done, and Windows wants a restart. "f 5": a tool ended with this code.</summary>
        public string Look() { lock (_lock) return _state; }
        /// <summary>A tool in the middle of its work on Windows is never left alone or stopped.</summary>
        public void Wait() { try { _task?.Wait(); } catch (AggregateException) { } }

        private void Run((string File, string Arguments)[] steps)
        {
            int bad = 0; bool restart = false;
            try
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    int at = i, code = Run(steps[i].File, steps[i].Arguments, p => Set("r " + (int)((at + p / 100) / steps.Length * 100)));
                    Log.Write(steps[i].File + " " + steps[i].Arguments + " ended with " + code);
                    if (code == 3010) restart = true; else if (code != 0 && bad == 0) bad = code;
                }
                Set(bad != 0 ? "f " + bad : restart ? "s" : "d");
            }
            catch (Exception ex) { Log.Error("Care", ex); Set("f -1"); }
        }

        private void Set(string state) { lock (_lock) _state = state; }

        private static int Run(string file, string arguments, Action<double> far)
        {
            // Of the same kind as Windows: a 32-bit copy of DISM refuses to work on a 64-bit Windows
            string folder = Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative") : Environment.SystemDirectory;
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(folder, file), arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.GetEncoding(28591) }))
            {
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } // the computer stays free for its user
                var tail = new StringBuilder();
                var some = new char[512];
                for (int n; (n = p.StandardOutput.Read(some, 0, some.Length)) > 0;)
                {
                    for (int i = 0; i < n; i++) if (some[i] != '\0') tail.Append(some[i]); // sfc writes two bytes for a letter
                    if (Percent(tail.ToString()) is double now) far(now);
                    if (tail.Length > 200) tail.Remove(0, tail.Length - 100);
                }
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        /// <summary>The last percentage in what a tool has written.</summary>
        public static double? Percent(string text)
        {
            var all = Regex.Matches(text, @"(\d{1,3})(?:[.,]\d+)?\s?%");
            return all.Count == 0 ? (double?)null : Math.Min(100, double.Parse(all[all.Count - 1].Groups[1].Value));
        }
    }
}
