using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Dreams.Controls
{
    /// <summary>The ground of a ready set: flat, in the colour of its own, with rings that go out from its picture.</summary>
    public sealed class SetGround : Card
    {
        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(SetGround), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        /// <summary>Where the middle of the picture is, from the start of the card.</summary>
        public double Middle { get; set; }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (Ink == null) return;
            dc.PushClip(Shape);
            for (int i = 0; i < 5; i++)
            {
                dc.PushOpacity(0.2 - i * 0.036);
                dc.DrawEllipse(null, new Pen(Ink, 1.25), new Point(Middle, ActualHeight / 2), 42 + i * 21, 42 + i * 21);
                dc.Pop();
            }
            dc.Pop();
        }
    }

    /// <summary>The picture of a ready set, drawn by us in tones of one colour, so it is sharp in every size and fits light and dark.</summary>
    public sealed class SetArt : FrameworkElement
    {
        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(SetArt), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }

        /// <summary>From the deepest tone to nearly white; Warm is the one spot of another colour.</summary>
        private enum Tone { Deep, Main, Soft, Pale, Warm }

        private struct Part { public Geometry Shape; public Tone Tone; public double Line; }
        private static Part Fill(Tone tone, string shape) => new Part { Tone = tone, Shape = Read(shape) };
        private static Part Line(Tone tone, double line, string shape) => new Part { Tone = tone, Line = line, Shape = Read(shape) };
        private static Geometry Read(string shape) { var g = Geometry.Parse(shape); g.Freeze(); return g; }
        private static string Box(double x, double y, double w, double h, double r) => FormattableString.Invariant($"M{x + r},{y} h{w - 2 * r} a{r},{r} 0 0 1 {r},{r} v{h - 2 * r} a{r},{r} 0 0 1 {-r},{r} h{2 * r - w} a{r},{r} 0 0 1 {-r},{-r} v{2 * r - h} a{r},{r} 0 0 1 {r},{-r} z ");
        private static string Dot(double x, double y, double r) => FormattableString.Invariant($"M{x - r},{y} a{r},{r} 0 1 1 {2 * r},0 a{r},{r} 0 1 1 {-2 * r},0 z ");

        /// <summary>Each on a field of 48 by 48.</summary>
        private static readonly Dictionary<string, Part[]> All = new Dictionary<string, Part[]>
        {
            // A game pad
            ["Games"] = new[]
            {
                Fill(Tone.Deep, Box(9, 9, 11, 9, 4) + Box(28, 9, 11, 9, 4)),
                Fill(Tone.Main, "M14,12 h20 a11,11 0 0 1 10.7,8.5 l2.4,11.2 a5.9,5.9 0 0 1 -10.2,5.2 L32.4,32 h-16.8 l-4.5,4.9 a5.9,5.9 0 0 1 -10.2,-5.2 l2.4,-11.2 A11,11 0 0 1 14,12 z"),
                Fill(Tone.Pale, "M12.4,17.5 h3.2 v3.4 h3.4 v3.2 h-3.4 v3.4 h-3.2 v-3.4 h-3.4 v-3.2 h3.4 z"),
                Fill(Tone.Pale, Dot(34, 18.6, 1.9) + Dot(30, 22.5, 1.9) + Dot(38, 22.5, 1.9)),
                Fill(Tone.Warm, Dot(34, 26.4, 1.9)),
            },
            // A report with its numbers
            ["Office"] = new[]
            {
                Fill(Tone.Deep, Box(5, 4, 27, 34, 4.5)),
                Fill(Tone.Pale, Box(14, 9, 29, 35, 4.5)),
                Fill(Tone.Main, Box(19, 14.5, 12, 3.4, 1.7)),
                Fill(Tone.Soft, Box(19, 20.6, 19, 2.6, 1.3)),
                Fill(Tone.Soft, Box(19.5, 32, 4.6, 7, 1.4)),
                Fill(Tone.Main, Box(26.2, 27, 4.6, 12, 1.4)),
                Fill(Tone.Warm, Box(32.9, 29.5, 4.6, 9.5, 1.4)),
            },
            // Windows over each other
            ["Windows"] = new[]
            {
                Fill(Tone.Deep, Box(2, 5, 29, 23, 4.5)),
                Fill(Tone.Main, Box(9, 12, 29, 23, 4.5)),
                Fill(Tone.Pale, Box(16, 19, 30, 24, 4.5)),
                Fill(Tone.Soft, "M20.5,19 h21 a4.5,4.5 0 0 1 4.5,4.5 v2.7 h-30 v-2.7 a4.5,4.5 0 0 1 4.5,-4.5 z"),
                Fill(Tone.Warm, Dot(20.8, 22.7, 1.4)),
                Fill(Tone.Main, Dot(25.2, 22.7, 1.4)),
                Fill(Tone.Soft, Box(20.5, 30, 9, 8.6, 1.8) + Box(32, 30, 9.6, 3, 1.5) + Box(32, 35.2, 6.4, 3, 1.5)),
            },
            // A shield with a lock
            ["Privacy"] = new[]
            {
                Fill(Tone.Main, "M24,2.5 C29,6.4 35,8.3 41.5,8.6 V22.5 C41.5,33.6 34.6,41.4 24,45.5 C13.4,41.4 6.5,33.6 6.5,22.5 V8.6 C13,8.3 19,6.4 24,2.5 z"),
                Fill(Tone.Deep, "M24,2.5 C29,6.4 35,8.3 41.5,8.6 V22.5 C41.5,33.6 34.6,41.4 24,45.5 z"),
                Line(Tone.Pale, 2.8, "M19,21.5 v-3.7 a5,5 0 0 1 10,0 v3.7"),
                Fill(Tone.Pale, Box(15.6, 21, 16.8, 13, 3.4)),
                Fill(Tone.Warm, Dot(24, 26.4, 2.1)),
                Line(Tone.Warm, 1.9, "M24,27 v3.4"),
            },
            // A rocket: an old computer gets going again
            ["Light"] = new[]
            {
                Fill(Tone.Warm, "M31.6,16.4 z M9.5,38.5 C8.2,34.6 10,30.6 14.2,29.6 L18.4,33.8 C17.4,38 13.4,39.8 9.5,38.5 z"),
                Fill(Tone.Deep, "M19.5,17 L9.6,19.4 C8.2,19.8 7.4,21 7.7,22.4 L15,26.5 z M31,28.5 L28.6,38.4 C28.2,39.8 27,40.6 25.6,40.3 L21.5,33 z"),
                Fill(Tone.Pale, "M43.2,4.8 C44.2,16 39.6,26.4 23.6,35.6 L12.4,24.4 C21.6,8.4 32,3.8 43.2,4.8 z"),
                Fill(Tone.Main, "M43.2,4.8 C43.7,9.6 43.1,14.2 41,18.4 L29.6,7 C33.8,4.9 38.4,4.3 43.2,4.8 z"),
                Fill(Tone.Main, Dot(27.6, 20.4, 4.6)),
                Fill(Tone.Soft, Dot(27.6, 20.4, 2.4)),
                Line(Tone.Soft, 2.2, "M4.5,31.5 L8,28 M16.5,43.5 L20,40"),
            },
            // A page of code
            ["Code"] = new[]
            {
                Fill(Tone.Deep, Box(3, 6, 42, 36, 6)),
                Fill(Tone.Main, "M9,6 h30 a6,6 0 0 1 6,6 v3.4 h-42 v-3.4 a6,6 0 0 1 6,-6 z"),
                Fill(Tone.Warm, Dot(9.4, 10.8, 1.6)),
                Fill(Tone.Pale, Dot(14.4, 10.8, 1.6) + Dot(19.4, 10.8, 1.6)),
                Line(Tone.Pale, 3, "M16.5,22.5 L10.5,28.5 L16.5,34.5 M31.5,22.5 L37.5,28.5 L31.5,34.5"),
                Line(Tone.Warm, 3, "M26.6,21.4 L21.4,35.6"),
            },
        };

        private readonly Part[] _parts;

        public SetArt(string key)
        {
            _parts = All[key];
            FlowDirection = FlowDirection.LeftToRight; // a picture does not turn round in an Arabic page
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!(Ink is SolidColorBrush ink)) return;
            Color c = ink.Color;
            Brush Of(Tone tone)
            {
                Color to = tone == Tone.Deep ? Color.FromRgb(20, 24, 40) : Colors.White;
                double part = tone == Tone.Deep ? 0.36 : tone == Tone.Soft ? 0.42 : tone == Tone.Pale ? 0.86 : 0;
                Color own = tone == Tone.Warm ? Color.FromRgb(0xF2, 0xA6, 0x5A) : Color.FromRgb((byte)(c.R + (to.R - c.R) * part), (byte)(c.G + (to.G - c.G) * part), (byte)(c.B + (to.B - c.B) * part));
                return new SolidColorBrush(own);
            }
            dc.PushTransform(new ScaleTransform(ActualWidth / 48, ActualHeight / 48));
            foreach (var p in _parts)
                if (p.Line == 0) dc.DrawGeometry(Of(p.Tone), null, p.Shape);
                else dc.DrawGeometry(null, new Pen(Of(p.Tone), p.Line) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, p.Shape);
            dc.Pop();
        }
    }
}
