using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Dreams.Controls
{
    /// <summary>A ring made of parts, each in its tone. What is chosen stays bright and the rest steps back. For a job it is one plain line from 0 to 100.</summary>
    public sealed class Donut : FrameworkElement
    {
        private static readonly DependencyProperty BlendProperty = DependencyProperty.Register("Blend", typeof(double), typeof(Donut), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
        // First how far it is drawn and how much is chosen at all, then the share of each part, then how much of each part is chosen
        private double[] _from = new double[2], _to = new double[2];
        private string _plain;
        private double _thickness = 11;
        public double Thickness { get => _thickness; set { _thickness = value; InvalidateVisual(); } }

        public Donut() { FlowDirection = FlowDirection.LeftToRight; Look.ColorsChanged += InvalidateVisual; }

        private double[] Now() { double part = (double)GetValue(BlendProperty); return _to.Select((t, i) => _from[i] + (t - _from[i]) * part).ToArray(); }

        /// <summary>Parts of a whole. Drawn is 0 to 100: while something is still counted, the ring is not closed yet.</summary>
        public void Show(double[] parts, double[] chosen, double drawn)
        {
            double all = parts.Sum();
            var to = new double[2 + parts.Length * 2];
            to[0] = all > 0 ? drawn / 100 : 0;
            to[1] = chosen.Sum() > 0 ? 1 : 0;
            for (int i = 0; i < parts.Length; i++) { to[2 + i] = all > 0 ? parts[i] / all : 0; to[2 + parts.Length + i] = parts[i] > 0 ? Math.Min(1, chosen[i] / parts[i]) : 0; }
            Go(to, null);
        }

        /// <summary>One line in one colour.</summary>
        public void Show(double percent, string brush) => Go(new[] { percent / 100, 0, 1.0, 0 }, brush);

        private void Go(double[] to, string plain)
        {
            if (plain == _plain && to.SequenceEqual(_to)) return;
            var now = Now();
            if (now.Length != to.Length) { var fit = (double[])to.Clone(); fit[0] = now[0]; now = fit; } // another kind of ring: it goes on from the same place
            // A ring that was empty grows; its parts do not slide in from nothing
            if (now[0] <= 0) { now = (double[])to.Clone(); now[0] = 0; }
            (_from, _to, _plain) = (now, to, plain);
            BeginAnimation(BlendProperty, null);
            SetValue(BlendProperty, 0.0);
            Look.Move(this, BlendProperty, 1, 260);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double r = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2;
            if (r <= 0) return;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            dc.DrawEllipse(null, new Pen((Brush)FindResource("TrackBrush"), Thickness), center, r, r);
            var v = Now();
            int n = (v.Length - 2) / 2;
            double at = 0;
            int seen = Enumerable.Range(0, n).Count(i => v[2 + i] * v[0] > 0.004);
            for (int i = 0; i < n; i++)
            {
                double share = v[2 + i] * v[0];
                if (share <= 0.004) { at += share; continue; }
                var brush = (Brush)FindResource(_plain ?? "Step_" + i % Paint.Steps);
                double gap = seen > 1 ? Math.Min(0.006, share / 3) : 0, from = at + gap, wide = share - 2 * gap;
                if (_plain != null) Arc(brush, 1, 0, share, PenLineCap.Round);
                else
                {
                    Arc(brush, 1 - 0.75 * v[1], from, wide, PenLineCap.Flat);
                    if (v[1] > 0 && v[2 + n + i] > 0) Arc(brush, v[1], from, wide * v[2 + n + i], PenLineCap.Flat);
                }
                at += share;
            }

            void Arc(Brush brush, double opacity, double from, double wide, PenLineCap cap)
            {
                if (wide <= 0) return;
                var pen = new Pen(brush, Thickness) { StartLineCap = cap, EndLineCap = cap };
                dc.PushOpacity(opacity);
                if (wide > 0.999) dc.DrawEllipse(null, pen, center, r, r);
                else
                {
                    Point On(double part) => new Point(center.X + r * Math.Sin(part * 2 * Math.PI), center.Y - r * Math.Cos(part * 2 * Math.PI));
                    var line = new StreamGeometry();
                    using (var g = line.Open()) { g.BeginFigure(On(from), false, false); g.ArcTo(On(from + wide), new Size(r, r), 0, wide > 0.5, SweepDirection.Clockwise, true, false); }
                    dc.DrawGeometry(null, pen, line);
                }
                dc.Pop();
            }
        }
    }

    /// <summary>
    /// Cards of different heights in as many columns as fit, each new one in the shortest column, so no holes stay between them.
    /// Once shared out they keep their columns until there are others to show or another number of columns.
    /// </summary>
    public sealed class Blocks : System.Windows.Controls.Panel
    {
        public double Least { get; set; } = 330;
        public double Gap { get; set; } = 12;
        public int Most { get; set; } = 4;
        private Rect[] _places = new Rect[0];
        private int[] _columns = new int[0];
        private int _count;
        private double _all;

        public Blocks()
        {
            void Again() { if (Look.Fits(_all, Least, Gap, Most) != _count) InvalidateMeasure(); }
            Loaded += (s, e) => { Look.RoomChanged -= Again; Look.RoomChanged += Again; Again(); };
            Unloaded += (s, e) => Look.RoomChanged -= Again;
        }

        /// <summary>Other things are in the cards now: they are shared out anew.</summary>
        public void Share() { _count = 0; InvalidateMeasure(); }

        protected override Size MeasureOverride(Size space)
        {
            double all = double.IsInfinity(space.Width) ? 1000 : space.Width;
            _all = all;
            int count = Look.Fits(all, Least, Gap, Most);
            bool anew = count != _count || _columns.Length != InternalChildren.Count;
            if (anew) _columns = new int[InternalChildren.Count];
            _count = count;
            double wide = Math.Floor((all - Gap * (count - 1)) / count);
            var ends = new double[count];
            _places = new Rect[InternalChildren.Count];
            for (int i = 0; i < _places.Length; i++)
            {
                var child = InternalChildren[i];
                if (child.Visibility == Visibility.Collapsed) continue;
                child.Measure(new Size(wide, double.PositiveInfinity));
                int to = anew ? _columns[i] = Array.IndexOf(ends, ends.Min()) : _columns[i];
                _places[i] = new Rect(to * (wide + Gap), ends[to], wide, child.DesiredSize.Height);
                ends[to] += child.DesiredSize.Height + Gap;
            }
            return new Size(double.IsInfinity(space.Width) ? all : 0, Math.Max(0, ends.Max() - Gap));
        }

        protected override Size ArrangeOverride(Size size)
        {
            for (int i = 0; i < InternalChildren.Count; i++) if (InternalChildren[i].Visibility != Visibility.Collapsed) InternalChildren[i].Arrange(_places[i]);
            return size;
        }
    }
}
