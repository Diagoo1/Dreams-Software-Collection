using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Dreams.Controls;
using Dreams.Core;

namespace Dreams.Views
{
    public partial class HomePage : UserControl, IPage
    {
        private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        private readonly ProcessorLoad _load = new ProcessorLoad();
        private readonly Warmth _warmth = new Warmth();
        private Window _window;
        private Hardware _facts;
        private bool? _active;
        private bool _askedActive;
        private Fact _chipWarm, _outside;
        private readonly Dictionary<string, Fact> _cardWarm = new Dictionary<string, Fact>();
        private int _beat;
        private bool _asking;
        private (int Processes, int Services)? _running;

        public HomePage()
        {
            InitializeComponent();
            _timer.Tick += (s, e) => { if (Flow.IsMoving) return; Clock(); if (++_beat % 2 == 0) Measure(); if (_beat % 6 == 0) Warm(); };
            Look.LanguageChanged += () => { Clock(); Measure(); Draw(); ShowLinks(); };
            WindowsCard.Opened += AskOutside;
            // Measuring stops when nobody can see it
            IsVisibleChanged += (s, e) => { Watch(); if (IsVisible) ReadLinks(); };
            Loaded += (s, e) =>
            {
                if (_window == null) { _window = Window.GetWindow(this); _window.StateChanged += (a, b) => Watch(); ReadFacts(); }
                Watch();
            };
            Unloaded += (s, e) => _timer.Stop();
        }

        FrameworkElement IPage.Sheet => Sheet;

        private void Go_Click(object sender, RoutedEventArgs e) => ((MainWindow)_window).Open((string)((FrameworkElement)sender).Tag);

        // ---- What each page has to say

        private (int On, int All)? _tweaks;
        private DateTime? _cleaned;

        private async void ReadLinks()
        {
            try
            {
                var (tweaks, cleaned) = await Task.Run(() =>
                {
                    var all = Tweaks.Real.Fitting.ToList();
                    return ((all.Count(t => Tweaks.Real.IsOn(t)), all.Count), History.Mine.Read().Where(c => c.Kind == ChangeKind.Clean).Select(c => (DateTime?)c.When).Max());
                });
                (_tweaks, _cleaned) = (tweaks, cleaned);
                ShowLinks();
            }
            catch (Exception ex) { Log.Error("Home links", ex); }
        }

