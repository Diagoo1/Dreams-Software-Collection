using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dreams.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Views
{
    public partial class StartupPage : UserControl, IPage
    {
        private List<(StartupItem Item, ImageSource Icon)> _items;
        private int _reading;

        public StartupPage()
        {
            InitializeComponent();
            Look.LanguageChanged += Draw;
            IsVisibleChanged += (s, e) => { if (IsVisible) Refresh(); };
        }

        FrameworkElement IPage.Sheet => Sheet;

        private async void Refresh()
        {
            int mine = ++_reading;
            List<(StartupItem, ImageSource)> items;
            try { items = await Task.Run(() => Startup.Machine.Read().OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => (i, FileIcon.Of(i.File))).ToList()); }
            catch (Exception ex) { Log.Error("Startup list", ex); return; }
            if (mine != _reading) return; // a newer reading is on its way
            // Coming back to the page usually finds the same list: nothing is built again then
            bool same = _items != null && _items.Count == items.Count && _items.Zip(items, (a, b) => a.Item.Id == b.Item1.Id && a.Item.IsOn == b.Item1.IsOn && a.Item.Command == b.Item1.Command).All(x => x);
            if (same) return;
            _items = items;
            Draw();
        }

        private void Draw()
        {
            if (_items == null) return;
            Count();
            List.Children.Clear();
            foreach (var (item, icon) in _items)
            {
                var toggle = new Switch();
                toggle.Show(item.IsOn);
                System.Windows.Automation.AutomationProperties.SetName(toggle, item.Name);
                var row = new RowCard { Icon = SegoeFluentIcons.PowerButton, Header = "\u200E" + item.Name + "\u200E", Description = Describe(item), Action = toggle, Margin = new Thickness(0, 0, 0, 8) };
                if (icon != null)
                {
                    var picture = new Image { Source = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
                    RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
                    row.Picture = picture;
                }
                toggle.Asked = async on =>
                {
                    if (!await ((MainWindow)Window.GetWindow(this)).SetStartup(item.Id, item.Name, on)) return false;
                    item.IsOn = on;
                    Count();
                    return true;
                };
                List.Children.Add(row);
            }
        }

        private void Count() => Summary.Text = _items.Count == 0 ? Look.Text("Startup_None") : Look.Text("Startup_Count", _items.Count(i => i.Item.IsOn), _items.Count);

        private static string Describe(StartupItem item)
        {
            var parts = new List<string>();
            if (Path.IsPathRooted(item.File) && !File.Exists(item.File)) parts.Add(Look.Text("Startup_Missing"));
            if (item.Publisher.Length > 0) parts.Add("\u200E" + item.Publisher + "\u200E");
            parts.Add(Look.Text(item.NeedsAdmin ? "Startup_Everyone" : "Startup_Me"));
            return string.Join(" · ", parts);
        }
    }
}
