using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Controls
{
    /// <summary>What a colour says. Most things are quiet; the accent is for what is chosen or running; the others are never only for looks.</summary>
    public enum Hue { Quiet, Accent, Green, Amber, Red, Violet }

    /// <summary>A picture on a rounded, quiet ground. Only a state that means something colours it.</summary>
    public sealed class Tile : Border
    {
        private readonly FontIcon _icon = new FontIcon { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        private Hue _hue;

        public FontIconData Icon { get => _icon.Icon ?? default; set => _icon.Icon = value; }
        public Hue Hue { get => _hue; set { _hue = value; Paint(); } }
        /// <summary>A colour from outside the ones that mean something, by the name of its brush.</summary>
        public string Ink { set { SetResourceReference(BackgroundProperty, "TileBrush"); _icon.SetResourceReference(IconElement.ForegroundProperty, value); } }
        /// <summary>A picture of its own colours, such as the icon of a program, stands on a quiet ground.</summary>
        public ImageSource Picture
        {
            set
            {
                if (value == null) return;
                var image = new Image { Source = value, Width = Width * 0.6, Height = Width * 0.6 };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                Child = image;
                SetResourceReference(BackgroundProperty, "TileBrush");
            }
        }
        public double Side { get => Width; set { Width = Height = value; CornerRadius = new CornerRadius(Math.Round(value * 0.28)); _icon.FontSize = Math.Round(value * 0.44); } }

        public Tile() { VerticalAlignment = VerticalAlignment.Center; Side = 44; Child = _icon; Paint(); }

        private void Paint()
        {
            SetResourceReference(BackgroundProperty, _hue == Hue.Quiet ? "TileBrush" : "Tint_" + _hue);
            _icon.SetResourceReference(IconElement.ForegroundProperty, _hue == Hue.Quiet ? "IconBrush" : "Hue_" + _hue);
        }
    }

    /// <summary>A small coloured word beside a name.</summary>
    public sealed class Tag : Border
    {
        private readonly TextBlock _text = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold };
        public string Text { get => _text.Text; set => _text.Text = value; }
        public Hue Hue { set { SetResourceReference(BackgroundProperty, "Tint_" + value); _text.SetResourceReference(TextBlock.ForegroundProperty, "Hue_" + value); } }
        public Tag() { CornerRadius = new CornerRadius(7); Padding = new Thickness(8, 1, 8, 2); VerticalAlignment = VerticalAlignment.Center; Margin = new Thickness(8, 0, 0, 0); Child = _text; }
    }

    /// <summary>How much of a whole, 0 to 100, in one line. Only this small strip is drawn again while it moves.</summary>
    public sealed class Bar : FrameworkElement
    {
        public static readonly DependencyProperty ShownProperty = DependencyProperty.Register(nameof(Shown), typeof(double), typeof(Bar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(nameof(Track), typeof(Brush), typeof(Bar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Bar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public double Shown { get => (double)GetValue(ShownProperty); set => SetValue(ShownProperty, value); }
        public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Hue Hue { set => SetResourceReference(FillProperty, "Fill_" + value); }

        public Bar() { Height = 8; SetResourceReference(TrackProperty, "TrackBrush"); Hue = Hue.Accent; }
        public void Show(double value) => Look.Move(this, ShownProperty, Math.Max(0, Math.Min(100, value)), 200);

        protected override void OnRender(DrawingContext dc)
        {
            double r = ActualHeight / 2;
            dc.DrawRoundedRectangle(Track, null, new Rect(RenderSize), r, r);
            if (Shown > 0) dc.DrawRoundedRectangle(Fill, null, new Rect(0, 0, Math.Max(ActualHeight, ActualWidth * Shown / 100), ActualHeight), r, r);
        }
    }

    /// <summary>One line in several tones of the accent: which part takes how much.</summary>
    public sealed class Shares : FrameworkElement
    {
        private double[] _parts = new double[0];
        public Shares() { Height = 10; Look.ColorsChanged += InvalidateVisual; }
        public void Show(double[] parts) { _parts = parts; InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            double all = 0, x = 0, r = ActualHeight / 2;
            foreach (double p in _parts) all += p;
            dc.DrawRoundedRectangle((Brush)FindResource("TrackBrush"), null, new Rect(RenderSize), r, r);
            if (all <= 0) return;
            dc.PushClip(new RectangleGeometry(new Rect(RenderSize), r, r));
            for (int i = 0; i < _parts.Length; i++)
            {
                double w = ActualWidth * _parts[i] / all;
                if (w >= 1) dc.DrawRectangle((Brush)FindResource("Step_" + i % Paint.Steps), null, new Rect(x, 0, Math.Max(1, w - 2), ActualHeight));
                x += w;
            }
            dc.Pop();
        }
    }

    /// <summary>Things side by side in as many equal columns as fit, each row as high as its highest.</summary>
    public sealed class Columns : Panel
    {
        public double Least { get; set; } = 380;
        public int Most { get; set; } = 2;
        public double Gap { get; set; } = 12;
        /// <summary>A last row with fewer things in it takes the whole width too, so no hole stays beside it.</summary>
        public bool Even { get; set; }
        /// <summary>So many columns, whatever the width: for one row of a longer list that has counted them itself.</summary>
        public int Fixed { get; set; }

        public Columns()
        {
            void Again() { if (Fixed == 0 && Look.Fits(_all, Least, Gap, Most) != _count) InvalidateMeasure(); }
            Loaded += (s, e) => { Look.RoomChanged -= Again; Look.RoomChanged += Again; Again(); };
            Unloaded += (s, e) => Look.RoomChanged -= Again;
        }
        private double _all;
        private int _count = 1;
        private double _width;
        private int _last;
        private double LastWidth(double all) => Math.Floor((all - Gap * (_last - 1)) / _last);

        protected override Size MeasureOverride(Size space)
        {
            double all = double.IsInfinity(space.Width) ? 1000 : space.Width;
            _all = all;
            _count = Fixed > 0 ? Fixed : Look.Fits(all, Least, Gap, Most);
            _width = Math.Floor((all - Gap * (_count - 1)) / _count);
            double y = 0, high = 0;
            int at = 0;
            int total = 0, done = 0;
            foreach (UIElement child in InternalChildren) if (child.Visibility != Visibility.Collapsed) total++;
            _last = Even && total > _count && total % _count != 0 ? total % _count : 0;
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility == Visibility.Collapsed) continue;
                child.Measure(new Size(++done > total - _last ? LastWidth(all) : _width, double.PositiveInfinity));
                if (at == _count) { y += high + Gap; high = 0; at = 0; }
                high = Math.Max(high, child.DesiredSize.Height);
                at++;
            }
            // It takes the width it is given and asks for none: a list that remembers wishes would stay wide after the window has become narrow
            return new Size(double.IsInfinity(space.Width) ? all : 0, y + high);
        }

        protected override Size ArrangeOverride(Size size)
        {
            double y = 0;
            var row = new List<UIElement>();
            void Row()
            {
                double high = 0;
                foreach (var c in row) high = Math.Max(high, c.DesiredSize.Height);
                bool last = _last > 0 && row.Count == _last;
                double wide = last ? LastWidth(size.Width) : _width;
                for (int i = 0; i < row.Count; i++) row[i].Arrange(new Rect(i * (wide + Gap), y, i == (last ? _last : _count) - 1 ? Math.Max(0, size.Width - i * (wide + Gap)) : wide, high));
                y += high + Gap;
                row.Clear();
            }
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility == Visibility.Collapsed) continue;
                if (row.Count == _count) Row();
                row.Add(child);
            }
            if (row.Count > 0) Row();
            return size;
        }
    }

    /// <summary>The top of a page: its name, one line about it, and what can be pressed.</summary>
    [ContentProperty(nameof(Action))]
    public sealed class PageHead : DockPanel
    {
        private readonly TextBlock _title = new TextBlock { FontSize = 28, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _text = new TextBlock { Margin = new Thickness(0, 1, 12, 0), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly ContentPresenter _action = new ContentPresenter { VerticalAlignment = VerticalAlignment.Center };

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(PageHead), new PropertyMetadata("", (d, e) => ((PageHead)d)._title.Text = (string)e.NewValue));
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(PageHead), new PropertyMetadata("", (d, e) => { var t = ((PageHead)d)._text; t.Text = (string)e.NewValue; t.Visibility = t.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
        public object Action { get => _action.Content; set => _action.Content = value; }

        public PageHead()
        {
            _text.SetResourceReference(StyleProperty, "Muted");
            _text.Visibility = Visibility.Collapsed;
            foreach (var part in new FrameworkElement[] { _title, _text, _action }) Flow.SetPart(part, true);
            SetDock(_action, Dock.Right);
            Children.Add(_action);
            Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, _text } });
        }
    }

    /// <summary>A number that matters, with its picture and a line of how full it is.</summary>
    [ContentProperty(nameof(Action))]
    public sealed class StatCard : Card
    {
        private readonly Tile _tile = new Tile { Margin = new Thickness(0, 0, 14, 0) };
        private readonly TextBlock _title = new TextBlock(), _value = new TextBlock { FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 1, 0, 0) }, _text = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly Bar _bar = new Bar { Margin = new Thickness(0, 14, 0, 0) };
        private readonly DockPanel _foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        private readonly ContentPresenter _action = new ContentPresenter { VerticalAlignment = VerticalAlignment.Top };

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(StatCard), new PropertyMetadata("", (d, e) => ((StatCard)d)._title.Text = (string)e.NewValue));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string Value { get => _value.Text; set => _value.Text = value; }
        public string Text { get => _text.Text; set { _text.Text = value; ShowFoot(); } }
        public FontIconData Icon { get => _tile.Icon; set => _tile.Icon = value; }
        public Hue Hue { get => _tile.Hue; set { _tile.Hue = value; _bar.Hue = value == Hue.Quiet ? Hue.Accent : value; } }
        public object Action { get => _action.Content; set { _action.Content = value; ShowFoot(); } }
        public bool HasBar { get => _bar.Visibility == Visibility.Visible; set => _bar.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
        public void Fill(double percent) => _bar.Show(percent);

        public StatCard()
        {
            _title.SetResourceReference(StyleProperty, "Muted");
            _text.SetResourceReference(StyleProperty, "Muted");
            var end = new Steady { Child = _action, VerticalAlignment = VerticalAlignment.Center };
            Flow.SetPart(end, true);
            DockPanel.SetDock(_tile, Dock.Left);
            DockPanel.SetDock(end, Dock.Right);
            _foot.Children.Add(end);
            _foot.Children.Add(new Steady { Child = _text, VerticalAlignment = VerticalAlignment.Center });
            var top = new DockPanel { Children = { _tile, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new Steady { Child = _title }, new Steady { Child = _value } } } } };
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(_bar, Dock.Top);
            _foot.VerticalAlignment = VerticalAlignment.Bottom; // cards of one row have their buttons on one line
            Child = new DockPanel { Children = { top, _bar, _foot } };
            ShowFoot();
        }

        private void ShowFoot() => _foot.Visibility = Text.Length == 0 && Action == null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>A part of the computer as a ring: what it is, how much of it is used, and the numbers.</summary>
    public sealed class GaugeCard : Card
    {
        private readonly FontIcon _icon = new FontIcon { FontSize = 19, Margin = new Thickness(0, 1, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _title = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _value = new TextBlock { FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 0) }, _text = new TextBlock { Margin = new Thickness(0, 2, 0, 0) };
        private readonly TextBlock _percent = new TextBlock { FontSize = 17, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        private readonly Ring _ring = new Ring { Width = 82, Height = 82 };

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(GaugeCard), new PropertyMetadata("", (d, e) => ((GaugeCard)d)._title.Text = (string)e.NewValue));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string Value { set => _value.Text = value; }
        public string Text { set => _text.Text = value; }
        public FontIconData Icon { get => _icon.Icon ?? default; set => _icon.Icon = value; }
        /// <summary>The ring is in the accent, and turns amber when there is hardly any room left.</summary>
        public void Show(double percent) { _ring.SetResourceReference(Ring.StrokeProperty, percent >= 90 ? "Fill_Amber" : "MainBrush"); _ring.Show(percent); _percent.Text = percent.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%"; }

        public GaugeCard()
        {
            _text.SetResourceReference(StyleProperty, "Muted");
            _ring.SetResourceReference(Ring.TrackProperty, "TrackBrush");
            _ring.SetResourceReference(Ring.StrokeProperty, "MainBrush");
            var ring = new Grid { Children = { new Grid { Width = 82, Height = 82, FlowDirection = FlowDirection.LeftToRight, Children = { _ring, _percent } } }, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Flow.SetPart(ring, true);
            _icon.SetResourceReference(IconElement.ForegroundProperty, "IconBrush");
            DockPanel.SetDock(ring, Dock.Right);
            DockPanel.SetDock(_icon, Dock.Left);
            Child = new DockPanel { Children = { ring, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new DockPanel { Children = { _icon, new Steady { Child = _title, VerticalAlignment = VerticalAlignment.Center } } }, new Steady { Child = _value }, new Steady { Child = _text } } } } };
        }
    }

    /// <summary>One line of a FactCard. A lead stands alone, in the colour of the app; a secret is hidden until the eye of the card is pressed.</summary>
    public sealed class Fact
    {
        public string Name, Value;
        public bool Secret;
        public Fact(string name, string value, bool secret = false) => (Name, Value, Secret) = (name, value, secret);
    }

    /// <summary>What is known about one part of the computer, line by line.</summary>
    public sealed class FactCard : Card
    {
        private readonly Tile _tile = new Tile { Margin = new Thickness(0, 0, 14, 0) };
        private readonly TextBlock _title = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        private readonly Grid _lines = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        private readonly Button _eye = new Button { VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        private readonly FontIcon _eyeIcon = new FontIcon { FontSize = 16 };
        private Fact[] _facts = new Fact[0];
        private bool _open;
        /// <summary>The eye was pressed and the secrets show now.</summary>
        public event Action Opened;

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(FactCard), new PropertyMetadata("", (d, e) => ((FactCard)d)._title.Text = (string)e.NewValue));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public FontIconData Icon { get => _tile.Icon; set => _tile.Icon = value; }

        public FactCard()
        {
            _eye.SetResourceReference(StyleProperty, "IconButton");
            _eye.Content = _eyeIcon;
            _eye.Click += (s, e) => { _open = !_open; Draw(); if (_open) Opened?.Invoke(); };
            Flow.SetPart(_eye, true);
            _lines.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _lines.ColumnDefinitions.Add(new ColumnDefinition());
            DockPanel.SetDock(_tile, Dock.Left);
            DockPanel.SetDock(_eye, Dock.Right);
            Child = new StackPanel { Children = { new DockPanel { Children = { _tile, _eye, _title } }, _lines } };
        }

        public void Show(params Fact[] facts) { _facts = Array.FindAll(facts, f => !string.IsNullOrEmpty(f?.Value)); Draw(); }

        /// <summary>The values have changed, such as a temperature; the lines are the same.</summary>
        public void Again() { for (int i = 0; i < _facts.Length; i++) ((TextBlock)_lines.Children[i * 2 + 1]).Text = Shown(_facts[i]); }
        private string Shown(Fact f) => f.Secret && !_open ? "\u200E••••••••\u200E" : f.Value;

        private void Draw()
        {
            _eye.Visibility = Array.Exists(_facts, f => f.Secret) ? Visibility.Visible : Visibility.Collapsed;
            _eyeIcon.Icon = _open ? SegoeFluentIcons.Hide : SegoeFluentIcons.View;
            _eye.ToolTip = Look.Text(_open ? "Eye_Close" : "Eye_Open");
            System.Windows.Automation.AutomationProperties.SetName(_eye, (string)_eye.ToolTip + " " + Title);
            _lines.Children.Clear();
            _lines.RowDefinitions.Clear();
            for (int i = 0; i < _facts.Length; i++)
            {
                var f = _facts[i];
                bool lead = f.Name == null;
                _lines.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var name = new TextBlock { Text = f.Name ?? "", Margin = new Thickness(0, 3, 18, 3), TextWrapping = TextWrapping.NoWrap };
                name.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                var value = new TextBlock { Text = Shown(f), Margin = new Thickness(0, lead && i > 0 ? 12 : 3, 0, 3), TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = lead ? FontWeights.SemiBold : FontWeights.Normal, FontSize = lead ? 14.5 : 14 };
                if (!f.Secret && f.Value.Length > 22) value.ToolTip = f.Value;
                value.SetResourceReference(TextBlock.ForegroundProperty, lead ? "BrandBrush" : "TextBrush");
                Grid.SetRow(name, i);
                Grid.SetRow(value, i);
                if (lead) Grid.SetColumnSpan(value, 2); else Grid.SetColumn(value, 1);
                _lines.Children.Add(name);
                _lines.Children.Add(value);
            }
        }
    }

    /// <summary>
    /// The panel under a page that does long work: what happens now, how far it is, how long it takes, and its buttons.
    /// The clock runs only while the work does.
    /// </summary>
    [ContentProperty(nameof(Buttons))]
    public sealed class JobPanel : Card
    {
        private readonly TextBlock _status = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, _percent = new TextBlock { FontWeight = FontWeights.Bold }, _facts = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _clock = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 20, 0), MinWidth = 64 };
        private readonly Bar _bar = new Bar { Height = 8, Margin = new Thickness(0, 9, 0, 9) };
        private readonly StackPanel _buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        private readonly DispatcherTimer _tick = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();

        public UIElementCollection Buttons => _buttons.Children;
        public string Status { set => _status.Text = value; }
        public string Facts { set => _facts.Text = value; }
        public double Percent { set { _far = value > 0; Shape(); _bar.Show(value); _percent.Text = "\u200E" + value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%\u200E"; } }

        public JobPanel()
        {
            Padding = new Thickness(20, 14, 20, 14);
            _facts.SetResourceReference(StyleProperty, "Muted");
            _percent.SetResourceReference(TextBlock.ForegroundProperty, "BrandBrush");
            var picture = _picture;
            Fresh();
            Flow.SetPart(_percent, true);
            Flow.SetPart(_buttons, true);
            DockPanel.SetDock(_percent, Dock.Right);
            DockPanel.SetDock(_buttons, Dock.Right);
            DockPanel.SetDock(picture, Dock.Left);
            DockPanel.SetDock(_clock, Dock.Left);
            _buttons.Margin = new Thickness(24, 0, 0, 0);
            Child = new DockPanel { Children = { _buttons, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new DockPanel { Children = { _percent, _status } }, _bar, new DockPanel { Children = { picture, _clock, _facts } } } } } };
            _more = new UIElement[] { _bar, _percent, picture, _clock };
            _tick.Tick += (s, e) => Clock();
            Percent = 0;
            Clock();
        }

        /// <summary>Before the work there is no time and no share of it to show, only what is chosen.</summary>
        private void Shape() { foreach (var part in _more) part.Visibility = _far || _tick.IsEnabled ? Visibility.Visible : Visibility.Collapsed; _facts.Margin = new Thickness(0, _far || _tick.IsEnabled ? 0 : 3, 0, 0); }
        private readonly UIElement[] _more;
        private bool _far;

        public void Start() { Fresh(); _watch.Restart(); _tick.Start(); Shape(); Clock(); }
        public void Stop() { _watch.Stop(); _tick.Stop(); Clock(); }

        private readonly FontIcon _picture = new FontIcon { Icon = SegoeFluentIcons.Recent, FontSize = 16, VerticalAlignment = VerticalAlignment.Center };

        /// <summary>The end is plain to see: a full green line and a tick if all went well, amber if not.</summary>
        public void Finish(int good, int all)
        {
            Stop();
            var hue = good == all && all > 0 ? Hue.Green : Hue.Amber;
            _bar.Hue = hue;
            _picture.Icon = hue == Hue.Green ? SegoeFluentIcons.Completed : SegoeFluentIcons.Warning;
            _picture.SetResourceReference(IconElement.ForegroundProperty, "Hue_" + hue);
            _percent.SetResourceReference(TextBlock.ForegroundProperty, "Hue_" + hue);
        }

        private void Fresh()
        {
            _bar.Hue = Hue.Accent;
            _picture.Icon = SegoeFluentIcons.Recent;
            _picture.SetResourceReference(IconElement.ForegroundProperty, "BrandBrush");
            _percent.SetResourceReference(TextBlock.ForegroundProperty, "BrandBrush");
        }

        /// <summary>It comes up from below when there is something to do with it, and leaves the whole page to the list when there is not.</summary>
        public void Present(bool on)
        {
            if (on == IsEnabled && Visibility == Visibility.Visible) return;
            bool first = Visibility != Visibility.Visible;
            Visibility = Visibility.Visible;
            IsEnabled = IsHitTestVisible = on;
            if (!(RenderTransform is TranslateTransform shift) || shift.IsFrozen) RenderTransform = shift = new TranslateTransform();
            if (first) { Opacity = on ? 1 : 0; return; }
            if (on) { shift.BeginAnimation(TranslateTransform.YProperty, null); shift.Y = 14; }
            Look.Move(this, OpacityProperty, on ? 1 : 0, 160);
            Look.Move(shift, TranslateTransform.YProperty, on ? 0 : 14, 160, true);
        }

        private void Clock() => _clock.Text = "\u200E" + _watch.Elapsed.ToString(@"hh\:mm\:ss") + "\u200E";
    }

    /// <summary>Rows on one card with a thin line between them, as in a list of settings.</summary>
    [ContentProperty(nameof(Rows))]
    public sealed class Lines : Card
    {
        private sealed class Stack : Panel
        {
            private readonly List<double> _lines = new List<double>();
            public Stack() => Look.ColorsChanged += InvalidateVisual;

            protected override Size MeasureOverride(Size space)
            {
                double y = 0;
                foreach (UIElement child in InternalChildren) { child.Measure(new Size(space.Width, double.PositiveInfinity)); y += child.DesiredSize.Height; }
                return new Size(double.IsInfinity(space.Width) ? 600 : 0, y);
            }

            protected override Size ArrangeOverride(Size size)
            {
                double y = 0;
                _lines.Clear();
                foreach (UIElement child in InternalChildren)
                {
                    if (child.Visibility == Visibility.Collapsed) continue;
                    if (y > 0) _lines.Add(y);
                    child.Arrange(new Rect(0, y, size.Width, child.DesiredSize.Height));
                    y += child.DesiredSize.Height;
                }
                InvalidateVisual();
                return size;
            }

            protected override void OnRender(DrawingContext dc)
            {
                var brush = (Brush)TryFindResource("LineBrush");
                foreach (double y in _lines) dc.DrawRectangle(brush, null, new Rect(18, Look.Pixel(y), Math.Max(0, ActualWidth - 36), 1 / Look.Scale));
            }
        }

        private readonly Stack _stack = new Stack();
        public UIElementCollection Rows => _stack.Children;
        public Lines() { Padding = new Thickness(0, 4, 0, 4); Radius = 14; Child = _stack; }
    }
}
