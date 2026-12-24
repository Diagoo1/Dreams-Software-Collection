using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Dreams.Controls
{
    /// <summary>A ring that shows 0 to 100.</summary>
    public sealed class Ring : FrameworkElement
    {
        private const double Thickness = 9;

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

    /// <summary>The fine lines of the banner. They stand still, so they cost nothing after they are drawn.</summary>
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

    public sealed class Waves : FrameworkElement
    {
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Waves), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            double x = ActualWidth / 600, y = ActualHeight / 120;
            var pen = new Pen(Stroke, 1.3);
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
