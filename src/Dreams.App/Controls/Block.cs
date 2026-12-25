using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Controls
{
    /// <summary>One kind of thing: a card with its name, a box for all of it, and what is in it as small cards of their own.</summary>
    public sealed class Block : Card
    {
        private readonly TextBlock _title = new TextBlock { FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 2, 0) };
        private readonly Tag _badge = new Tag { Hue = Hue.Accent, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _foot = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 0, 18, 14), Visibility = Visibility.Collapsed };
        // As far from the edge on every side, so all corners are round the same way
        private readonly StackPanel _rows = new StackPanel { Margin = new Thickness(8, 0, 8, 4) };
        public readonly CheckBox All = new CheckBox { VerticalAlignment = VerticalAlignment.Center };

        public string Title { get => _title.Text; set { _title.Text = value; AutomationProperties.SetName(All, Look.Text("Clean_All", value)); } }
        public string Badge { set { _badge.Text = value; _badge.Visibility = value.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } }
        /// <summary>A quiet line after the last row.</summary>
        public string Foot { set { _foot.Text = value; _foot.Visibility = value.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } }
        /// <summary>In the dense list the rows are small enough to stand beside each other.</summary>
        private readonly Columns _tight = new Columns { Least = 180, Most = 6, Gap = 6, Margin = new Thickness(8, 0, 8, 8) };
        private bool _dense;
        public bool Dense { set { if (value == _dense) return; Rows.Clear(); _dense = value; } }
        public UIElementCollection Rows => _dense ? _tight.Children : _rows.Children;

        public Block(FontIconData icon, string ink = null)
        {
            Padding = new Thickness(0);
            All.SetResourceReference(StyleProperty, "PickAll");
            Flow.SetPart(All, true);
            _foot.SetResourceReference(StyleProperty, "Muted");
            var tile = new Tile { Side = 36, Icon = icon, Hue = Hue.Accent };
            if (ink != null) tile.Ink = ink;
            DockPanel.SetDock(tile, Dock.Left);
            DockPanel.SetDock(All, Dock.Right);
            DockPanel.SetDock(_title, Dock.Left);
            Child = new StackPanel { Children = { new DockPanel { Margin = new Thickness(18, 14, 18, 12), Children = { tile, All, _title, _badge } }, _rows, _tight, _foot } };
        }

        /// <summary>A row for one of these; pressing any part of it ticks its box.</summary>
        public static RowCard Row(CheckBox box)
        {
            var card = new RowCard { Plain = true, Radius = 10, Rest = "InsetBrush", Marked = false, Padding = new Thickness(10, 10, 10, 11), Margin = new Thickness(0, 0, 0, 4), Action = box };
            box.SetResourceReference(StyleProperty, "Pick");
            PairList.Choose(card, box);
            return card;
        }
    }
}
