using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Dreams.Controls
{
    /// <summary>A colour in use. Pressing it opens a panel under it: ready colours, gradients, and a free choice.</summary>
    public sealed class ColorButton : Button
    {
        private readonly List<(RadioButton Button, string First, string Second, string Name, int Number)> _all = new List<(RadioButton, string, string, string, int)>();
        private readonly Border _now = new Border { Width = 64, Height = 20, CornerRadius = new CornerRadius(5) };
        private readonly StackPanel _ready = new StackPanel(), _panel = new StackPanel { Width = 336, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4) }; // without the margin the scrolling cuts the round edge of the last buttons
        private readonly Drop _drop;
        private readonly string _group = Guid.NewGuid().ToString();
        private readonly List<(TextBlock Text, string Key)> _titles = new List<(TextBlock, string)>();
        private Func<string, Color> _paint = c => Paint.Parse(c, Colors.White);
        private Button _usual;
        private bool _showing;
        private string _first = "", _second = "";
        private StackPanel _own;
        private Button _open;
        private Switch _two;
        private Tabs _ends;
        private Tab _one, _other;
        private ColorField _field;

        public event Action<string, string> Chosen;

        public ColorButton()
        {
            SetResourceReference(StyleProperty, "ColorBox");
            Content = _now;
            _panel.Children.Add(_ready);
            // With the free choice open it is taller than an old screen
            var view = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(0, 0, -13, 0) };
            _drop = new Drop(this, view, 336);
            _drop.Opening += () => view.MaxHeight = Math.Max(300, SystemParameters.WorkArea.Height / Look.Zoom - 100);
            _drop.Opening += () => { ShowOwn(false); };
            Click += (s, e) => _drop.Toggle();
        }

        private void Title(string key)
        {
            var text = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, _ready.Children.Count == 0 ? 0 : 12, 0, 6) };
            _titles.Add((text, key));
            _ready.Children.Add(text);
        }

        private void Tiles(int columns, string name, IEnumerable<(string First, string Second)> all)
        {
            var grid = new UniformGrid { Columns = columns, Margin = new Thickness(-4, 0, -4, 0) };
            int n = 0;
            foreach (var (first, second) in all)
            {
                var button = new RadioButton { GroupName = _group };
                button.SetResourceReference(StyleProperty, "Swatch");
                if (columns == 6) button.Width = 40; // a circle
                iNKORE.UI.WPF.Modern.Controls.Helpers.ControlHelper.SetCornerRadius(button, new CornerRadius(columns == 6 ? 20 : 12));
                AutomationProperties.SetAutomationId(button, "Swatch" + first + second);
                button.Checked += (s, e) => { if (!_showing) Chosen?.Invoke(first, second); };
                _all.Add((button, first, second, name, ++n));
                grid.Children.Add(button);
            }
            _ready.Children.Add(grid);
        }

        public void Colours(string name, string[] all) { Title("Color_Ready"); Tiles(6, name, all.Select(c => (c, ""))); }
        public void Gradients(string name, string[,] all) { Title("Color_Gradients"); Tiles(4, name, Enumerable.Range(0, all.GetLength(0)).Select(i => (all[i, 0], all[i, 1]))); }

        /// <summary>The way back to the colour of the app.</summary>
        public void Usual()
        {
            _usual = new Button { Margin = new Thickness(0, 0, 4, 0) };
            _usual.Click += (s, e) => Chosen?.Invoke("", "");
        }

        /// <summary>Any colour, or any two.</summary>
        public void Own()
        {
            _two = new Switch { HorizontalAlignment = HorizontalAlignment.Right };
            _ends = new Tabs { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            (_one, _other) = (_ends.Add("First", SegoeFluentIcons.Color), _ends.Add("Second", SegoeFluentIcons.Color));
            _field = new ColorField { Margin = new Thickness(0, 12, 0, 0) };
            var words = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            _titles.Add((words, "Color_Two"));
            _own = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 0), Children = { new Grid { Children = { words, _two } }, _ends, _field } };
            _open = new Button { Margin = new Thickness(_usual == null ? 0 : 4, 0, 0, 0) };
            AutomationProperties.SetAutomationId(_open, "OwnColour");
            _open.Click += (s, e) => { ShowOwn(!_owning); Look.Enter(_owning ? _own : _ready); };
            var foot = new UniformGrid { Rows = 1, Margin = new Thickness(0, 14, 0, 0) };
            if (_usual != null) foot.Children.Add(_usual);
            foot.Children.Add(_open);
            _panel.Children.Add(_own);
            _panel.Children.Add(foot);
            _two.Asked = on => { _ends.Choose("First"); string a = Paint.Hex(_paint(_first)); Chosen?.Invoke(a, on ? Paint.Hex(Next(a)) : ""); return Task.FromResult(true); };
            _ends.Changed += ShowField;
            _field.Picked += c => { if (OnSecond) Chosen?.Invoke(_first, Paint.Hex(c)); else Chosen?.Invoke(Paint.Hex(c), _second); };
        }

        private bool _owning;
        private void ShowOwn(bool own)
        {
            if (_own == null) return;
            _owning = own;
            _own.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
            _ready.Visibility = own ? Visibility.Collapsed : Visibility.Visible;
            _open.Content = Look.Text(own ? "Color_Back" : "Color_Own");
        }

        private bool OnSecond => _second.Length > 0 && Equals(_ends.Chosen, "Second");
        private void ShowField() => _field.Set(_paint(OnSecond ? _second : _first));
        /// <summary>The second colour to begin with: the next one on the circle of colours.</summary>
        private static Color Next(string first) { var (h, s, l) = Paint.ToHsl(Paint.Parse(first, Colors.White)); return Paint.FromHsl((h + 40) % 360, s, l); }

        public void Write()
        {
            foreach (var (text, key) in _titles) text.Text = Look.Text(key);
            foreach (var x in _all) AutomationProperties.SetName(x.Button, Look.Text(x.Name, x.Number));
            if (_usual != null) _usual.Content = Look.Text("Color_Usual");
            if (_own == null) return;
            _open.Content = Look.Text(_owning ? "Color_Back" : "Color_Own");
            _one.Content = Look.Text("Color_First");
            _other.Content = Look.Text("Color_Second");
            _field.NumberName = Look.Text("Color_Number");
            AutomationProperties.SetName(_two, Look.Text("Color_Two"));
        }

        /// <summary>Paints them, and ticks the one in use.</summary>
        public void Show(string first, string second, Func<string, Color> paint)
        {
            (_first, _second, _showing, _paint) = (first, second, true, paint);
            if (_usual != null) _usual.IsEnabled = first.Length > 0;
            Brush Fill(string a, string b) { Color from = paint(a); return new LinearGradientBrush(from, b.Length > 0 ? paint(b) : from, new Point(0, 0), new Point(1, 1)); }
            _now.Background = Fill(first, second);
            foreach (var x in _all)
            {
                x.Button.Background = Fill(x.First, x.Second);
                x.Button.Foreground = new SolidColorBrush(Paint.On(paint(x.First)));
                x.Button.IsChecked = x.First == first && x.Second == second;
            }
            if (_own != null)
            {
                _two.Show(second.Length > 0);
                _ends.Visibility = second.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                ShowField();
            }
            _showing = false;
        }
    }

    /// <summary>Any colour at all: a field for how strong and how light, a strip for which one, and its number for those who know it.</summary>
    public sealed class ColorField : StackPanel
    {
        private readonly Border _field = new Border { Height = 150, CornerRadius = new CornerRadius(12), Cursor = Cursors.Cross };
        private readonly Border _strip = new Border { Height = 18, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 14, 0, 0), Cursor = Cursors.Hand };
        private readonly Ellipse _dot = new Ellipse { Width = 18, Height = 18, Stroke = Brushes.White, StrokeThickness = 2.5, IsHitTestVisible = false }, _knob = new Ellipse { Width = 18, Height = 18, Stroke = Brushes.White, StrokeThickness = 2.5, Fill = Brushes.Transparent, IsHitTestVisible = false };
        private readonly TextBox _number = new TextBox { Width = 130, MaxLength = 7, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) };
        private double _hue, _strong, _bright; // as in every such picker: 0-360, 0-1, 0-1
        private bool _writing;

        /// <summary>Not on every step of the mouse: a new colour paints the whole app again.</summary>
        public event Action<Color> Picked;

        public ColorField()
        {
            FlowDirection = FlowDirection.LeftToRight;
            Width = 336;
            HorizontalAlignment = HorizontalAlignment.Left;
            var shade = new Border { CornerRadius = new CornerRadius(12), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) };
            shade.Child = new Canvas { Children = { _dot } };
            _field.Child = shade;
            var rainbow = new LinearGradientBrush { EndPoint = new Point(1, 0) };
            for (int i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(Paint.FromHsl(i % 6 * 60, 1, 0.5), i / 6.0));
            _strip.Background = rainbow;
            _strip.Child = new Canvas { Children = { _knob } };
            Children.Add(_field);
            Children.Add(_strip);
            Children.Add(_number);
            Drag(_field, p => { _strong = p.X; _bright = 1 - p.Y; });
            Drag(_strip, p => _hue = Math.Min(359.9, p.X * 360));
            SizeChanged += (s, e) => Draw();
            _number.TextChanged += (s, e) =>
            {
                string text = _number.Text.Trim().TrimStart('#');
                if (_writing || text.Length != 6) return;
                Color a = Paint.Parse(text, Colors.White), b = Paint.Parse(text, Colors.Black);
                if (a != b) return; // not a number
                Set(a);
                Picked?.Invoke(a);
            };
        }

        public string NumberName { set { System.Windows.Automation.AutomationProperties.SetName(_number, value); System.Windows.Automation.AutomationProperties.SetAutomationId(_number, "ColorNumber"); } }

        private void Drag(FrameworkElement on, Action<Point> take)
        {
            void Take(MouseEventArgs e)
            {
                var p = e.GetPosition(on);
                take(new Point(Math.Max(0, Math.Min(1, p.X / on.ActualWidth)), Math.Max(0, Math.Min(1, p.Y / on.ActualHeight))));
                Draw();
            }
            on.MouseLeftButtonDown += (s, e) => { on.CaptureMouse(); Take(e); };
            on.MouseMove += (s, e) => { if (on.IsMouseCaptured) Take(e); };
            on.MouseLeftButtonUp += (s, e) => { if (!on.IsMouseCaptured) return; on.ReleaseMouseCapture(); Picked?.Invoke(Now); };
        }

        private Color Now
        {
            get
            {
                double light = _bright * (1 - _strong / 2), strong = light <= 0 || light >= 1 ? 0 : (_bright - light) / Math.Min(light, 1 - light);
                return Paint.FromHsl(_hue, strong, light);
            }
        }

        public void Set(Color c)
        {
            var (h, s, l) = Paint.ToHsl(c);
            _bright = l + s * Math.Min(l, 1 - l);
            _strong = _bright <= 0 ? 0 : 2 * (1 - l / _bright);
            if (_strong > 0) _hue = h; // a grey has no colour of its own: the strip stays where it is
            Draw();
        }

        private void Draw()
        {
            var now = Now;
            _field.Background = new LinearGradientBrush(Colors.White, Paint.FromHsl(_hue, 1, 0.5), 0);
            _dot.Fill = new SolidColorBrush(now);
            Canvas.SetLeft(_dot, _strong * Width - 9);
            Canvas.SetTop(_dot, (1 - _bright) * _field.Height - 9);
            Canvas.SetLeft(_knob, _hue / 360 * (Width - 18));
            if (_number.IsKeyboardFocused) return;
            _writing = true;
            _number.Text = Paint.Hex(now);
            _writing = false;
        }
    }
}
