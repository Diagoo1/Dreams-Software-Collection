using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Dreams.Controls;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Views
{
    /// <summary>How the app looks and works. What is chosen waits in a draft; "Apply" carries all of it out together, and until then each can be taken back.</summary>
    public partial class SettingsPage : UserControl, IPage
    {
        /// <summary>One setting as the list of changes names it. A colour takes two places in the draft.</summary>
        private sealed class Item { public string Name; public FontIconData Icon; public string[] Keys; public Func<Dictionary<string, string>, FrameworkElement> Show; }

        private static readonly string[] Keys = { "Theme", "Accent", "Accent2", "Ground", "Ground2", "Font", "Language", "Motion", "Welcome", "OnTop" };
        private readonly Dictionary<string, string> _draft = new Dictionary<string, string>(), _before = new Dictionary<string, string>();
        private readonly Dictionary<Tab, string> _words = new Dictionary<Tab, string>();
        private readonly List<Item> _items;
        private readonly Drop _changes;
        private readonly StackPanel _list = new StackPanel();
        private readonly Button _undoAll = new Button { Margin = new Thickness(0, 12, 0, 0) };
        private bool _showing, _applying;
        private int _applied;

        public SettingsPage()
        {
            InitializeComponent();
            _items = new List<Item>
            {
                new Item { Name = "Settings_Theme", Icon = SegoeFluentIcons.QuietHours, Keys = new[] { "Theme" }, Show = d => Word(Look.Text(d["Theme"] == "light" ? "Theme_Light" : d["Theme"] == "dark" ? "Theme_Dark" : "Theme_Auto")) },
                new Item { Name = "Settings_Accent", Icon = SegoeFluentIcons.Color, Keys = new[] { "Accent", "Accent2" }, Show = d => Sample(Accent(d).First, Accent(d).Second, Plain) },
                new Item { Name = "Settings_Ground", Icon = SegoeFluentIcons.Personalize, Keys = new[] { "Ground", "Ground2" }, Show = d => Sample(d["Ground"], d["Ground2"], Behind) },
                new Item { Name = "Settings_Font", Icon = SegoeFluentIcons.Font, Keys = new[] { "Font" }, Show = d => Word(d["Font"].Length == 0 ? "Sidra Pro" : d["Font"]) },
                new Item { Name = "Settings_Language", Icon = SegoeFluentIcons.LocaleLanguage, Keys = new[] { "Language" }, Show = d => Word(d["Language"] == "ar" ? "العربية" : "English") },
                new Item { Name = "Settings_Motion", Icon = SegoeFluentIcons.LightningBolt, Keys = new[] { "Motion" }, Show = d => Word(Look.Text(d["Motion"] == "1" ? "Word_On" : "Word_Off")) },
                new Item { Name = "Settings_Welcome", Icon = SegoeFluentIcons.FavoriteStar, Keys = new[] { "Welcome" }, Show = d => Word(Look.Text(d["Welcome"] == "1" ? "Word_On" : "Word_Off")) },
                new Item { Name = "Window_Pin", Icon = SegoeFluentIcons.Pin, Keys = new[] { "OnTop" }, Show = d => Word(Look.Text(d["OnTop"] == "1" ? "Word_On" : "Word_Off")) },
            };
            foreach (var (key, icon) in new[] { ("General", SegoeFluentIcons.Settings), ("App", SegoeFluentIcons.PC1) }) _words[Parts.Add(key, icon)] = "Settings_" + key;
            Parts.Changed += () => { Filter(); Scroll.ScrollToTop(); Look.Enter(All); };
            AccentButton.Colours("Swatch_Color", Paint.Colors);
            AccentButton.Gradients("Swatch_Gradient", Paint.Gradients);
            AccentButton.Own();
            AccentButton.Chosen += (a, b) => { if (b.Length == 0 && a == Paint.First) b = a; Set(("Accent", a), ("Accent2", b)); };
            GroundButton.Colours("Swatch_Color", Paint.Grounds);
            GroundButton.Gradients("Swatch_Gradient", Paint.Gradients);
            GroundButton.Usual();
            GroundButton.Own();
            GroundButton.Chosen += (a, b) => Set(("Ground", a), ("Ground2", b));

            FontBox.Items.Add(new ComboBoxItem { Tag = "", Content = "Sidra Pro" });
            foreach (string name in Look.InstalledFonts()) FontBox.Items.Add(new ComboBoxItem { Tag = name, Content = name, FontFamily = new FontFamily(name) });
            ThemeBox.SelectionChanged += (s, e) => Chose("Theme", ThemeBox);
            LanguageBox.SelectionChanged += (s, e) => Chose("Language", LanguageBox);
            FontBox.SelectionChanged += (s, e) => Chose("Font", FontBox);
            MotionSwitch.Asked = on => { Set(("Motion", on ? "1" : "0")); return Task.FromResult(true); };
            WelcomeSwitch.Asked = on => { Set(("Welcome", on ? "1" : "0")); return Task.FromResult(true); };
            PinSwitch.Asked = on => { Set(("OnTop", on ? "1" : "0")); return Task.FromResult(true); };

            AutomationProperties.SetAutomationId(_undoAll, "UndoAll");
            _undoAll.Click += (s, e) => { _changes.Close(); foreach (string k in Keys) _draft[k] = _before[k]; Show(); };
            _changes = new Drop(ChangesButton, new StackPanel { Children = { new ScrollViewer { MaxHeight = 340, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new Border { Child = _list, Padding = new Thickness(0, 0, 14, 0) }, Margin = new Thickness(0, 0, -14, 0) }, _undoAll } }, 330);
            _changes.Opening += Fill;

            new Suggest(Search, Find, Reveal);
            foreach (string k in Keys) _draft[k] = _before[k] = Live(k);
            Write();
            Show();
            Look.LanguageChanged += () => { Write(); TakeOver(); };
            Look.ColorsChanged += TakeOver;
            IsVisibleChanged += (s, e) => { if (IsVisible) TakeOver(); };
        }

        FrameworkElement IPage.Sheet => Sheet;

        // ---- The draft

        private static string Live(string key)
        {
            switch (key)
            {
                case "Language": return Look.Language;
                case "Motion": return Settings.Motion ? "1" : "0";
                case "Welcome": return Settings.Welcome ? "1" : "0";
                case "OnTop": return Settings.OnTop ? "1" : "0";
                default: return Settings.Get(key);
            }
        }

        private void Set(params (string Key, string Value)[] values)
        {
            if (_showing) return;
            foreach (var (key, value) in values) _draft[key] = value;
            Show();
        }

        private void Chose(string key, ComboBox box) { if (!_showing && box.SelectedItem is ComboBoxItem item) Set((key, (string)item.Tag)); }

        private bool Changed(Item i) => i.Keys.Any(k => _draft[k] != _before[k]);

        /// <summary>The buttons in the header change some of these at once. What waits here stays, the rest follows.</summary>
        private void TakeOver()
        {
            if (_applying) return;
            foreach (string k in Keys)
            {
                string live = Live(k);
                if (_draft[k] == _before[k]) _draft[k] = live;
                _before[k] = live;
            }
            Show();
        }

        private async void Apply_Click(object sender, RoutedEventArgs e)
        {
            _changes.Close();
            var changed = new HashSet<string>(Keys.Where(k => _draft[k] != _before[k]));
            _applying = true;
            foreach (string k in Keys) _before[k] = _draft[k];
            if (changed.Contains("Motion")) Settings.Motion = _draft["Motion"] == "1";
            if (changed.Contains("Welcome")) Settings.Welcome = _draft["Welcome"] == "1";
            if (changed.Contains("OnTop")) ((MainWindow)Window.GetWindow(this)).KeepOnTop(_draft["OnTop"] == "1");
            (Settings.Accent, Settings.Accent2, Settings.Ground, Settings.Ground2) = (_draft["Accent"], _draft["Accent2"], _draft["Ground"], _draft["Ground2"]);
            if (changed.Contains("Theme")) Look.SetTheme(Settings.Theme = _draft["Theme"]);
            if (changed.Overlaps(new[] { "Accent", "Accent2", "Ground", "Ground2" })) Look.SetColors();
            if (changed.Contains("Font")) Look.SetFont(Settings.Font = _draft["Font"]);
            if (changed.Contains("Language")) Look.SetLanguage(Settings.Language = _draft["Language"]);
            _applying = false;
            Show();
            int mine = ++_applied;
            ApplyText.Text = Look.Text("Settings_Applied");
            ApplyIcon.Visibility = Visibility.Visible;
            (ApplyButton.IsEnabled, ApplyButton.IsHitTestVisible) = (true, false); // it says so in full colour for a moment
            await Task.Delay(1800);
            if (mine == _applied) Count();
        }

        private void Reset_Click(object sender, RoutedEventArgs e) => Set(("Theme", ""), ("Accent", ""), ("Accent2", ""), ("Ground", ""), ("Ground2", ""), ("Font", ""), ("Motion", "1"));
        private void Changes_Click(object sender, RoutedEventArgs e) => _changes.Toggle();
        private void Data_Click(object sender, RoutedEventArgs e) => Look.Open(Core.Log.Folder);

        // ---- What shows

        private static Color Plain(string c) => Paint.Parse(c, Colors.White);
        private static Color Behind(string c) => c.Length > 0 ? Plain(c) : Paint.Ground("", Look.IsDark);
        private static (string First, string Second) Accent(Dictionary<string, string> d) => d["Accent"].Length > 0 ? (d["Accent"], d["Accent2"]) : (Paint.First, Paint.Second);
        private static TextBlock Word(string text) => new TextBlock { Text = text, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 100, VerticalAlignment = VerticalAlignment.Center };
        private static Border Sample(string first, string second, Func<string, Color> paint) => new Border { Width = 34, Height = 14, CornerRadius = new CornerRadius(7), VerticalAlignment = VerticalAlignment.Center, Background = new LinearGradientBrush(paint(first), paint(second.Length > 0 ? second : first), new Point(0, 0), new Point(1, 1)) };

        private void Write()
        {
            foreach (var w in _words) w.Key.Content = Look.Text(w.Value);
            Head.Text = Look.Text("Settings_Text");
            _undoAll.Content = Look.Text("Settings_UndoAll");
            AccentButton.Write();
            GroundButton.Write();
        }

        /// <summary>Every control shows what the draft says.</summary>
        private void Show()
        {
            _showing = true;
            Choose(ThemeBox, _draft["Theme"]);
            AccentButton.Show(Accent(_draft).First, Accent(_draft).Second, Plain);
            GroundButton.Show(_draft["Ground"], _draft["Ground2"], Behind);
            Choose(LanguageBox, _draft["Language"]);
            Choose(FontBox, _draft["Font"]);
            MotionSwitch.Show(_draft["Motion"] == "1");
            WelcomeSwitch.Show(_draft["Welcome"] == "1");
            PinSwitch.Show(_draft["OnTop"] == "1");
            _showing = false;
            Count();
        }

        private void Count()
        {
            int n = _items.Count(Changed);
            (ApplyButton.IsEnabled, ApplyButton.IsHitTestVisible) = (n > 0, true);
            ApplyText.Text = Look.Text("Settings_Apply");
            ApplyIcon.Visibility = Visibility.Collapsed;
            CountBubble.Visibility = ChangesButton.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
            CountText.Text = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string spoken = Look.Text("Settings_Changes", n);
            AutomationProperties.SetName(ApplyButton, Look.Text("Settings_Apply") + (n > 0 ? ", " + spoken : ""));
            AutomationProperties.SetName(ChangesButton, spoken);
            ChangesButton.ToolTip = spoken;
        }

        /// <summary>The changes that wait: what each was, what it becomes, and a way back.</summary>
        private void Fill()
        {
            _list.Children.Clear();
            foreach (var item in _items.Where(Changed))
            {
                var was = item.Show(_before);
                was.Opacity = 0.6;
                var arrow = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1,1 L4.5,4.5 1,8"), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(9, 1, 9, 0), VerticalAlignment = VerticalAlignment.Center };
                arrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "MutedBrush");
                var icon = new FontIcon { Icon = item.Icon, FontSize = 17, Width = 22, Margin = new Thickness(0, 0, 12, 0) };
                icon.SetResourceReference(IconElement.ForegroundProperty, "IconBrush");
                var back = new Button { Content = new FontIcon { Icon = SegoeFluentIcons.Undo, FontSize = 14 }, ToolTip = Look.Text("Settings_Undo"), VerticalAlignment = VerticalAlignment.Center };
                back.SetResourceReference(StyleProperty, "IconButton");
                AutomationProperties.SetName(back, Look.Text("Settings_Undo") + ": " + Look.Text(item.Name));
                back.Click += (s, e) => { foreach (string k in item.Keys) _draft[k] = _before[k]; Show(); if (_items.Any(Changed)) Fill(); else _changes.Close(); };
                DockPanel.SetDock(icon, Dock.Left);
                DockPanel.SetDock(back, Dock.Right);
                _list.Children.Add(new DockPanel { Margin = new Thickness(0, 6, 0, 6), Children = { icon, back, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = Look.Text(item.Name), FontWeight = FontWeights.SemiBold }, new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0), Children = { was, arrow, item.Show(_draft) } } } } } });
            }
        }

        private static void Choose(ComboBox box, string tag) => box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == tag) ?? box.Items[box.Items.Count - 1];

        private void Filter() { foreach (StackPanel group in All.Children) group.Visibility = Equals(group.Tag, Parts.Chosen) ? Visibility.Visible : Visibility.Collapsed; }

        // ---- Search

        /// <summary>Every setting at first, fewer while typing; those that start with the words come first.</summary>
        private IEnumerable<Suggest.Found> Find(string[] words) =>
            from StackPanel part in All.Children
            from card in part.Children.OfType<RowCard>()
            where card.Header != null && PairList.Fits(card.Header + " " + card.Description, string.Join(" ", words))
            orderby words.Length > 0 && card.Header.StartsWith(words[0], StringComparison.CurrentCultureIgnoreCase) descending, words.Length > 0 && PairList.Fits(card.Header, words[0]) descending
            select new Suggest.Found { Name = card.Header, Place = Look.Text("Settings_" + part.Tag), Icon = card.Icon, Key = card };

        private void Reveal(object key)
        {
            var card = (RowCard)key;
            Parts.Choose(((StackPanel)card.Parent).Tag);
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(async () =>
            {
                Scroll.UpdateLayout();
                Scroll.ScrollToVerticalOffset(card.TranslatePoint(new Point(), All).Y - Scroll.ViewportHeight * 0.3);
                for (int i = 0; i < 3; i++) { card.Marked = true; await Task.Delay(350); card.Marked = false; await Task.Delay(180); } // it glows for a moment
            }));
        }
    }
}
