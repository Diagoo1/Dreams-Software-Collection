using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Controls
{
    /// <summary>One change that is chosen and waits: nothing has been done yet, and it can still be taken back.</summary>
    public sealed class Step
    {
        public string Name, Place, Risk;
        public bool On, Machine;
        public FontIconData Icon;
        /// <summary>Instead of the drawn icon, such as the icon of a program.</summary>
        public ImageSource Picture;
        /// <summary>The coloured word; without one it says whether something is turned on or off, and an empty one is left out.</summary>
        public string Word;
        /// <summary>Carries it out, and says whether it is done.</summary>
        public Func<Task<bool>> Do;
        public Action Back;
        /// <summary>What it belongs to.</summary>
        public object Of;
    }

    /// <summary>The changes that wait, one under the other: what each will do, what is risky about it, and a way back.</summary>
    public sealed class StepList : StackPanel
    {
        /// <summary>One was taken back; or the last one.</summary>
        public event Action Changed, Emptied;

        public bool Ordered { get; }

        /// <param name="sorted">The order matters: each shows its number, can be dragged to another place, or sent to the top.</param>
        public StepList(IEnumerable<Step> steps, bool sorted = false)
        {
            Ordered = sorted;
            foreach (var step in steps)
            {
                var icon = new Tile { Side = 42, Icon = step.Icon, Hue = step.Risk != null ? Hue.Red : Hue.Accent, Margin = new Thickness(0, 0, 14, 0), Picture = step.Picture };
                var back = new Button { Content = new FontIcon { Icon = sorted ? SegoeFluentIcons.Cancel : SegoeFluentIcons.Undo, FontSize = sorted ? 12 : 14 }, ToolTip = Look.Text(sorted ? "Turn_Remove" : "Settings_Undo"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(sorted ? 2 : 8, 0, 0, 0) };
                back.SetResourceReference(StyleProperty, "IconButton");
                AutomationProperties.SetAutomationId(back, "StepBack");
                AutomationProperties.SetName(back, Look.Text(sorted ? "Turn_Remove" : "Settings_Undo") + ": " + step.Name);
                var what = new Tag { Text = step.Word ?? Look.Text(step.On ? "Step_On" : "Step_Off"), Hue = step.Word != null ? Hue.Accent : step.On ? Hue.Green : Hue.Quiet, Margin = new Thickness(0, 0, 8, 0), Visibility = step.Word == "" ? Visibility.Collapsed : Visibility.Visible };
                var place = new TextBlock { Text = step.Place, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
                place.SetResourceReference(StyleProperty, "Muted");
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = step.Name, FontSize = 14.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }, new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0), Children = { what, place } } } };
                if (step.Risk != null)
                {
                    var risk = new TextBlock { Text = step.Risk, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Margin = new Thickness(0, 5, 0, 0) };
                    risk.SetResourceReference(TextBlock.ForegroundProperty, "Hue_Red");
                    words.Children.Add(risk);
                }
                DockPanel.SetDock(icon, Dock.Left);
                DockPanel.SetDock(back, Dock.Right);
                var card = new Card { Radius = 12, Edge = null, Padding = new Thickness(sorted ? 14 : 12, 10, 10, 10), Margin = new Thickness(0, 0, 0, 6), Tag = step, Rest = "RowBrush", Marked = false };
                var line = new DockPanel();
                if (sorted) Sort(card, line, step);
                line.Children.Add(icon);
                line.Children.Add(back);
                if (sorted) line.Children.Add(_tops[card]);
                line.Children.Add(words);
                card.Child = line;
                card.Answer();
                back.Click += (s, e) => { step.Back(); Leave(card); };
                Children.Add(card);
            }
            if (sorted) Number();
#if MEASURE
            if (sorted && Program.Option("--drag") is string drag) Loaded += (s, e) => { if (_rehearsed) return; _rehearsed = true; Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Rehearse(drag))); };
