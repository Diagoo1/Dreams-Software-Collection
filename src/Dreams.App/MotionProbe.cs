using System.Windows;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using Dreams.Controls;

namespace Dreams
{
    /// <summary>Counts the frames of every motion. Only in the build of "tools\build.ps1 -Measure".</summary>
    internal static class MotionProbe
    {
        public static async void Run(MainWindow window, string file)
        {
            await Task.Delay(2500);
            using (var log = new StreamWriter(file))
            {
                log.WriteLine($"graphics tier {RenderCapability.Tier >> 16}, motion {Look.CanMove}, {(Environment.Is64BitProcess ? 64 : 32)}-bit");
                for (int i = 0; i < 2; i++)
                    foreach (var item in new[] { window.NetworkItem, window.TweaksItem, window.HomeItem })
                    {
                        log.WriteLine(await Watch(window, "to " + item.Name.PadRight(12), () => window.Menu.SelectedItem = item));
                        log.WriteLine(await Watch(window, "fold           ", () => window.Fold(true, true)));
                        log.WriteLine(await Watch(window, "unfold         ", () => window.Fold(false, true)));
                    }
                var all = new[] { window.HomeItem, window.TweaksItem, window.StartupItem, window.HistoryItem, window.SettingsItem };
                window.Menu.SelectedItem = window.HomeItem;
                await Task.Delay(500);
                foreach (var item in all)
                {
                    var found = window.Menu.EntryAt(item.TranslatePoint(new Point(item.ActualWidth / 2, item.ActualHeight / 2), window.Menu));
                    log.WriteLine("place of " + item.Name + " finds " + (found?.Name ?? "nothing"));
                }
                // A quick mouse, up and down the menu, a new entry every 40 ms
                log.WriteLine(await Watch(window, "quick mouse    ", async () => { for (int i = 0; i < 6; i++) { window.Menu.Under(all[1 + i % 4]); await Task.Delay(40); } }));
                window.Menu.Under(null);
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern System.IntPtr GetCurrentThread();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool QueryThreadCycleTime(System.IntPtr thread, out ulong cycles);

        private static async Task<string> Watch(MainWindow window, string name, Action start)
        {
            var clock = Stopwatch.StartNew();
            var frames = new List<double>();
            TimeSpan last = TimeSpan.MinValue;
            void Tick(object s, EventArgs e) { var t = ((RenderingEventArgs)e).RenderingTime; if (t != last) { last = t; frames.Add(clock.Elapsed.TotalMilliseconds); } }
            QueryThreadCycleTime(GetCurrentThread(), out ulong c0);
            CompositionTarget.Rendering += Tick;
            start();
            window.UpdateLayout();
            QueryThreadCycleTime(GetCurrentThread(), out ulong c1);
            await Task.Delay(260);
            CompositionTarget.Rendering -= Tick;
            QueryThreadCycleTime(GetCurrentThread(), out ulong c2);
            // Every tenth of the way by hand, with the layout it asks for
            var one = Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) { window.Menu.Openness = i % 10 / 10.0; window.UpdateLayout(); }
            double work = one.Elapsed.TotalMilliseconds;
            window.Menu.Openness = window.Menu.IsOpen ? 1 : 0;
            var gaps = frames.Zip(frames.Skip(1), (a, b) => b - a).ToList();
            await Task.Delay(350);
            return $"{name} work: start {(c1 - c0) / 1e6:0.0}, whole motion {(c2 - c0) / 1e6:0.0} million cycles; first frame {frames.FirstOrDefault():0.0} ms, frames {frames.Count}, average {gaps.DefaultIfEmpty().Average():0.0} ms, longest {gaps.DefaultIfEmpty().Max():0.0} ms, one step costs {work / 20:0.00} ms | {string.Join(" ", gaps.Select(g => g.ToString("0")))}";
        }
    }
}
