using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Dreams.Core
{
    /// <summary>Where the app is installed. The tests use places of their own, so they never touch the computer.</summary>
    public sealed class InstallPlace
    {
        public string Folder, StartMenu, Desktop, KeyPath;
        public RegistryHive Hive;

        public string Exe => Path.Combine(Folder, Installer.ExeName);
        public string StartLink => Path.Combine(StartMenu, Installer.AppName + ".lnk");
        public string DesktopLink => Path.Combine(Desktop, Installer.AppName + ".lnk");

        public static InstallPlace Machine { get; } = new InstallPlace
        {
            Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Installer.AppName),
            StartMenu = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Desktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Hive = RegistryHive.LocalMachine,
            KeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + Installer.AppName,
        };

        internal RegistryKey Root() => RegistryKey.OpenBaseKey(Hive, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32);
    }

    /// <summary>The one EXE installs itself: a copy in Program Files, shortcuts, and an entry in the list of Windows.</summary>
    public static class Installer
    {
        public const string AppName = "Dreams Software Collection";
        public const string ExeName = "Dreams.exe";

        public static bool IsInstalled(InstallPlace place) => File.Exists(place.Exe) && Version(place) != null;

        public static string Version(InstallPlace place)
        {
            using (var root = place.Root())
            using (var key = root.OpenSubKey(place.KeyPath)) return key?.GetValue("DisplayVersion") as string;
        }

        public static bool RunsFrom(InstallPlace place, string exe) => string.Equals(Path.GetFullPath(exe), Path.GetFullPath(place.Exe), StringComparison.OrdinalIgnoreCase);

        public static void Install(InstallPlace place, string source, string version, bool desktop)
        {
            if (RunsFrom(place, source)) throw new InvalidOperationException("This copy is the installed one.");
            var undo = new Stack<Action>();
            string fresh = place.Exe + ".new", old = place.Exe + ".old";
            try
            {
                bool newFolder = !Directory.Exists(place.Folder);
                Directory.CreateDirectory(place.Folder);
                if (newFolder) undo.Push(() => Directory.Delete(place.Folder, false));

                File.Copy(source, fresh, true);
                undo.Push(() => File.Delete(fresh));
                if (!Hash(source).SequenceEqual(Hash(fresh))) throw new IOException("The copy differs from the original.");

                // A running copy cannot be replaced, but it can be renamed
                if (File.Exists(old)) File.Delete(old);
                if (File.Exists(place.Exe))
                {
                    File.Move(place.Exe, old);
                    undo.Push(() => File.Move(old, place.Exe));
                }
                File.Move(fresh, place.Exe);
                undo.Push(() => File.Delete(place.Exe));

                bool hadStart = File.Exists(place.StartLink), hadDesktop = File.Exists(place.DesktopLink);
                if (!hadStart) undo.Push(() => File.Delete(place.StartLink));
                Shortcut.Create(place.StartLink, place.Exe);
                if (desktop)
                {
                    if (!hadDesktop) undo.Push(() => File.Delete(place.DesktopLink));
                    Shortcut.Create(place.DesktopLink, place.Exe);
                }

                using (var root = place.Root())
                using (var key = root.CreateSubKey(place.KeyPath))
                {
                    key.SetValue("DisplayName", AppName);
                    key.SetValue("DisplayVersion", version);
                    key.SetValue("Publisher", "Tarek Sadek");
                    key.SetValue("DisplayIcon", place.Exe);
                    key.SetValue("InstallLocation", place.Folder);
                    key.SetValue("UninstallString", "\"" + place.Exe + "\" --uninstall");
                    key.SetValue("URLInfoAbout", "https://github.com/Diagoo1/Dreams-Software-Collection");
                    key.SetValue("EstimatedSize", (int)(new FileInfo(place.Exe).Length / 1024), RegistryValueKind.DWord);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch (Exception)
            {
                foreach (var step in undo)
                    try { step(); } catch (Exception ex) { Log.Error("Install undo", ex); }
                throw;
            }
            try { File.Delete(old); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("Old copy", ex); }
        }

        /// <summary>Removes only what Install made. Returns true if the EXE is in use and goes a moment later.</summary>
        public static bool Uninstall(InstallPlace place)
        {
            foreach (var link in new[] { place.StartLink, place.DesktopLink })
                if (File.Exists(link)) File.Delete(link);
            foreach (var spare in new[] { place.Exe + ".new", place.Exe + ".old" })
                if (File.Exists(spare))
                    try { File.Delete(spare); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("Spare copy", ex); }

            bool later = false;
            if (File.Exists(place.Exe))
                try { File.Delete(place.Exe); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { DeleteLater(place); later = true; }
            using (var root = place.Root()) root.DeleteSubKeyTree(place.KeyPath, false);
            if (!later && Directory.Exists(place.Folder) && !Directory.EnumerateFileSystemEntries(place.Folder).Any()) Directory.Delete(place.Folder, false);
            return later;
        }

        /// <summary>A program cannot delete itself: the command line of Windows waits up to a minute for it to close. The folder goes only if it is empty.</summary>
        private static void DeleteLater(InstallPlace place)
        {
            string exe = "\"" + place.Exe + "\"", folder = "\"" + place.Folder + "\"";
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                $"/d /c for /l %i in (1,1,60) do @if exist {exe} (del /f /q {exe} 2>nul & ping -n 2 127.0.0.1 >nul) else (rd {folder} & exit)")
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory,
            })?.Dispose();
        }

        private static byte[] Hash(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file)) return sha.ComputeHash(stream);
        }
    }

    internal static class Shortcut
    {
        public static void Create(string link, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            var shell = (IShellLink)new ShellLink();
            try
            {
                shell.SetPath(target);
                shell.SetWorkingDirectory(Path.GetDirectoryName(target));
                ((IPersistFile)shell).Save(link, true);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        /// <summary>Where a shortcut leads, or null.</summary>
        public static string Target(string link)
        {
            if (!link.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return null;
            var shell = (IShellLink)new ShellLink();
            try
            {
                ((IPersistFile)shell).Load(link, 0);
                var file = new StringBuilder(1024);
                shell.GetPath(file, file.Capacity, IntPtr.Zero, 0);
                return file.Length > 0 ? Environment.ExpandEnvironmentVariables(file.ToString()) : null;
            }
            catch (COMException) { return null; }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] private class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, IntPtr data, uint flags);
            void GetIDList(out IntPtr list); void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int size); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int size); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key); void SetHotkey(short key);
            void GetShowCmd(out int show); void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int icon); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int icon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [ComImport, Guid("0000010b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPersistFile
        {
            void GetClassID(out Guid id);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string file, uint mode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string file);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string file);
        }
    }
}
