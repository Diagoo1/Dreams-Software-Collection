using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Controls
{
    /// <summary>A coloured ground that fades in and out instead of jumping.</summary>
    public sealed class SoftGround : Border
    {
        public static readonly DependencyProperty ShownProperty = DependencyProperty.Register(nameof(Shown), typeof(bool), typeof(SoftGround), new PropertyMetadata(false, (d, e) => Look.Move((UIElement)d, OpacityProperty, (bool)e.NewValue ? 1 : 0, 120)));
        public bool Shown { get => (bool)GetValue(ShownProperty); set => SetValue(ShownProperty, value); }
        public SoftGround() { Opacity = 0; }
    }

    /// <summary>One of the buttons of the window: a drawn line, or a sign from the icons.</summary>
    public sealed class CaptionButton : Button
    {
        public static readonly DependencyProperty HotProperty = DependencyProperty.Register(nameof(Hot), typeof(bool), typeof(CaptionButton));
        public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(nameof(Shape), typeof(Geometry), typeof(CaptionButton));
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(FontIconData), typeof(CaptionButton));
        public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(nameof(IsOn), typeof(bool), typeof(CaptionButton));
        /// <summary>What it does is switched on now, such as the pin.</summary>
        public bool IsOn { get => (bool)GetValue(IsOnProperty); set => SetValue(IsOnProperty, value); }
        public static readonly DependencyProperty IsCloseProperty = DependencyProperty.Register(nameof(IsClose), typeof(bool), typeof(CaptionButton));

        /// <summary>The mouse is on it. Windows 11 keeps the mouse of the middle button for itself, so the window sets that one.</summary>
        public bool Hot { get => (bool)GetValue(HotProperty); set => SetValue(HotProperty, value); }
        public FontIconData Icon { get => (FontIconData)GetValue(IconProperty); set => SetValue(IconProperty, value); }
        public Geometry Shape { get => (Geometry)GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
        public bool IsClose { get => (bool)GetValue(IsCloseProperty); set => SetValue(IsCloseProperty, value); }

        public CaptionButton() { IsMouseDirectlyOverChanged += (s, e) => Hot = IsMouseOver; MouseEnter += (s, e) => Hot = true; MouseLeave += (s, e) => Hot = false; }
        public void Press() => OnClick();
    }

    public sealed class MenuEntry : ListBoxItem
    {
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(FontIconData), typeof(MenuEntry));
        public FontIconData Icon { get => (FontIconData)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    }

    /// <summary>The small name over a group of entries. In the narrow menu, and in a low window, only a short line is left of it.</summary>
    public sealed class MenuHead : ListBoxItem
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(MenuHead));
        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
        internal const double Low = 13;
        public MenuHead() { IsEnabled = false; IsHitTestVisible = false; ClipToBounds = true; }
    }

    /// <summary>One under the other. In a low window the names of the groups become short lines.</summary>
    public sealed class MenuPanel : Panel
    {
        private bool _low;
        private double High(UIElement child) => _low && child is MenuHead ? MenuHead.Low : child.DesiredSize.Height;

        protected override Size MeasureOverride(Size space)
        {
            double height = 0;
            foreach (UIElement child in InternalChildren) { child.Measure(new Size(space.Width, double.PositiveInfinity)); height += child.DesiredSize.Height; }
            _low = height > space.Height;
            return new Size(0, double.IsInfinity(space.Height) ? height : Math.Min(height, space.Height));
        }

        protected override Size ArrangeOverride(Size space)
        {
            double y = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                var child = InternalChildren[i];
                double height = High(child);
                child.Arrange(new Rect(0, y, space.Width, height));
                y += height;
            }
            return space;
        }
    }

    /// <summary>
    /// The side menu. One number, Openness, goes from 0 to 1, and everything that moves is worked out from it in the same frame:
    /// the menu, its words, its mark and the page. Nothing is laid out again on the way, so the cost is the same on any page.
    /// </summary>
    public sealed class SideMenu : ListBox
    {
        public const double Wide = 232, Narrow = 64, Slide = Wide - Narrow;
        private const double Edge = 10;
        private FrameworkElement _mark;
        private bool _starting;
        private FrameworkElement _glide;
        private MenuEntry _under;
        private readonly TranslateTransform _place = new TranslateTransform(), _glidePlace = new TranslateTransform();

        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(SideMenu), new PropertyMetadata(true));
        public static readonly DependencyProperty OpennessProperty = DependencyProperty.Register(nameof(Openness), typeof(double), typeof(SideMenu), new PropertyMetadata(1.0, (d, e) => ((SideMenu)d).Follow()));
        public static readonly DependencyProperty EntryWidthProperty = DependencyProperty.Register(nameof(EntryWidth), typeof(double), typeof(SideMenu), new PropertyMetadata(Wide - 2 * Edge));
        public bool IsOpen { get => (bool)GetValue(IsOpenProperty); private set => SetValue(IsOpenProperty, value); }
        public double Openness { get => (double)GetValue(OpennessProperty); set => SetValue(OpennessProperty, value); }
        /// <summary>The ground under the mouse: as wide as the menu will be, not as it is on the way.</summary>
        public double EntryWidth { get => (double)GetValue(EntryWidthProperty); private set => SetValue(EntryWidthProperty, value); }

        public event Action OpennessChanged;

        public SideMenu()
        {
            Width = Wide;
            SelectionChanged += (s, e) => PlaceMark(true);
            SizeChanged += (s, e) => PlaceMark(false);
            // One ground follows the mouse from entry to entry. One for each entry would leave a trail of fading grounds behind a quick mouse
            MouseMove += (s, e) => Under(EntryAt(e.GetPosition(this)));
            MouseLeave += (s, e) => Under(null);
        }

        public void Open(bool open, bool move)
        {
            if (open == IsOpen) return;
            IsOpen = open;
            EntryWidth = (open ? Wide : Narrow) - 2 * Edge;
            // The value jumps to its end before the motion takes it over; nobody should see that
            Under(null);
            _starting = true;
            Look.Move(this, OpennessProperty, open ? 1 : 0, move ? 220 : 0);
            _starting = false;
            if (!move || !Look.CanMove) Follow();
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _mark = (FrameworkElement)GetTemplateChild("Mark");
            _mark.RenderTransform = _place;
            _glide = (FrameworkElement)GetTemplateChild("Glide");
            _glide.RenderTransform = _glidePlace;
            Follow();
        }

        private void Follow()
        {
            if (_starting) return;
            if (_mark != null) _mark.Width = Look.Pixel(Narrow - 2 * Edge + Slide * Openness);
            OpennessChanged?.Invoke();
        }

        private void PlaceMark(bool move)
        {
            if (_mark == null || !(SelectedItem is MenuEntry entry) || entry.ActualHeight == 0) return;
            double y = entry.TranslatePoint(new Point(), (UIElement)_mark.Parent).Y;
            Look.Move(_place, TranslateTransform.YProperty, y, move && _mark.Opacity == 1 ? 180 : 0, true);
            _mark.Opacity = 1;
            if (entry == _under) Under(null); // the mark takes over from the ground under the mouse
        }

        internal MenuEntry EntryAt(Point at)
        {
            foreach (var item in Items)
                if (item is MenuEntry entry && entry.IsEnabled && !entry.IsSelected && entry.TransformToAncestor(this).TransformBounds(new Rect(entry.RenderSize)).Contains(at)) return entry;
            return null;
        }

        internal void Under(MenuEntry entry)
        {
            if (entry == _under || _glide == null) return;
            bool had = _under != null, seen = _glide.Opacity > 0.05; // still fading out counts as seen: it glides on from there
            _under = entry;
#if MEASURE
            Core.Log.Write("under " + entry?.Name);
#endif
            if (entry != null)
                Look.Move(_glidePlace, TranslateTransform.YProperty, entry.TranslatePoint(new Point(), (UIElement)_glide.Parent).Y, seen ? 110 : 0, true);
            if (had != (entry != null)) Look.Move(_glide, OpacityProperty, entry != null ? 1 : 0, 110);
        }
    }
}
