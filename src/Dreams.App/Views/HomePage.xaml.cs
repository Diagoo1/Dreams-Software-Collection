using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Dreams.Controls;
using Dreams.Core;

namespace Dreams.Views
{
    public partial class HomePage : UserControl, IPage
    {
        private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        private readonly ProcessorLoad _load = new ProcessorLoad();
        private Window _window;

        public HomePage()
        {
            InitializeComponent();
            Cards.Children.Add(new AdminCard { Margin = new Thickness(0, 0, 0, 8) });
            Cards.Children.Add(new InstallCard { CanHide = true });
            (WindowsName.Text, ChipName.Text, GraphicsName.Text, BoardName.Text) = (SystemInfo.Windows, SystemInfo.Processor, SystemInfo.Graphics, SystemInfo.Board);
            foreach (var t in new[] { WindowsName, ChipName, GraphicsName, BoardName }) t.ToolTip = t.Text;
            _timer.Tick += (s, e) => { if (!Flow.IsMoving) Measure(); };
            Look.LanguageChanged += Measure;
            // Measuring stops when nobody can see it
            IsVisibleChanged += (s, e) => Watch();
            Loaded += (s, e) =>
            {
                if (_window == null) { _window = Window.GetWindow(this); _window.StateChanged += (a, b) => Watch(); }
                Watch();
            };
            Unloaded += (s, e) => _timer.Stop();
        }

        FrameworkElement IPage.Sheet => Sheet;

        private void Watch()
        {
            bool seen = IsVisible && _window != null && _window.WindowState != WindowState.Minimized;
            if (seen && !_timer.IsEnabled) { Measure(); _timer.Start(); }
            else if (!seen) _timer.Stop();
        }

        private void Measure()
        {
            var (used, total) = SystemInfo.Memory();
            Put(MemoryRing, MemoryPercent, total == 0 ? 0 : 100.0 * used / total);
            MemoryText.Text = Share(used, total);
            try
            {
                var disk = SystemInfo.SystemDisk();
                Put(DiskRing, DiskPercent, disk.Total == 0 ? 0 : 100.0 * disk.Used / disk.Total);
                DiskText.Text = Share(disk.Used, disk.Total);
            }
            catch (System.IO.IOException ex) { Log.Error("Disk", ex); }
            Put(ProcessorRing, ProcessorPercent, _load.Next());
            var up = SystemInfo.Uptime;
            ProcessorText.Text = Look.Text("Home_Uptime", up.TotalDays >= 3 ? Count("Unit_Days", (int)up.TotalDays) : up.TotalHours >= 1 ? Count("Unit_Hours", (int)up.TotalHours) : Count("Unit_Minutes", up.Minutes));
        }

        /// <summary>Arabic has another word for 3 to 10; it comes second in the text.</summary>
        private static string Count(string key, int n)
        {
            var words = Look.Text(key).Split('|');
            return string.Format(CultureInfo.InvariantCulture, words[words.Length > 1 && n >= 3 && n <= 10 ? 1 : 0], n).Replace(' ', '\u00A0');
        }

        private static void Put(Ring ring, TextBlock text, double value)
        {
            ring.Show(value);
            text.Text = value.ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        // WPF knows only the old left-to-right mark. Two of them keep "198.9 GB" in one piece inside Arabic
        private static string Share(ulong used, ulong total) => Look.Text("Home_Used", Gigabytes(used), "\u200E" + Gigabytes(total) + "\u00A0GB\u200E");
        private static string Gigabytes(ulong bytes) => (bytes / 1073741824.0).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
