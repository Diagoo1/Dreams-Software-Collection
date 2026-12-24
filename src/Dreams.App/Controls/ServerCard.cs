using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Controls
{
    /// <summary>One DNS server as a line of a list: what it does for you, its two numbers, and how quick it is from here.</summary>
    public sealed class ServerCard : RadioButton
    {
        private readonly TextBlock _name = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) }, _text = new TextBlock { Margin = new Thickness(0, 2, 0, 0) };
        private readonly TextBlock _first = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold }, _second = new TextBlock { Margin = new Thickness(0, 2, 0, 0) };
        private readonly TextBlock _time = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 7) };
        private readonly Bar _bar = new Bar { Height = 4 };
        private readonly StackPanel _speed = new StackPanel { Width = 130, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        private readonly Tag _used = new Tag { Hue = Hue.Green, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 1, 6, 1) };
        private readonly WrapPanel _top = new WrapPanel();
        private readonly Tile _tile;

        public string Title { get => _name.Text; set => _name.Text = value; }
        public string Text { get => _text.Text; set => _text.Text = value; }
        public string UsedWord { set => _used.Text = value; }
        /// <summary>What it is best for, so that the choice is easy.</summary>
        public void Tags(params (string Text, Hue Hue)[] tags)
        {
            while (_top.Children.Count > 2) _top.Children.RemoveAt(2);
            foreach (var t in tags) _top.Children.Add(new Tag { Text = t.Text, Hue = t.Hue, Margin = new Thickness(0, 1, 6, 1) });
        }
        public void Address(string first, string second) => (_first.Text, _second.Text) = (first, second);

        public ServerCard(FontIconData icon)
        {
            SetResourceReference(StyleProperty, "ServerCard");
            Flow.SetPart(this, true);
            _tile = new Tile { Side = 42, Icon = icon, Margin = new Thickness(0, 0, 16, 0) };
            _text.SetResourceReference(StyleProperty, "Muted");
            _second.SetResourceReference(StyleProperty, "Muted");
            _speed.Children.Add(_time);
            _speed.Children.Add(_bar);
            var numbers = new StackPanel { Width = 150, VerticalAlignment = VerticalAlignment.Center, Children = { _first, _second } };
            Flow.SetPart(numbers, true);
            Flow.SetPart(_speed, true);
            DockPanel.SetDock(_tile, Dock.Left);
            DockPanel.SetDock(_speed, Dock.Right);
            DockPanel.SetDock(numbers, Dock.Right);
            _top.Children.Add(_name);
            _top.Children.Add(_used);
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new Steady { Child = _top }, new Steady { Child = _text } } };
            Content = new DockPanel { Children = { _tile, _speed, numbers, words } };
        }

        public bool Used { set { _used.Visibility = value ? Visibility.Visible : Visibility.Collapsed; _tile.Hue = value ? Hue.Green : Hue.Quiet; } }

        /// <summary>A full line is quick, a short one is slow. Below 0: no number; without words the line is not there at all.</summary>
        public void Speed(string words, int ms)
        {
            var hue = ms < 0 ? Hue.Quiet : ms < 50 ? Hue.Green : ms < 120 ? Hue.Amber : Hue.Red;
            _speed.Visibility = words.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _time.Text = words;
            _time.SetResourceReference(TextBlock.ForegroundProperty, ms < 0 ? "MutedBrush" : "Hue_" + hue);
            _bar.Hue = hue;
            _bar.Show(ms < 0 ? 0 : 100.0 * 30 / (30 + ms));
        }
    }

    /// <summary>The way from this computer to a web page: one circle for each stop, and lines between them that fill as far as the way is open.</summary>
    public sealed class Route : Grid
    {
        private sealed class Stop { public Border Circle; public FontIcon Icon; public TextBlock Name, Text; public Bar Before; }
        private readonly Stop[] _stops;

        public Route(params FontIconData[] icons)
        {
            _stops = new Stop[icons.Length];
            for (int i = 0; i < icons.Length; i++)
            {
                var s = _stops[i] = new Stop
                {
                    Icon = new FontIcon { Icon = icons[i], FontSize = 22 }, Circle = new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(29), HorizontalAlignment = HorizontalAlignment.Center },
                    Name = new TextBlock { FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) }, Text = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12.5, Margin = new Thickness(0, 1, 0, 0) },
                };
                s.Circle.Child = s.Icon;
                ColumnDefinitions.Add(new ColumnDefinition());
                var stop = new StackPanel { Children = { s.Circle, s.Name, s.Text } };
                Flow.SetPart(stop, true);
                SetColumn(stop, i);
                if (i > 0)
                {
                    // From the edge of the circle before it to the edge of this one: half a place back
                    s.Before = new Bar { Height = 4, VerticalAlignment = VerticalAlignment.Top };
                    SetColumn(s.Before, i - 1);
                    SetColumnSpan(s.Before, 2);
                    Children.Add(s.Before);
                }
                Children.Add(stop);
            }
            SizeChanged += (s, e) => { double place = ActualWidth / _stops.Length; foreach (var x in _stops) if (x.Before != null) x.Before.Margin = new Thickness(place / 2 + 40, 27, place / 2 + 40, 0); };
        }

        public void Name(int i, string name) => _stops[i].Name.Text = name;
        /// <summary>What stands at this stop, such as the address of the router.</summary>
        public void Place(int i, string place) => _stops[i].Text.ToolTip = place.Length > 0 ? place : null;

        /// <summary>One stop: quiet while nothing is known, green when it answers, red when it does not.</summary>
        public void Show(int i, Hue hue, string text)
        {
            var s = _stops[i];
            s.Circle.SetResourceReference(Border.BackgroundProperty, hue == Hue.Quiet ? "ChipBrush" : "Tint_" + hue);
            s.Icon.SetResourceReference(IconElement.ForegroundProperty, hue == Hue.Quiet ? "IconBrush" : "Hue_" + hue);
            s.Text.Text = text;
            s.Text.SetResourceReference(TextBlock.ForegroundProperty, hue == Hue.Quiet ? "MutedBrush" : "Hue_" + hue);
            if (s.Before == null) return;
            s.Before.Hue = hue == Hue.Quiet ? Hue.Accent : hue;
            s.Before.Show(hue == Hue.Quiet ? 0 : 100);
        }
    }
}
