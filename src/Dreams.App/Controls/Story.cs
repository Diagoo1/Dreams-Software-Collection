using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Controls
{
    /// <summary>A number that says something, with its picture beside it and its name under it.</summary>
    public sealed class Figure : DockPanel
    {
        private readonly Tile _tile = new Tile { Margin = new Thickness(0, 0, 14, 0) };
        private readonly TextBlock _value = new TextBlock { FontSize = 22, FontWeight = FontWeights.Bold }, _text = new TextBlock { TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        public FontIconData Icon { get => _tile.Icon; set => _tile.Icon = value; }
        public Hue Hue { get => _tile.Hue; set => _tile.Hue = value; }
        public void Show(string value, string text) => (_value.Text, _text.Text) = (value, text);

        public Figure()
        {
            Margin = new Thickness(18, 0, 14, 0);
            _text.SetResourceReference(StyleProperty, "Muted");
            _text.TextWrapping = TextWrapping.NoWrap;
            Flow.SetPart(this, true);
            SetDock(_tile, Dock.Left);
            Children.Add(_tile);
            Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _value, _text } });
        }
    }

    /// <summary>One moment of a day: the hour, a mark on the line that runs through the day, what happened, and the way back if there is one.</summary>
    public sealed class Moment : Grid
    {
        public Moment(string time, FontIconData icon, Hue hue, string title, string place, UIElement action, bool first, bool last, bool faded)
        {
            MinHeight = 64;
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var hour = new TextBlock { Text = time, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            hour.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            Children.Add(hour);

            // The line stops at the marks: they are half clear
            for (int half = 0; half < 2; half++)
            {
                if (half == 0 ? first : last) continue;
                var line = new Border { Width = 2, Margin = half == 0 ? new Thickness(0, 0, 0, 23) : new Thickness(0, 23, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                var part = new Grid { RowDefinitions = { new RowDefinition(), new RowDefinition() }, Children = { line } };
                SetRow(line, half);
                SetColumn(part, 1);
                Children.Add(part);
            }
            var mark = new Tile { Side = 38, Icon = icon, Hue = faded ? Hue.Quiet : hue, CornerRadius = new CornerRadius(19), HorizontalAlignment = HorizontalAlignment.Center };
            SetColumn(mark, 1);
            Children.Add(mark);

            var name = new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            name.SetResourceReference(TextBlock.ForegroundProperty, faded ? "MutedBrush" : "TextBrush");
            var where = new TextBlock { Text = place, Margin = new Thickness(0, 2, 0, 0) };
            where.SetResourceReference(StyleProperty, "Muted");
            var words = new StackPanel { Margin = new Thickness(16, 10, 16, 11), VerticalAlignment = VerticalAlignment.Center, Children = { new Steady { Child = name }, new Steady { Child = where } } };
            SetColumn(words, 2);
            Children.Add(words);
            if (action == null) return;
            ((FrameworkElement)action).VerticalAlignment = VerticalAlignment.Center;
            Flow.SetPart(action, true);
            SetColumn(action, 3);
            Children.Add(action);
        }
    }
}
