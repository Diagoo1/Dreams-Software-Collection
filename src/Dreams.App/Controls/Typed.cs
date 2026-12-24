using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Dreams.Controls
{
    /// <summary>
    /// A line that writes itself, letter by letter, with a caret behind it. Each page has messages of its own; one stays a while, is taken back, and the next is written.
    /// Nothing around it moves, and it rests while the window is not in use.
    /// </summary>
    public sealed class Typed : Canvas
    {
        private const int Stay = 9000;
        private static readonly Random Dice = new Random();
        private readonly TextBlock _text = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly Border _caret = new Border { Width = 2, Height = 15, CornerRadius = new CornerRadius(1), Margin = new Thickness(3, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0 };
        private readonly DispatcherTimer _clock = new DispatcherTimer(DispatcherPriority.Background);
        private string _key = "", _whole = "";
        private int _shown, _last = -1, _blinks;
        private bool _back, _awake;

        public Typed()
        {
            ClipToBounds = true;
            Height = 24;
            IsHitTestVisible = false;
            _text.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            _caret.SetResourceReference(Border.BackgroundProperty, "BrandBrush");
            Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Height = 24, Children = { _text, _caret } });
            _clock.Tick += (s, e) => Step();
            Awake.Follow(this, on =>
            {
                _awake = on;
                if (on) { Wait(_shown < _whole.Length ? 60 : 530); return; }
                _clock.Stop();
                (_back, _shown) = (false, _whole.Length);
                _text.Text = _whole;
                _caret.Opacity = 0;
            });
        }

        /// <summary>The messages of a page, in one word of the language with | between them.</summary>
        public void Say(string key)
        {
            if (key != _key) _last = -1;
            _key = key;
            Next();
        }

        private void Next()
        {
            var all = Look.Text(_key).Split('|');
            int n = Dice.Next(all.Length);
            if (n == _last) n = (n + 1) % all.Length;
            (_last, _whole, _back) = (n, all[n], false);
            AutomationProperties.SetName(this, _whole);
            _shown = _awake ? 0 : _whole.Length;
            _text.Text = _whole.Substring(0, _shown);
            if (_awake) { _caret.Opacity = 1; Wait(320); } // the page has come in by then
        }

        private void Wait(int ms) { _clock.Stop(); _clock.Interval = TimeSpan.FromMilliseconds(ms); _clock.Start(); }

        private void Step()
        {
            if (_back)
            {
                _shown = Math.Max(0, _shown - 2);
                _text.Text = _whole.Substring(0, _shown);
                if (_shown == 0) Next(); else Wait(16);
                return;
            }
            if (_shown < _whole.Length)
            {
                _caret.Opacity = 1;
                _blinks = 0;
                char c = _whole[_shown++];
                _text.Text = _whole.Substring(0, _shown);
                Wait(c == '.' || c == ',' || c == '،' ? 190 : c == ' ' ? 60 : Dice.Next(26, 58)); // the uneven pace of a hand
                return;
            }
            if (_blinks * 530 >= Stay) { _caret.Opacity = 1; _back = true; Wait(16); return; }
            // A few blinks, then the caret is gone until the next message
            _caret.Opacity = ++_blinks < 8 && _blinks % 2 == 0 ? 1 : 0;
            if (_blinks < 8) Wait(530); else { _blinks = Stay; Wait(Stay - 8 * 530); }
        }
    }
}
