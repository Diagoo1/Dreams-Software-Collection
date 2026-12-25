using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Dreams.Controls
{
    /// <summary>A button that opens the ready sets of a page under its head; the arrow turns over while they are open.</summary>
    public sealed class SetsButton : Button
    {
        private readonly RotateTransform _turn = new RotateTransform();
        private readonly TextBlock _words = new TextBlock();
        /// <summary>What it opens.</summary>
        public Panel Cards;

        public SetsButton()
        {
            SetResourceReference(StyleProperty, typeof(Button));
            var arrow = new Path { Data = Geometry.Parse("M1,1 L5.5,5.5 10,1"), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 11, Height = 7, Margin = new Thickness(10, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = _turn };
            arrow.SetResourceReference(Shape.StrokeProperty, "TextBrush");
            _words.SetResourceReference(TextBlock.TextProperty, "Store_Sets");
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { _words, arrow } };
        }

        protected override void OnClick()
        {
            base.OnClick();
            bool open = Cards.Visibility != Visibility.Visible;
            Look.Move(_turn, RotateTransform.AngleProperty, open ? 180 : 0, 200);
            Flow.Run((FrameworkElement)Cards.Parent, () => Cards.Visibility = open ? Visibility.Visible : Visibility.Collapsed);
            if (open) Look.Enter(Cards);
        }
    }

    /// <summary>One ready set: pictures or a sign, its name, what it is for, and how many of it are left to choose.</summary>
    public sealed class SetCard : Button
    {
        private Card _ground;
        private readonly TextBlock _title = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 0) }, _text = new TextBlock { FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) };
        private readonly TextBlock _count = new TextBlock { FontSize = 12, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        private readonly Path _tick = new Path { Data = Geometry.Parse("M0.8,4.2 L3.6,7 L9.2,1.2"), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 10, Height = 8, Margin = new Thickness(0, 1, 6, 0), FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        private readonly ScaleTransform _grow = new ScaleTransform(1, 1);
        private readonly string _art;
        private Border _pill;
        private readonly string _key;

        private SetCard(string key)
        {
            _key = key;
            SetResourceReference(StyleProperty, "LinkCard");
            AutomationProperties.SetAutomationId(this, "Set_" + key);
            _text.SetResourceReference(StyleProperty, "Muted");
            Content = _ground = new Card { Padding = new Thickness(18, 16, 14, 15) };
        }

        /// <summary>A set with a drawn picture and a colour of its own; <paramref name="art"/> says which.</summary>
        public SetCard(string key, string art) : this(key)
        {
            _art = art;
            var picture = new SetArt(art) { Width = 54, Height = 54, Margin = new Thickness(0, 0, 18, 0), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = _grow };
            var ground = new SetGround { Padding = new Thickness(18, 18, 16, 18), Middle = 18 + 27 };
            picture.SetResourceReference(SetArt.InkProperty, "SetInk_" + art);
            ground.SetResourceReference(SetGround.InkProperty, "SetInk_" + art);
            foreach (var words in new[] { _count, (DependencyObject)_tick }) ((FrameworkElement)words).SetResourceReference(words == _count ? TextBlock.ForegroundProperty : Shape.StrokeProperty, "SetInk_" + art);
            _pill = new Border { CornerRadius = new CornerRadius(11), Height = 22, MinWidth = 30, Padding = new Thickness(9, 0, 9, 1), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top, Child = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { _tick, _count } } };
            _pill.SetResourceReference(Border.BackgroundProperty, "SetPill_" + art);
            _title.Margin = new Thickness(0);
            _title.FontSize = 16;
            DockPanel.SetDock(picture, Dock.Left);
            DockPanel.SetDock(_pill, Dock.Right);
            ground.Child = new DockPanel { Children = { picture, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new DockPanel { Children = { _pill, new Steady { Child = _title } } }, new Steady { Child = _text } } } } };
            Content = _ground = ground;
            Chosen = false;
            MouseEnter += (s, e) => Grow(1.07);
            MouseLeave += (s, e) => Grow(1);
        }

        private void Grow(double to) { Look.Move(_grow, ScaleTransform.ScaleXProperty, to, 160); Look.Move(_grow, ScaleTransform.ScaleYProperty, to, 160); }

        public SetCard(string key, IEnumerable<ImageSource> pictures) : this(key)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            _ground.Child = new StackPanel { Children = { row, new Steady { Child = _title }, new Steady { Child = _text } } };
            foreach (var source in pictures)
            {
                var image = new Image { Source = source, Width = 26, Height = 26, Margin = new Thickness(0, 0, 9, 0) };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                row.Children.Add(image);
            }
        }

        public bool Chosen
        {
            set
            {
                if (_art == null) { _ground.Marked = value; return; }
                _ground.SetResourceReference(Card.FillProperty, (value ? "SetOn_" : "SetGround_") + _art);
                _tick.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        /// <summary>What is left to choose of it, or that all of it is on.</summary>
        public void Say(string words) => _count.Text = words;

        public void Write(string inside)
        {
            _title.Text = Look.Text("Set_" + _key);
            _text.Text = Look.Text("Set_" + _key + "_Text");
            ToolTip = inside;
            AutomationProperties.SetName(this, _title.Text);
            AutomationProperties.SetHelpText(this, _text.Text);
        }
    }
}
