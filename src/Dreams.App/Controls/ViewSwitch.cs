using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Dreams.Controls
{
    /// <summary>
    /// How programs are shown: as cards that say what each one is, or as a dense list of icons and names to choose from quickly.
    /// It is one choice for all pages, and it is remembered.
    /// </summary>
    public sealed class ViewSwitch : Button
    {
        public static event Action Turned;
        private static bool? _dense;
        public static bool Dense
        {
            get
            {
#if MEASURE
                if (_dense == null && Program.Option("--dense") != null) _dense = true; // for a picture, without remembering it
#endif
                return _dense ?? (_dense = Settings.Dense).Value;
            }
        }

        private const double Half = 34;
        private readonly TranslateTransform _place = new TranslateTransform();
        private readonly Path[] _signs =
        {
            new Path { Data = Geometry.Parse("M0.75,0.75 h5 v5 h-5 z M9.25,0.75 h5 v5 h-5 z M0.75,9.25 h5 v5 h-5 z M9.25,9.25 h5 v5 h-5 z") },
            new Path { Data = Geometry.Parse("M0.9,2 h0.2 M0.9,7.5 h0.2 M0.9,13 h0.2 M5,2 h9.25 M5,7.5 h9.25 M5,13 h9.25") },
        };

        public ViewSwitch()
        {
            SetResourceReference(StyleProperty, "ViewSwitch");
            AutomationProperties.SetAutomationId(this, "ViewSwitch");
            var chosen = new Border { Width = Half - 2, Height = 30, CornerRadius = new CornerRadius(15), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 0, 0, 0), RenderTransform = _place };
            chosen.SetResourceReference(Border.BackgroundProperty, "SoftBrush");
            var all = new Grid { Width = 2 * Half + 4, Children = { chosen } };
            for (int i = 0; i < 2; i++)
            {
                var sign = _signs[i];
                (sign.StrokeThickness, sign.StrokeLineJoin, sign.StrokeStartLineCap, sign.StrokeEndLineCap) = (1.5, PenLineJoin.Round, PenLineCap.Round, PenLineCap.Round);
                (sign.Width, sign.Height, sign.HorizontalAlignment, sign.VerticalAlignment) = (15, 15, HorizontalAlignment.Left, VerticalAlignment.Center);
                sign.Margin = new Thickness(3 + (Half - 2 - 15) / 2 + i * Half, 0, 0, 0);
                all.Children.Add(sign);
            }
            Content = all;
            Show(false);
            Turned += () => Show(true);
            Look.LanguageChanged += () => Show(false);
        }

        protected override void OnClick()
        {
            base.OnClick();
            _dense = !Dense;
            Settings.Dense = Dense;
            Turned?.Invoke();
        }

        private void Show(bool moves)
        {
            for (int i = 0; i < 2; i++) _signs[i].SetResourceReference(Shape.StrokeProperty, (i == 1) == Dense ? "BrandBrush" : "MutedBrush");
            double to = Dense ? Half : 0;
            _place.BeginAnimation(TranslateTransform.XProperty, null);
            if (moves && IsVisible) { _place.X = Half - to; Look.Move(_place, TranslateTransform.XProperty, to, 160); } else _place.X = to;
            // It says what a press brings
            ToolTip = Look.Text(Dense ? "View_Cards" : "View_Dense");
            AutomationProperties.SetName(this, (string)ToolTip);
        }
    }
}
