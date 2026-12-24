using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Dreams.Controls
{
    /// <summary>
    /// An on-off switch that asks before it changes: it moves at once, and goes back if the change did not happen.
    /// Two grounds and one knob, so dozens of them on a page weigh next to nothing.
    /// </summary>
    public sealed class Switch : ToggleButton
    {
        private const double Way = 20;
        private readonly TranslateTransform _place = new TranslateTransform();
        private UIElement _color;
        private bool _busy;

        public bool IsOn { get; private set; }
        /// <summary>Does the work and says whether it is done.</summary>
        public Func<bool, Task<bool>> Asked;

        /// <summary>Shows a state that was read, without asking.</summary>
        public void Show(bool on) { if (_busy) return; IsOn = on; IsChecked = on; Draw(false); }

        // The mouse, the keyboard and screen readers all come through here
        protected override async void OnToggle()
        {
            if (_busy) return;
            base.OnToggle();
            bool on = IsChecked == true;
            Draw(true);
            _busy = true;
            bool done = false;
            try { done = Asked != null && await Asked(on); }
            catch (Exception ex) { Core.Log.Error("Switch", ex); }
            _busy = false;
            if (done) IsOn = on;
            else { IsChecked = IsOn; Draw(true); }
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            ((UIElement)GetTemplateChild("Knob")).RenderTransform = _place;
            _color = (UIElement)GetTemplateChild("Color");
            Draw(false);
        }

        private void Draw(bool move)
        {
            if (_color == null) return;
            bool on = IsChecked == true;
            Look.Move(_place, TranslateTransform.XProperty, on ? Way : 0, move ? 140 : 0, true);
            Look.Move(_color, OpacityProperty, on ? 1 : 0, move ? 140 : 0);
        }
    }
}