#endif
        }

        private void Leave(Card card)
        {
            if (_held == card) Drop(false);
            Children.Remove(card);
            Number();
            Changed?.Invoke();
            if (Children.Count == 0) Emptied?.Invoke();
        }

        /// <summary>Its turn has come, so it no longer waits here.</summary>
        public void Take(object of)
        {
            var card = Children.OfType<Card>().FirstOrDefault(c => ((Step)c.Tag).Of == of);
            if (card != null) Leave(card);
        }

        // ---- The order

        /// <summary>The new order, after one was moved.</summary>
        public event Action<IReadOnlyList<Step>> Sorted;

        private readonly Dictionary<Card, TextBlock> _numbers = new Dictionary<Card, TextBlock>();
        private readonly Dictionary<Card, Button> _tops = new Dictionary<Card, Button>();
        /// <summary>Six dots: here it can be taken hold of.</summary>
        private static readonly Geometry Dots = Geometry.Parse("M0,1.5 a1.5,1.5 0 1 1 3,0 a1.5,1.5 0 1 1 -3,0 M6,1.5 a1.5,1.5 0 1 1 3,0 a1.5,1.5 0 1 1 -3,0 M0,7.5 a1.5,1.5 0 1 1 3,0 a1.5,1.5 0 1 1 -3,0 M6,7.5 a1.5,1.5 0 1 1 3,0 a1.5,1.5 0 1 1 -3,0 M0,13.5 a1.5,1.5 0 1 1 3,0 a1.5,1.5 0 1 1 -3,0 M6,13.5 a1.5,1.5 0 1 1 3,0 a1.5,1.5 0 1 1 -3,0");
        private readonly DispatcherTimer _roll = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(16) };
        private Card _held;
        private bool _moving;
        private double _from;
        private int _to;

        private static TranslateTransform Place(UIElement card) => (TranslateTransform)card.RenderTransform;
        private static double Room(UIElement card) => ((FrameworkElement)card).ActualHeight + ((FrameworkElement)card).Margin.Bottom;

        private void Sort(Card card, DockPanel line, Step step)
        {
            card.RenderTransform = new TranslateTransform();
            card.Cursor = Cursors.SizeNS;
            var grip = new System.Windows.Shapes.Path { Data = Dots, Opacity = 0.55, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), ToolTip = Look.Text("Turn_Drag") };
            grip.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "MutedBrush");
            var number = _numbers[card] = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var badge = new Border { MinWidth = 26, Height = 26, CornerRadius = new CornerRadius(13), Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Child = number };
            var top = _tops[card] = new Button { Content = new FontIcon { Icon = SegoeFluentIcons.Up, FontSize = 13 }, ToolTip = Look.Text("Turn_First"), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Arrow };
            top.SetResourceReference(StyleProperty, "IconButton");
            AutomationProperties.SetAutomationId(top, "StepFirst");
            AutomationProperties.SetName(top, Look.Text("Turn_First") + ": " + step.Name);
            top.Click += (s, e) => { if (_held == null) Put(card, 0); };
            DockPanel.SetDock(grip, Dock.Left);
            DockPanel.SetDock(badge, Dock.Left);
            DockPanel.SetDock(top, Dock.Right);
            line.Children.Add(grip);
            line.Children.Add(badge);
            card.MouseLeftButtonDown += (s, e) => { if (_held == null && card.CaptureMouse()) { Hold(card, e.GetPosition(this).Y); e.Handled = true; } };
            card.MouseMove += (s, e) => { if (_held == card) Drag(e.GetPosition(this).Y); };
            card.MouseLeftButtonUp += (s, e) => { if (_held == card) Drop(true); };
            card.LostMouseCapture += (s, e) => { if (_held == card) Drop(false); };
        }

        /// <summary>While one is held, the numbers already say what the order would be.</summary>
        private void Number(int own = 0, int to = 0)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                if (!(Children[i] is Card card) || !_numbers.TryGetValue(card, out var number)) continue;
                int place = i == own ? to : i > own && i <= to ? i - 1 : i < own && i >= to ? i + 1 : i;
                number.Text = (place + 1).ToString();
                // The first one stands out: it is the next to be installed
                number.SetResourceReference(TextBlock.ForegroundProperty, place == 0 ? "OnMainBrush" : "Hue_Accent");
                ((Border)number.Parent).SetResourceReference(Border.BackgroundProperty, place == 0 ? "MainBrush" : "SoftBrush");
                _tops[card].Visibility = place == 0 ? Visibility.Hidden : Visibility.Visible;
            }
        }

        private void Hold(Card card, double at) => (_held, _from, _to, _moving) = (card, at, Children.IndexOf(card), false);

        /// <summary>The held one follows the mouse, and the others make room for it. Nothing is laid out until it is let go.</summary>
        private void Drag(double at)
        {
            int own = Children.IndexOf(_held);
            double far = at - _from;
            if (!_moving)
            {
                if (Math.Abs(far) < 5 || Children.Count < 2) return;
                _moving = true;
                SetZIndex(_held, 1);
                _held.SetResourceReference(Card.FillProperty, "RowOnBrush");
                _roll.Tick += Roll;
                _roll.Start();
            }
            double before = 0, after = 0;
            for (int i = 0; i < Children.Count; i++) if (i < own) before += Room(Children[i]); else if (i > own) after += Room(Children[i]);
            far = Math.Round(Math.Max(-before, Math.Min(after, far)) * Look.Scale) / Look.Scale;
            var place = Place(_held);
            place.BeginAnimation(TranslateTransform.YProperty, null);
            place.Y = far;
            // It takes the place of another once it covers half of it
            int to = own;
            double room = 0;
            for (int i = own + 1; i < Children.Count && far > room + Room(Children[i]) / 2; i++) { room += Room(Children[i]); to = i; }
            room = 0;
            for (int i = own - 1; i >= 0 && -far > room + Room(Children[i]) / 2; i--) { room += Room(Children[i]); to = i; }
            if (to == _to) return;
            _to = to;
            Number(own, to);
            for (int i = 0; i < Children.Count; i++)
                if (i != own) Slide(Children[i], i > own && i <= to ? -Room(_held) : i < own && i >= to ? Room(_held) : 0);
        }

        private readonly Dictionary<UIElement, double> _aims = new Dictionary<UIElement, double>();
        private void Slide(UIElement card, double y)
        {
            if ((_aims.TryGetValue(card, out double aim) ? aim : 0) == y) return;
            _aims[card] = y;
            Look.Move(Place(card), TranslateTransform.YProperty, y, 150, true);
        }

        /// <summary>Near the upper or lower end of what can be seen, the list goes on by itself.</summary>
        private void Roll(object sender, EventArgs e)
        {
            if (_held == null || !_held.IsMouseCaptured) return;
            DependencyObject up = this;
            while (up != null && !(up is ScrollViewer)) up = VisualTreeHelper.GetParent(up);
            if (!(up is ScrollViewer view)) return;
            double y = Mouse.GetPosition(view).Y, step = y < 36 ? y - 36 : y > view.ActualHeight - 36 ? y - view.ActualHeight + 36 : 0;
            if (step == 0) return;
            double old = view.VerticalOffset;
            view.ScrollToVerticalOffset(old + Math.Round(Math.Max(-10, Math.Min(10, step / 3))));
            view.UpdateLayout();
            if (view.VerticalOffset != old) Drag(Mouse.GetPosition(this).Y);
        }

        private void Drop(bool stays)
        {
            var (card, to, moved) = (_held, _to, _moving);
            _held = null;
            _moving = false;
            _roll.Stop();
            _roll.Tick -= Roll;
            card.ReleaseMouseCapture();
            if (!moved) return;
            card.Marked = false;
            Put(card, stays ? to : Children.IndexOf(card));
        }

        /// <summary>Gives it its new place. Each one is laid out there at once, and slides the rest of the way from where it was seen.</summary>
        private void Put(Card card, int to)
        {
            int own = Children.IndexOf(card);
            var seen = new Dictionary<UIElement, double>();
            double y = 0;
            foreach (UIElement c in Children) { seen[c] = y + Place(c).Y; y += Room(c); }
            if (to != own) { Children.RemoveAt(own); Children.Insert(to, card); }
            _aims.Clear();
            y = 0;
            foreach (UIElement c in Children)
            {
                SetZIndex(c, c == card ? 1 : 0);
                var place = Place(c);
                place.BeginAnimation(TranslateTransform.YProperty, null);
                place.Y = seen[c] - y;
                Look.Move(place, TranslateTransform.YProperty, 0, 170, true);
                y += Room(c);
            }
            Number();
            if (to == own) return;
            Sorted?.Invoke(Children.OfType<Card>().Select(c => (Step)c.Tag).ToList());
        }
#if MEASURE

        private bool _rehearsed;
        /// <summary>For a test without a mouse: "2:0" takes the third to the first place and keeps holding it, "2:0:drop" lets it go.</summary>
        private void Rehearse(string drag)
        {
            var part = drag.Split(':');
            int own = int.Parse(part[0]), to = int.Parse(part[1]);
            if (own >= Children.Count || to >= Children.Count) return;
            double far = 0;
            for (int i = Math.Min(own, to); i < Math.Max(own, to); i++) far += Room(Children[i]);
            Hold((Card)Children[own], 0);
            Drag(to < own ? 14 - far : far - 14);
            if (part.Length > 2) Drop(true);
        }
#endif
    }
}
