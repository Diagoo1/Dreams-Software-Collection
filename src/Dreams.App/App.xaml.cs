using System.Threading;
using System.Windows;
using Dreams.Core;

namespace Dreams
{
    public partial class App : Application
    {
        public static AdminSession Admin { get; } = new AdminSession(Program.Exe);

        public int Run(EventWaitHandle show, EventWaitHandle remove, bool uninstall)
        {
            DispatcherUnhandledException += (s, e) => Log.Error("Window", e.Exception);
            // For computers with a broken graphics driver, and for pictures of a window that is not on the screen
            if (System.Array.IndexOf(Program.Args, "--software") >= 0) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
#if MEASURE
            // A startup list of its own, in a test key and folder, so that a test can press everything
            if (Program.Option("--fake") is string fake)
            {
                var s = Dreams.Core.Startup.Machine;
                s.Root = (machine, view) => Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\DreamsFake\" + (machine ? "machine" + view : "user"));
                s.UserFolder = fake + @"\user"; s.CommonFolder = fake + @"\common";
                Tweaks.Real.Root = machine => Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\DreamsFake\tweaks" + (machine ? "machine" : "user"));
                Programs.Real.Root = (machine, view) => Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\DreamsFake\programs" + (machine ? "machine" + view : "user"));
                Winget.Real.Exe = fake + @"\winget.exe";
                FakeNetwork.Use(Network.Real, @"Software\DreamsFake");
                var clean = Cleaner.Real;
                clean.Local = fake + @"\local"; clean.Windows = fake + @"\windows"; clean.ProgramData = fake + @"\data"; clean.IsRunning = n => n == "chrome";
                int bin = 4; clean.AskBin = () => new CleanResult { Files = bin, Bytes = bin * 30000000L }; clean.EmptyBin = () => bin = 0;
                History.Mine = new History(fake + @"\history.txt");
            }
#endif
            Look.Start();
            var window = new MainWindow();
            MainWindow = window;
            var a = ThreadPool.RegisterWaitForSingleObject(show, (s, t) => Dispatcher.BeginInvoke(new System.Action(window.BringUp)), null, -1, false);
            var b = ThreadPool.RegisterWaitForSingleObject(remove, (s, t) => Dispatcher.BeginInvoke(new System.Action(window.AskUninstall)), null, -1, false);
            if (uninstall) window.ContentRendered += (s, e) => window.AskUninstall();
#if MEASURE
            if (System.Array.IndexOf(Program.Args, "--hot") >= 0) window.ContentRendered += (s, e) => window.CloseButton.Hot = true;
            // Stops the menu in the middle of its way, to compare a picture on the way with one at rest
            if (Program.Option("--stop") is string at) window.ContentRendered += (s, e) => { window.Fold(true, true); window.Menu.BeginAnimation(Controls.SideMenu.OpennessProperty, null); window.Menu.Openness = double.Parse(at, System.Globalization.CultureInfo.InvariantCulture); };
            if (System.Array.IndexOf(Program.Args, "--hover") >= 0) window.ContentRendered += (s, e) => window.Menu.Under(window.StartupItem);
            if (Program.Option("--measure") is string file) window.ContentRendered += (s, e) => MotionProbe.Run(window, file);
#endif
            int code = Run(window);
            a.Unregister(null);
            b.Unregister(null);
            Admin.Dispose();
            return code;
        }
    }
}
