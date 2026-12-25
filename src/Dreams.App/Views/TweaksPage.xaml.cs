using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Dreams.Controls;
using Switch = Dreams.Controls.Switch;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Views
{
    /// <summary>One section at a time under its tab. Each tweak says beside its name what we think of it. A switch only chooses: the changes wait in the bar below until they are reviewed.</summary>
    public partial class TweaksPage : UserControl, IPage
    {
        private sealed class Row
        {
            public Tweak Tweak; public RowCard Card; public Switch Switch; public string Words;
            /// <summary>How Windows is now; the switch shows what is wanted.</summary>
            public bool On;
            public bool Waits => Switch.IsOn != On;
        }

        private static readonly TweakSection[] Order = { TweakSection.Privacy, TweakSection.Speed, TweakSection.Files, TweakSection.Taskbar, TweakSection.Looks, TweakSection.Services, TweakSection.Network, TweakSection.System };
        private readonly List<Row> _rows = new List<Row>();
        private readonly Dictionary<TweakSection, (GroupHead Title, Columns Cards, Tab Tab)> _sections = new Dictionary<TweakSection, (GroupHead, Columns, Tab)>();
        private readonly StartupRows _startup = new StartupRows();
        private readonly GroupHead _startupTitle;
        private readonly Tab _startupTab;
        private readonly Drop _filter;
        private readonly StackPanel _choices = new StackPanel();
        private Advice? _advice;
        private bool _applying, _explorer;
        private Func<string> _said;

        public TweaksPage()
        {
            InitializeComponent();
            // The rows are made once; later only their words and states change
            foreach (var section in Tweaks.Real.Fitting.GroupBy(t => t.Section).OrderBy(g => Array.IndexOf(Order, g.Key)))
            {
                var icon = PictureOf(section.Key);
                var title = Title(icon);
                var cards = new Columns { Least = 360, Gap = 10, Most = 4 };
                foreach (var tweak in section.OrderBy(t => t.Advice))
                {
                    var row = new Row { Tweak = tweak, Switch = new Switch() };
                    row.Card = new RowCard { NoIcon = true, Action = row.Switch };
                    row.Switch.Turned = () => { Fresh(); Say(row); Count(); };
                    _rows.Add(row);
                    cards.Children.Add(row.Card);
                }
                _sections[section.Key] = (title, cards, Sections.Add(section.Key, icon));
                List.Children.Add(title);
                List.Children.Add(cards);
            }
            foreach (var set in Tweaks.Sets)
            {
                var mine = new Bundle { Rows = _rows.Where(r => set.Ids.Contains(r.Tweak.Id)).ToList(), Card = new SetCard("Tweaks" + set.Key, set.Key) };
                if (mine.Rows.Count == 0) continue; // nothing of it is for this Windows
                mine.Card.Click += (s, e) => Take(mine);
                _sets.Add(mine);
                SetCards.Children.Add(mine.Card);
            }
            SetsButton.Cards = SetCards;
            SetsButton.Click += (s, e) => Scroll.ScrollToTop();
            _startupTitle = Title(SegoeFluentIcons.SpeedHigh);
            _startupTab = Sections.Add("Startup", SegoeFluentIcons.SpeedHigh);
            List.Children.Add(_startupTitle);
            List.Children.Add(_startup);
            _startup.Counted += Count;
            Sections.Changed += () => { _advice = null; Search.Text = ""; Filter(); /* a section asked for shows whole */ Scroll.ScrollToTop(); Look.Enter(List); };
            _filter = new Drop(FilterButton, _choices, 250);
            _filter.Opening += Choices;
            Write();
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (IsVisible) Refresh(); };
            // Not at once: when the app opens on this page, there is no window yet for the answer to come back to
            Dispatcher.BeginInvoke(new Action(Refresh));
        }

        FrameworkElement IPage.Sheet => Sheet;
        private static GroupHead Title(FontIconData icon) => new GroupHead(icon) { Margin = new Thickness(0, 22, 0, 12) };
        private MainWindow Shell => (MainWindow)Window.GetWindow(this);

        private static FontIconData PictureOf(TweakSection s)
        {
            switch (s)
            {
                case TweakSection.Files: return SegoeFluentIcons.FolderOpen;
                case TweakSection.Taskbar: return SegoeFluentIcons.TVMonitor;
                case TweakSection.Looks: return SegoeFluentIcons.Personalize;
                case TweakSection.Speed: return SegoeFluentIcons.Game;
                case TweakSection.Privacy: return SegoeFluentIcons.Shield;
                case TweakSection.Services: return SegoeFluentIcons.Processing;
                case TweakSection.Network: return SegoeFluentIcons.Globe;
                default: return SegoeFluentIcons.Settings;
            }
        }

        // ---- Ready sets: tweaks that go together for one use of the computer

        private sealed class Bundle { public List<Row> Rows; public SetCard Card; public bool Taken; }
        private readonly List<Bundle> _sets = new List<Bundle>();

        /// <summary>Chooses all of a set, or leaves it again. It only chooses: what is on in Windows already stays on, and the rest waits for the review.</summary>
        private void Take(Bundle set)
        {
            if (_applying) return;
            Fresh();
            bool take = !set.Rows.All(r => r.Switch.IsOn);
            var turn = set.Rows.Where(r => take ? !r.Switch.IsOn : r.Waits).ToList();
            if (!take)
            {
                // What another chosen set wants too stays, unless nothing would be left to take back
                var own = turn.Where(r => !_sets.Any(o => o != set && o.Taken && o.Rows.Contains(r))).ToList();
                if (own.Count > 0) turn = own;
            }
            set.Taken = take;
            foreach (var r in turn) { r.Switch.Show(take); Say(r); }
            Count();
        }

        internal static Hue HueOf(Advice a) => a == Advice.Recommended ? Hue.Green : a == Advice.Optional ? Hue.Quiet : a == Advice.Careful ? Hue.Amber : Hue.Red;

        private void Write()
        {
            foreach (var s in _sections) s.Value.Tab.Content = s.Value.Title.Title = Look.Text("Section_" + s.Key);
            foreach (var r in _rows)
            {
                var notes = new List<string> { Look.Text("Tweak_" + r.Tweak.Id + "_Text") };
                if (r.Tweak.Needs != TweakNeeds.Nothing) notes.Add(Look.Text("Needs_" + r.Tweak.Needs));
                r.Card.Header = Look.Text("Tweak_" + r.Tweak.Id);
                r.Card.Description = string.Join(" · ", notes);
                string advice = Look.Text("Advice_" + r.Tweak.Advice);
                Say(r);
                r.Words = r.Card.Header + " " + r.Card.Description + " " + _sections[r.Tweak.Section].Title.Title + " " + advice + " " + r.Tweak.Id;
                System.Windows.Automation.AutomationProperties.SetName(r.Switch, r.Card.Header);
            }
            foreach (var s in _sets) s.Card.Write(Look.Text("Set_Inside") + "\n" + string.Join("\n", s.Rows.Select(r => r.Card.Header)));
            _startupTab.Content = _startupTitle.Title = Look.Text("Menu_Startup");
            // The others are for another Windows: they would do nothing here, so they are not shown
            int others = Tweaks.All.Length - _rows.Count;
            Head.Text = Look.Text("Tweaks_Text") + (others > 0 ? " " + Look.Text("Tweaks_Others", others) : "");
            Count();
            Filter();
        }

        private static void Say(Row r)
        {
            var advice = (Look.Text("Advice_" + r.Tweak.Advice), HueOf(r.Tweak.Advice));
            // In place of our advice, not after it: another word could need a line of its own, and the cards below would jump
            r.Card.Tags(r.Waits ? (Look.Text(r.Switch.IsOn ? "Step_WillOn" : "Step_WillOff"), Hue.Accent) : advice);
            r.Card.Marked = r.Switch.IsOn;
        }

        private async void Refresh()
        {
            if (_applying) return;
            _startup.Refresh();
            try
            {
                var on = await Task.Run(() => _rows.Select(r => Tweaks.Real.IsOn(r.Tweak)).ToList());
                if (_applying) return;
                for (int i = 0; i < _rows.Count; i++)
                {
                    var r = _rows[i];
                    bool waited = r.Waits;
                    if (!waited && r.On == on[i]) continue;
                    r.On = on[i];
                    if (!waited) r.Switch.Show(r.On); // what was chosen and not applied yet stays chosen
                    Say(r);
                }
                Count();
            }
            catch (Exception ex) { Log.Error("Tweaks", ex); }
        }

        private void Count()
        {
            int on = _rows.Count(r => r.On), left = _rows.Count(r => r.Tweak.Advice == Advice.Recommended && !r.On);
            OnText.Text = Look.Text("Tweaks_OnCount", on, _rows.Count);
            LeftText.Text = left == 0 ? Look.Text("Tweaks_BestDone") : Look.Text("Tweaks_BestLeft", left);
            double part = 100.0 * on / Math.Max(1, _rows.Count);
            OnRing.Show(part, "MainBrush");
            OnPercent.Text = "\u200E" + part.ToString("0", CultureInfo.InvariantCulture) + "%\u200E";
            BestButton.IsEnabled = !_applying && _rows.Any(r => r.Tweak.Advice == Advice.Recommended && !r.Switch.IsOn);
            foreach (var s in _sets)
            {
                int more = s.Rows.Count(r => !r.On);
                s.Card.Chosen = more > 0 && s.Rows.All(r => r.Switch.IsOn);
                if (more == 0) s.Card.Say(Look.Text("Set_On")); else s.Card.Say(more.ToString(CultureInfo.InvariantCulture));
                s.Card.IsEnabled = more > 0 && !_applying;
            }
            foreach (var s in _sections) s.Value.Title.Badge = Look.Text("Tweaks_Share", _rows.Count(r => r.Tweak.Section == s.Key && r.On), _rows.Count(r => r.Tweak.Section == s.Key));
            _startupTitle.Badge = _startup.All == 0 ? "" : Look.Text("Tweaks_Share", _startup.On, _startup.All);

            int waiting = Waiting().Count;
            Job.Present(waiting > 0 || _applying || _said != null);
            Job.Status = _said != null ? _said() : Look.Text("Step_Waiting", Look.Count("Unit_Changes", waiting));
            Job.Facts = _applying ? "" : waiting > 0 && _said == null ? Look.Text("Step_NotYet") : _explorer ? Look.Text("Tweaks_ExplorerText") : "";
            BackButton.Content = Look.Text(waiting > 0 ? "Settings_UndoAll" : "Close");
            BackButton.Visibility = _applying ? Visibility.Collapsed : Visibility.Visible;
            ExplorerButton.Visibility = _explorer && !_applying && waiting == 0 ? Visibility.Visible : Visibility.Collapsed;
            ReviewButton.Content = Look.Text("Step_Review");
            ReviewButton.Visibility = waiting > 0 && !_applying ? Visibility.Visible : Visibility.Collapsed;
            List.IsHitTestVisible = !_applying;
        }

        /// <summary>A new choice: what the bar said about the last work is over.</summary>
        private void Fresh() { if (_said == null) return; _said = null; Job.Percent = 0; }

        // ---- What is chosen and not done yet

        private List<Step> Waiting() => _rows.Where(r => r.Waits).Select(r => new Step
        {
            Name = r.Card.Header, Place = Look.Text("Section_" + r.Tweak.Section), Icon = PictureOf(r.Tweak.Section), On = r.Switch.IsOn, Machine = r.Tweak.Machine,
            Risk = r.Switch.IsOn && r.Tweak.Advice == Advice.Risky ? Look.Text("Tweak_" + r.Tweak.Id + "_Risk") : null,
            Back = () => { r.Switch.Show(r.On); Say(r); Count(); },
            Do = async () =>
            {
                bool on = r.Switch.IsOn;
                if (!await Shell.SetTweak(r.Tweak, on)) return false;
                r.On = on;
                if (r.Tweak.Needs == TweakNeeds.Explorer) _explorer = true;
                Say(r);
                return true;
            }
        }).Concat(_startup.Waiting()).ToList();

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            if (_applying) return;
            _said = null;
            foreach (var step in Waiting()) step.Back();
            Count();
        }

        /// <summary>All that waits, in one list. Only "Apply" in it changes anything; each change is kept in the history by itself, so each can go back by itself.</summary>
        private async void Review_Click(object sender, RoutedEventArgs e)
        {
            if (_applying) return;
            if (!await Shell.Review(Look.Text("Step_Title"), Look.Text("Step_Note"), new StepList(Waiting()), Look.Text("Settings_Apply"), "AccentButtonStyle")) return;
            // What needs no rights first, so a "no" to Windows does not hold it back
            var steps = Waiting().OrderBy(s => s.Machine).ToList();
            if (_applying || steps.Count == 0) return;
            _applying = true;
            int good = 0;
            Job.Percent = 0;
            Job.Start();
            try
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    string name = steps[i].Name, number = (i + 1).ToString(CultureInfo.InvariantCulture);
                    _said = () => Look.Text("Step_Now", name, number, steps.Count);
                    Count();
                    if (!await steps[i].Do()) break; // it has said why; the rest go on waiting
                    good++;
                    Job.Percent = 100.0 * good / steps.Count;
                }
            }
            catch (Exception ex) { Log.Error("Tweaks", ex); }
            finally
            {
                _applying = false;
                Job.Finish(good, steps.Count);
                _said = () => Look.Text("Step_Done", good, steps.Count);
                Count();
            }
        }

        /// <summary>Chooses all that is recommended and not on yet; they wait for the review like any other.</summary>
        private void Best_Click(object sender, RoutedEventArgs e)
        {
            if (_applying) return;
            Fresh();
            foreach (var row in _rows.Where(r => r.Tweak.Advice == Advice.Recommended && !r.Switch.IsOn)) { row.Switch.Show(true); Say(row); }
            Count();
        }

        /// <summary>Opens a section from another page.</summary>
        internal void Show(object section) { _advice = null; Search.Text = ""; Filter(); Sections.Choose(section); }

        private void Search_Changed(object sender, TextChangedEventArgs e) => Filter();
        private void Filter_Click(object sender, RoutedEventArgs e) => _filter.Toggle();

        /// <summary>What we think of a tweak, as a way to see only some of them. It looks through every section.</summary>
        private void Choices()
        {
            _choices.Children.Clear();
            Add(null, Look.Text("Advice_All"), _rows.Count);
            foreach (Advice a in Enum.GetValues(typeof(Advice))) Add(a, Look.Text("Advice_" + a), _rows.Count(r => r.Tweak.Advice == a));

            void Add(Advice? advice, string name, int count)
            {
                var number = new TextBlock { Text = count.ToString(CultureInfo.InvariantCulture), Style = (Style)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(number, Dock.Right);
                // The dot has the colour of the word on the cards
                var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(2, 1, 14, 0), VerticalAlignment = VerticalAlignment.Center };
                dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, advice == null ? "BrandBrush" : "Hue_" + HueOf(advice.Value));
                var choice = new RadioButton { Style = (Style)FindResource("DropChoice"), Margin = new Thickness(0, 1, 0, 1), Content = new DockPanel { Children = { dot, number, new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } } }, IsChecked = _advice == advice };
                System.Windows.Automation.AutomationProperties.SetName(choice, name);
                choice.Checked += (s, e) => { _advice = advice; _filter.Close(); Filter(); Scroll.ScrollToTop(); Look.Enter(List); };
                _choices.Children.Add(choice);
            }
        }

        /// <summary>A search looks through every section; without one, only the section of the tab shows.</summary>
        private void Filter()
        {
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            var words = Search.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var advice = _advice;
            FilterDot.Visibility = advice != null ? Visibility.Visible : Visibility.Collapsed;
            bool everywhere = words.Length > 0 || advice != null;
            Summary.Visibility = everywhere ? Visibility.Collapsed : Visibility.Visible; // the results come first
            foreach (var r in _rows)
                r.Card.Visibility = (everywhere || r.Tweak.Section.Equals(Sections.Chosen)) && (advice == null || r.Tweak.Advice == advice) && words.All(w => compare.IndexOf(r.Words, w, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0) ? Visibility.Visible : Visibility.Collapsed;
            foreach (var s in _sections)
            {
                bool any = _rows.Any(r => r.Tweak.Section == s.Key && r.Card.Visibility == Visibility.Visible);
                s.Value.Cards.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                s.Value.Title.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            }
            bool startup = _startup.Filter(Search.Text) && advice == null && (everywhere || Equals(Sections.Chosen, "Startup"));
            _startup.Visibility = _startupTitle.Visibility = startup ? Visibility.Visible : Visibility.Collapsed;
            Nothing.Visibility = !startup && _rows.All(r => r.Card.Visibility != Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Explorer_Click(object sender, RoutedEventArgs e)
        {
            _explorer = false;
            _said = null;
            Count();
            try { await Task.Run(() => Desktop.RestartExplorer()); }
            catch (Exception ex) { Log.Error("Explorer", ex); }
        }
    }
}
