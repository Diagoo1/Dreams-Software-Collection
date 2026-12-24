using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace Dreams.Core
{
    public enum InstallResult { Done, Already, Restart, Cancelled, NoNetwork, InUse, DiskFull, NotForThisPc, NotSafe, Blocked, Gone, Unsure, Failed }

    /// <summary>
    /// The package manager of Windows 10 (1809) and later. It takes each program from its maker and compares it with the fingerprint in the
    /// list of Microsoft before it runs. Only names from the fixed list of this app are ever given to it.
    /// </summary>
    public sealed class Winget
    {
        public static Winget Real { get; } = new Winget();
        public string Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
        public int Build = Environment.OSVersion.Version.Build;

        /// <summary>This Windows can have it.</summary>
        public bool Fits => Build >= 17763;
        public bool IsHere => Fits && File.Exists(Exe);

        /// <summary>The names of what is installed, as winget knows it.</summary>
        public HashSet<string> Installed()
        {
            var all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string file = Path.Combine(Path.GetTempPath(), "Dreams-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                // Its code is not zero when some programs are unknown to it, which is always so
                Run($"export -o \"{file}\" --source winget --disable-interactivity");
                if (File.Exists(file)) foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"PackageIdentifier\"\\s*:\\s*\"([^\"]+)\"")) all.Add(m.Groups[1].Value);
            }
            finally { try { File.Delete(file); } catch (IOException) { } }
            return all;
        }

        /// <summary>The user has agreed to the terms of the program before this is called.</summary>
        public InstallResult Install(string id, out int code)
        {
            code = Run($"install --id {id} -e --source winget --silent --accept-package-agreements --disable-interactivity");
            var result = Read(code);
            // Some installers say yes and do nothing: look
            if (result == InstallResult.Done && Run($"list --id {id} -e --source winget --disable-interactivity") != 0) return InstallResult.Unsure;
            return result;
        }

        public InstallResult Remove(string id, out int code)
        {
            code = Run($"uninstall --id {id} -e --source winget --silent --disable-interactivity");
            return code == 0 ? InstallResult.Done : Read(code);
        }

        /// <summary>From the list of return codes in the winget sources.</summary>
        public static InstallResult Read(int code)
        {
            switch ((uint)code)
            {
                case 0: return InstallResult.Done;
                case 0x8A15002B: case 0x8A150061: case 0x8A15010D: case 0x8A15010E: return InstallResult.Already;
                case 0x8A150109: case 0x8A15010B: return InstallResult.Restart;
                case 0x8A15010C: case 0x800704C7: return InstallResult.Cancelled;
                case 0x8A150008: case 0x8A15000F: case 0x8A150107: case 0x80072EE2: case 0x80072EE7: case 0x80072EFD: case 0x80072EFE: return InstallResult.NoNetwork;
                case 0x8A150101: case 0x8A150102: case 0x8A150103: case 0x8A150111: case 0x8A15010A: return InstallResult.InUse;
                case 0x8A150105: return InstallResult.DiskFull;
                case 0x8A150010: case 0x8A150113: return InstallResult.NotForThisPc;
                case 0x8A150011: case 0x8A15005E: return InstallResult.NotSafe;
                case 0x8A15010F: return InstallResult.Blocked;
                case 0x8A150014: return InstallResult.Gone;
                default: return InstallResult.Failed;
            }
        }

        private int Run(string arguments)
        {
            using (var p = new Process { StartInfo = new ProcessStartInfo(Exe, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true } })
            {
                // Nobody reads the words, but a full pipe would stop it
                p.OutputDataReceived += (s, e) => { };
                p.ErrorDataReceived += (s, e) => { };
                p.Start();
                p.StandardInput.Close();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                return p.ExitCode;
            }
        }
    }
}
