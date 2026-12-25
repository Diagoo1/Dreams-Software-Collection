using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Dreams.Core;
using Microsoft.Win32;

namespace Dreams
{
    internal static class Program
    {
        public static string Exe { get; } = Assembly.GetExecutingAssembly().Location;
        public static string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        /// <summary>The name of the version for people, such as 1.01; both come from Directory.Build.props.</summary>
        public static string VersionName { get; } = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
        public static string[] Args { get; private set; }

        [STAThread]
        private static int Main(string[] args)
        {
            Args = args;
#if MEASURE
            Mark("main");
#endif
            // An older .NET 4 would start the app and break somewhere in the middle
            using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                if (!(key?.GetValue("Release") is int release) || release < 394802)
                {
                    if (MessageBox(IntPtr.Zero, "Dreams needs .NET Framework 4.6.2 or later, free from Microsoft.\nيحتاج Dreams إلى ‎.NET Framework 4.6.2 أو أحدث، مجاني من مايكروسوفت.\n\nOpen the download page?  فتح صفحة التحميل؟", Installer.AppName, 0x44) == 6)
                        Process.Start("https://dotnet.microsoft.com/download/dotnet-framework/net48");
                    return 1;
                }
            return Start(args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Start(string[] args)
        {
            if (args.Length == 3 && args[0] == "--worker" && int.TryParse(args[2], out int parent)) return AdminWorker.Run(args[1], parent, Exe, Version);

            if (Option("--wait") is string id && int.TryParse(id, out int before))
                try { using (var p = Process.GetProcessById(before)) p.WaitForExit(10000); } catch (ArgumentException) { }

            bool uninstall = args.Contains("--uninstall");
            string own = @"Local\DreamsSoftwareCollection";
#if MEASURE
            own += ".Measure"; // beside a copy that the user has open
#endif
            using (var one = new Mutex(true, own, out bool first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, own + ".Show"))
            using (var remove = new EventWaitHandle(false, EventResetMode.AutoReset, own + ".Uninstall"))
            {
                if (!first) { (uninstall ? remove : show).Set(); return 0; }
                try
                {
                    // Windows remembers what the start needs and prepares it on the other processor cores next time
                    Directory.CreateDirectory(Log.Folder);
                    ProfileOptimization.SetProfileRoot(Log.Folder);
                    ProfileOptimization.StartProfile("start.profile");
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
                var app = new App();
                app.InitializeComponent();
#if MEASURE
                Mark("app");
#endif
                int code = app.Run(show, remove, uninstall);
                GC.KeepAlive(one);
                return code;
            }
        }

#if MEASURE
        private static readonly System.Text.StringBuilder _marks = new System.Text.StringBuilder();
        /// <summary>How long after the start of the process something is reached.</summary>
        internal static void Mark(string what, bool last = false)
        {
            _marks.Append(what).Append(' ').Append((int)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds).Append("  ");
            if (last && Option("--marks") is string file) File.AppendAllText(file, _marks + "\r\n");
        }
#endif

        public static string Option(string name)
        {
            int i = Array.IndexOf(Args, name);
            return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")] private static extern int MessageBox(IntPtr owner, string text, string title, uint type);
    }
}
