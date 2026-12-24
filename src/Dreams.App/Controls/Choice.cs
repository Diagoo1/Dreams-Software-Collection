using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Dreams.Controls
{
    /// <summary>
    /// A field with a list that drops down from it: always right under the field and exactly as wide, whatever is chosen.
    /// Only where the screen ends under the field, and there is more room above it, the list stands above.
    /// </summary>
    public sealed class Choice : ComboBox
    {
        private const double Row = 40, Inside = 5, Shade = 20, Gap = 6; // a row; what is around the rows inside the card; the room for its shadow; from the field to the card

        private readonly RotateTransform _arrow = new RotateTransform();
        private Popup _popup;
        private Unroll _ground;
        private FrameworkElement _rows, _items;
        private ScrollViewer _scroll;
        private bool _up;
        private int _time;

        public Choice() => Unloaded += (s, e) => { _time++; if (_popup != null) _popup.IsOpen = false; };

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            // Not under the name that WPF looks for: it would take the list away at once, without its way out
            _popup = (Popup)GetTemplateChild("List");
            _ground = (Unroll)GetTemplateChild("Ground");
            _rows = (FrameworkElement)GetTemplateChild("Rows");
            _items = (FrameworkElement)GetTemplateChild("Items");
            _scroll = (ScrollViewer)GetTemplateChild("Scroll");
            ((UIElement)GetTemplateChild("Arrow")).RenderTransform = _arrow;
            if (RenderCapability.Tier >> 16 == 0) _ground.Effect = null;
            _popup.CustomPopupPlacementCallback = Place;
        }

        /// <summary>A closed field does not change its value when the page is scrolled over it.</summary>
        protected override void OnMouseWheel(MouseWheelEventArgs e) { if (IsDropDownOpen) base.OnMouseWheel(e); }

        protected override void OnDropDownOpened(EventArgs e)
        {
            base.OnDropDownOpened(e);
            if (_popup == null) return;
            _time++;
            // The side and the height are settled before it opens; the list then never jumps
            var (above, below) = Under.Room(this);
            double around = Gap + 2 * Inside + Shade, all = Math.Min(Items.Count * Row, MaxDropDownHeight);
            _up = below < around + Math.Min(all, 4 * Row) && above > below;
            double most = (_up ? above : below) - around;
            _scroll.MaxHeight = Math.Max(Row, most >= all ? all : Math.Floor(most / Row) * Row);
            _items.Margin = new Thickness(0, 0, Items.Count * Row > _scroll.MaxHeight ? 12 : 0, 0); // the bar stands beside the rows, not on them
            _ground.Width = _rows.Width = ActualWidth;
            _ground.Clipped = _rows;
            _popup.Child.BeginAnimation(OpacityProperty, null);
            _popup.Child.Opacity = 1;
            _popup.Child.IsHitTestVisible = true;
            _ground.BeginAnimation(Unroll.ShareProperty, null);
            _ground.Share = Look.CanMove ? 0 : 1;
            _popup.IsOpen = true;
            Look.Move(_arrow, RotateTransform.AngleProperty, 180, 180);
            // When the list knows its height
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                _scroll.ScrollToVerticalOffset(Math.Round((SelectedIndex * Row + Row / 2 - _scroll.ViewportHeight / 2) / Row) * Row);
                _ground.Up = _up;
                Look.Move(_ground, Unroll.ShareProperty, 1, 180);
            }));
        }

        protected override async void OnDropDownClosed(EventArgs e)
        {
            base.OnDropDownClosed(e);
            Look.Move(_arrow, RotateTransform.AngleProperty, 0, 160);
            if (_popup == null || !_popup.IsOpen) return;
            int mine = ++_time;
            _popup.Child.IsHitTestVisible = false;
            if (Look.CanMove)
            {
                Look.Move(_popup.Child, OpacityProperty, 0, 100);
                await Task.Delay(110);
                if (mine != _time) return;
            }
            _popup.IsOpen = false;
        }

        private CustomPopupPlacement[] Place(Size popup, Size target, Point offset)
        {
            double scale = ActualHeight > 0 ? target.Height / ActualHeight : 1, x = (target.Width - popup.Width) / 2;
            if (FlowDirection == FlowDirection.RightToLeft) x = -x - popup.Width; // counted from the right edge, where a line begins
            double y = _up ? (Shade - Gap) * scale - popup.Height : target.Height + (Gap - Shade) * scale;
            return new[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Vertical) };
        }
    }

    /// <summary>The ground of a list that opens: a card that grows from the side of its field, and shows as much of the rows.</summary>
    public sealed class Unroll : FrameworkElement
    {
        public static readonly DependencyProperty ShareProperty = DependencyProperty.Register(nameof(Share), typeof(double), typeof(Unroll), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Unroll), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty EdgeProperty = DependencyProperty.Register(nameof(Edge), typeof(Brush), typeof(Unroll), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>The colour of its edge, one point of the screen wide.</summary>
        public Brush Edge { get => (Brush)GetValue(EdgeProperty); set => SetValue(EdgeProperty, value); }
        public double Share { get => (double)GetValue(ShareProperty); set => SetValue(ShareProperty, value); }
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        /// <summary>It grows upwards.</summary>
        public bool Up { get; set; }
        public UIElement Clipped { get; set; }

        protected override void OnRender(DrawingContext to)
        {
            double first = Math.Min(24, ActualHeight), high = first + (ActualHeight - first) * Share;
            var part = new Rect(0, Up ? ActualHeight - high : 0, ActualWidth, high);
            // Two whole shapes, one in the other: a drawn line would fall between the points of the screen and be blurred
            to.DrawRoundedRectangle(Edge, null, part, 12, 12);
            double line = 1 / Look.Scale;
            to.DrawRoundedRectangle(Fill, null, new Rect(line, part.Y + line, Math.Max(0, part.Width - 2 * line), Math.Max(0, part.Height - 2 * line)), 12 - line, 12 - line);
            if (Clipped != null) Clipped.Clip = Share >= 1 ? null : new RectangleGeometry(part, 12, 12);
        }
    }
}
