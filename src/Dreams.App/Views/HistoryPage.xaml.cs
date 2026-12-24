using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Dreams.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Views
{
    public partial class HistoryPage : UserControl, IPage
    {
        public HistoryPage()
        {
            InitializeComponent();
            Look.LanguageChanged += () => { if (IsVisible) Draw(); };
            IsVisibleChanged += (s, e) => { if (IsVisible) Draw(); };
        }

        FrameworkElement IPage.Sheet => Sheet;

        private static string Cleaned(Change c) =>
            Look.Text("History_Clean", Look.Size(long.TryParse(c.After, out long bytes) ? bytes : 0), c.Name.Length > 0 ? "\u200E" + c.Name + "\u200E" : Look.Text("Clean_" + c.Target));

        private static string Dns(Change c)
        {
            string v4 = c.After.Split('|')[0];
            return v4.Length == 0 ? Look.Text("History_DnsAuto") : Look.Text("History_Dns", "\u200E" + (c.Name.Length > 0 ? c.Name : v4.Replace(",", ", ")) + "\u200E");
        }

        private void Draw()
        {
            List.Children.Clear();
            System.Collections.Generic.List<Change> all;
            try { all = History.Mine.Read(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); Summary.Text = Look.Text("Failed"); return; }
            Summary.Text = Look.Text(all.Count == 0 ? "History_None" : "History_Text");
            foreach (var change in all.Take(200))
            {
                UIElement action;
                bool net = change.Kind == ChangeKind.Dns || change.Kind == ChangeKind.NetReset;
                bool moved = change.Kind == ChangeKind.Installed || change.Kind == ChangeKind.Removed;
                if (moved) action = null;
                else if (change.Kind == ChangeKind.Clean || change.Kind == ChangeKind.NetReset) action = new TextBlock { Text = Look.Text("History_Gone"), Style = (Style)FindResource("Muted") };
                else if (change.Undone) action = new TextBlock { Text = Look.Text("History_Undone"), Style = (Style)FindResource("Muted") };
                else
                {
                    var undo = new Button { Content = Look.Text("History_Undo") };
                    undo.Click += async (s, e) => { if (await ((MainWindow)Window.GetWindow(this)).Undo(change)) Draw(); };
                    action = undo;
                }
                List.Children.Add(new RowCard
                {
                    Icon = net ? SegoeFluentIcons.Globe : moved ? SegoeFluentIcons.AllApps : change.Kind == ChangeKind.Clean ? SegoeFluentIcons.Broom : change.Kind == ChangeKind.Tweak ? SegoeFluentIcons.Repair : SegoeFluentIcons.PowerButton, Margin = new Thickness(0, 0, 0, 8), Action = action,
                    Header = change.Kind == ChangeKind.NetReset ? Look.Text("Net_Reset") : net ? Dns(change) : moved ? Look.Text("History_" + change.Kind, "\u200E" + change.Name + "\u200E") : change.Kind == ChangeKind.Clean ? Cleaned(change) : Look.Text(change.After == "on" ? "History_On" : "History_Off", change.Kind == ChangeKind.Tweak ? "\u00AB" + Look.Text("Tweak_" + change.Target) + "\u00BB" : "\u200E" + change.Name + "\u200E"),
                    Description = Look.Text(net ? "Menu_Network" : moved ? "Menu_Apps" : change.Kind == ChangeKind.Clean ? "Menu_Clean" : change.Kind == ChangeKind.Tweak ? "Menu_Tweaks" : "Menu_Startup") + " · \u200E" + change.When.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + "\u200E",
                });
            }
        }
    }
}
