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
            // One press that goes wrong must not take the whole app with it. Trouble that comes back at once, over and over, is let through:
            // an app that is broken for good should close, not hang
            var trouble = new System.Collections.Generic.Queue<System.DateTime>();
            DispatcherUnhandledException += (s, e) =>
            {
                Log.Error("Window", e.Exception);
                trouble.Enqueue(System.DateTime.UtcNow);
                if (trouble.Count > 5) trouble.Dequeue();
                e.Handled = MainWindow?.IsLoaded == true && !(e.Exception is System.OutOfMemoryException) && (trouble.Count < 5 || System.DateTime.UtcNow - trouble.Peek() > System.TimeSpan.FromSeconds(10));
            };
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
                var live = new System.Collections.Concurrent.ConcurrentDictionary<string, object>();
                foreach (var tweak in Tweaks.All) foreach (var v in tweak.Values) if (v.Live != null) live[v.Live] = v.Off;
                Tweaks.Real.ReadLive = n => live.TryGetValue(n, out var x) ? x : null;
                Tweaks.Real.WriteLive = (n, x) => live[n] = x;
                Offline.NeedsAdmin = false;
                Winget.Real.Exe = fake + @"\winget.exe";
                FakeNetwork.Use(Network.Real, @"Software\DreamsFake");
                var clean = Cleaner.Real;
                clean.Local = fake + @"\local"; clean.Roaming = fake + @"\roaming"; clean.TypedRoot = () => Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\DreamsFake\typed"); clean.Windows = fake + @"\windows"; clean.ProgramData = fake + @"\data"; clean.IsRunning = n => n == "chrome";
                int bin = 4; clean.AskBin = () => new CleanResult { Files = bin, Bytes = bin * 30000000L }; clean.EmptyBin = () => bin = 0;
                if (Program.Option("--build") is string build) Tweaks.Real.Build = Care.Real.Build = int.Parse(build); // what another Windows would show
                Care.Real.NeedsAdmin = false; Care.Real.Commands = job => new[] { ("cmd.exe", "/c for /l %i in (1,1,9) do @(echo %i0% & ping -n 2 127.0.0.1 >nul)") };
                History.Mine = new History(fake + @"\history.txt");
            }
#endif
#if MEASURE
            Sample.Start();
#endif
            Look.Start();
#if MEASURE
            Program.Mark("look");
#endif
            var window = new MainWindow();
#if MEASURE
            Program.Mark("window");
            window.SourceInitialized += (s, e) => Program.Mark("handle");
            window.Loaded += (s, e) => Program.Mark("loaded");
            window.ContentRendered += (s, e) => Program.Mark("drawn");
#endif
            MainWindow = window;
            var a = ThreadPool.RegisterWaitForSingleObject(show, (s, t) => Dispatcher.BeginInvoke(new System.Action(window.BringUp)), null, -1, false);
            var b = ThreadPool.RegisterWaitForSingleObject(remove, (s, t) => Dispatcher.BeginInvoke(new System.Action(window.AskUninstall)), null, -1, false);
            if (uninstall) window.ContentRendered += (s, e) => window.AskUninstall();
#if MEASURE
            if (System.Array.IndexOf(Program.Args, "--hot") >= 0) window.ContentRendered += (s, e) => window.CloseButton.Hot = true;
            // Stops the menu in the middle of its way, to compare a picture on the way with one at rest
            if (Program.Option("--stop") is string at) window.ContentRendered += (s, e) => { window.Fold(true, true); window.Menu.BeginAnimation(Controls.SideMenu.OpennessProperty, null); window.Menu.Openness = double.Parse(at, System.Globalization.CultureInfo.InvariantCulture); };
            if (System.Array.IndexOf(Program.Args, "--hover") >= 0) window.ContentRendered += (s, e) => window.Menu.Under(window.NetworkItem);
            if (Program.Option("--layers") != null) Layers();
            if (Program.Option("--measure") is string file) window.ContentRendered += (s, e) => MotionProbe.Run(window, file);
#endif
            int code = Run(window);
            a.Unregister(null);
            b.Unregister(null);
            Admin.Dispose();
            return code;
        }
#if MEASURE

        /// <summary>The window and its lists as it draws them itself, with their half-clear shadows and in any size, for tools/ui-shots.ps1. The file "ask" says how large.</summary>
        private static void Layers()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DreamsLayers");
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            System.IO.Directory.CreateDirectory(folder);
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(100) };
            string ask = System.IO.Path.Combine(folder, "ask");
            timer.Tick += (s, e) =>
            {
                if (!System.IO.File.Exists(ask)) return;
                double times = double.Parse(System.IO.File.ReadAllText(ask), System.Globalization.CultureInfo.InvariantCulture);
                foreach (System.Windows.Interop.HwndSource source in PresentationSource.CurrentSources)
                {
                    if (!(source.RootVisual is FrameworkElement root) || !root.IsVisible || root.ActualWidth < 20) continue;
                    double scale = times * source.CompositionTarget.TransformToDevice.M11;
                    var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)System.Math.Ceiling(root.ActualWidth * scale), (int)System.Math.Ceiling(root.ActualHeight * scale), 96 * scale, 96 * scale, System.Windows.Media.PixelFormats.Pbgra32);
                    picture.Render(root);
                    var file = new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(picture) } };
                    using (var to = System.IO.File.Create(System.IO.Path.Combine(folder, source.Handle.ToInt64() + ".png"))) file.Save(to);
                }
                System.IO.File.Delete(ask);
            };
            timer.Start();
        }
#endif
    }
}
