using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Controls
{
    /// <summary>One capsule with equal places; capsules of their own that fill straight rows; or one under the other beside a page.</summary>
    public enum TabShape { Row, Chips, Side }

    /// <summary>One of the words in a row of tabs, with its picture and, if it helps, a number.</summary>
    public sealed class Tab : RadioButton
    {
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(FontIconData), typeof(Tab));
        public static readonly DependencyProperty CountProperty = DependencyProperty.Register(nameof(Count), typeof(string), typeof(Tab), new PropertyMetadata(""));
        public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(nameof(Shape), typeof(TabShape), typeof(Tab));
        public FontIconData Icon { get => (FontIconData)GetValue(IconProperty); set => SetValue(IconProperty, value); }
        public string Count { get => (string)GetValue(CountProperty); set => SetValue(CountProperty, value); }
        public TabShape Shape { get => (TabShape)GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
        public object Key;
    }

    /// <summary>The tabs of a page. One mark belongs to all of them: it slides to the chosen one and takes its size on the way.</summary>
    public sealed class Tabs : Card
    {
        private sealed class Strip : Panel
        {
            public readonly Card Mark = new Card { Edge = null, Padding = new Thickness(), Visibility = Visibility.Hidden };
            public TabShape Shape;
            public int Chosen = -1;
            private readonly TranslateTransform _slide = new TranslateTransform();
            private Rect[] _places = new Rect[0];
            private Rect _from, _to;

            private static readonly DependencyProperty PartProperty = DependencyProperty.Register("Part", typeof(double), typeof(Strip), new PropertyMetadata(1.0, (d, e) => ((Strip)d).Follow()));

            public Strip()
            {
                Mark.RenderTransform = _slide;
                Flow.SetPart(Mark, true);
                Children.Add(Mark);
            }

            public IEnumerable<Tab> Tabs => InternalChildren.OfType<Tab>();

            protected override Size MeasureOverride(Size space)
            {
                var sizes = new List<Size>();
                foreach (var tab in Tabs)
                {
                    tab.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); // always the same room, so WPF does it once
                    sizes.Add(new Size(Math.Ceiling(tab.DesiredSize.Width), tab.DesiredSize.Height));
                }
                _places = new Rect[sizes.Count];
                if (sizes.Count == 0) return new Size();
                bool open = double.IsInfinity(space.Width);
                double widest = sizes.Max(s => s.Width), high = sizes.Max(s => s.Height), wide;
                if (Shape == TabShape.Side)
                {
                    wide = open ? widest : space.Width;
                    for (int i = 0; i < _places.Length; i++) _places[i] = new Rect(0, i * high, wide, high);
                }
                else if (Shape == TabShape.Row)
                {
                    int fit = open ? sizes.Count : Math.Max(1, Math.Min(sizes.Count, (int)(space.Width / widest))), rows = (sizes.Count + fit - 1) / fit, row = (sizes.Count + rows - 1) / rows;
                    wide = widest * row;
                    for (int i = 0; i < _places.Length; i++) _places[i] = new Rect(i % row * widest, i / row * high, widest, high);
                }
                else wide = Chips(sizes, open ? 0 : space.Width, high);
                if (Chosen >= 0 && Chosen < _places.Length) Mark.Measure(_places[Chosen].Size);
                return new Size(wide, _places[_places.Length - 1].Bottom);
            }

            /// <summary>One row. If there is room left they share it, so the row ends where the page does.</summary>
            private double Chips(List<Size> sizes, double wide, double high)
            {
                const double Gap = 8;
                double used = Gap * (sizes.Count - 1) + sizes.Sum(s => s.Width), more = Math.Floor(Math.Max(0, wide - used) / sizes.Count), x = 0;
                bool loose = more > 60; // a few chips alone keep their own size
                if (loose) more = 24;
                for (int i = 0; i < sizes.Count; i++)
                {
                    double w = i == sizes.Count - 1 && !loose && wide > used ? wide - x : sizes[i].Width + more;
                    _places[i] = new Rect(x, 0, w, high);
                    x += w + Gap;
                }
                return x - Gap;
            }

            public Rect PlaceOf(int i) => i >= 0 && i < _places.Length ? _places[i] : new Rect();

            protected override Size ArrangeOverride(Size size)
            {
                int i = 0;
                foreach (var tab in Tabs) tab.Arrange(_places[i++]);
                Mark.Arrange(Chosen >= 0 && Chosen < _places.Length ? _places[Chosen] : new Rect());
                return size;
            }

            public void Choose(int to)
            {
                if (to == Chosen) return;
                bool move = Chosen >= 0 && Mark.IsVisible && _places.Length > Math.Max(to, Chosen) && _places[Chosen].Width > 0 && Look.CanMove;
                _from = move ? new Rect(new Point(_places[Chosen].X + _slide.X, _places[Chosen].Y + _slide.Y), Mark.Drawn) : new Rect();
                Chosen = to;
                Mark.Visibility = to < 0 ? Visibility.Hidden : Visibility.Visible;
                BeginAnimation(PartProperty, null);
                InvalidateMeasure();
                if (!move) { _slide.X = _slide.Y = 0; return; }
                UpdateLayout(); // the mark stands at its new place with its new size before the way begins
                _to = _places[to];
                SetValue(PartProperty, 0.0);
                Look.Move(this, PartProperty, 1, 200);
            }

            private void Follow()
            {
                if (Flow.IsMoving || _to.Width <= 0) return;
                double left = 1 - (double)GetValue(PartProperty);
                _slide.X = Look.Pixel((_from.X - _to.X) * left);
                _slide.Y = Look.Pixel((_from.Y - _to.Y) * left);
                Mark.Drawn = new Size(Look.Pixel(_to.Width + (_from.Width - _to.Width) * left), Look.Pixel(_to.Height + (_from.Height - _to.Height) * left));
            }
        }

        /// <summary>Holds chips that are wider than the page: arrows at the ends, the wheel, or a pull with the mouse bring the others.</summary>
        private sealed class Rail : Panel
        {
            private readonly Strip _strip;
            private readonly TranslateTransform _move = new TranslateTransform();
            private readonly Grid _back, _on;
            private double _at, _grab = double.NaN, _grabAt;
            private bool _pulling;

            public Rail(Strip strip)
            {
                ClipToBounds = true;
                Background = Brushes.Transparent;
                _strip = strip;
                _strip.RenderTransform = _move;
                Children.Add(_strip);
                Children.Add(_back = End(-1));
                Children.Add(_on = End(1));
            }

            private double Most => Math.Max(0, _strip.DesiredSize.Width - ActualWidth);

            private Grid End(int way)
            {
                var arrow = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1,1 L6,6 1,11"), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
                arrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextBrush");
                var button = new Button { Content = arrow, Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Right, Focusable = false };
                button.SetResourceReference(StyleProperty, "RoundButton");
                System.Windows.Automation.AutomationProperties.SetAutomationId(button, way > 0 ? "ChipsOn" : "ChipsBack");
                button.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, way > 0 ? "Tabs_On" : "Tabs_Back");
                button.Click += (s, e) => Go(_at + way * ActualWidth * 0.7);
                var fade = new Border { IsHitTestVisible = false };
                fade.SetResourceReference(Border.BackgroundProperty, "SideFadeBrush");
                var end = new Grid { Width = 84, Opacity = 0, IsHitTestVisible = false, Children = { fade, button }, RenderTransformOrigin = new Point(0.5, 0.5) };
                if (way < 0) end.RenderTransform = new ScaleTransform(-1, 1);
                return end;
            }

            protected override Size MeasureOverride(Size space)
            {
                _strip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (!double.IsInfinity(space.Width) && _strip.DesiredSize.Width <= space.Width) _strip.Measure(space);
                _back.Measure(new Size(84, _strip.DesiredSize.Height));
                _on.Measure(new Size(84, _strip.DesiredSize.Height));
                return new Size(double.IsInfinity(space.Width) ? _strip.DesiredSize.Width : 0, _strip.DesiredSize.Height);
            }

            protected override Size ArrangeOverride(Size size)
            {
                _strip.Arrange(new Rect(0, 0, Math.Max(size.Width, _strip.DesiredSize.Width), size.Height));
                _back.Arrange(new Rect(0, 0, 84, size.Height));
                _on.Arrange(new Rect(size.Width - 84, 0, 84, size.Height));
                double most = Math.Max(0, _strip.DesiredSize.Width - size.Width);
                if (_at > most) { _at = most; _move.BeginAnimation(TranslateTransform.XProperty, null); _move.X = -Look.Pixel(_at); }
                Ends(most);
                return size;
            }

            private void Ends(double most)
            {
                void Set(Grid end, bool on) { if (end.IsHitTestVisible == on) return; end.IsHitTestVisible = on; Look.Move(end, OpacityProperty, on ? 1 : 0, 140); }
                Set(_back, _at > 1);
                Set(_on, _at < most - 1);
            }

            private void Go(double to)
            {
                _at = Math.Max(0, Math.Min(Most, to));
                Look.Move(_move, TranslateTransform.XProperty, -Look.Pixel(_at), 220, true);
                Ends(Most);
            }

            /// <summary>The chosen one is never half hidden.</summary>
            public void Show(Rect place)
            {
                if (place.Left < _at + 50) Go(place.Left - 60);
                else if (place.Right > _at + ActualWidth - 50) Go(place.Right - ActualWidth + 60);
            }

            protected override void OnPreviewMouseWheel(System.Windows.Input.MouseWheelEventArgs e)
            {
                if (Most <= 0) return;
                Go(_at - e.Delta);
                e.Handled = true;
            }

            protected override void OnPreviewMouseLeftButtonDown(System.Windows.Input.MouseButtonEventArgs e) { if (Most > 0) (_grab, _grabAt) = (e.GetPosition(this).X, _at); }
            protected override void OnPreviewMouseMove(System.Windows.Input.MouseEventArgs e)
            {
                if (double.IsNaN(_grab)) return;
                if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { _grab = double.NaN; return; }
                double way = e.GetPosition(this).X - _grab;
                if (!_pulling && Math.Abs(way) < 6) return;
                if (!_pulling) { _pulling = true; CaptureMouse(); } // the chip under the mouse lets go: a pull is not a press
                _at = Math.Max(0, Math.Min(Most, _grabAt - way));
                _move.BeginAnimation(TranslateTransform.XProperty, null);
                _move.X = -Look.Pixel(_at);
                Ends(Most);
            }
            protected override void OnPreviewMouseLeftButtonUp(System.Windows.Input.MouseButtonEventArgs e)
            {
                _grab = double.NaN;
                if (!_pulling) return;
                ReleaseMouseCapture();
                e.Handled = true;
            }
            protected override void OnLostMouseCapture(System.Windows.Input.MouseEventArgs e) { if (e.OriginalSource == this) { _pulling = false; _grab = double.NaN; } }
        }

        private readonly Strip _strip = new Strip();
        private Rail _rail;
        private readonly string _group = Guid.NewGuid().ToString();
        public event Action Changed;
        public object Chosen { get; private set; }

        public TabShape Shape
        {
            get => _strip.Shape;
            set
            {
                _strip.Shape = value;
                _strip.Mark.Radius = value == TabShape.Row ? 18 : value == TabShape.Chips ? 19 : 10;
                _strip.Mark.SetResourceReference(FillProperty, value == TabShape.Chips ? "MainBrush" : "SoftBrush");
                Padding = new Thickness(value == TabShape.Row ? 5 : value == TabShape.Chips ? 0 : 8);
                Radius = value == TabShape.Row ? 23 : 14;
                if (value == TabShape.Side) SetResourceReference(FillProperty, "CardBrush");
                else if (value == TabShape.Row) SetResourceReference(FillProperty, "InsetBrush");
                else Fill = null;
                if (value == TabShape.Chips && _rail == null) { Child = null; Child = _rail = new Rail(_strip); }
                if (value == TabShape.Side) SetResourceReference(EdgeProperty, "EdgeBrush"); else Edge = null;
            }
        }

        public Tabs()
        {
            Child = _strip;
            Shape = TabShape.Row;
        }

        public void Clear() { foreach (var tab in _strip.Tabs.ToList()) _strip.Children.Remove(tab); Chosen = null; _strip.Choose(-1); }

        public Tab Add(object key, FontIconData icon)
        {
            var tab = new Tab { Key = key, Icon = icon, Shape = Shape, GroupName = _group };
            Flow.SetPart(tab, true);
            int place = _strip.Tabs.Count();
            if (place == 0) { tab.IsChecked = true; Chosen = key; _strip.Choose(0); }
            tab.Checked += (s, e) => { Chosen = key; _strip.Choose(place); _rail?.Show(_strip.PlaceOf(place)); Changed?.Invoke(); };
            System.Windows.Automation.AutomationProperties.SetAutomationId(tab, "Tab_" + key);
            _strip.Children.Add(tab);
            return tab;
        }

        /// <summary>Shows a choice that was made elsewhere.</summary>
        public void Choose(object key) { if (!Equals(key, Chosen) && _strip.Tabs.FirstOrDefault(t => Equals(t.Key, key)) is Tab tab) tab.IsChecked = true; }
    }
}
