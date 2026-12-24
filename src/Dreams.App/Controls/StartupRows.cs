using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Controls
{
    /// <summary>The programs that start with Windows, each with its switch. A section of the tweaks.</summary>
    public sealed class StartupRows : ContentControl
    {
        private readonly Columns _lines = new Columns { Least = 360, Gap = 10, Most = 4 };
        private List<(StartupItem Item, ImageSource Icon, RowCard Card)> _items;
        private int _reading;
        private string _words = "";
        /// <summary>What was chosen and is not done yet, by the id of the program.</summary>
        private readonly Dictionary<string, bool> _wanted = new Dictionary<string, bool>();
        /// <summary>The number that are on, or that wait, has changed.</summary>
        public event Action Counted;

        public int All => _items?.Count ?? 0;
        public int On => _items?.Count(i => i.Item.IsOn) ?? 0;

        public IEnumerable<Step> Waiting() => (_items ?? new List<(StartupItem, ImageSource, RowCard)>()).Where(i => _wanted.ContainsKey(i.Item.Id)).Select(i => new Step
        {
            Name = "\u200E" + i.Item.Name + "\u200E", Place = Look.Text("Menu_Startup"), Icon = SegoeFluentIcons.SpeedHigh, On = _wanted[i.Item.Id], Machine = i.Item.NeedsAdmin,
            Back = () => { ((Switch)i.Card.Action).Show(i.Item.IsOn); Want(i.Item, i.Card, i.Item.IsOn); },
            Do = async () =>
            {
                bool on = _wanted[i.Item.Id];
                if (!await ((MainWindow)Window.GetWindow(this)).SetStartup(i.Item.Id, i.Item.Name, on)) return false;
                i.Item.IsOn = on;
                Want(i.Item, i.Card, on);
                return true;
            }
        }).ToList();

        private void Want(StartupItem item, RowCard card, bool on)
        {
            if (on == item.IsOn) _wanted.Remove(item.Id); else _wanted[item.Id] = on;
            Tags(item, card);
            Counted?.Invoke();
        }

        private void Tags(StartupItem item, RowCard card)
        {
            var tags = new List<(string, Hue)>();
            if (_wanted.TryGetValue(item.Id, out bool on)) tags.Add((Look.Text(on ? "Step_WillOn" : "Step_WillOff"), Hue.Accent));
            if (Path.IsPathRooted(item.File) && !File.Exists(item.File)) tags.Add((Look.Text("Startup_Missing"), Hue.Red));
            card.Tags(tags.ToArray());
        }

        public string Says => _items == null ? "" : Look.Text(_items.Count == 0 ? "Startup_None" : "Startup_Count", On, All);

        public StartupRows()
        {
            Focusable = false;
            Content = _lines;
            Look.LanguageChanged += Draw;
        }

        public async void Refresh()
        {
            int mine = ++_reading;
            List<(StartupItem, ImageSource)> items;
            try { items = await Task.Run(() => Startup.Machine.Read().OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => (i, FileIcon.Of(i.File))).ToList()); }
            catch (Exception ex) { Log.Error("Startup list", ex); return; }
            if (mine != _reading) return; // a newer reading is on its way
            // Coming back to the page usually finds the same list: nothing is built again then
            if (_items != null && _items.Count == items.Count && _items.Zip(items, (a, b) => a.Item.Id == b.Item1.Id && a.Item.IsOn == b.Item1.IsOn && a.Item.Command == b.Item1.Command).All(x => x)) return;
            _items = items.Select(i => (i.Item1, i.Item2, (RowCard)null)).ToList();
            foreach (string id in _wanted.Keys.ToList()) if (!items.Any(i => i.Item1.Id == id && i.Item1.IsOn != _wanted[id])) _wanted.Remove(id);
            Draw();
            Counted?.Invoke();
        }

        private void Draw()
        {
            if (_items == null) return;
            _lines.Children.Clear();
            for (int n = 0; n < _items.Count; n++)
            {
                var (item, icon, _) = _items[n];
                var toggle = new Switch();
                toggle.Show(_wanted.TryGetValue(item.Id, out bool wanted) ? wanted : item.IsOn);
                System.Windows.Automation.AutomationProperties.SetName(toggle, item.Name);
                var row = new RowCard { Icon = SegoeFluentIcons.PowerButton, Header = "\u200E" + item.Name + "\u200E", Description = Describe(item), Action = toggle, Picture = icon };
                Tags(item, row);
                toggle.Turned = () => Want(item, row, toggle.IsOn);
                _items[n] = (item, icon, row);
                _lines.Children.Add(row);
            }
            Filter(_words);
        }

        /// <summary>Shows what fits the words; says whether anything does.</summary>
        public bool Filter(string words)
        {
            _words = words;
            bool any = false;
            foreach (var i in _items ?? new List<(StartupItem, ImageSource, RowCard)>())
            {
                if (i.Card == null) continue;
                bool fits = PairList.Fits(i.Item.Name + " " + i.Item.Publisher + " " + Look.Text("Menu_Startup"), words);
                i.Card.Visibility = fits ? Visibility.Visible : Visibility.Collapsed;
                any |= fits;
            }
            _lines.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            return any;
        }

        private static string Describe(StartupItem item)
        {
            string who = Look.Text(item.NeedsAdmin ? "Startup_Everyone" : "Startup_Me");
            return item.Publisher.Length > 0 ? "\u200E" + item.Publisher + "\u200E · " + who : who;
        }
    }
}
