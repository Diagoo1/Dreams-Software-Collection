using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Dreams.Core
{
    /// <summary>Tells the windows of Windows that settings have changed.</summary>
    public static class Desktop
    {
        /// <summary>May take a moment: call it away from the window.</summary>
        public static void SettingsChanged()
        {
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
            foreach (string what in new[] { "ImmersiveColorSet", "TraySettings", "Policy" })
                SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, what, 2, 200, out _); // 2: pass over windows that hang
        }

        /// <summary>Restarts the taskbar and the folders of this user. Windows starts them again by itself; if not, this does.</summary>
        public static void RestartExplorer()
        {
            int session = Process.GetCurrentProcess().SessionId;
            foreach (var p in Process.GetProcessesByName("explorer"))
                using (p) if (p.SessionId == session) { p.Kill(); p.WaitForExit(3000); }
            for (int i = 0; i < 20; i++) { Thread.Sleep(200); if (FindWindow("Shell_TrayWnd", null) != IntPtr.Zero) return; }
            Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true })?.Dispose();
        }

        [DllImport("shell32.dll")] private static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, int message, IntPtr w, string l, uint flags, uint time, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string kind, string title);
    }
}
