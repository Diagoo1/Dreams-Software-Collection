using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Dreams.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Views
{
    public partial class TweaksPage : UserControl, IPage
    {
        private sealed class Row { public Tweak Tweak; public RowCard Card; public Switch Switch; public string Words; }

        private readonly List<Row> _rows = new List<Row>();
        private readonly Dictionary<TweakSection, TextBlock> _titles = new Dictionary<TweakSection, TextBlock>();

        public TweaksPage()
        {
            InitializeComponent();
            // The rows are made once; later only their words and states change
            foreach (var section in Tweaks.Real.Fitting.GroupBy(t => t.Section))
            {
                var title = new TextBlock { Style = (Style)FindResource("Section") };
                _titles[section.Key] = title;
                List.Children.Add(title);
                foreach (var tweak in section)
                {
                    var row = new Row { Tweak = tweak, Switch = new Switch() };
                    row.Card = new RowCard { Icon = IconOf(section.Key), Action = row.Switch, Margin = new Thickness(0, 0, 0, 8) };
                    row.Switch.Asked = on => Change(row, on);
                    _rows.Add(row);
                    List.Children.Add(row.Card);
                }
            }
            Write();
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (IsVisible) Refresh(); };
            // Not at once: when the app opens on this page, there is no window yet for the answer to come back to
            Dispatcher.BeginInvoke(new Action(Refresh));
        }

        FrameworkElement IPage.Sheet => Sheet;

        private static FontIconData IconOf(TweakSection s) =>
            s == TweakSection.Files ? SegoeFluentIcons.Folder : s == TweakSection.Taskbar ? SegoeFluentIcons.TVMonitor : s == TweakSection.Looks ? SegoeFluentIcons.Personalize :
            s == TweakSection.Speed ? SegoeFluentIcons.LightningBolt : s == TweakSection.Privacy ? SegoeFluentIcons.Shield : SegoeFluentIcons.Settings;

        private void Write()
        {
            foreach (var t in _titles) t.Value.Text = Look.Text("Section_" + t.Key);
            foreach (var r in _rows)
            {
                var notes = new List<string> { Look.Text("Tweak_" + r.Tweak.Id + "_Text") };
                if (r.Tweak.Needs != TweakNeeds.Nothing) notes.Add(Look.Text("Needs_" + r.Tweak.Needs));
                if (r.Tweak.Machine) notes.Add(Look.Text("Startup_Everyone"));
                r.Card.Header = Look.Text("Tweak_" + r.Tweak.Id);
                r.Card.Description = string.Join(" · ", notes);
                r.Words = r.Card.Header + " " + r.Card.Description + " " + _titles[r.Tweak.Section].Text + " " + r.Tweak.Id;
                System.Windows.Automation.AutomationProperties.SetName(r.Switch, r.Card.Header);
            }
            Count();
            Filter();
        }

        private async void Refresh()
        {
            try
            {
                var on = await Task.Run(() => _rows.Select(r => Tweaks.Real.IsOn(r.Tweak)).ToList());
                for (int i = 0; i < _rows.Count; i++) _rows[i].Switch.Show(on[i]);
                Count();
            }
            catch (Exception ex) { Log.Error("Tweaks", ex); }
        }

        private void Count() => Summary.Text = Look.Text("Tweaks_Count", _rows.Count(r => r.Switch.IsOn), _rows.Count);

        private async Task<bool> Change(Row row, bool on)
        {
            if (!await ((MainWindow)Window.GetWindow(this)).SetTweak(row.Tweak, on)) return false;
            if (row.Tweak.Needs == TweakNeeds.Explorer) ExplorerCard.Visibility = Visibility.Visible;
            _ = Dispatcher.BeginInvoke(new Action(Count));
            return true;
        }

        private void Search_Changed(object sender, TextChangedEventArgs e) => Filter();

        private void Filter()
        {
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            var words = Search.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var r in _rows) r.Card.Visibility = words.All(w => compare.IndexOf(r.Words, w, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0) ? Visibility.Visible : Visibility.Collapsed;
            foreach (var t in _titles) t.Value.Visibility = _rows.Any(r => r.Tweak.Section == t.Key && r.Card.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
            Nothing.Visibility = _rows.All(r => r.Card.Visibility != Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Explorer_Click(object sender, RoutedEventArgs e)
        {
            ExplorerCard.Visibility = Visibility.Collapsed;
            try { await Task.Run(() => Desktop.RestartExplorer()); }
            catch (Exception ex) { Log.Error("Explorer", ex); }
        }
    }
}