        private void ShowLinks()
        {
            StoreLink.Text = Look.Text("Home_StoreText", Catalogue.All.Length);
            CleanLink.Text = _tweaks == null ? "…" : _cleaned == null ? Look.Text("Home_CleanNever") : Look.Text("Home_CleanLast", Ltr(_cleaned.Value.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
            TweaksLink.Text = _tweaks == null ? "…" : Look.Text("Home_TweaksText", _tweaks.Value.On, _tweaks.Value.All);
            NetworkLink.Text = Look.Text("Home_NetworkText");
        }

        private void Watch()
        {
            bool seen = IsVisible && _window != null && _window.WindowState != WindowState.Minimized;
            if (seen && !_timer.IsEnabled) { Clock(); Measure(); _timer.Start(); }
            else if (!seen) _timer.Stop();
        }

        private void Clock()
        {
            var now = DateTime.Now;
            string half = Look.Text(now.Hour < 12 ? "Clock_Am" : "Clock_Pm");
            ClockText.Text = Ltr(now.ToString("hh:mm:ss", CultureInfo.InvariantCulture)) + " " + half;
            DateText.Text = Look.Text("Day_" + (int)now.DayOfWeek) + Look.Text("Comma") + " " + now.Day + " " + Look.Text("Month_" + now.Month) + " " + now.Year;
            Greeting.Text = Look.Text(now.Hour >= 4 && now.Hour < 12 ? "Home_Morning" : "Home_Evening");
            UserName.Text = Ltr(SystemInfo.User);
        }

        private void Measure()
        {
            var (used, total) = SystemInfo.Memory();
            Put(MemoryCard, used, total);
            try { var disk = SystemInfo.SystemDisk(); DiskCard.Title = Look.Text("Home_Disk", Ltr(disk.Name)); Put(DiskCard, disk.Used, disk.Total); }
            catch (System.IO.IOException ex) { Log.Error("Disk", ex); }
            double load = _load.Next();
            LoadCard.Show(load);
            LoadCard.Value = Look.Text(load < 40 ? "Load_Calm" : load < 80 ? "Load_Busy" : "Load_Full");
            var up = SystemInfo.Uptime;
            LoadCard.Text = Look.Text("Home_Uptime", up.TotalDays >= 3 ? Count("Unit_Days", (int)up.TotalDays) : up.TotalHours >= 1 ? Count("Unit_Hours", (int)up.TotalHours) : Count("Unit_Minutes", up.Minutes));
        }

        private static void Put(GaugeCard card, ulong used, ulong total)
        {
            card.Show(total == 0 ? 0 : 100.0 * used / total);
            card.Value = Look.Size((long)used);
            card.Text = Look.Text("Home_Rest", Look.Size((long)total), Look.Size((long)(total - Math.Min(used, total)))).Replace("|", "\n");
        }

        // ---- What does not change

        private async void ReadFacts()
        {
            try { _facts = await Task.Run(() => Hardware.Read());
#if MEASURE
                Sample.Show(_facts);
#endif
                Draw(); Warm(); _running = await Task.Run(() => (System.Diagnostics.Process.GetProcesses().Length, Hardware.RunningServices())); (_active, _askedActive) = (await Task.Run(() => Licence()), true); Draw();
#if MEASURE
                await Task.Delay(700); Sample.Parts(this);
#endif
                }
            catch (Exception ex) { Log.Error("Facts", ex); }
        }

#if MEASURE
        private static bool? Licence() => Sample.On ? true : Hardware.IsGenuine();
#else
        private static bool? Licence() => Hardware.IsGenuine();
#endif

        private void Draw()
        {
            var f = _facts;
            if (f == null) return;
            Fact Line(string key, string value, bool secret = false) => new Fact(Look.Text(key), string.IsNullOrWhiteSpace(value) ? null : value, secret);
            _chipWarm = Line("Fact_Zone", _chipWarm?.Value ?? "—");
            ChipCard.Show(new Fact(null, Ltr(SystemInfo.Processor)), Line("Fact_Speed", f.Megahertz > 0 ? Ltr((f.Megahertz / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " GHz") : ""), Line("Fact_Cores", f.Cores.ToString()), Line("Fact_Threads", f.Threads.ToString()), Line("Fact_Running", _running == null ? "…" : Look.Text("Fact_RunningText", _running.Value.Processes, _running.Value.Services)), _chipWarm);

            var cards = new List<Fact>();
            foreach (var c in f.Cards.OrderByDescending(c => c.Bytes).Take(3))
            {
                cards.Add(new Fact(null, Ltr(c.Name)));
                cards.Add(Line("Fact_Memory", c.Bytes > 0 ? Look.Size(c.Bytes) : ""));
                if (_cardWarm.TryGetValue(c.Name, out var warm)) cards.Add(_cardWarm[c.Name] = Line("Fact_Warm", warm.Value));
            }
            double scale = 100 * (PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1);
            cards.Add(new Fact(null, Look.Text(f.Screens > 1 ? "Screen_Many" : "Screen_One", f.Screens)));
            cards.Add(Line("Fact_Size", Ltr(f.Width + " × " + f.Height)));
            cards.Add(Line("Fact_Hertz", f.Hertz > 1 ? Ltr(f.Hertz + " Hz") : ""));
            cards.Add(Line("Fact_Scale", Ltr(Math.Round(scale) + "%")));
            GraphicsCards.Show(cards.ToArray());
            BoardCard.Show(Line("Fact_Maker", Ltr(f.Maker)), Line("Fact_Model", Ltr(SystemInfo.Board)), Line("Fact_Board", Ltr(f.Board)), Line("Fact_BoardSerial", f.BoardSerial, true), Line("Fact_BiosSerial", f.BiosSerial, true), Line("Fact_Bios", Ltr(f.BiosVersion + (f.BiosDate.Length > 0 ? " · " + f.BiosDate : ""))));
            _outside = Line("Fact_Outside", _outside?.Value ?? Look.Text("Fact_Asking"), true);
            WindowsCard.Show(new Fact(null, Ltr(f.Windows)), Line("Fact_Version", Ltr(f.Version)), Line("Fact_Active", !_askedActive ? "…" : Look.Text(_active == true ? "Licence_Yes" : _active == false ? "Licence_No" : "Licence_Unknown")), Line("Fact_Installed", f.Installed.Length > 0 ? Ltr(f.Installed) : ""), Line("Fact_Secure", f.SecureBoot == null ? "" : Look.Text(f.SecureBoot.Value ? "Word_On" : "Word_Off")), Line("Fact_Host", Ltr(f.Host)), Line("Fact_User", Ltr(f.User)), Line("Fact_Mac", f.Mac, true), Line("Fact_Address", f.Address, true), f.Address.Length > 0 ? _outside : null);
        }

        private async void Warm()
        {
            if (_facts == null || _asking) return;
            _asking = true;
            try
            {
                var (board, cards) = await Task.Run(() => (_warmth.Board(), Warmth.Graphics()));
                string value = board > 0 ? Degrees(board) : "—";
                bool more = false;
                foreach (var c in cards) if (_facts.Cards.Exists(x => x.Name == c.Key))
                    if (_cardWarm.TryGetValue(c.Key, out var fact)) fact.Value = Degrees(c.Value); else { _cardWarm[c.Key] = new Fact("", Degrees(c.Value)); more = true; }
                if (_chipWarm != null) _chipWarm.Value = value;
                if (more) Draw(); else { ChipCard.Again(); GraphicsCards.Again(); }
            }
            catch (Exception ex) { Log.Error("Warmth", ex); }
            finally { _asking = false; }
        }

        private async void AskOutside()
        {
            if (_outside == null || _outside.Value != Look.Text("Fact_Asking")) return;
            string said;
            try { var (address, country) = await Task.Run(() => Hardware.Outside()); said = address.Length > 0 ? Ltr(address + (country.Length > 0 ? " (" + country + ")" : "")) : Look.Text("Net_NoAnswer"); }
            catch (Exception ex) { Log.Error("Outside address", ex); said = Look.Text("Net_NoAnswer"); }
            _outside.Value = said;
            WindowsCard.Again();
        }

        private static string Ltr(string text) => string.IsNullOrWhiteSpace(text) ? "" : "\u200E" + text + "\u200E";
        private static string Degrees(int n) => Ltr(n + " °C");

        private static string Count(string key, int n) => Look.Count(key, n);
    }
}
