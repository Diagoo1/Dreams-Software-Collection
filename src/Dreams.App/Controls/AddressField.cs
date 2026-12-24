using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Dreams.Core;

namespace Dreams.Controls
{
    /// <summary>
    /// The address of a server in its four parts, as Windows asks for it. Only numbers up to 255 go in, and a part that is full hands over to the next one;
    /// a dot, a space or Tab does it too, Backspace goes back, and a whole address can be pasted anywhere.
    /// </summary>
    public sealed class AddressField : Border
    {
        private readonly TextBox[] _parts;
        private int _at;

        public AddressField(string name, string id)
        {
            CornerRadius = new CornerRadius(12);
            Padding = new Thickness(8, 6, 8, 6);
            FlowDirection = FlowDirection.LeftToRight;
            SetResourceReference(BackgroundProperty, "FieldBrush");
            var row = new Grid();
            _parts = Enumerable.Range(0, 4).Select(i =>
            {
                var box = new TextBox { MaxLength = 3 };
                box.SetResourceReference(StyleProperty, "AddressPart");
                AutomationProperties.SetName(box, name + " " + (i + 1));
                AutomationProperties.SetAutomationId(box, id + (i + 1));
                box.GotKeyboardFocus += (s, e) => { _at = i; box.SelectAll(); };
                box.PreviewTextInput += (s, e) => { _at = i; foreach (char c in e.Text) Put(c); e.Handled = true; };
                box.PreviewKeyDown += (s, e) => { _at = i; e.Handled = Key(e.Key); };
                box.PreviewMouseLeftButtonDown += (s, e) => { if (box.IsKeyboardFocused) return; box.Focus(); e.Handled = true; };
                DataObject.AddPastingHandler(box, (s, e) => { _at = i; Paste(e.DataObject.GetData(DataFormats.UnicodeText) as string); e.CancelCommand(); });
                return box;
            }).ToArray();
            for (int i = 0; i < 4; i++)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetColumn(_parts[i], i * 2);
                row.Children.Add(_parts[i]);
                if (i == 3) break;
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var dot = new TextBlock { Text = ".", FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
                dot.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                Grid.SetColumn(dot, i * 2 + 1);
                row.Children.Add(dot);
            }
            Child = row;
        }

        public Control First => _parts[0];

        /// <summary>Empty if nothing was written at all.</summary>
        public string Text
        {
            get => _parts.All(p => p.Text.Length == 0) ? "" : string.Join(".", _parts.Select(p => p.Text));
            set { var all = (value ?? "").Split('.'); for (int i = 0; i < 4; i++) _parts[i].Text = all.Length == 4 ? all[i] : ""; }
        }

        private void Go(int to, bool all = true)
        {
            if (to < 0 || to > 3) return;
            _at = to;
            _parts[to].Focus();
            if (all) _parts[to].SelectAll(); else _parts[to].CaretIndex = _parts[to].Text.Length;
        }

        internal void Put(char c)
        {
            var box = _parts[_at];
            if (c == '.' || c == ',' || c == ' ') { if (box.Text.Length > 0 && box.SelectionLength < box.Text.Length) Go(_at + 1); return; }
            double digit = char.GetNumericValue(c); // the numbers of an Arabic keyboard count too
            if (!char.IsDigit(c) || digit < 0) return;
            string next = box.Text.Remove(box.SelectionStart, box.SelectionLength).Insert(box.SelectionStart, ((int)digit).ToString());
            if (next.Length > 1 && next[0] == '0') next = next.TrimStart('0').PadLeft(1, '0');
            if (next.Length > 3 || int.Parse(next) > 255) return;
            int caret = box.SelectionStart + 1;
            box.Text = next;
            box.CaretIndex = Math.Min(caret, next.Length);
            // Nothing more fits after 26, or after a 0
            if (box.CaretIndex == next.Length && (next.Length == 3 || next == "0" || int.Parse(next) > 25)) Go(_at + 1);
        }

        private bool Key(Key key)
        {
            var box = _parts[_at];
            bool start = box.CaretIndex == 0 && box.SelectionLength == 0, end = box.CaretIndex == box.Text.Length || box.SelectionLength == box.Text.Length;
            switch (key)
            {
                case System.Windows.Input.Key.Space: Put(' '); return true;
                case System.Windows.Input.Key.Back when box.Text.Length == 0 && _at > 0: Go(_at - 1, false); return true;
                case System.Windows.Input.Key.Left when (start || box.SelectionLength == box.Text.Length) && _at > 0: Go(_at - 1, false); return true;
                case System.Windows.Input.Key.Right when end && _at < 3: Go(_at + 1); return true;
                default: return false;
            }
        }

        internal void Paste(string text)
        {
            string whole = Network.Address(text);
            if (whole != null && !whole.Contains(":")) { Text = whole; Go(3, false); return; }
            foreach (char c in (text ?? "").Trim().Take(15)) Put(c);
        }
    }
}
