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
        private sealed class Row { public DnsProvider Provider; public ServerCard Card; public int Time = -1; }

        // What each is best for: a word, and the colour of its kind
        private static readonly Dictionary<string, string[]> For = new Dictionary<string, string[]>
        {
            ["Cloudflare"] = new[] { "Play", "Private" }, ["Google"] = new[] { "Play", "Steady" }, ["Quad9"] = new[] { "Safe", "Private" }, ["OpenDNS"] = new[] { "Safe" },
            ["CloudflareSafe"] = new[] { "Safe" }, ["AdGuard"] = new[] { "Ads" }, ["CloudflareFamily"] = new[] { "Family", "Safe" }, ["AdGuardFamily"] = new[] { "Family", "Ads" },
        };
        private static Hue HueOf(string use) => use == "Play" ? Hue.Accent : use == "Safe" ? Hue.Green : use == "Ads" ? Hue.Amber : use == "Family" ? Hue.Violet : Hue.Quiet;

        private static readonly string[] Stops = { "Device", "Router", "Internet", "Names", "Web" };
        private readonly Route _way = new Route(SegoeFluentIcons.PC1, SegoeFluentIcons.Wifi, SegoeFluentIcons.Globe, SegoeFluentIcons.Dictionary, SegoeFluentIcons.Page);
        private readonly List<Row> _rows = new List<Row>();
        private List<Adapter> _adapters = new List<Adapter>();
        private Adapter _now;
        private string _state = "|", _given = "";
        private NetReport _report;
        private bool _checking, _measuring, _filling, _read, _flushed, _using;
        private int _nowTime = -1;

        public NetworkPage()
        {
            InitializeComponent();
            Way.Content = _way;
            foreach (var p in Network.Providers)
            {
                var row = new Row { Provider = p, Card = new ServerCard(p.Kind == DnsKind.Family ? SegoeFluentIcons.People : p.Kind == DnsKind.Ads ? SegoeFluentIcons.Blocked2 : p.Kind == DnsKind.Safe ? SegoeFluentIcons.Shield : SegoeFluentIcons.SpeedHigh) { GroupName = "Dns" } };
                AutomationProperties.SetAutomationId(row.Card, "Dns_" + p.Id);
                row.Card.Checked += (s, e) => Show();
                _rows.Add(row);
                List.Rows.Add(row.Card);
            }
            Write();
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (IsVisible) Refresh(); };
            // Not at once: when the app opens on this page, there is no window yet for the answer to come back to
            Dispatcher.BeginInvoke(new Action(Refresh));
        }

        FrameworkElement IPage.Sheet => Sheet;
        private MainWindow Shell => (MainWindow)Window.GetWindow(this);

        // ---- Words and states

        private static string Ltr(string text) => "\u200E" + text + "\u200E";
        private static string Time(int ms) => Ltr(ms + " ms");
        private string ActiveId => _state.Split('|')[0].Length == 0 ? "Auto" : Network.Provider(_state)?.Id ?? "Own";
        private Row Chosen => _rows.Find(r => r.Card.IsChecked == true);

        private void Write()
        {
            for (int i = 0; i < Stops.Length; i++) _way.Name(i, Look.Text("Net_" + Stops[i]));
            foreach (var row in _rows)
            {
                row.Card.Title = Ltr(row.Provider.Name);
                row.Card.Address(Ltr(row.Provider.V4[0]), Ltr(row.Provider.V4[1]));
                row.Card.Tags(For[row.Provider.Id].Select(use => (Look.Text("For_" + use), HueOf(use))).ToArray());
                row.Card.UsedWord = Look.Text("Net_Used");
                row.Card.Text = Look.Text("Dns_" + row.Provider.Id + "_Text");
                AutomationProperties.SetName(row.Card, row.Provider.Name);
            }
            Show();
            ShowReport();
            ShowFlush();
        }

        private void Show()
        {
            string active = ActiveId, own = _state.Split('|')[0];
            if (_now != null) Head.Text = Look.Text(_now.Wireless ? "Net_Wireless" : "Net_Cable") + " · " + Ltr(_now.Device);
            else Head.Text = _read ? Look.Text("Net_None") : "";
            var provider = Network.Provider(_state);
            NowName.Text = _now == null ? Look.Text("Net_Dns") : Look.Text("Net_InUse", active == "Auto" ? Look.Text("Dns_Auto") : active == "Own" ? Look.Text("Dns_Own") : Ltr(provider.Name)) + (_nowTime >= 0 ? " · " + Time(_nowTime) : "");
            string address = active != "Auto" ? own : _given;
            NowAddress.Text = _now == null ? "—" : address.Length > 0 ? Ltr(address.Replace(",", "  ·  ")) : Look.Text("Net_FromRouter");
            foreach (var row in _rows) row.Card.Used = _now != null && row.Provider.Id == active;
            var chosen = Chosen;
            Job.Present(chosen != null && (chosen.Provider.Id != active || _using));
            if (chosen != null)
            {
                Job.Status = Ltr(chosen.Provider.Name) + " · " + chosen.Card.Text;
                Job.Facts = Ltr(string.Join("  ·  ", chosen.Provider.V4));
            }
            UseButton.IsEnabled = _now != null && !_using;
            ShowReport();
            AutoButton.Visibility = _now != null && active != "Auto" ? Visibility.Visible : Visibility.Collapsed;
            AutoButton.IsEnabled = !_using;
            OwnButton.IsEnabled = _now != null && !_using;
            CheckButton.IsEnabled = _read && !_checking;
            SpeedButton.IsEnabled = _now != null && !_measuring;
        }

        /// <summary>The server that Windows asks at this moment, by its name if it has one.</summary>
        private string DnsNow => ActiveId == "Auto" ? (_given.Length > 0 ? Ltr(_given) : Look.Text("Dns_Auto")) : ActiveId == "Own" ? Ltr(_state.Split('|')[0].Split(',')[0]) : Ltr(Network.Provider(_state).Name);

        private void Leave() { foreach (var r in _rows) r.Card.IsChecked = false; Show(); }
        private void Leave_Click(object sender, RoutedEventArgs e) => Leave();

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
            catch (Exception ex) { Log.Error("Network", ex); Head.Text = Look.Text("Failed"); }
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
            foreach (var row in _rows) { row.Time = -1; row.Card.Speed("", -1); }
            _nowTime = -1;
            ShowReport();
            try { await ReadState(); }
            catch (Exception ex) { Log.Error("Network", ex); }
        }

        // ---- Choosing

        private async void Use_Click(object sender, RoutedEventArgs e) { if (Chosen is Row row) await Use(row.Provider.V4, row.Provider.V6, row.Provider.Name); }
        private async void Auto_Click(object sender, RoutedEventArgs e) => await Use(new string[0], new string[0], "");
        private async void Own_Click(object sender, RoutedEventArgs e)
        {
            var written = await AskOwn();
            if (written != null) await Use(written.Where(s => !s.Contains(":")).ToArray(), written.Where(s => s.Contains(":")).ToArray(), "");
        }

        private async Task Use(string[] v4, string[] v6, string name)
        {
            var a = _now;
            if (a == null || _using) return;
            _using = true;
            Show();
            try
            {
                // A server that this network cannot reach would look like a dead internet
                if (v4.Length > 0 && !await Task.Run(() => Network.Real.Answers(v4))) { await Shell.Say(Look.Text("Net_Silent"), Look.Text("Net_SilentText")); return; }
                if (!await Shell.SetDns(a.Id, await Task.Run(() => Network.Real.Plan(a, v4, v6)), name)) return;
                _nowTime = -1;
                foreach (var r in _rows) r.Card.IsChecked = false;
                Refresh();
            }
            catch (Exception ex) { Log.Error("DNS", ex); await Shell.Say(Look.Text("Failed"), ex.Message); }
            finally { _using = false; Show(); }
        }

        /// <summary>One or two addresses of the user, or null.</summary>
        private async Task<string[]> AskOwn()
        {
            var old = ActiveId == "Own" ? _state.Split('|')[0].Split(',') : new string[0];
            var boxes = new[] { "Net_First", "Net_Second" }.Select((key, i) => new AddressField(Look.Text(key), key) { Text = old.Length > i ? old[i] : "", Margin = new Thickness(0, 6, 0, 16) }).ToArray();
#if MEASURE
            if (Program.Option("--type") is string typed) boxes[0].Loaded += (s, e) => { boxes[0].First.Focus(); foreach (char c in typed) boxes[0].Put(c); };
#endif
            var wrong = new TextBlock { Text = Look.Text("Net_Wrong"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            wrong.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
            var how = new TextBlock { Text = Look.Text("Net_OwnHow"), Margin = new Thickness(0, 0, 0, 18) };
            how.SetResourceReference(StyleProperty, "Muted");
            TextBlock Name(string key) => new TextBlock { Text = Look.Text(key), FontWeight = FontWeights.SemiBold };
            while (true)
            {
                var body = new StackPanel { Children = { how, Name("Net_First"), boxes[0], Name("Net_Second"), boxes[1], wrong } };
                bool yes = await Shell.Ask(Look.Text("Dns_Own"), body, Look.Text("Net_Use"), "AccentButtonStyle", Look.Text("Cancel"), boxes[0].First);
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
            _nowTime = -1;
            var a = _now;
            string mine = ActiveId == "Auto" ? _given : _state.Split('|')[0].Split(',')[0];
            Flow.Run(this, () => { foreach (var row in _rows) { row.Time = 0; row.Card.Speed("…", -1); } Show(); });
            try
            {
                var own = mine.Length == 0 ? Task.FromResult(-1) : Task.Run(() => Network.Real.Speed(mine));
                await Task.WhenAll(_rows.Select(async row =>
                {
                    int ms = await Task.Run(() => Network.Real.Speed(row.Provider.V4[0]));
                    if (a != _now) return;
                    row.Time = ms < 0 ? int.MaxValue : ms;
                    row.Card.Speed(ms < 0 ? Look.Text("Net_NoAnswer") : Time(ms), ms);
                }));
                int now = await own;
                if (a != _now) return;
                _nowTime = now;
                // The quickest comes first: the order is the answer
                int best = _rows.Min(r => r.Time);
                if (best < int.MaxValue) foreach (var r in _rows.Where(r => r.Time == best)) r.Card.Speed(Look.Text("Net_Fastest") + " · " + Time(best), best);
                Flow.Run(this, () => { List.Rows.Clear(); foreach (var r in _rows.OrderBy(r => r.Time)) List.Rows.Add(r.Card); });
            }
            catch (Exception ex) { Log.Error("DNS speed", ex); }
            finally { _measuring = false; Show(); }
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
            CheckTitle.Text = Look.Text(r != null ? "Verdict_" + r.Verdict : _checking ? "Net_Checking" : "Net_Check");
            CheckText.Text = r != null ? Look.Text("Verdict_" + r.Verdict + "_Text") : _now == null ? Look.Text("Net_CheckText") : Look.Text("Net_CheckNow", Look.Text(_now.Wireless ? "Net_Wireless" : "Net_Cable"), DnsNow);
            CheckButton.IsEnabled = _read && !_checking;
            var times = r == null ? new int[5] : new[] { 0, r.Router, r.Internet, r.Names, r.Web };
            for (int i = 0; i < times.Length; i++)
            {
                int ms = times[i];
                string here = _now == null ? "" : i == 0 ? Look.Text(_now.Wireless ? "Net_Wireless" : "Net_Cable") : i == 1 ? Ltr(_now.Gateway) : i == 3 ? DnsNow : "";
                _way.Place(i, here);
                _way.Show(i, r == null ? Hue.Quiet : ms < 0 ? Hue.Red : Hue.Green, i == 0 ? here : r == null ? (_checking ? "…" : here) : ms < 0 ? Look.Text("Net_Stopped") : ms == 0 ? Look.Text("Net_Works") : Time(ms));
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
