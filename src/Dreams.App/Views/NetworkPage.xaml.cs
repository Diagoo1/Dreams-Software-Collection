using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Dreams.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Views
{
    public partial class NetworkPage : UserControl, IPage
    {
        /// <summary>One choice of DNS. Automatic has no provider and an empty list; the user's own has no list until it is used.</summary>
        private sealed class Row
        {
            public string Id;
            public DnsProvider Provider;
            public RowCard Card;
            public TextBlock Time, InUse;
            public Button Use;
        }

        private sealed class Step { public string Id; public TextBlock Name, State; }

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<Step> _steps = new List<Step>();
        private List<Adapter> _adapters = new List<Adapter>();
        private Adapter _now;
        private string _state = "|", _given = "";
        private NetReport _report;
        private bool _checking, _measuring, _filling, _read, _flushed;

        public NetworkPage()
        {
            InitializeComponent();
            foreach (string id in new[] { "Router", "Internet", "Names", "Web" })
            {
                var step = new Step { Id = id, Name = new TextBlock { FontSize = 14 }, State = new TextBlock { Style = (Style)FindResource("Muted"), Margin = new Thickness(0, 3, 0, 0) } };
                step.Name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                _steps.Add(step);
                Steps.Children.Add(new Card { Margin = new Thickness(4, 0, 4, 0), Padding = new Thickness(18, 14, 12, 14), Child = new StackPanel { Children = { new Steady { Child = step.Name }, new Steady { Child = step.State } } } });
            }
            Add("Auto", null, SegoeFluentIcons.Sync);
            foreach (var p in Network.Providers) Add(p.Id, p, p.Id == "AdGuard" || p.Id == "Quad9" ? SegoeFluentIcons.Shield : SegoeFluentIcons.Globe);
            Add("Own", null, SegoeFluentIcons.Edit);
            Write();
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (IsVisible) Refresh(); };
            // Not at once: when the app opens on this page, there is no window yet for the answer to come back to
            Dispatcher.BeginInvoke(new Action(Refresh));
        }

        FrameworkElement IPage.Sheet => Sheet;
        private MainWindow Shell => (MainWindow)Window.GetWindow(this);

        private void Add(string id, DnsProvider provider, iNKORE.UI.WPF.Modern.Common.IconKeys.FontIconData icon)
        {
            var row = new Row { Id = id, Provider = provider, Use = new Button(), Time = new TextBlock { Style = (Style)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }, InUse = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 7, 0, 7) } };
            row.InUse.SetResourceReference(TextBlock.ForegroundProperty, "IconBrush");
            row.Use.Click += async (s, e) => await Use(row);
            row.Card = new RowCard { Icon = icon, Margin = new Thickness(0, 0, 0, 8), Action = new StackPanel { Orientation = Orientation.Horizontal, Children = { row.Time, row.InUse, row.Use } } };
            _rows.Add(row);
            List.Children.Add(row.Card);
        }

        // ---- Words and states

        private static string Ltr(string text) => "\u200E" + text + "\u200E";
        private static string Time(int ms) => Ltr(ms + " ms");
        private string ActiveId => _state.Split('|')[0].Length == 0 ? "Auto" : Network.Provider(_state)?.Id ?? "Own";

        private void Write()
        {
            foreach (var step in _steps) step.Name.Text = Look.Text("Net_" + step.Id);
            foreach (var row in _rows)
            {
                row.Card.Header = row.Provider?.Name ?? Look.Text("Dns_" + row.Id);
                row.Use.Content = Look.Text(row.Id == "Own" ? "Net_Write" : "Net_Use");
                row.InUse.Text = Look.Text("Net_InUse");
                AutomationProperties.SetName(row.Use, row.Use.Content + " " + row.Card.Header);
            }
            Show();
            ShowReport();
            ShowFlush();
        }

        private void Show()
        {
            string active = ActiveId, own = _state.Split('|')[0];
            if (_now != null) Summary.Text = Look.Text(_now.Wireless ? "Net_Wireless" : "Net_Cable") + " · " + Ltr(_now.Device) + " · " + Look.Text("Net_Now", Ltr(string.Join(", ", _now.Servers.Take(2))));
            else Summary.Text = _read ? Look.Text("Net_None") : "";
            foreach (var row in _rows)
            {
                bool used = _now != null && row.Id == active;
                string servers = row.Provider != null ? string.Join(", ", row.Provider.V4) : row.Id == "Auto" ? _given : used ? own.Replace(",", ", ") : "";
                row.Card.Description = Look.Text("Dns_" + row.Id + "_Text") + (servers.Length > 0 ? " · " + Ltr(servers) : "");
                row.InUse.Visibility = used ? Visibility.Visible : Visibility.Collapsed;
                // The user's own can be written again
                row.Use.Visibility = used && row.Id != "Own" ? Visibility.Collapsed : Visibility.Visible;
                row.InUse.Margin = new Thickness(0, 7, used && row.Id == "Own" ? 14 : 0, 7);
                row.Use.IsEnabled = _now != null;
            }
            CheckButton.IsEnabled = _read && !_checking;
            SpeedButton.IsEnabled = _now != null && !_measuring;
        }

        private async void Refresh()
        {
            try
            {
                string id = _now?.Id;
                var all = await Task.Run(() => Network.Real.Adapters());
                bool same = all.Select(a => a.Id + a.Name).SequenceEqual(_adapters.Select(a => a.Id + a.Name));
                _adapters = all;
                _now = all.Find(a => a.Id == id) ?? all.FirstOrDefault();
                _read = true;
                if (!same)
                {
                    _filling = true;
                    Which.Items.Clear();
                    foreach (var a in all) Which.Items.Add(new ComboBoxItem { Content = a.Name, Tag = a.Id });
                    Which.SelectedIndex = all.IndexOf(_now);
                    Which.Visibility = all.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                    _filling = false;
                }
                await ReadState();
            }
            catch (Exception ex) { Log.Error("Network", ex); Summary.Text = Look.Text("Failed"); }
        }

        private async Task ReadState()
        {
            var a = _now;
            var read = a == null ? new[] { "|", "" } : await Task.Run(() => new[] { Network.Real.State(a.Id), Network.Real.Given(a.Id) });
            if (a != _now) return;
            (_state, _given) = (read[0], read[1]);
            Show();
        }

        private async void Which_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_filling || Which.SelectedIndex < 0) return;
            _now = _adapters[Which.SelectedIndex];
            _report = null;
            foreach (var row in _rows) row.Time.Text = "";
            ShowReport();
            try { await ReadState(); }
            catch (Exception ex) { Log.Error("Network", ex); }
        }

        // ---- Choosing

        private async Task Use(Row row)
        {
            var a = _now;
            if (a == null) return;
            string[] v4 = row.Provider?.V4 ?? new string[0], v6 = row.Provider?.V6 ?? new string[0];
            string name = row.Provider?.Name ?? "";
            row.Use.IsEnabled = false;
            try
            {
                if (row.Id == "Own")
                {
                    var written = await AskOwn();
                    if (written == null) return;
                    v4 = written.Where(s => !s.Contains(":")).ToArray();
                    v6 = written.Where(s => s.Contains(":")).ToArray();
                }
                // A server that this network cannot reach would look like a dead internet
                if (v4.Length > 0 && !await Task.Run(() => Network.Real.Answers(v4))) { await Shell.Say(Look.Text("Net_Silent"), Look.Text("Net_SilentText")); return; }
                if (await Shell.SetDns(a.Id, await Task.Run(() => Network.Real.Plan(a, v4, v6)), name)) Refresh();
            }
            catch (Exception ex) { Log.Error("DNS", ex); await Shell.Say(Look.Text("Failed"), ex.Message); }
            finally { row.Use.IsEnabled = _now != null; }
        }

        /// <summary>One or two addresses of the user, or null.</summary>
        private async Task<string[]> AskOwn()
        {
            var old = ActiveId == "Own" ? _state.Split('|')[0].Split(',') : new string[0];
            var boxes = new[] { "Net_First", "Net_Second" }.Select((key, i) =>
            {
                var box = new TextBox { Text = old.Length > i ? old[i] : "", FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 4, 0, 10), MaxLength = 45 };
                AutomationProperties.SetName(box, Look.Text(key));
                AutomationProperties.SetAutomationId(box, key);
                return box;
            }).ToArray();
            var wrong = new TextBlock { Text = Look.Text("Net_Wrong"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            while (true)
            {
                var body = new StackPanel { Children = { new TextBlock { Text = Look.Text("Net_First") }, boxes[0], new TextBlock { Text = Look.Text("Net_Second") }, boxes[1], wrong } };
                bool yes = await Shell.Ask(Look.Text("Dns_Own"), body, Look.Text("Net_Use"), "AccentButtonStyle", Look.Text("Cancel"), boxes[0]);
                body.Children.Clear(); // they go into the next question
                if (!yes) return null;
                var written = boxes.Select(b => b.Text.Trim()).Where(t => t.Length > 0).Select(Network.Address).ToArray();
                if (written.Length > 0 && written.All(w => w != null) && written.Any(w => !w.Contains(":"))) return written.Distinct().ToArray();
                wrong.Visibility = Visibility.Visible;
            }
        }

        // ---- Speed

        private async void Speed_Click(object sender, RoutedEventArgs e)
        {
            if (_measuring || _now == null) return;
            _measuring = true;
            SpeedButton.IsEnabled = false;
            var a = _now;
            string own = ActiveId == "Own" ? _state.Split('|')[0].Split(',')[0] : "";
            foreach (var row in _rows) row.Time.Text = "";
            try
            {
                var found = new Dictionary<Row, int>();
                await Task.WhenAll(_rows.Select(async row =>
                {
                    string server = row.Provider != null ? row.Provider.V4[0] : row.Id == "Auto" ? _given : own;
                    if (server.Length == 0) return;
                    row.Time.Text = "…";
                    int ms = await Task.Run(() => Network.Real.Speed(server));
                    if (a != _now) return;
                    found[row] = ms;
                    row.Time.Text = ms < 0 ? Look.Text("Net_NoAnswer") : Time(ms);
                }));
                var good = found.Where(f => f.Value >= 0).ToList();
                if (a != _now || good.Count < 2) return;
                int best = good.Min(f => f.Value);
                foreach (var f in good.Where(f => f.Value == best)) f.Key.Time.Text = Look.Text("Net_Fastest") + " · " + Time(best);
            }
            catch (Exception ex) { Log.Error("DNS speed", ex); }
            finally { _measuring = false; SpeedButton.IsEnabled = _now != null; }
        }

        // ---- The check

        private async void Check_Click(object sender, RoutedEventArgs e)
        {
            if (_checking) return;
            _checking = true;
            _report = null;
            ShowReport();
            try
            {
                // The connection may have changed since the page was opened
                _adapters = await Task.Run(() => Network.Real.Adapters());
                var a = _adapters.Find(x => x.Id == _now?.Id) ?? _adapters.FirstOrDefault();
                _report = await Task.Run(() => Network.Real.Check(a));
            }
            catch (Exception ex) { Log.Error("Network check", ex); }
            _checking = false;
            ShowReport();
        }

        private void ShowReport()
        {
            var r = _report;
            CheckCard.Header = Look.Text(r != null ? "Verdict_" + r.Verdict : _checking ? "Net_Checking" : "Net_Check");
            CheckCard.Description = Look.Text(r != null ? "Verdict_" + r.Verdict + "_Text" : "Net_CheckText");
            CheckButton.IsEnabled = _read && !_checking;
            foreach (var step in _steps)
            {
                int ms = r == null ? 0 : step.Id == "Router" ? r.Router : step.Id == "Internet" ? r.Internet : step.Id == "Names" ? r.Names : r.Web;
                step.State.Text = r == null ? (_checking ? "…" : Look.Text("Net_NotChecked")) : ms < 0 ? Look.Text("Net_Stopped") : ms == 0 ? Look.Text("Net_Works") : Look.Text("Net_Works") + " · " + Time(ms);
            }
        }

        // ---- Tools

        private void ShowFlush() => FlushCard.Description = Look.Text(_flushed ? "Net_Flushed" : "Net_FlushText");

        private async void Flush_Click(object sender, RoutedEventArgs e)
        {
            FlushButton.IsEnabled = false;
            // Only old Windows wants an administrator for this
            try { _flushed = await Task.Run(() => Network.Real.Flush()) || Network.Real.NeedsAdmin && await Shell.RunAdmin(AdminTask.DnsFlush); }
            catch (Exception ex) { Log.Error("DNS flush", ex); }
            FlushButton.IsEnabled = true;
            ShowFlush();
        }

        private async void Reset_Click(object sender, RoutedEventArgs e)
        {
            if (!await Shell.Ask(Look.Text("Net_ResetAsk"), new TextBlock { Text = Look.Text("Net_ResetAskText"), TextWrapping = TextWrapping.Wrap }, Look.Text("Net_ResetButton"), "DangerButton", Look.Text("Cancel"))) return;
            if (await Shell.ResetNetwork()) await Shell.Say(Look.Text("Net_ResetDone"), Look.Text("Net_ResetDoneText"));
        }
    }
}
