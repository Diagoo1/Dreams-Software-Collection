using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Controls
{
    /// <summary>What a search finds, floating under the field and just as wide: everything at first, fewer while typing. Arrows and Enter work from the field. It goes as soon as the user turns to something else.</summary>
    public sealed class Suggest
    {
        public struct Found { public string Name, Place; public FontIconData Icon; public object Key; }

        private readonly TextBox _box;
        private readonly Func<string[], IEnumerable<Found>> _find;
        private readonly Action<object> _chosen;
        private readonly StackPanel _list = new StackPanel();
        private readonly List<(Border Ground, FrameworkElement Row, object Key)> _rows = new List<(Border, FrameworkElement, object)>();
        private readonly Drop _drop;
        private Window _window;
        private int _at;
        private bool _emptying;
        private readonly DispatcherTimer _away = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };

        public Suggest(TextBox box, Func<string[], IEnumerable<Found>> find, Action<object> chosen)
        {
            (_box, _find, _chosen) = (box, find, chosen);
            var view = new ScrollViewer { MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = _list };
            view.ScrollChanged += (s, e) => _list.Margin = new Thickness(0, 0, view.ScrollableHeight > 0 ? 12 : 0, 0); // the bar stands beside the rows, not on them
            _drop = new Drop(box, view, 0, true);
            // Not by the keyboard alone: Windows gives it back by itself when the app is chosen again
            box.LostKeyboardFocus += (s, e) => _drop.Close();
            box.PreviewMouseLeftButtonUp += (s, e) => { if (!_drop.IsOpen) Show(); };
            box.TextChanged += (s, e) => { if (!_emptying) Show(); };
            box.PreviewKeyDown += OnKey;
            box.IsVisibleChanged += (s, e) => _drop.Close();
            // The mouse has left the field and the list: they are no longer wanted
            _away.Tick += (s, e) => { _away.Stop(); if (!_box.IsMouseOver && !_drop.IsMouseOver) Leave(); };
            foreach (var part in new[] { box, _drop.Ground })
            {
                part.MouseLeave += (s, e) => { _away.Stop(); if (_drop.IsOpen) _away.Start(); };
                part.MouseEnter += (s, e) => _away.Stop();
            }
            box.Loaded += (s, e) =>
            {
                if (_window != null || (_window = Window.GetWindow(box)) == null) return;
                _window.PreviewMouseDown += (a, b) => { if (!_box.IsMouseOver && !_drop.IsMouseOver) End(); };
                // The title bar belongs to Windows and tells of a press in its own way
                (PresentationSource.FromVisual(_window) as HwndSource)?.AddHook((IntPtr h, int message, IntPtr a, IntPtr b, ref bool c) => { if (message == 0xA1 || message == 0xA4 || message == 0xA7) End(); return IntPtr.Zero; });
                _window.LocationChanged += (a, b) => _drop.Close();
                _window.SizeChanged += (a, b) => _drop.Close();
                _window.Deactivated += (a, b) => _drop.Close();
            };
        }

        /// <summary>Closes the list and gives up the keyboard, so that the next press opens it again.</summary>
        private void Leave()
        {
            _drop.Close();
            if (!_box.IsKeyboardFocusWithin) return;
            FocusManager.SetFocusedElement(FocusManager.GetFocusScope(_box), null);
            Keyboard.ClearFocus();
        }

        private void Clear()
        {
            _emptying = true;
            _box.Text = "";
            _emptying = false;
        }

        /// <summary>A press anywhere else: the search is over and its field empty again.</summary>
        private void End()
        {
            if (!_drop.IsOpen && !_box.IsKeyboardFocusWithin && _box.Text == "") return;
            Clear();
            Leave();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            _away.Stop();
            if (e.Key == Key.Escape && _drop.IsOpen) _drop.Close();
            else if (e.Key == Key.Down || e.Key == Key.Up) { if (!_drop.IsOpen) Show(); else Mark(_at + (e.Key == Key.Down ? 1 : -1)); }
            else if (e.Key == Key.Enter && _drop.IsOpen && _at >= 0 && _at < _rows.Count) Choose(_rows[_at].Key);
            else return;
            e.Handled = true;
        }

        private void Mark(int to)
        {
            if (_rows.Count == 0) return;
            _at = Math.Max(0, Math.Min(_rows.Count - 1, to));
            for (int i = 0; i < _rows.Count; i++) _rows[i].Ground.Visibility = i == _at ? Visibility.Visible : Visibility.Collapsed;
            _rows[_at].Row.BringIntoView();
        }

        private void Choose(object key)
        {
            Clear();
            Leave();
            _chosen(key);
        }

        private void Show()
        {
            if (!_box.IsVisible) return;
            _away.Stop();
            var words = _box.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            _list.Children.Clear();
            _rows.Clear();
            _at = -1;
            foreach (var f in _find(words)) _list.Children.Add(Line(f, words));
            if (_rows.Count == 0)
            {
                var none = new TextBlock { Text = Look.Text("Tweaks_Nothing"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 10) };
                none.SetResourceReference(FrameworkElement.StyleProperty, "Muted");
                _list.Children.Add(none);
            }
            else if (words.Length > 0) Mark(0); // Enter opens the best one
            _drop.Open();
        }

        private FrameworkElement Line(Found f, string[] words)
        {
            var icon = new FontIcon { Icon = f.Icon, FontSize = 17, Width = 17, Margin = new Thickness(0, 0, 12, 0) };
            icon.SetResourceReference(IconElement.ForegroundProperty, "IconBrush");
            var place = new TextBlock { Text = f.Place, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            place.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            var name = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            int at = words.Length == 0 ? -1 : f.Name.IndexOf(words[0], StringComparison.CurrentCultureIgnoreCase);
            if (at < 0) name.Text = f.Name;
            else
            {
                int end = Math.Min(f.Name.Length, at + words[0].Length);
                // Arabic letters join, so a word is not cut into parts of different weight
                if (Look.Direction == FlowDirection.RightToLeft) { while (at > 0 && f.Name[at - 1] != ' ') at--; while (end < f.Name.Length && f.Name[end] != ' ') end++; }
                name.Inlines.Add(new Run(f.Name.Substring(0, at)));
                var hit = new Run(f.Name.Substring(at, end - at)) { FontWeight = FontWeights.Bold };
                hit.SetResourceReference(TextElement.ForegroundProperty, "BrandBrush");
                name.Inlines.Add(hit);
                name.Inlines.Add(new Run(f.Name.Substring(end)));
            }
            DockPanel.SetDock(icon, Dock.Left);
            DockPanel.SetDock(place, Dock.Right);
            var button = new Button { Focusable = false, Height = 38, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = new DockPanel { Children = { icon, place, name } } };
            button.SetResourceReference(FrameworkElement.StyleProperty, "DropRow");
            AutomationProperties.SetName(button, f.Name + ", " + f.Place);
            button.Click += (s, e) => Choose(f.Key);
            var ground = new Border { CornerRadius = new CornerRadius(10), Visibility = Visibility.Collapsed };
            ground.SetResourceReference(Border.BackgroundProperty, "SoftBrush");
            var row = new Grid { Margin = new Thickness(0, 1, 0, 1), Children = { ground, button } };
            _rows.Add((ground, row, f.Key));
            return row;
        }
    }
}
