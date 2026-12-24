using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Dreams.Controls
{
    /// <summary>A panel that opens under a button and closes with a press beside it. It is a window of its own, so it has to be told how the app draws its letters and how large it shows everything.</summary>
    public sealed class Drop
    {
        private const double Room = 26;
        private Popup _popup;
        private readonly FrameworkElement _under;
        private readonly Border _ground;
        private readonly bool _stays, _wide, _scrolls;
        private bool? _up;
        private readonly TranslateTransform _slide = new TranslateTransform();
        private readonly ScaleTransform _zoom = new ScaleTransform(1, 1);
        private readonly Grid _all;
        private DateTime _closed;
        public event Action Opening;

        /// <param name="width">Of what is in it. Zero: the panel belongs to a field, is exactly as wide, and stands in the middle under it.</param>
        public Drop(FrameworkElement under, UIElement content, double width, bool stays = false)
        {
            (_under, _stays, _wide, _scrolls) = (under, stays, width == 0, content is ScrollViewer);
            int round = _wide ? 16 : 14;
            var ground = _ground = new Border { CornerRadius = new CornerRadius(round), BorderThickness = new Thickness(_wide ? 0 : 1), Padding = _wide ? new Thickness(6) : new Thickness(16, 14, 16, 16), Child = content, Width = width + 34 };
            ground.SetResourceReference(Border.BackgroundProperty, "ListBrush");
            ground.SetResourceReference(Border.BorderBrushProperty, "FrameBrush");
            // The shadow is of a second ground behind it: an effect on the panel itself would blur the letters
            // It has the colour of the edge and stands a little inside it: a black one showed as a dark, rough line round the corners
            var shadow = new Border { CornerRadius = new CornerRadius(round - 1), Margin = new Thickness(1) };
            shadow.SetResourceReference(Border.BackgroundProperty, "FrameBrush");
            if (RenderCapability.Tier >> 16 > 0) shadow.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Direction = 270, Opacity = 0.3 }; else shadow.Visibility = Visibility.Collapsed;
            _all = new Grid { Margin = new Thickness(Room), LayoutTransform = _zoom, RenderTransform = _slide, UseLayoutRounding = true, Children = { shadow, ground } };
            _all.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
            _all.SetResourceReference(TextElement.FontFamilyProperty, "AppFont");
            TextElement.SetFontSize(_all, 14);
            Look.Letters(_all);
            _popup = Fresh();
        }

        public bool IsMouseOver => _popup.IsOpen && _ground.IsMouseOver;
        public UIElement Ground => _ground;

        /// <summary>A new window every time it opens: a used one keeps the size of what it showed before, and from right to left it then stands in the wrong place.</summary>
        private Popup Fresh()
        {
            if (VisualTreeHelper.GetParent(_all) is Border old) old.Child = null;
            var popup = new Popup { AllowsTransparency = true, StaysOpen = _stays, PopupAnimation = _wide ? PopupAnimation.None : PopupAnimation.Fade, Placement = PlacementMode.Custom, PlacementTarget = _under };
            popup.Child = new Border { Child = _all }; // WPF measures the panel without the room around it; this one takes it in
            popup.CustomPopupPlacementCallback = (size, target, offset) =>
            {
                double m = Room * Look.Scale / _zoom.ScaleX, gap = _wide ? 7 : 6;
                bool rtl = Look.Direction == FlowDirection.RightToLeft; // a mirrored button counts from its right side
                // The far edge of the panel stands under the far edge of the button, whichever way the page reads
                double x = _wide ? (rtl ? -(target.Width + size.Width) / 2 : (target.Width - size.Width) / 2) : rtl ? -target.Width - m : target.Width - size.Width + m;
                // Under its button, as long as it fits there or can be scrolled there. One side for as long as it is open: Windows would turn it over for a part of the shadow
                if (_up == null)
                {
                    var (above, below) = Under.Room(_under);
                    double unit = _under.ActualHeight > 0 ? target.Height / _under.ActualHeight : 1, need = (size.Height - m + gap) / unit;
                    _up = need > below && above > below && !(_scrolls && below > 320);
                }
                return new[] { new CustomPopupPlacement(new Point(x, _up == true ? m - gap - size.Height : target.Height + gap - m), PopupPrimaryAxis.Vertical) };
            };
            popup.Closed += (s, e) => _closed = DateTime.UtcNow;
            return popup;
        }

        public bool IsOpen => _popup.IsOpen;
        public void Close() => _popup.IsOpen = false;

        public void Toggle()
        {
            if (_popup.IsOpen) { Close(); return; }
            if ((DateTime.UtcNow - _closed).TotalMilliseconds < 200) return; // the press that closed it
            Open();
        }

        public void Open()
        {
            if (_popup.IsOpen) return;
            Opening?.Invoke();
            _zoom.ScaleX = _zoom.ScaleY = Look.Zoom;
            _popup = Fresh();
            if (_wide) _ground.Width = _under.ActualWidth;
            _popup.FlowDirection = _all.FlowDirection = Look.Direction;
            // It seems to be a part of its field, so it only fades in, once its place and size are settled
            _all.BeginAnimation(UIElement.OpacityProperty, null);
            _all.Opacity = _wide && Look.CanMove ? 0 : 1;
            _up = null;
            _ground.MaxHeight = double.PositiveInfinity;
            _popup.IsOpen = true;
            if (_scrolls)
            {
                var (above, below) = Under.Room(_under);
                _ground.MaxHeight = Math.Max(120, (_up == true ? above : below) - Room - 7);
            }
            if (!Look.CanMove) return;
            if (_wide) { _all.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => Look.Move(_all, UIElement.OpacityProperty, 1, 140))); return; }
            _slide.BeginAnimation(TranslateTransform.YProperty, null);
            _slide.Y = _up == true ? 8 : -8;
            Look.Move(_slide, TranslateTransform.YProperty, 0, 160, true);
        }
    }

    /// <summary>One thing to do, as a line in a panel: its picture and its name.</summary>
    public sealed class DropRow : Button
    {
        private readonly TextBlock _text = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        public string Text { set { _text.Text = value; System.Windows.Automation.AutomationProperties.SetName(this, value); } }

        public DropRow(iNKORE.UI.WPF.Modern.Common.IconKeys.FontIconData icon)
        {
            SetResourceReference(StyleProperty, "DropRow");
            var picture = new iNKORE.UI.WPF.Modern.Controls.FontIcon { Icon = icon, FontSize = 16, Width = 20, Margin = new Thickness(0, 0, 14, 0) };
            picture.SetResourceReference(iNKORE.UI.WPF.Modern.Controls.IconElement.ForegroundProperty, "IconBrush");
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { picture, _text } };
        }
    }

    /// <summary>
    /// The frame around what has the keyboard. WPF shows one whenever the last thing pressed was any key, such as after changing the window or the language,
    /// and then everything seems to be framed. Here only the Tab key brings it, and the mouse takes it away.
    /// </summary>
    public sealed class FocusFrame : Border
    {
        private static bool _byTab;
        public static void Watch() => InputManager.Current.PreProcessInput += (s, e) =>
        {
            if (e.StagingItem.Input is KeyEventArgs key && key.Key == Key.Tab && key.IsDown) _byTab = true;
            else if (e.StagingItem.Input is MouseButtonEventArgs) _byTab = false;
        };
        public FocusFrame() { IsHitTestVisible = false; if (!_byTab) Visibility = Visibility.Hidden; }
    }
}
