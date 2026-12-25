using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Dreams.Controls
{
    /// <summary>
    /// The first thing the app shows: its stars, its name, and small at the foot the line of its maker, with a heart that beats. The pages are made ready behind it meanwhile.
    /// It is drawn by a thread of its own, so it moves evenly while the window is busy with the pages. Every moment is worked out from one clock.
    /// </summary>
    public sealed class Welcome : FrameworkElement
    {
        private const int Signed = 1350, Played = 1900, Resting = 1100, Longest = 5000;
        private readonly HostVisual _host = new HostVisual();
        private readonly Scene _scene;
        private readonly Brush _ground;
        private readonly DispatcherTimer _clock = new DispatcherTimer();
        private readonly Stopwatch _since = new Stopwatch();
        private readonly bool _moves = Look.CanMove;
        private bool _ready, _leaving;

        /// <summary>It is over, and can be taken off the window.</summary>
        public event Action Gone;
        /// <summary>Everything stands. What costs work can begin now without a frame being lost.</summary>
        public event Action Calm;
        /// <summary>It begins to go, maybe early: whatever is behind it must be there now.</summary>
        public event Action Going;

        public Welcome()
        {
            FlowDirection = FlowDirection.LeftToRight;
            _ground = Brush("WindowBrush");
            _scene = new Scene(_host, _moves)
            {
                Ground = _ground, Main = Brush("MainBrush"), Text = Brush("TextBrush"), Muted = Brush("MutedBrush"), Track = Brush("TrackBrush"), Accent = ((SolidColorBrush)Brush("BrandBrush")).Color, Dark = Look.IsDark,
                Sharp = Look.Scale, Made = Look.Text("About_Made"), By = Look.Text("About_By"), Name = Look.Text("About_Name"), Right = Look.Direction == FlowDirection.RightToLeft,
                Failed = () => Dispatcher.BeginInvoke(new Action(End)),
            };
            AddVisualChild(_host);
            _scene.Open();
            _clock.Interval = TimeSpan.FromMilliseconds(50);
            _clock.Tick += (s, e) => { long t = _since.ElapsedMilliseconds; if (t >= Signed) Settle(); if (_ready && t >= (_moves ? Played : Resting) || t >= Longest) Leave(); };
        }

        private static Brush Brush(string key) { var b = ((Brush)Application.Current.FindResource(key)).CloneCurrentValue(); b.Freeze(); return b; }

        /// <summary>The window is on the screen now.</summary>
        public void Begin()
        {
            _scene.Do(_scene.Begin);
#if MEASURE
            if (Program.Option("--welcome") is string at && at != "play") { _scene.Do(() => _scene.Hold(int.Parse(at))); return; } // one moment of it, for a picture
#endif
            if (!_moves) Settle();
            _since.Start();
            _clock.Start();
        }

        private bool _calm;
        private void Settle() { if (_calm) return; _calm = true; Calm?.Invoke(); }

        /// <summary>How much of the app is ready, from 0 to 1.</summary>
        public void Show(double part) { _scene.Do(() => _scene.Part = part); if (part >= 1) _ready = true; }

        /// <summary>It goes by itself; a key or a press sends it away at once.</summary>
        public void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            _clock.Stop();
            Going?.Invoke();
            InvalidateVisual(); // from here on only the scene covers the page, and the scene fades
            if (_moves) AfterFrames(3, () => _scene.Do(() => _scene.Fade(() => Dispatcher.BeginInvoke(new Action(End)))));
            else End();
        }

        /// <summary>Does something when this many frames have gone to the screen. A frame that takes long is waited for.</summary>
        internal static void AfterFrames(int count, Action what)
        {
            EventHandler tick = null;
            tick = (s, e) => { if (--count > 0) return; CompositionTarget.Rendering -= tick; what(); };
            CompositionTarget.Rendering += tick;
        }

        private bool _ended;
        private void End() { if (_ended) return; _ended = _leaving = true; _clock.Stop(); Going?.Invoke(); _scene.Close(); Gone?.Invoke(); Settle(); }

        /// <summary>The window closes in the middle of it.</summary>
        public void Stop() => _scene.Close();

        protected override void OnMouseDown(System.Windows.Input.MouseButtonEventArgs e) { e.Handled = true; Leave(); }
        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _host;
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => _leaving ? null : new PointHitTestResult(this, p.HitPoint);
        protected override Size ArrangeOverride(Size size) { double sharp = Look.Scale; _scene.Do(() => { _scene.Sharp = sharp; _scene.Place(size); }); return size; }
        protected override void OnRender(DrawingContext dc) { if (!_leaving) dc.DrawRectangle(_ground, null, new Rect(RenderSize)); }

        /// <summary>One thing in the picture: it is drawn once, and then only its place, size and clearness change.</summary>
        private sealed class Part : DrawingVisual
        {
            public readonly ScaleTransform Size = new ScaleTransform();
            public readonly RotateTransform Turn = new RotateTransform();
            public readonly TranslateTransform Place = new TranslateTransform(), Shift = new TranslateTransform();
            public Part() { Transform = new TransformGroup { Children = { Size, Turn, Shift, Place } }; Opacity = 0; }
            public void Draw(Action<DrawingContext> how) { using (var dc = RenderOpen()) how(dc); }
        }

        /// <summary>The ground is painted once and kept as a picture.</summary>
        private sealed class Backdrop : DrawingVisual { public double Sharp { set => VisualCacheMode = new BitmapCache(value); } }

        /// <summary>Lives on the other thread. Everything in it is made and touched there.</summary>
        private sealed class Scene
        {
            private const double Dot = 1; // letters are drawn as shapes, so the size of a pixel does not matter to them
            public Brush Ground, Main, Text, Muted, Track;
            public Color Accent;
            public bool Dark;
            public double Sharp;
            public string Made, By, Name;
            public bool Right;
            public Action Failed;

            private readonly HostVisual _host;
            private readonly bool _moves;
            private readonly Thread _thread;
            private readonly ManualResetEventSlim _up = new ManualResetEventSlim();
            private Dispatcher _own;
            private VisualTarget _target;
            private readonly Stopwatch _time = new Stopwatch();
            private int _hold = -1;
            private double _fadeAt = -1, _shown, _last;
            private int _waited;
            private bool _waits = true;
            private Action _faded;
            private bool _running;
#if MEASURE
            private int _frames, _late;
            private readonly System.Text.StringBuilder _log = new System.Text.StringBuilder();
            private double _before, _gap;
#endif

            private ContainerVisual _root;
            private Backdrop _back;
            private Part _big, _upper, _lower, _title, _under, _track, _bar, _words, _heart, _left, _right;
            private DashStyle _dash;
            private Brush _grain;
            private double _dashes, _half, _love;

            public double Part { get; set; }

            public Scene(HostVisual host, bool moves)
            {
                _host = host; _moves = moves;
                _thread = new Thread(Live) { IsBackground = true, Name = "Welcome" };
                _thread.SetApartmentState(ApartmentState.STA);
            }

            public void Open() => _thread.Start();

            public void Do(Action what)
            {
                _up.Wait(2000);
                _own?.BeginInvoke(new Action(() => { try { what(); if (!_moves) Step(null, null); } catch (Exception ex) { Fail(ex); } }));
            }

            public void Close() { _up.Wait(2000); if (_own != null && !_own.HasShutdownStarted) _own.BeginInvokeShutdown(DispatcherPriority.Send); }

            private void Fail(Exception ex) { Core.Log.Error("Welcome", ex); Rest(); Failed(); }

            private void Live()
            {
                try
                {
                    _own = Dispatcher.CurrentDispatcher;
                    _up.Set();
                    _target = new VisualTarget(_host);
                    Make();
                    _target.RootVisual = _root;
                    Dispatcher.Run();
                    Rest();
                    _target.Dispose();
                }
                catch (Exception ex) { _own = null; _up.Set(); Fail(ex); } // the app opens without it
            }

            // ---- The picture

            /// <summary>A soft light over a dark ground shows its steps as rings. A grain that nobody sees breaks them up.</summary>
            private static Brush Grain()
            {
                const int n = 128;
                var dots = new byte[n * n * 4];
                var dice = new Random(7);
                for (int i = 0; i < dots.Length; i += 4) { byte a = (byte)dice.Next(5); byte v = dice.Next(2) == 0 ? a : (byte)0; dots[i] = dots[i + 1] = dots[i + 2] = v; dots[i + 3] = a; }
                var picture = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, dots, n * 4);
                var brush = new ImageBrush(picture) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, n, n) };
                brush.Freeze();
                return brush;
            }

            private void Make()
            {
                _grain = Grain();
                _root = new ContainerVisual();
                _root.Children.Add(_back = new Backdrop());
                T Add<T>(T part) where T : Visual { _root.Children.Add(part); return part; }
                Part New() => Add(new Part());

                // The three stars of the logo, each by itself
                var logo = new BitmapImage();
                logo.BeginInit(); logo.UriSource = new Uri("pack://application:,,,/Assets/Logo.png"); logo.CacheOption = BitmapCacheOption.OnLoad; logo.EndInit(); logo.Freeze();
                Geometry upper = Diamond(136, 128, 76, 84), lower = Diamond(104, 360, 92, 108), big = Geometry.Combine(Geometry.Combine(new RectangleGeometry(new Rect(140, 60, 344, 408)), upper, GeometryCombineMode.Exclude, null), lower, GeometryCombineMode.Exclude, null);
                Part Star(Geometry clip, Point middle)
                {
                    var star = New();
                    RenderOptions.SetBitmapScalingMode(star, BitmapScalingMode.HighQuality);
                    star.Draw(dc => { dc.PushTransform(new ScaleTransform(Large, Large)); dc.PushTransform(new TranslateTransform(-middle.X, -middle.Y)); dc.PushClip(clip); dc.DrawImage(logo, new Rect(0, 0, 512, 512)); });
                    return star;
                }
                _big = Star(big, Big); _upper = Star(upper, Upper); _lower = Star(lower, Lower);

                Words(_title = New(), "Dreams", 46, FontWeights.Bold, Text, 0);
                Words(_under = New(), "SOFTWARE COLLECTION", 12, FontWeights.SemiBold, Muted, 4.2);
                (_track = New()).Draw(dc => dc.DrawRoundedRectangle(Track, null, new Rect(-Long / 2, -1.25, Long, 2.5), 1.25, 1.25));
                (_bar = New()).Draw(dc => dc.DrawRoundedRectangle(Main, null, new Rect(0, -1.25, Long, 2.5), 1.25, 1.25));

                // One quiet line: made with a heart by him, and the pulse that runs into the heart's line from both sides
                (_words = New()).Draw(dc =>
                {
                    const double small = 13.5, room = 6, love = 15;
                    var made = Letters(Made, small, FontWeights.Normal, Muted); var by = Letters(By, small, FontWeights.Normal, Muted); var name = Letters(Name, small, FontWeights.Bold, Text);
                    double all = made.Width + room + love + room + by.Width + room - 1 + name.Width, at = -all / 2;
                    _half = all / 2;
                    foreach (var part in Right ? new[] { name, by, null, made } : new[] { made, null, by, name })
                    {
                        if (part == null) { _love = at + love / 2; at += love + room; continue; }
                        dc.DrawGeometry(part == name ? Text : Muted, null, part.BuildGeometry(new Point(Right ? at + part.Width : at, -part.Baseline + 4.5)));
                        at += part.Width + room - (part == name && Right || part == by && !Right ? 1 : 0);
                    }
                });
                (_heart = New()).Draw(dc => { dc.PushTransform(new ScaleTransform(16 / 24.0, 16 / 24.0)); dc.PushTransform(new TranslateTransform(-12, -12.15)); dc.DrawGeometry(Heart.Red, null, Heart.Shape); });

                Color rose = Dark ? Color.FromRgb(0xFB, 0x71, 0x85) : Color.FromRgb(0xE1, 0x1D, 0x48), gone = Color.FromArgb(0, rose.R, rose.G, rose.B);
                rose.A = (byte)(Dark ? 150 : 130);
                var beat = Geometry.Parse("M0,0 H44 L48,-3 L52,0 H60 L64,3 L70,-13 L76,9 L80,0 H88 L93,-4 L98,0 H124");
                const double thick = 1.1;
                _dashes = Length(beat.GetFlattenedPathGeometry().Figures[0]) / thick + 1;
                _dash = new DashStyle(new[] { _dashes, _dashes }, _dashes);
                var pen = new Pen(new LinearGradientBrush(new GradientStopCollection { new GradientStop(gone, 0), new GradientStop(rose, 0.62), new GradientStop(rose, 1) }, new Point(0, 0), new Point(1, 0)), thick) { DashStyle = _dash, DashCap = PenLineCap.Flat, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                foreach (var side in new[] { _left = New(), _right = New() }) side.Draw(dc => { dc.PushTransform(new TranslateTransform(-124, 0)); dc.DrawGeometry(null, pen, beat); });
            }

            private const double Large = 0.27, Long = 132;
            private static readonly Point Big = new Point(312, 264), Upper = new Point(136, 128), Lower = new Point(104, 360), Centre = new Point(256, 264);

            private static Geometry Diamond(double x, double y, double w, double h) { var g = Geometry.Parse(FormattableString.Invariant($"M{x - w},{y} L{x},{y - h} L{x + w},{y} L{x},{y + h}Z")); g.Freeze(); return g; }
            private static double Length(PathFigure f)
            {
                double all = 0; Point at = f.StartPoint;
                foreach (var s in f.Segments) foreach (Point p in s is PolyLineSegment many ? (IEnumerable<Point>)many.Points : new[] { ((LineSegment)s).Point }) { all += (p - at).Length; at = p; }
                return all;
            }

            private static Geometry Shape(string text, double size, FontWeight weight) => Letters(text, size, weight, Brushes.Black).BuildGeometry(new Point());
            private static FormattedText Letters(string text, double size, FontWeight weight, Brush brush)
            {
                bool arabic = text.Any(c => c >= 0x600 && c < 0x700);
                var face = new Typeface(new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Sidra Pro"), FontStyles.Normal, weight, FontStretches.Normal);
                return new FormattedText(text, CultureInfo.GetCultureInfo(arabic ? "ar" : "en"), arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, face, size, brush, Dot);
            }
            private static Geometry Middle(Geometry g) { var b = g.Bounds; g = g.Clone(); g.Transform = new TranslateTransform(-b.X - b.Width / 2, -b.Y - b.Height / 2); return g.GetFlattenedPathGeometry(0.02, ToleranceType.Absolute); }

            /// <summary>Words round their own middle, with room between the letters where that is wanted.</summary>
            private static void Words(Part part, string text, double size, FontWeight weight, Brush brush, double room)
            {
                Geometry all;
                if (room == 0) all = Shape(text, size, weight);
                else
                {
                    var group = new GeometryGroup { FillRule = FillRule.Nonzero };
                    double x = 0;
                    foreach (char c in text)
                    {
                        if (c == ' ') { x += size * 0.3 + room; continue; }
                        var letter = Shape(c.ToString(), size, weight);
                        var b = letter.Bounds;
                        letter = letter.Clone();
                        letter.Transform = new TranslateTransform(x - b.X, 0);
                        group.Children.Add(letter);
                        x += b.Width + room;
                    }
                    all = group;
                }
                var whole = Middle(all);
                whole.Freeze();
                part.Draw(dc => dc.DrawGeometry(brush, null, whole));
            }

            public void Place(Size size)
            {
                double w = size.Width, h = size.Height, x = Math.Round(w / 2), y = Math.Round(h * 0.36), foot = Math.Round(h - Math.Max(40, h * 0.062));
                _back.Sharp = Sharp;
                using (var dc = _back.RenderOpen())
                {
                    dc.DrawRectangle(Ground, null, new Rect(size));
                    Color glow = Color.FromArgb((byte)(Dark ? 46 : 52), Accent.R, Accent.G, Accent.B), half = Color.FromArgb((byte)(glow.A * 0.36), Accent.R, Accent.G, Accent.B), none = Color.FromArgb(0, Accent.R, Accent.G, Accent.B);
                    double r = Math.Max(w, h) * 0.52;
                    dc.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(glow, 0), new GradientStop(half, 0.42), new GradientStop(none, 1) }), null, new Point(x, y), r, r);
                    dc.DrawRectangle(_grain, null, new Rect(size));
                    dc.PushOpacity(Dark ? 0.2 : 0.26);
                    dc.PushTransform(new TranslateTransform(0, h * 0.5));
                    Waves.Draw(dc, Main, w, h * 0.36);
                }
                void At(Part part, double px, double py) { part.Place.X = px; part.Place.Y = py; }
                void Star(Part part, Point middle) => At(part, x + (middle.X - Centre.X) * Large, y + (middle.Y - Centre.Y) * Large);
                Star(_big, Big); Star(_upper, Upper); Star(_lower, Lower);
                At(_title, x, y + 98); At(_under, x, y + 136);
                At(_track, x, y + 172); At(_bar, x - Long / 2, y + 172);
                At(_words, x, foot); At(_heart, x + _love, foot);
                At(_left, x - _half - 16, foot); At(_right, x + _half + 16, foot);
            }

            // ---- The motion

            public void Begin()
            {
                _time.Restart();
                if (_moves && !_running) { _running = true; CompositionTarget.Rendering += Step; }
                Step(null, null);
            }
            public void Hold(int at) { _hold = at; Step(null, null); }
            public void Fade(Action after) { _faded = after; _fadeAt = _time.Elapsed.TotalMilliseconds; }
            private void Rest() { if (_running) CompositionTarget.Rendering -= Step; _running = false; }

            /// <summary>Where something stands between two moments, slowing down at its end.</summary>
            private static double Ease(double t, double from, double to) { double x = Math.Max(0, Math.Min(1, (t - from) / (to - from))); return 1 - Math.Pow(1 - x, 3); }
            private static double Even(double t, double from, double to) { double x = Math.Max(0, Math.Min(1, (t - from) / (to - from))); return x * x * (3 - 2 * x); }

            private void Step(object sender, EventArgs e)
            {
                double t = _hold >= 0 ? _hold : _moves ? _time.Elapsed.TotalMilliseconds : 1e6;
#if MEASURE
                _frames++; if (_frames > 2) _gap = Math.Max(_gap, t - _before); if (t - _before > 34) _late++; _before = t; if (_frames < 400) _log.Append((int)t).Append(_fadeAt < 0 ? " " : $"({_root.Opacity:0.00}) ");
#endif

                void Star(Part star, double from, double turn, double beat)
                {
                    double go = Ease(t, from, from + 560), twinkle = _moves && t > 1500 && beat > 0 ? 1 + 0.07 * Math.Sin((t - 1500) / beat) : 1;
                    star.Opacity = Ease(t, from, from + 260);
                    star.Size.ScaleX = star.Size.ScaleY = (0.45 + 0.55 * go) * twinkle;
                    star.Turn.Angle = turn * (1 - go);
                }
                Star(_big, 0, -40, 0); Star(_upper, 170, 60, 330); Star(_lower, 290, -60, 420);
                void Rise(Part part, double from, double way = 10) { part.Opacity = Ease(t, from, from + 380); part.Shift.Y = way * (1 - Ease(t, from, from + 460)); }
                Rise(_title, 260); Rise(_under, 380);
                _track.Opacity = _bar.Opacity = Ease(t, 480, 800);
                _shown = _moves && _hold < 0 ? _shown + (Part - _shown) * 0.14 : _hold >= 0 ? 0.7 : Part;
                _bar.Size.ScaleX = Math.Max(0.02, _shown);

                Rise(_words, 520, 6);
                // The pulse runs in from both sides, and the heart begins to beat when it arrives
                _left.Opacity = _right.Opacity = t < 620 ? 0 : 1;
                _dash.Offset = _dashes * (1 - Even(t, 620, 1150));
                _left.Size.ScaleX = 1; _right.Size.ScaleX = -1;
                _heart.Opacity = Ease(t, 900, 1100);
                double beat = _moves && t > 1150 ? ((t - 1150) % 1300) / 1300 : 1;
                double Swell(double at, double high) => high * Math.Max(0, 1 - Math.Abs(beat - at) / 0.1);
                _heart.Size.ScaleX = _heart.Size.ScaleY = 0.4 + 0.6 * Ease(t, 900, 1200) + Swell(0.1, 0.2) + Swell(0.3, 0.11);

                if (_fadeAt < 0) return;
                // The first clear frame draws all that is behind and can take long. The fade begins when the frames flow again, so none of it is skipped; a slow computer is not waited for longer than half a second
                double now = _time.Elapsed.TotalMilliseconds, since = now - _last;
                _last = now;
                if (_waits)
                {
                    _root.Opacity = 0.995;
                    _waits = ++_waited < 3 || since >= 30 && now - _fadeAt < 500;
                    if (!_waits) _fadeAt = now;
                    return;
                }
                double away = Even(now, _fadeAt, _fadeAt + 340);
                _root.Opacity = 1 - away;
                if (away < 1) return;
                Rest();
#if MEASURE
                if (Program.Option("--marks") is string marks) System.IO.File.AppendAllText(marks, $"welcome {_frames} frames in {_before:0} ms, longest {_gap:0} ms, over 34 ms: {_late}\r\n{_log}\r\n");
#endif
                _faded?.Invoke();
                _faded = null;
            }
        }
    }
}
