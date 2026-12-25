using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Controls
{
    /// <summary>
    /// Takes a page from one width to another. The page is laid out once, for the new width; then every part goes from where it was
    /// to where it now belongs, and the cards grow with it. Everything stands on whole pixels in every frame, so letters and edges
    /// are drawn the same on the way as at rest. That is what keeps the eye calm.
    /// </summary>
    internal static class Flow
    {
        private sealed class Item { public FrameworkElement Element, Parent; public TranslateTransform Shift; public Point From; public Vector Way; public Size Size; }

        public static readonly DependencyProperty PartProperty = DependencyProperty.RegisterAttached("Part", typeof(bool), typeof(Flow), new PropertyMetadata(false));
        public static bool GetPart(DependencyObject d) => (bool)d.GetValue(PartProperty);
        public static void SetPart(DependencyObject d, bool value) => d.SetValue(PartProperty, value);

        private static readonly List<Item> Items = new List<Item>();
        public static bool IsMoving { get; private set; }

        /// <summary>The page is what stays; what is in it moves.</summary>
        public static void Begin(FrameworkElement page, Action change)
        {
            _drive = null; // whoever begins last drives
            var before = new List<Item>();
            Collect(page, page, page, before);
            foreach (var i in before) i.Shift.X = i.Shift.Y = 0;
            foreach (var i in Items) i.Shift.X = i.Shift.Y = 0;
            Items.Clear();
            IsMoving = false;
            change();
            page.UpdateLayout();
            foreach (var i in before)
            {
                if (!i.Parent.IsAncestorOf(i.Element)) continue; // a long list has let go of it
                i.Way = i.From - Place(i);
                Items.Add(i);
            }
            IsMoving = true;
            Step(0);
        }

        /// <summary>From 0 to 1.</summary>
        public static void Step(double part)
        {
            if (!IsMoving) return;
            double left = 1 - part;
            foreach (var i in Items)
            {
                i.Shift.X = Look.Pixel(i.Way.X * left);
                i.Shift.Y = Look.Pixel(i.Way.Y * left);
                if (i.Element is Card card) card.Drawn = new Size(Look.Pixel(card.ActualWidth + (i.Size.Width - card.ActualWidth) * left), Look.Pixel(card.ActualHeight + (i.Size.Height - card.ActualHeight) * left));
            }
            if (part < 1) return;
            foreach (var i in Items) if (i.Element is Card card) card.Drawn = card.RenderSize;
            IsMoving = false;
            Items.Clear();
        }

        private sealed class Drive : UIElement
        {
            public static readonly DependencyProperty PartProperty = DependencyProperty.Register("Part", typeof(double), typeof(Drive), new PropertyMetadata(1.0, (d, e) => { if (d == _drive) Step((double)e.NewValue); }));
        }
        private static Drive _drive;

        /// <summary>Changes a page and takes every part to its new place, such as when a card opens and the others make room.</summary>
        public static void Run(FrameworkElement page, Action change)
        {
            if (IsMoving) Step(1);
            if (!Look.CanMove) { change(); return; }
            Begin(page, change);
            _drive = null;
            var drive = new Drive();
            drive.SetValue(Drive.PartProperty, 0.0);
            // The value jumps to its end before the motion takes it over; nobody should see that
            Look.Move(drive, Drive.PartProperty, 1, 200);
            _drive = drive;
        }

        private static void Collect(DependencyObject at, FrameworkElement page, FrameworkElement parent, List<Item> items)
        {
            for (int n = 0, count = VisualTreeHelper.GetChildrenCount(at); n < count; n++)
            {
                var child = VisualTreeHelper.GetChild(at, n);
                if (child is UIElement ui && ui.Visibility != Visibility.Visible) continue;
                var next = parent;
                if (child is FrameworkElement e && (e is Card || GetPart(e)))
                {
                    if (!(e.RenderTransform is TranslateTransform shift) || shift.IsFrozen) e.RenderTransform = shift = new TranslateTransform();
                    var item = new Item { Element = e, Parent = parent, Shift = shift, Size = e is Card card ? card.Drawn : e.RenderSize };
                    item.From = Place(item);
                    // What is above or below the window changes unseen, so a long page costs no more than a short one
                    if (parent == page && (item.From.Y > page.ActualHeight || item.From.Y + item.Size.Height < 0)) { shift.X = shift.Y = 0; continue; }
                    items.Add(item);
                    next = e;
                }
                Collect(child, page, next, items);
            }
        }

        /// <summary>Measured from the part around it, so what stands at the end of a card follows the edge of that card.</summary>
        private static Point Place(Item i) => i.Element.TransformToAncestor(i.Parent).Transform(new Point());
    }

    /// <summary>
    /// The one card of the app: a rounded ground with a soft edge under it and no line around it, all drawn in one go, without the
    /// shadow effect of WPF, which costs a weak computer more than the rest of the page. It can be drawn in another size than it is laid out in.
    /// </summary>
    [ContentProperty(nameof(Child))]
    public class Card : Decorator
    {
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Card), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(nameof(Padding), typeof(Thickness), typeof(Card), new FrameworkPropertyMetadata(new Thickness(20, 18, 20, 18), FrameworkPropertyMetadataOptions.AffectsMeasure));
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Thickness Padding { get => (Thickness)GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

        public static readonly DependencyProperty EdgeProperty = DependencyProperty.Register(nameof(Edge), typeof(Brush), typeof(Card), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Edge { get => (Brush)GetValue(EdgeProperty); set => SetValue(EdgeProperty, value); }

        private readonly RectangleGeometry _under = new RectangleGeometry(), _shape = new RectangleGeometry();
        /// <summary>The outline as it is drawn now, also on the way to another size.</summary>
        protected Geometry Shape => _shape;
        private double _radius;
        public double Radius { get => _radius; set => _under.RadiusX = _under.RadiusY = _shape.RadiusX = _shape.RadiusY = _radius = value; }
        private Size _drawn;
        internal Size Drawn
        {
            get => _drawn;
            set
            {
                _drawn = value;
                _under.Rect = new Rect(0, 2 / Look.Scale, value.Width, value.Height);
                _shape.Rect = new Rect(value);
            }
        }

        /// <summary>The card in use, or a chosen one, has a breath of the accent in its ground. No frame around it.</summary>
        public bool Marked { set => SetResourceReference(FillProperty, value ? "MarkedBrush" : Rest); }
        /// <summary>The ground it has while it is not chosen.</summary>
        public string Rest { get; set; } = "CardBrush";

        /// <summary>How much it answers to the mouse now, 0 to 1. Only the ground is drawn again on the way.</summary>
        private static readonly DependencyProperty WarmProperty = DependencyProperty.Register("Warm", typeof(double), typeof(Card), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public void Answer() { MouseEnter += (s, e) => Look.Move(this, WarmProperty, 1, 120); MouseLeave += (s, e) => Look.Move(this, WarmProperty, 0, 120); }

        public Card() { Radius = 16; SetResourceReference(FillProperty, "CardBrush"); SetResourceReference(EdgeProperty, "EdgeBrush"); }

        protected override Size MeasureOverride(Size space)
        {
            double x = Padding.Left + Padding.Right, y = Padding.Top + Padding.Bottom;
            if (Child == null) return new Size(x, y);
            Child.Measure(new Size(Math.Max(0, space.Width - x), Math.Max(0, space.Height - y)));
            return new Size(Child.DesiredSize.Width + x, Child.DesiredSize.Height + y);
        }

        protected override Size ArrangeOverride(Size size)
        {
            Child?.Arrange(new Rect(Padding.Left, Padding.Top, Math.Max(0, size.Width - Padding.Left - Padding.Right), Math.Max(0, size.Height - Padding.Top - Padding.Bottom)));
            if (!Flow.IsMoving) Drawn = size;
            return size;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Edge != null) dc.DrawGeometry(Edge, null, _under);
            dc.DrawGeometry(Fill, null, _shape);
            double warm = (double)GetValue(WarmProperty);
            if (warm <= 0) return;
            dc.PushOpacity(warm);
            dc.DrawGeometry((Brush)TryFindResource("InsetBrush"), null, _shape);
            dc.Pop();
        }
    }

    /// <summary>
    /// Holds what has a size of its own, such as a line of text or a button. WPF measures everything again whenever the room changes, and
    /// that was nearly all the work of folding the menu. Here it is offered endless room each time, always the same, so WPF skips it;
    /// only what does not fit is measured for the room there is.
    /// </summary>
    public sealed class Steady : Decorator
    {
        protected override Size MeasureOverride(Size space)
        {
            if (Child == null) return new Size();
            Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (Child.DesiredSize.Width > space.Width) Child.Measure(space);
            return Child.DesiredSize;
        }

        protected override Size ArrangeOverride(Size size)
        {
            Child?.Arrange(new Rect(new Size(Math.Min(Child.DesiredSize.Width, size.Width), Math.Min(Child.DesiredSize.Height, size.Height))));
            return size;
        }
    }

    /// <summary>A card with a picture, a name, a line of text, and something to press at the end.</summary>
    [ContentProperty(nameof(Action))]
    public class RowCard : Card
    {
        public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(nameof(Header), typeof(string), typeof(RowCard));
        public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(string), typeof(RowCard));
        public string Header { get => (string)GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
        public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

        private readonly FontIcon _icon = new FontIcon { FontSize = 20, Width = 24, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly Image _picture = new Image { Width = 38, Height = 38, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        private Hue _hue;
        private readonly WrapPanel _top = new WrapPanel();
        private readonly ContentPresenter _action = new ContentPresenter();
        private readonly Steady _end = new Steady { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
        public FontIconData Icon { get => _icon.Icon ?? default; set => _icon.Icon = value; }
        /// <summary>Only for a state that means something, such as red for what does not work.</summary>
        public Hue Hue { get => _hue; set { _hue = value; _icon.SetResourceReference(IconElement.ForegroundProperty, value == Hue.Quiet ? "IconBrush" : "Hue_" + value); } }
        public object Action { get => _action.Content; set => _action.Content = value; }

        /// <summary>A picture instead of the drawn icon, such as the icon of a program.</summary>
        public ImageSource Picture { set { _picture.Source = value; _picture.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible; _icon.Visibility = value == null ? Visibility.Visible : Visibility.Collapsed; } }

        /// <summary>One of several rows on a card that is there already.</summary>
        public bool Plain { set { if (!value) return; Fill = Brushes.Transparent; Edge = null; MinHeight = 64; Padding = new Thickness(18, 11, 18, 12); } }
        public bool NoIcon { set { if (value) _icon.Visibility = Visibility.Collapsed; } }
        /// <summary>One line only; the rest shows under the mouse.</summary>
        public bool Short { set { _text.TextWrapping = value ? TextWrapping.NoWrap : TextWrapping.Wrap; _text.TextTrimming = TextTrimming.CharacterEllipsis; } }
        private readonly TextBlock _text = new TextBlock { Margin = new Thickness(0, 3, 0, 0) };
        private readonly Steady _words = new Steady();

        private readonly System.Windows.Shapes.Ellipse _dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        private readonly TextBlock _name = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0) };
        private (string Text, Hue Hue)[] _tags = new (string, Hue)[0];
        private (Thickness Padding, Thickness Margin, double High) _full;
        private bool _dense;

        /// <summary>One line of a dense list: the picture, the name and the box. What the card said besides shows under the mouse, and a word that matters becomes a dot in its colour.</summary>
        public bool Dense
        {
            set
            {
                if (value == _dense) return;
                if (value) _full = (Padding, Margin, MinHeight);
                _dense = value;
                (Padding, Margin, MinHeight) = value ? (new Thickness(11, 6, 8, 6), new Thickness(0), 46) : _full;
                (_picture.Width, _picture.Height, _picture.Margin) = value ? (26.0, 26.0, new Thickness(0, 0, 11, 0)) : (38.0, 38.0, new Thickness(0, 0, 14, 0));
                (_icon.Width, _icon.Margin) = value ? (26.0, new Thickness(0, 0, 11, 0)) : (24.0, new Thickness(0, 0, 16, 0));
                _end.Margin = new Thickness(value ? 4 : 18, 0, 0, 0);
                (_name.FontSize, _name.TextWrapping, _name.TextTrimming) = value ? (13.0, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis) : (15.0, TextWrapping.Wrap, TextTrimming.None);
                _name.Margin = new Thickness(0, 0, value ? 0 : 8, 0);
                _words.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
                Tags(_tags);
            }
        }

        private void Tell()
        {
            // A Latin name that is cut must be cut at its own end, in an Arabic page too
            if (_dense && Header?.StartsWith("\u200E") == true) _name.FlowDirection = FlowDirection.LeftToRight; else _name.ClearValue(FlowDirectionProperty);
            string more = string.Join(" · ", new[] { Header, Description, _dot.Visibility == Visibility.Visible ? _tags[0].Text : null }.Where(x => !string.IsNullOrEmpty(x)));
            if (_dense) ToolTip = more; else ClearValue(ToolTipProperty);
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (_dense && (e.Property == HeaderProperty || e.Property == DescriptionProperty)) Tell();
        }

        /// <summary>Coloured words after the name.</summary>
        public void Tags(params (string Text, Hue Hue)[] tags)
        {
            _tags = tags;
            bool says = _dense && tags.Length > 0 && tags[0].Hue != Hue.Quiet;
            _dot.Visibility = says ? Visibility.Visible : Visibility.Collapsed;
            if (says) _dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Hue_" + tags[0].Hue);
            Tell();
            if (_dense) tags = new (string, Hue)[0];
            while (_top.Children.Count > 1) _top.Children.RemoveAt(1);
            foreach (var t in tags) _top.Children.Add(new Tag { Text = t.Text, Hue = t.Hue, Margin = new Thickness(0, 0, 6, 0) });
        }

        public RowCard()
        {
            Padding = new Thickness(18, 14, 18, 14);
            MinHeight = 68;
            Radius = 12;
            Hue = Hue.Quiet;
            RenderOptions.SetBitmapScalingMode(_picture, BitmapScalingMode.HighQuality);
            _end.Child = _action;
            Flow.SetPart(_end, true);
            var header = _name;
            header.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            header.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Header)) { Source = this });
            _text.SetResourceReference(StyleProperty, "Muted");
            _text.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Description)) { Source = this, Converter = Seen });
            _text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Description)) { Source = this });
            _top.Children.Add(header);
            DockPanel.SetDock(_icon, Dock.Left);
            DockPanel.SetDock(_picture, Dock.Left);
            DockPanel.SetDock(_end, Dock.Right);
            DockPanel.SetDock(_dot, Dock.Right);
            _words.Child = _text;
            Child = new DockPanel { Children = { _icon, _picture, _end, _dot, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new Steady { Child = _top }, _words } } } };
        }

        private static readonly System.Windows.Data.IValueConverter Seen = new WordsSeen();
        private sealed class WordsSeen : System.Windows.Data.IValueConverter
        {
            public object Convert(object value, Type type, object p, System.Globalization.CultureInfo c) => string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
            public object ConvertBack(object value, Type type, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
        }
    }
}
