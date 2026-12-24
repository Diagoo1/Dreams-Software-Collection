using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Controls
{
    /// <summary>
    /// A ground with a calm sea in it that goes on from one card to the next. A soft light follows the mouse, and only where it falls do the waves
    /// shine. The card is drawn once; the light is a brush that moves, so following the mouse costs next to nothing.
    /// </summary>
    public sealed class LightCard : Card
    {
        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(LightCard), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((LightCard)d).Colour()));
        public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        public int Place { get; set; }
        private readonly RadialGradientBrush _glow = Light(190, 145), _shine = Light(150, 120);
        private readonly SolidColorBrush _wash = new SolidColorBrush { Opacity = 0 };
        private Color _ink;

        private static RadialGradientBrush Light(double wide, double high) => new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, RadiusX = wide, RadiusY = high, Opacity = 0, GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Transparent, 1) } };
        private Color Tone(byte alpha) => Color.FromArgb(alpha, _ink.R, _ink.G, _ink.B);

        private void Colour()
        {
            if (!(Ink is SolidColorBrush ink)) return;
            _ink = ink.Color;
            (_glow.GradientStops[0].Color, _glow.GradientStops[1].Color) = (Tone(60), Tone(0));
            _wash.Color = Tone(20);
            (_shine.GradientStops[0].Color, _shine.GradientStops[1].Color) = (Tone(255), Tone(0));
        }

        public void Follow(Point at) { foreach (var light in new[] { _glow, _shine }) light.Center = light.GradientOrigin = at; }
        public void Show(bool on) { foreach (var light in new Brush[] { _glow, _shine, _wash }) Look.Move(light, Brush.OpacityProperty, on ? 1 : 0, 200); }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double high = ActualHeight, from = Place * (ActualWidth + 12);
            // Clear beside the words, and a little stronger towards the far edge
            var calm = new Pen(new LinearGradientBrush(Tone(0), Tone(74), 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(ActualWidth * 0.35, 0), EndPoint = new Point(ActualWidth, 0) }, 1.1);
            var lit = new Pen(_shine, 1.2);
            dc.PushClip(Shape);
            dc.DrawRectangle(_wash, null, new Rect(0, 0, ActualWidth + 420, high + 200));
            dc.DrawRectangle(_glow, null, new Rect(0, 0, ActualWidth + 420, high + 200));
            // They begin after the picture, never behind it
            dc.PushOpacityMask(new LinearGradientBrush(Colors.Transparent, Colors.Black, 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(66, 0), EndPoint = new Point(120, 0) });
            for (int k = 0; k < 5; k++) { var wave = Wave(k * 0.55); dc.DrawGeometry(null, calm, wave); dc.DrawGeometry(null, lit, wave); }
            dc.Pop();
            dc.Pop();

            // Above the words, never behind them. Wider than the card, as it may be on its way from a wider one
            Geometry Wave(double k)
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    Point At(double x) => new Point(x, high * (0.27 + k * 0.1) + 12 * Math.Sin((x + from) / 88 + k * 0.7) + 5 * Math.Sin((x + from) / 41 - k * 0.5));
                    c.BeginFigure(At(0), false, false);
                    for (double x = 10; x <= ActualWidth + 420; x += 10) c.LineTo(At(x), true, true);
                }
                g.Freeze();
                return g;
            }
        }
    }

    /// <summary>A card that leads to a page: its picture, its name, and what there is to know about it now.</summary>
    public sealed class LinkCard : Button
    {
        private readonly FontIcon _icon = new FontIcon { FontSize = 23 };
        private readonly Border _tile = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(13), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly LightCard _card = new LightCard { Padding = new Thickness(16, 16, 16, 15) };
        private readonly TextBlock _title = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 0) }, _text = new TextBlock { FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) };
        private readonly TranslateTransform _step = new TranslateTransform();

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(LinkCard), new PropertyMetadata("", (d, e) => { ((LinkCard)d)._title.Text = (string)e.NewValue; System.Windows.Automation.AutomationProperties.SetName(d, (string)e.NewValue); }));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string Text { set => _text.Text = value; }
        public FontIconData Icon { get => _icon.Icon ?? default; set => _icon.Icon = value; }

        /// <summary>Which of the shortcuts it is, from 0: the waves go on through them.</summary>
        public int Place
        {
            set
            {
                _card.Place = value;
                // The picture, its ground, the waves and the light under the mouse are all of the one colour of this card
                _tile.SetResourceReference(Border.BackgroundProperty, "LinkTint_" + value);
                _icon.SetResourceReference(IconElement.ForegroundProperty, "Link_" + value);
                _card.SetResourceReference(LightCard.InkProperty, "Link_" + value);
            }
        }

        public LinkCard()
        {
            SetResourceReference(StyleProperty, "LinkCard");
            Resources["ChipBrush"] = Brushes.Transparent; // the light of the card itself is its answer to the mouse
            _text.SetResourceReference(StyleProperty, "Muted");
            _tile.Child = _icon;
            _card.SetResourceReference(Card.FillProperty, "LinkBrush");
            var arrow = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1,1 L6,6 1,11"), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 7, 0, 0), RenderTransform = _step };
            arrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "MutedBrush");
            var end = new Border { Child = arrow };
            Flow.SetPart(end, true);
            DockPanel.SetDock(end, Dock.Right);
            _card.Child = new StackPanel { Children = { new DockPanel { Children = { end, _tile } }, new Steady { Child = _title }, new Steady { Child = _text } } };
            Content = _card;
#if MEASURE
            if (Program.Option("--light") != null) Loaded += (s, e) => { _card.Follow(new Point(130, 70)); _card.Show(_card.Place == 1); };
#endif
            MouseEnter += (s, e) => Look.Move(_step, TranslateTransform.XProperty, 3, 120);
            MouseEnter += (s, e) => { _card.Follow(e.GetPosition(_card)); _card.Show(true); };
            MouseMove += (s, e) => _card.Follow(e.GetPosition(_card));
            MouseLeave += (s, e) => Look.Move(_step, TranslateTransform.XProperty, 0, 120);
            MouseLeave += (s, e) => _card.Show(false);
        }
    }
}
