using System;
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

    /// <summary>The one card of the app: a rounded ground, no frame and no shadow. It can be drawn in another size than it is laid out in.</summary>
    [ContentProperty(nameof(Child))]
    public class Card : Decorator
    {
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Card), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(nameof(Padding), typeof(Thickness), typeof(Card), new FrameworkPropertyMetadata(new Thickness(20, 18, 20, 18), FrameworkPropertyMetadataOptions.AffectsMeasure));
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Thickness Padding { get => (Thickness)GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

        private readonly RectangleGeometry _shape = new RectangleGeometry { RadiusX = 16, RadiusY = 16 };
        internal Size Drawn { get => _shape.Rect.Size; set => _shape.Rect = new Rect(value); }

        public Card() { SetResourceReference(FillProperty, "CardBrush"); }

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

        protected override void OnRender(DrawingContext dc) => dc.DrawGeometry(Fill, null, _shape);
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

        private readonly FontIcon _icon = new FontIcon { FontSize = 20, Width = 24, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly ContentPresenter _action = new ContentPresenter();
        private readonly Steady _end = new Steady { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
        public FontIconData Icon { get => _icon.Icon ?? default; set => _icon.Icon = value; }
        public object Action { get => _action.Content; set => _action.Content = value; }

        /// <summary>A picture instead of the drawn icon, such as the icon of a program.</summary>
        public UIElement Picture { set { var row = (DockPanel)Child; row.Children.RemoveAt(0); DockPanel.SetDock(value, Dock.Left); row.Children.Insert(0, value); } }

        public RowCard()
        {
            Padding = new Thickness(18, 14, 16, 14);
            MinHeight = 70;
            _end.Child = _action;
            Flow.SetPart(_end, true);
            _icon.SetResourceReference(IconElement.ForegroundProperty, "IconBrush");
            var header = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap };
            header.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            header.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Header)) { Source = this });
            var text = new TextBlock { Margin = new Thickness(0, 3, 0, 0) };
            text.SetResourceReference(StyleProperty, "Muted");
            text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Description)) { Source = this });
            DockPanel.SetDock(_icon, Dock.Left);
            DockPanel.SetDock(_end, Dock.Right);
            Child = new DockPanel { Children = { _icon, _end, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new Steady { Child = header }, new Steady { Child = text } } } } };
        }
    }
}
