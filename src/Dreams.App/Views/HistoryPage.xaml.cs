using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Dreams.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Views
{
    public partial class HistoryPage : UserControl, IPage
    {
        public HistoryPage()
        {
            InitializeComponent();
            Kinds.Changed += () => { if (_filling) return; Fill(); Look.Enter(Days); };
            Look.LanguageChanged += () => { if (IsVisible) Draw(); };
            IsVisibleChanged += (s, e) => { if (IsVisible) Draw(); };
        }

        FrameworkElement IPage.Sheet => Sheet;

        private static string Cleaned(Change c) =>
            Look.Text("History_Clean", Look.Size(long.TryParse(c.After, out long bytes) ? bytes : 0), c.Name.Length > 0 ? "\u200E" + c.Name + "\u200E" : Look.Text("Clean_" + c.Target));

        private static string Dns(Change c)
        {
            string v4 = c.After.Split('|')[0];
            return v4.Length == 0 ? Look.Text("History_DnsAuto") : Look.Text("History_Dns", "\u200E" + (c.Name.Length > 0 ? c.Name : v4.Replace(",", ", ")) + "\u200E");
        }

        // ---- One kind at a time, or all of them

        private static string KindOf(Change c)
        {
            switch (c.Kind)
            {
                case ChangeKind.Clean: case ChangeKind.Care: return "Clean";
                case ChangeKind.Installed: case ChangeKind.Removed: return "Store";
                case ChangeKind.Dns: case ChangeKind.NetReset: return "Network";
                default: return "Tweaks"; // what starts with Windows stands on that page too
            }
        }

        private static readonly (string Key, FontIconData Icon)[] Groups = { ("Tweaks", SegoeFluentIcons.Repair), ("Clean", SegoeFluentIcons.Broom), ("Store", SegoeFluentIcons.AllApps), ("Network", SegoeFluentIcons.Globe) };
        private static bool CanUndo(Change c) => !c.Undone && (c.Kind == ChangeKind.Tweak || c.Kind == ChangeKind.Startup || c.Kind == ChangeKind.Dns);
        private static string Ltr(string text) => "\u200E" + text + "\u200E";
        private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

        private static string Title(Change c)
        {
            switch (c.Kind)
            {
                case ChangeKind.NetReset: return Look.Text("Net_Reset");
                case ChangeKind.Dns: return Dns(c);
                case ChangeKind.Installed: case ChangeKind.Removed: return Look.Text("History_" + c.Kind, Ltr(c.Name));
                case ChangeKind.Clean: return Cleaned(c);
                case ChangeKind.Care: return Look.Text("Care_" + c.Target);
                default: return Look.Text(c.After == "on" ? "History_On" : "History_Off", c.Kind == ChangeKind.Tweak ? "\u00AB" + Look.Text("Tweak_" + c.Target) + "\u00BB" : Ltr(c.Name));
            }
        }

        private static string Day(DateTime day)
        {
            int ago = (DateTime.Today - day).Days;
            if (ago == 0 || ago == 1) return Look.Text(ago == 0 ? "Day_Today" : "Day_Yesterday");
            return day.ToString(day.Year == DateTime.Today.Year ? "dddd d MMMM" : "d MMMM yyyy", Look.Language == "ar" ? new CultureInfo("ar-EG") : new CultureInfo("en-GB"));
        }

        private void Draw()
        {
            List<Change> all;
            try { all = History.Mine.Read(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); Head.Text = Look.Text("Failed"); return; }
            Head.Text = Look.Text("History_Text");
            Empty.Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Full.Visibility = all.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            AllFigure.Show(Number(all.Count), Look.Text("History_All"));
            BackFigure.Show(Number(all.Count(CanUndo)), Look.Text("History_CanUndo"));
            FreeFigure.Show(Look.Size(all.Where(c => c.Kind == ChangeKind.Clean).Sum(c => long.TryParse(c.After, out long bytes) ? bytes : 0)), Look.Text("History_Freed"));

            // Only the kinds that are there
            _filling = true;
            object chosen = Kinds.Chosen ?? "All";
            Kinds.Clear();
            void Kind(string key, FontIconData icon, int n, string name) { var tab = Kinds.Add(key, icon); tab.Content = name; tab.Count = Number(n); }
            Kind("All", SegoeFluentIcons.List, all.Count, Look.Text("History_Every"));
            foreach (var (key, icon) in Groups) { int n = all.Count(c => KindOf(c) == key); if (n > 0) Kind(key, icon, n, Look.Text("Menu_" + key)); }
            Kinds.Choose(chosen);
            _filling = false;
            _all = all;
            Fill();
        }

        private List<Change> _all = new List<Change>();
        private bool _filling;

        private void Fill()
        {
            Days.Children.Clear();
            var some = _all.Where(c => Equals(Kinds.Chosen, "All") || KindOf(c) == (string)Kinds.Chosen).Take(200).ToList();
            foreach (var day in some.GroupBy(c => c.When.ToLocalTime().Date))
            {
                var changes = day.ToList();
                Days.Children.Add(new GroupHead(SegoeFluentIcons.Calendar) { Title = Day(day.Key), Badge = Look.Count("Unit_Changes", changes.Count), Margin = new Thickness(0, 20, 0, 12) });
                var rows = new StackPanel();
                for (int i = 0; i < changes.Count; i++)
                {
                    var c = changes[i];
                    string kind = KindOf(c);
                    var icon = c.Kind == ChangeKind.Startup ? SegoeFluentIcons.PowerButton : c.Kind == ChangeKind.Removed ? SegoeFluentIcons.Delete : c.Kind == ChangeKind.Care ? SegoeFluentIcons.Repair : Groups.First(g => g.Key == kind).Icon;
                    rows.Children.Add(new Moment(Ltr(c.When.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)), icon, c.Kind == ChangeKind.Clean ? Hue.Green : Hue.Accent, Title(c), Look.Text(c.Kind == ChangeKind.Startup ? "Menu_Startup" : "Menu_" + kind), End(c), i == 0, i == changes.Count - 1, c.Undone));
                }
                Days.Children.Add(new Card { Radius = 14, Padding = new Thickness(22, 8, 18, 8), Child = rows });
            }
        }

        /// <summary>The way back, or a word on why there is none.</summary>
        private UIElement End(Change c)
        {
            if (c.Undone) return new Tag { Text = Look.Text("History_Undone"), Hue = Hue.Quiet };
            if (c.Kind == ChangeKind.Clean || c.Kind == ChangeKind.NetReset) return new Tag { Text = Look.Text("History_Gone"), Hue = Hue.Quiet };
            if (c.Kind == ChangeKind.Care) return new Tag { Text = Look.Text("Care_Done"), Hue = Hue.Quiet };
            if (!CanUndo(c)) return null;
            var icon = new FontIcon { Icon = SegoeFluentIcons.Undo, FontSize = 13, Margin = new Thickness(0, 1, 9, 0) };
            icon.SetResourceReference(IconElement.ForegroundProperty, "BrandBrush");
            var undo = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, new TextBlock { Text = Look.Text("History_Undo") } } } };
            System.Windows.Automation.AutomationProperties.SetName(undo, Look.Text("History_Undo") + ": " + Title(c));
            undo.Click += async (s, e) => { if (await ((MainWindow)Window.GetWindow(this)).Undo(c)) Draw(); };
            return undo;
        }
    }
}
