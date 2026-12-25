using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Controls
{
    /// <summary>The name over a group of cards: its picture on a ground, how many there are, and a line to the end of the page.</summary>
    public sealed class GroupHead : DockPanel
    {
        private readonly TextBlock _title = new TextBlock { FontSize = 17, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 2, 0) };
        private readonly Tag _count = new Tag { Hue = Hue.Accent };
        /// <summary>A box for the whole group at the end of the line; only where the cards can be chosen.</summary>
        public readonly CheckBox All = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 18, 0), Visibility = Visibility.Collapsed };
        public string Title { get => _title.Text; set { _title.Text = value; System.Windows.Automation.AutomationProperties.SetName(All, Look.Text("Clean_All", value)); } }
        public int Count { set => Badge = Look.Count("Unit_Apps", value); }
        public string Badge { set { _count.Text = value; _count.Visibility = value.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } }

        public GroupHead(FontIconData icon)
        {
            MaxWidth = 1760;
            Margin = new Thickness(32, 16, 32, 12);
            var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            foreach (var part in new FrameworkElement[] { new Tile { Side = 36, Icon = icon, Hue = Hue.Accent }, _title, _count }) { SetDock(part, Dock.Left); Flow.SetPart(part, true); Children.Add(part); }
            All.SetResourceReference(StyleProperty, "PickAll");
            SetDock(All, Dock.Right);
            Flow.SetPart(All, true);
            Children.Add(All);
            Children.Add(line);
        }
    }

    /// <summary>Cards side by side, as many as fit, under the names of their groups. Only the rows that can be seen are drawn, so two hundred cards weigh as much as ten.</summary>
    public sealed class PairList : ItemsControl
    {
        /// <summary>Empty room after the last card, for a panel that stands over the end of the list.</summary>
        public double End { get; set; }

        private List<(GroupHead Head, List<UIElement> Cards)> _groups;
        private string _nothing;
        private int _wide;

        public PairList()
        {
            SetResourceReference(StyleProperty, "RowList");
            Look.RoomChanged += () => { if (_groups != null && Wide() != _wide) Fill(_groups, _nothing); };
        }

        private static int Wide() => ViewSwitch.Dense ? Look.Fits(1760, 196, 8, 9) : Look.Fits(1760, 360, 10, 4);

        public void Fill(IEnumerable<(GroupHead Head, List<UIElement> Cards)> all, string nothing)
        {
            var groups = _groups = all.ToList();
            _nothing = nothing;
            int wide = _wide = Wide(), gap = ViewSwitch.Dense ? 8 : 10;
            // A card can stand in one place only: it leaves the old pairs before it goes into the new ones
            foreach (var old in (ItemsSource as List<UIElement> ?? new List<UIElement>()).OfType<Columns>()) if (old.Tag is string) old.Children.Clear();
            var rows = new List<UIElement>();
            foreach (var (head, cards) in groups)
            {
                if (cards.Count == 0) continue;
                if (head != null) { head.Count = cards.Count; rows.Add(head); }
                for (int i = 0; i < cards.Count; i += wide)
                {
                    var pair = new Columns { Tag = "pair", Fixed = wide, Gap = gap, Margin = new Thickness(32, 0, 32, gap), MaxWidth = 1760 };
                    foreach (var card in cards.Skip(i).Take(wide)) pair.Children.Add(card);
                    rows.Add(pair);
                }
            }
            if (rows.Count == 0 && nothing != null)
            {
                var text = new TextBlock { Text = nothing, Margin = new Thickness(34, 16, 34, 0) };
                text.SetResourceReference(StyleProperty, "Muted");
                rows.Add(text);
            }
            else if (End > 0) rows.Add(new Border { Height = End });
            ItemsSource = rows;
        }

        public static bool Fits(string words, string search)
        {
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            return search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(w => compare.IndexOf(words, w, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
        }

        /// <summary>The whole card chooses it, not only the small box; what can be pressed by itself stays apart.</summary>
        public static void Choose(RowCard card, CheckBox box)
        {
            card.Answer();
            card.MouseLeftButtonUp += (s, e) => Press(card, box, e);
        }

        private static void Press(RowCard card, CheckBox box, System.Windows.Input.MouseButtonEventArgs e)
        {
            for (var at = e.OriginalSource as DependencyObject; at != null && at != card; at = at is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
                if (at is System.Windows.Controls.Primitives.ButtonBase) return;
            if (box.IsEnabled) box.IsChecked = box.IsChecked != true;
        }
    }
}
