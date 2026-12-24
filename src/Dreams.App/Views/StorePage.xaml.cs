using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dreams.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Views
{
    /// <summary>The programs that can be installed from the internet, each from its maker.</summary>
    public partial class StorePage : UserControl, IPage
    {
        private sealed class Row
        {
            public CatalogueEntry Entry; public RowCard Card; public string Words;
            public readonly CheckBox Box = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            public readonly Button Site = new Button { Content = new FontIcon { Icon = SegoeFluentIcons.Globe, FontSize = 15 } };
            public bool IsHere; public Func<string> Says; public Hue Hue;
            public bool Chosen => Box.IsChecked == true;
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly Dictionary<CatalogueSection, (GroupHead Head, Tab Tab)> _sections = new Dictionary<CatalogueSection, (GroupHead, Tab)>();
        /// <summary>What people put on a new computer, in one press.</summary>
        private static readonly (string Key, string[] Ids)[] Sets =
        {
            ("Basics", new[] { "Google.Chrome", "7zip.7zip", "VideoLAN.VLC", "SumatraPDF.SumatraPDF", "Notepad++.Notepad++" }),
            ("Games", new[] { "Valve.Steam", "EpicGames.EpicGamesLauncher", "Discord.Discord", "OBSProject.OBSStudio" }),
            ("Study", new[] { "TheDocumentFoundation.LibreOffice", "Notion.Notion", "Zoom.Zoom", "Adobe.Acrobat.Reader.64-bit" }),
            ("Code", new[] { "Microsoft.VisualStudioCode", "Git.Git", "Python.Python.3.14", "OpenJS.NodeJS.LTS" }),
        };

        private sealed class Bundle
        {
            public readonly string Key;
            public readonly List<Row> Rows;
            public readonly Button Card = new Button();
            private readonly Card _ground;
            private readonly TextBlock _title = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 0) }, _text = new TextBlock { FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) };

            public Bundle(string key, List<Row> rows)
            {
                (Key, Rows) = (key, rows);
                Card.SetResourceReference(StyleProperty, "LinkCard");
                System.Windows.Automation.AutomationProperties.SetAutomationId(Card, "Set_" + key);
                _text.SetResourceReference(StyleProperty, "Muted");
                var pictures = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
                foreach (var r in rows)
                {
                    var image = new Image { Source = PictureOf(r.Entry.Id), Width = 26, Height = 26, Margin = new Thickness(0, 0, 9, 0) };
                    RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                    pictures.Children.Add(image);
                }
                Card.Content = _ground = new Card { Padding = new Thickness(18, 16, 14, 15), Child = new StackPanel { Children = { pictures, new Steady { Child = _title }, new Steady { Child = _text } } } };
            }

            public bool Chosen { set => _ground.Marked = value; }
            public void Write()
            {
                _title.Text = Look.Text("Set_" + Key);
                _text.Text = Look.Text("Set_" + Key + "_Text");
                Card.ToolTip = Mark(string.Join(", ", Rows.Select(r => r.Entry.Name)));
                System.Windows.Automation.AutomationProperties.SetName(Card, _title.Text);
            }
        }

        private readonly List<Bundle> _sets = new List<Bundle>();

        /// <summary>Takes all of a set; if all of it is taken, leaves it.</summary>
        private void Take(Bundle set)
        {
            if (_working) return;
            var free = set.Rows.Where(r => !r.IsHere).ToList();
            Choose(free, !free.All(r => r.Chosen));
        }

        private void Choose(List<Row> rows, bool on)
        {
            _choosing = true;
            _said = null;
            foreach (var r in rows) r.Box.IsChecked = on;
            _choosing = false;
            Count();
        }

        /// <summary>What can be chosen of what shows now, or of one section of it. What is installed already is left out: choosing all is for installing.</summary>
        private List<Row> Free(CatalogueSection? section = null) => _shown.Where(r => (section == null || r.Entry.Section == section) && r.Box.IsEnabled && !r.IsHere).ToList();

        private Tab _all;
        private List<Row> _shown = new List<Row>();
        private bool _asked, _working, _installs, _stop, _choosing;
        private Func<string> _said;
        private readonly Turns<Row> _turns;

        public StorePage()
        {
            InitializeComponent();
            _turns = new Turns<Row>(r => new Step { Name = r.Card.Header, Place = Look.Text("AppSection_" + r.Entry.Section), Word = "", Icon = PictureOf(r.Entry.Section), Picture = PictureOf(r.Entry.Id), Back = () => { r.Says = null; r.Box.IsChecked = false; Write(r); } });
            _all = Sections.Add("All", SegoeFluentIcons.AllApps);
            bool winget = Winget.Real.IsHere;
            foreach (var section in Catalogue.All.GroupBy(e => e.Section))
            {
                var icon = PictureOf(section.Key);
                var head = new GroupHead(icon);
                _sections[section.Key] = (head, Sections.Add(section.Key, icon));
                if (winget) head.All.Visibility = Visibility.Visible;
                head.All.Click += (s, e) => Choose(Free(section.Key), head.All.IsChecked == true);
                foreach (var entry in section)
                {
                    var r = new Row { Entry = entry };
                    r.Site.SetResourceReference(StyleProperty, "IconButton");
                    r.Box.SetResourceReference(StyleProperty, "Pick");
                    bool can = winget && entry.InWinget;
                    r.Card = new RowCard { Icon = icon, Action = can ? new StackPanel { Orientation = Orientation.Horizontal, Children = { r.Site, r.Box } } : (object)r.Site, Picture = PictureOf(entry.Id), Short = true };
                    r.Box.Checked += (s, e) => Count();
                    r.Box.Unchecked += (s, e) => Count();
                    if (can) PairList.Choose(r.Card, r.Box); else r.Box.IsEnabled = false;
                    r.Site.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(entry.Site) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) { Log.Error("Site", ex); } };
                    _rows.Add(r);
                }
            }
            foreach (var (key, ids) in Sets) if (new Bundle(key, _rows.Where(r => ids.Contains(r.Entry.Id) && r.Entry.InWinget).ToList()) is var set && set.Rows.Count > 1) { _sets.Add(set); set.Card.Click += (s, e) => Take(set); SetCards.Children.Add(set.Card); }
            if (!winget) SetsButton.Visibility = Visibility.Collapsed;
            Foot.Visibility = winget ? Visibility.Visible : Visibility.Collapsed;
            Write();
            Sections.Changed += () => { Fill(); Look.Enter(List); };
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (IsVisible) Ask(); };
        }

        FrameworkElement IPage.Sheet => Sheet;
        private MainWindow Shell => (MainWindow)Window.GetWindow(this);
        private static string Mark(string latin) => "\u200E" + latin + "\u200E";

        private static FontIconData PictureOf(CatalogueSection s)
        {
            switch (s)
            {
                case CatalogueSection.Browsers: return SegoeFluentIcons.Globe;
                case CatalogueSection.Chat: return SegoeFluentIcons.Message;
                case CatalogueSection.Media: return SegoeFluentIcons.MusicNote;
                case CatalogueSection.Office: return SegoeFluentIcons.Document;
                case CatalogueSection.Design: return SegoeFluentIcons.Color;
                case CatalogueSection.Games: return SegoeFluentIcons.Game;
                case CatalogueSection.Work: return SegoeFluentIcons.Code;
                case CatalogueSection.Tools: return SegoeFluentIcons.Repair;
                case CatalogueSection.Security: return SegoeFluentIcons.Shield;
                case CatalogueSection.Print: return SegoeFluentIcons.Printer3D;
                default: return SegoeFluentIcons.Component;
            }
        }

        /// <summary>The icon of a program that is known by its name, or null.</summary>
        internal static ImageSource PictureNamed(string name) => Array.Find(Catalogue.All, e => e.Name == name) is CatalogueEntry entry ? PictureOf(entry.Id) : null;

        private static ImageSource PictureOf(string id)
        {
            try
            {
                var picture = new BitmapImage(new Uri("pack://application:,,,/Assets/Apps/" + id.Replace('+', 'p') + ".png"));
                picture.Freeze();
                return picture;
            }
            catch (IOException) { return null; } // the parts of Windows have no picture
        }

        private void Write()
        {
            _all.Content = Look.Text("AppSection_All");
            foreach (var s in _sections) s.Value.Tab.Content = s.Value.Head.Title = Look.Text("AppSection_" + s.Key);
            foreach (var r in _rows) Write(r);
            foreach (var set in _sets) set.Write();
            Head.Text = Look.Text(Winget.Real.IsHere ? "Apps_FromMakers" : Winget.Real.Fits ? "Apps_NoWinget" : "Apps_OldWindows");
            Fill();
        }

        private void Write(Row r)
        {
            r.Card.Header = Mark(r.Entry.Name);
            r.Card.Description = Look.Language == "ar" ? r.Entry.Arabic : r.Entry.English;
            r.Words = _sections[r.Entry.Section].Head.Title + " " + r.Entry.Name + " " + r.Entry.Arabic + " " + r.Entry.English;
            r.Site.ToolTip = Look.Text("Apps_Site");
            if (r.Says != null) r.Card.Tags((r.Says(), r.Hue));
            else if (r.IsHere) r.Card.Tags((Look.Text("Apps_IsHere"), Hue.Green));
            else if (!r.Entry.InWinget && Winget.Real.IsHere) r.Card.Tags((Look.Text("Apps_SiteOnly"), Hue.Quiet));
            else r.Card.Tags();
            r.Box.IsEnabled = r.Entry.InWinget && Winget.Real.IsHere && !_working;
            System.Windows.Automation.AutomationProperties.SetName(r.Site, Look.Text("Apps_Site") + " " + r.Entry.Name);
            System.Windows.Automation.AutomationProperties.SetName(r.Box, r.Entry.Name);
        }

        /// <summary>The sets stay out of the way until they are asked for.</summary>
        private void Sets_Click(object sender, RoutedEventArgs e)
        {
            bool open = SetCards.Visibility != Visibility.Visible;
            Look.Move(SetsArrow, RotateTransform.AngleProperty, open ? 180 : 0, 200);
            Flow.Run(this, () => SetCards.Visibility = open ? Visibility.Visible : Visibility.Collapsed);
            if (open) Look.Enter(SetCards);
        }

        private void Search_Changed(object sender, TextChangedEventArgs e) => Fill();

        /// <summary>A search looks through all sections.</summary>
        private void Fill()
        {
            bool all = Search.Text.Trim().Length > 0 || !(Sections.Chosen is CatalogueSection);
            _shown = _rows.Where(r => (all || r.Entry.Section.Equals(Sections.Chosen)) && PairList.Fits(r.Words, Search.Text)).ToList();
            List.Fill(_sections.Select(s => (s.Value.Head, _shown.Where(r => r.Entry.Section == s.Key).Select(r => (UIElement)r.Card).ToList())), Look.Text("Tweaks_Nothing"));
            Count();
        }

        private void Count()
        {
            if (_choosing) return;
            _turns.Keep(_rows.Where(r => r.Chosen).ToList());
            int fresh = _rows.Count(r => r.Chosen && !r.IsHere), here = _rows.Count(r => r.Chosen && r.IsHere);
            foreach (var r in _rows) if (r.Chosen != Equals(r.Card.Tag, true)) { r.Card.Marked = r.Chosen; r.Card.Tag = r.Chosen; }
            foreach (var set in _sets) { var free = set.Rows.Where(r => !r.IsHere).ToList(); set.Chosen = free.Count > 0 && free.All(r => r.Chosen); }
            foreach (var s in _sections)
            {
                var mine = Free(s.Key);
                s.Value.Head.All.IsEnabled = mine.Count > 0;
                s.Value.Head.All.IsChecked = mine.Count > 0 && mine.All(r => r.Chosen) ? true : mine.Any(r => r.Chosen) ? (bool?)null : false;
            }
            Job.Present(fresh + here > 0 || _working || _said != null);
            Job.Status = _said != null ? _said() : Look.Text(fresh + here > 0 ? "Apps_Ready" : "Apps_Choose");
            Job.Facts = Look.Text("Apps_Chosen", fresh + here);
            GoButton.Content = _working ? Look.Text("Apps_StopAfter") : fresh > 0 ? Look.Text("Apps_InstallCount", fresh) : Look.Text("Install_Button");
            GoButton.IsEnabled = _working ? !_stop : fresh > 0;
            RemoveButton.Content = Look.Text("Apps_RemoveCount", here);
            RemoveButton.Visibility = here > 0 && !_working ? Visibility.Visible : Visibility.Collapsed;
            ListButton.Visibility = (_working ? _installs && !_stop && _turns.Left > 0 : fresh > 0) ? Visibility.Visible : Visibility.Collapsed;
            NoneButton.Visibility = fresh + here > 0 && !_working ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Asks winget once; it takes some seconds, and nothing waits for it.</summary>
        private async void Ask()
        {
            if (_asked || !Winget.Real.IsHere) return;
            _asked = true;
            try
            {
                var here = await Task.Run(() => Winget.Real.Installed());
                foreach (var r in _rows.Where(r => here.Contains(r.Entry.Id))) { r.IsHere = true; Write(r); }
                Count();
            }
            catch (Exception ex) { Log.Error("Winget list", ex); }
        }

        private void None_Click(object sender, RoutedEventArgs e) { _said = null; _choosing = true; foreach (var r in _rows) r.Box.IsChecked = false; _choosing = false; Count(); }
        private void Go_Click(object sender, RoutedEventArgs e) { if (_working) { _stop = true; Count(); } else Do(true); }
        private async void List_Click(object sender, RoutedEventArgs e) => await Shell.Review(Look.Text("Turn_List"), Look.Text("Turn_Note"), _turns.List(r => _working || !r.IsHere), Look.Text("Close"), "AccentButtonStyle", asks: false);
        private void Remove_Click(object sender, RoutedEventArgs e) => Do(false);

        private async void Do(bool install)
        {
            List<Row> Mine() => _turns.Chosen.Where(r => r.IsHere != install).ToList();
            if (Mine().Count == 0 || _working) return;
            if (!await Shell.Review(Look.Text(install ? "Apps_InstallTitle" : "Apps_RemoveTitle"), Look.Text(install ? "Apps_InstallText" : "Apps_RemoveText"), _turns.List(r => r.IsHere != install), Look.Text(install ? "Install_Button" : "Uninstall_Button"), install ? "AccentButtonStyle" : "DangerButton")) return;
            var chosen = Mine();
            if (chosen.Count == 0 || _working) return;
            _working = true;
            _installs = install;
            _turns.Start(chosen);
            _stop = false;
            int good = 0, tried = 0;
            foreach (var r in chosen) { r.Says = () => Look.Text("Apps_Waiting"); r.Hue = Hue.Quiet; }
            foreach (var r in _rows) Write(r);
            Job.Percent = 0;
            Job.Start();
            while (!_stop && _turns.Next() is Row r)
            {
                int number = ++tried;
                _said = () => Look.Text(install ? "Apps_Installing" : "Apps_Removing", Mark(r.Entry.Name), number, number + _turns.Left);
                r.Says = () => Look.Text(install ? "Apps_InstallingNow" : "Apps_RemovingNow");
                r.Hue = Hue.Accent;
                Write(r);
                Count();
                // winget says nothing on the way that can be trusted, so the bar goes program by program
                Job.Percent = 100.0 * (number - 0.5) / (number + _turns.Left);
                InstallResult result;
                int code = 0;
                try { result = await Task.Run(() => install ? Winget.Real.Install(r.Entry.Id, out code) : Winget.Real.Remove(r.Entry.Id, out code)); }
                catch (Exception ex) { Log.Error("Winget " + r.Entry.Id, ex); result = InstallResult.Failed; }
                bool done = result == InstallResult.Done || result == InstallResult.Restart;
                if (done) { good++; Note(install ? ChangeKind.Installed : ChangeKind.Removed, r.Entry); }
                else Log.Write("Winget " + r.Entry.Id + ": " + result + " 0x" + code.ToString("X8"));
                if (install) r.IsHere = done || result == InstallResult.Already; else if (done) r.IsHere = false;
                r.Says = () => Look.Text(install || result != InstallResult.Done && result != InstallResult.Failed ? "Result_" + result : result == InstallResult.Done ? "Result_Removed" : "Result_NotRemoved");
                r.Hue = done || result == InstallResult.Already ? Hue.Green : result == InstallResult.Unsure || result == InstallResult.Cancelled ? Hue.Amber : Hue.Red;
                r.Box.IsChecked = false;
                Write(r);
                Job.Percent = 100.0 * number / (number + _turns.Left);
            }
            foreach (var r in _turns.End()) r.Says = null;
            Job.Finish(good, tried);
            _working = false;
            _said = () => Look.Text(install ? "Apps_InstallDone" : "Apps_RemoveDone", good, tried);
            foreach (var r in _rows) Write(r);
            Count();
        }

        private static void Note(ChangeKind kind, CatalogueEntry entry)
        {
            try { History.Mine.Add(new Change { Kind = kind, Target = entry.Id, Name = entry.Name }); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
        }
    }
}
