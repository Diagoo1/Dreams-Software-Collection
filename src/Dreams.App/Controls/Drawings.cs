using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Dreams.Controls
{
    /// <summary>A ring that shows 0 to 100.</summary>
    public sealed class Ring : FrameworkElement
    {
        public double Thickness { get; set; } = 9;

        public static readonly DependencyProperty ShownProperty = Register<double>(nameof(Shown));
        public static readonly DependencyProperty StrokeProperty = Register<Brush>(nameof(Stroke));
        public static readonly DependencyProperty TrackProperty = Register<Brush>(nameof(Track));

        public double Shown { get => (double)GetValue(ShownProperty); set => SetValue(ShownProperty, value); }
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
        public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

        private static DependencyProperty Register<T>(string name) => DependencyProperty.Register(name, typeof(T), typeof(Ring), new FrameworkPropertyMetadata(default(T), FrameworkPropertyMetadataOptions.AffectsRender));

        public void Show(double value)
        {
            double from = Shown;
            BeginAnimation(ShownProperty, null);
            Shown = value;
            if (Look.CanMove && Math.Abs(from - value) >= 1)
                BeginAnimation(ShownProperty, new DoubleAnimation(from, value, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
        }

        protected override void OnRender(DrawingContext dc)
        {
            double r = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2;
            if (r <= 0) return;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            dc.DrawEllipse(null, new Pen(Track, Thickness), center, r, r);
            double part = Math.Max(0, Math.Min(0.9999, Shown / 100));
            if (part < 0.005) return;
            double angle = part * 2 * Math.PI;
            var arc = new StreamGeometry();
            using (var g = arc.Open())
            {
                g.BeginFigure(new Point(center.X, center.Y - r), false, false);
                g.ArcTo(new Point(center.X + r * Math.Sin(angle), center.Y - r * Math.Cos(angle)), new Size(r, r), 0, part > 0.5, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, new Pen(Stroke, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
        }
    }

    /// <summary>
    /// Keeps a drawing as a picture, so that what moves over it or with it does not draw it again in every frame.
    /// Without a graphics card this is most of the work. Not for text: letters are drawn best by themselves.
    /// </summary>
    internal static class Kept
    {
        public static readonly DependencyProperty DrawingProperty = DependencyProperty.RegisterAttached("Drawing", typeof(bool), typeof(Kept), new PropertyMetadata(false, (d, e) =>
        {
            var element = (FrameworkElement)d;
            // The picture has as many points as the screen shows, also after the window has grown
            element.LayoutUpdated += (s, a) =>
            {
                if (!element.IsVisible) return;
                double scale = Look.Scale;
                if (element.CacheMode is BitmapCache now && now.RenderAtScale == scale) return;
                element.CacheMode = new BitmapCache(scale) { SnapsToDevicePixels = true };
            };
        }));
        public static bool GetDrawing(DependencyObject d) => (bool)d.GetValue(DrawingProperty);
        public static void SetDrawing(DependencyObject d, bool value) => d.SetValue(DrawingProperty, value);
    }

    /// <summary>For what moves without end: it moves only while it can be seen and the window is in use.</summary>
    internal static class Awake
    {
        public static void Follow(FrameworkElement what, Action<bool> run)
        {
            Window window = null;
            bool on = false;
#if MEASURE
            bool Used(Window w) => w.IsActive || Program.Option("--awake") != null; // the desktop of the tests has no window in use
#else
            bool Used(Window w) => w.IsActive;
#endif
            void Check()
            {
                bool now = what.IsVisible && Look.CanMove && window != null && Used(window) && window.WindowState != WindowState.Minimized;
                if (now != on) run(on = now);
            }
            what.IsVisibleChanged += (s, e) => Check();
            what.Loaded += (s, e) =>
            {
                if (window == null && (window = Window.GetWindow(what)) != null) { window.StateChanged += (a, b) => Check(); window.Activated += (a, b) => Check(); window.Deactivated += (a, b) => Check(); }
                Check();
            };
        }
    }

    /// <summary>
    /// The ring around the picture of the designer, with a light that runs round in five seconds.
    /// The circle itself stands still and only its colours turn, so its edge stays smooth.
    /// </summary>
    public sealed class TurningRing : FrameworkElement
    {
        private const double Side = 116, Thick = 5;
        private readonly RotateTransform _turn = new RotateTransform(0, 0.5, 0.5);

        public TurningRing()
        {
            Width = Height = Side;
            IsHitTestVisible = false;
            Look.ColorsChanged += InvalidateVisual;
            Awake.Follow(this, on =>
            {
                double from = _turn.Angle % 360;
                _turn.BeginAnimation(RotateTransform.AngleProperty, null);
                _turn.Angle = from;
                if (!on) return;
                var turn = new DoubleAnimation(from, from + 360, TimeSpan.FromSeconds(5)) { RepeatBehavior = RepeatBehavior.Forever };
                Timeline.SetDesiredFrameRate(turn, 60); // a fast screen would draw it 165 times a second, for nothing
                _turn.BeginAnimation(RotateTransform.AngleProperty, turn);
            });
        }

        protected override void OnRender(DrawingContext dc)
        {
            var main = (LinearGradientBrush)FindResource("MainBrush");
            Color a = main.GradientStops[0].Color, b = main.GradientStops[1].Color, light = Look.IsDark ? Colors.White : b;
            var stops = new GradientStopCollection { new GradientStop(b, 0), new GradientStop(a, 0.6), new GradientStop(a, 0.86), new GradientStop(light, 1) };
            var colours = new LinearGradientBrush(stops, new Point(0, 0.5), new Point(1, 0.5)) { RelativeTransform = _turn };
            dc.DrawEllipse(null, new Pen(colours, Thick), new Point(Side / 2, Side / 2), (Side - Thick) / 2, (Side - Thick) / 2);
        }
    }

    /// <summary>A heart that beats: two quick beats, then a rest, like a real one.</summary>
    public sealed class Heart : FrameworkElement
    {
        internal static readonly Geometry Shape = Geometry.Parse("M12,21.3 L10.6,20 C5.4,15.4 2,12.3 2,8.5 C2,5.4 4.4,3 7.5,3 C9.2,3 10.9,3.8 12,5.1 C13.1,3.8 14.8,3 16.5,3 C19.6,3 22,5.4 22,8.5 C22,12.3 18.6,15.4 13.4,20 Z");
        internal static readonly Brush Red = new LinearGradientBrush(Color.FromRgb(0xFB, 0x71, 0x85), Color.FromRgb(0xE1, 0x1D, 0x48), new Point(0, 0), new Point(1, 1));
        private readonly ScaleTransform _beat = new ScaleTransform(1, 1, 12, 12.15);

        static Heart() { Shape.Freeze(); Red.Freeze(); }

        public Heart()
        {
            IsHitTestVisible = false;
            var beat = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            foreach (var (at, size) in new[] { (0.0, 1.0), (0.14, 1.22), (0.28, 1.0), (0.42, 1.14), (0.62, 1.0), (1.7, 1.0) }) beat.KeyFrames.Add(new LinearDoubleKeyFrame(size, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at))));
            Timeline.SetDesiredFrameRate(beat, 60);
            beat.Freeze();
            Awake.Follow(this, on =>
            {
                _beat.BeginAnimation(ScaleTransform.ScaleXProperty, on ? beat : null);
                _beat.BeginAnimation(ScaleTransform.ScaleYProperty, on ? beat : null);
            });
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(ActualWidth / 24, ActualHeight / 24));
            dc.PushTransform(_beat);
            dc.DrawGeometry(Red, null, Shape);
            dc.Pop();
            dc.Pop();
        }
    }

    /// <summary>The fine lines of the banner. They stand still, so they cost nothing after they are drawn.</summary>
    public sealed class Waves : FrameworkElement
    {
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Waves), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

        protected override void OnRender(DrawingContext dc) => Draw(dc, Stroke, ActualWidth, ActualHeight);

        internal static void Draw(DrawingContext dc, Brush stroke, double width, double height)
        {
            double x = width / 600, y = height / 120;
            var pen = new Pen(stroke, 1.3);
            for (int k = 0; k < 10; k++)
            {
                Point P(double px, double py) => new Point(px * x, py * y);
                var line = new StreamGeometry();
                using (var g = line.Open())
                {
                    g.BeginFigure(P(0, 60 + k * 5), false, false);
                    g.BezierTo(P(120, 10 + k * 9), P(220, 120 - k * 2), P(330, 52 + k * 7), true, true);
                    g.BezierTo(P(440, -16 + k * 16), P(520, 8 + k * 11), P(600, 62 + k * 3), true, true);
                }
                dc.PushOpacity(0.7 - k * 0.062);
                dc.DrawGeometry(null, pen, line);
                dc.Pop();
            }
        }
    }
}
