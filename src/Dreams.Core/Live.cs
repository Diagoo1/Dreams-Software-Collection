using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Dreams.Core
{
    /// <summary>What is not one plain registry value: services, hibernation, the power plan. Null means that this computer does not have it.</summary>
    internal static class Live
    {
        public const string Fast = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        private const string Graphics = @"Software\Microsoft\DirectX\UserGpuPreferences", GraphicsName = "DirectXUserGlobalSettings", Windowed = "SwapEffectUpgradeEnable=";

        public static object Read(string what)
        {
            if (what.StartsWith("service:"))
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
                using (var key = root.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + what.Substring(8))) return key?.GetValue("Start") as int?;
            switch (what)
            {
                case "hibernate":
                    var able = new byte[128];
                    return GetPwrCapabilities(able) && able[6] != 0 ? able[8] != 0 ? 1 : 0 : (object)null; // 6: the computer can sleep on the disk, 8: the file for it is there
                case "plan":
                    // Many laptops know only the balanced plan
                    if (!HasPlan(Fast) || !HasPlan(Balanced) || PowerGetActiveScheme(IntPtr.Zero, out IntPtr at) != 0) return null;
                    try { return Marshal.PtrToStructure<Guid>(at).ToString(); } finally { LocalFree(at); }
                case "windowed":
                    using (var key = Registry.CurrentUser.OpenSubKey(Graphics)) return ((key?.GetValue(GraphicsName) as string) ?? "").Contains(Windowed + "1") ? 1 : 0;
            }
            throw new InvalidOperationException("Unknown: " + what);
        }

        public static void Write(string what, object value)
        {
            if (what.StartsWith("service:")) { SetStart(what.Substring(8), (int)value); return; }
            switch (what)
            {
                case "hibernate":
                    // The tool of Windows also looks after the boot settings
                    using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/hibernate " + ((int)value == 1 ? "on" : "off")) { UseShellExecute = false, CreateNoWindow = true }))
                    {
                        p.WaitForExit();
                        if (p.ExitCode != 0) throw new InvalidOperationException("powercfg: " + p.ExitCode);
                    }
                    return;
                case "plan":
                    var plan = new Guid((string)value);
                    int code = PowerSetActiveScheme(IntPtr.Zero, ref plan);
                    if (code != 0) throw new Win32Exception(code);
                    return;
                case "windowed":
                    using (var key = Registry.CurrentUser.CreateSubKey(Graphics))
                    {
                        // One line holds several settings; the others stay
                        var others = ((key.GetValue(GraphicsName) as string) ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(x => !x.StartsWith(Windowed));
                        key.SetValue(GraphicsName, string.Concat(others.Concat(new[] { Windowed + (int)value }).Select(x => x + ";")));
                    }
                    return;
            }
            throw new InvalidOperationException("Unknown: " + what);
        }

        private static bool HasPlan(string id) { using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\" + id)) return key != null; }

        /// <summary>Through the manager of the services, which would otherwise not know of it until the next start.</summary>
        private static void SetStart(string name, int start)
        {
            if (start < 2 || start > 4) throw new InvalidOperationException("Not a way to start a service.");
            IntPtr manager = OpenSCManagerW(null, null, 1), service = IntPtr.Zero;
            try
            {
                if (manager == IntPtr.Zero || (service = OpenServiceW(manager, name, 2)) == IntPtr.Zero || !ChangeServiceConfigW(service, uint.MaxValue, (uint)start, uint.MaxValue, null, null, IntPtr.Zero, null, null, null, null)) throw new Win32Exception();
            }
            finally
            {
                if (service != IntPtr.Zero) CloseServiceHandle(service);
                if (manager != IntPtr.Zero) CloseServiceHandle(manager);
            }
        }

        [DllImport("powrprof.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool GetPwrCapabilities([Out] byte[] able);
        [DllImport("powrprof.dll")] private static extern int PowerGetActiveScheme(IntPtr root, out IntPtr plan);
        [DllImport("powrprof.dll")] private static extern int PowerSetActiveScheme(IntPtr root, ref Guid plan);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr OpenSCManagerW(string machine, string database, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr OpenServiceW(IntPtr manager, string name, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool ChangeServiceConfigW(IntPtr service, uint type, uint start, uint error, string path, string group, IntPtr tag, string needs, string user, string password, string name);
        [DllImport("advapi32.dll")] private static extern bool CloseServiceHandle(IntPtr handle);
    }
}
