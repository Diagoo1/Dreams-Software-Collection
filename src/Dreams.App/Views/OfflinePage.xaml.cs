using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// <summary>The user's own installers from a folder with a place for each kind of program: one press installs all that are chosen, one after the other.</summary>
    public partial class OfflinePage : UserControl, IPage
    {
        private sealed class Row
        {
            public Setup Setup; public ImageSource Picture; public RowCard Card;
            public readonly CheckBox Box = new CheckBox { VerticalAlignment = VerticalAlignment.Center };
            public Func<string> Says; public Hue Hue;
            public bool Chosen => Box.IsChecked == true;
        }

        private readonly Offline _offline = new Offline(Place());
        private List<Row> _rows = new List<Row>();
        private Dictionary<string, (Block Head, Tab Tab)> _sections = new Dictionary<string, (Block, Tab)>();
        private readonly Drop _place;
        private readonly TextBlock _placeTitle = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold }, _placePath = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(0, 2, 0, 0) };
        private readonly DropRow _open = new DropRow(SegoeFluentIcons.FolderOpen), _change = new DropRow(SegoeFluentIcons.Edit), _again = new DropRow(SegoeFluentIcons.Refresh);

        private Tab _all;
        private bool _read, _reading, _working, _stop, _choosing;
        private TaskCompletionSource<bool> _pause;
        private Func<string> _said;
        private readonly Turns<Row> _turns;

        public OfflinePage()
        {
            InitializeComponent();
            _turns = new Turns<Row>(r => new Step { Name = r.Card.Header, Place = NameOf(r.Setup.Category) + " · " + Look.Size(r.Setup.Bytes), Word = "", Icon = PictureOf(r.Setup.Category), Picture = r.Picture, Back = () => { r.Says = null; r.Box.IsChecked = false; Write(r); } });
            var icons = new[] { SegoeFluentIcons.FolderOpen, SegoeFluentIcons.Import, SegoeFluentIcons.Play };
            for (int i = 0; i < 3; i++) Steps.Children.Add(new StatCard { Icon = icons[i], HasBar = false });
            Sections.Changed += () => { Fill(); List.ScrollToTop(); Look.Enter(Groups); };
            _placePath.SetResourceReference(StyleProperty, "Muted");
            _open.Click += (s, e) => { _place.Close(); Open_Click(s, e); };
            _change.Click += (s, e) => { _place.Close(); Change_Click(s, e); };
            _again.Click += (s, e) => { _place.Close(); Read(); };
            _placePath.TextWrapping = TextWrapping.NoWrap;
            var folder = new Tile { Side = 42, Icon = SegoeFluentIcons.Folder, Hue = Hue.Accent, Margin = new Thickness(0, 0, 14, 0) };
            DockPanel.SetDock(folder, Dock.Left);
            var line = new Border { Height = 1, Margin = new Thickness(0, 14, 0, 6) };
            line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            _place = new Drop(PlaceButton, new StackPanel { Margin = new Thickness(0, 2, 0, -8), Children = { new DockPanel { Children = { folder, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _placeTitle, _placePath } } } }, line, _open, _change, _again } }, 290);
            Write();
            ViewSwitch.Turned += () => { Dense(); Fill(); if (IsVisible) Look.Enter(Groups); };
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (IsVisible && !_working) Read(); };
        }

        FrameworkElement IPage.Sheet => Sheet;
        private MainWindow Shell => (MainWindow)Window.GetWindow(this);
        private static string Mark(string latin) => "\u200E" + latin + "\u200E";

        /// <summary>Beside the app, so that a USB stick carries both; if nothing can be written there, in the documents.</summary>
        private static string Place()
        {
#if MEASURE
            if (Program.Option("--fake") is string fake) return fake + @"\Programs";
#endif
            string own = Settings.OfflineFolder;
            if (own.Length > 0) return own;
            string beside = Path.Combine(Path.GetDirectoryName(Program.Exe), "Programs");
            if (Directory.Exists(beside)) return beside;
            if (!Installer.RunsFrom(InstallPlace.Machine, Program.Exe))
                try { using (File.Create(Path.Combine(Path.GetDirectoryName(Program.Exe), "dreams-" + Guid.NewGuid().ToString("N") + ".tmp"), 1, FileOptions.DeleteOnClose)) return beside; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Dreams Programs");
        }

        private static FontIconData PictureOf(string category)
        {
            switch (category)
            {
                case "Compression": return SegoeFluentIcons.ZipFolder;
                case "Design": return SegoeFluentIcons.Color;
                case "Drivers": return SegoeFluentIcons.USB;
                case "Gaming": return SegoeFluentIcons.Game;
                case "Internet": return SegoeFluentIcons.Globe;
                case "Media": return SegoeFluentIcons.MusicNote;
                case "Office": return SegoeFluentIcons.Document;
                case "PDF": return SegoeFluentIcons.PDF;
                case "Security": return SegoeFluentIcons.Shield;
                case "System": return SegoeFluentIcons.PC1;
                case "Tools": return SegoeFluentIcons.Repair;
                case "Utilities": return SegoeFluentIcons.Component;
                default: return SegoeFluentIcons.FolderOpen;
            }
        }

        private static string NameOf(string category) => Array.IndexOf(Offline.Categories, category) >= 0 ? Look.Text("Offline_" + category) : Mark(category);

        // ---- What is in the folder

        private async void Read()
        {
            if (_reading) return;
            _reading = true;
            try
            {
                var known = _rows.ToDictionary(r => r.Setup.Id);
                var found = await Task.Run(() => _offline.Read().Select(s => known.TryGetValue(s.Id, out var old) && old.Setup.Bytes == s.Bytes && old.Setup.Arguments == s.Arguments ? (Setup: s, Picture: (ImageSource)null, Old: old) : (Setup: s, Picture: FileIcon.Of(s.File), Old: (Row)null)).ToList());
                var rows = found.Select(x => x.Old ?? new Row { Setup = x.Setup, Picture = x.Picture }).ToList();
                foreach (var r in rows.Where(r => r.Card == null))
                {
                    r.Card = Block.Row(r.Box);
                    r.Card.Icon = PictureOf(r.Setup.Category);
                    r.Card.Picture = r.Picture;
                    r.Box.Checked += (s, e) => Count();
                    r.Box.Unchecked += (s, e) => Count();
                }
                // Only the kinds that have something in them: empty folders are no choice
                var show = rows.Select(r => r.Setup.Category).Distinct().ToList();
                if (_all == null || !show.SequenceEqual(_sections.Keys))
                {
                    Sections.Clear();
                    foreach (var s in _sections) s.Value.Head.Rows.Clear();
                    Groups.Children.Clear();
                    _sections = new Dictionary<string, (Block, Tab)>();
                    _all = Sections.Add("", SegoeFluentIcons.AllApps);
                    foreach (string c in show)
                    {
                        var block = new Block(PictureOf(c));
                        block.All.Click += (s, e) => { bool on = block.All.IsChecked == true; _said = null; _choosing = true; foreach (var r in _rows.Where(r => block.Rows.Contains(r.Card))) r.Box.IsChecked = on; _choosing = false; Count(); };
                        Groups.Children.Add(block);
                        _sections[c] = (block, Sections.Add(c, PictureOf(c)));
                    }
                }
                _rows = rows;
                _read = true;
                Dense();
                Write();
            }
            catch (Exception ex) { Log.Error("Offline", ex); }
            finally { _reading = false; }
        }

        private void Write()
        {
            Head.Text = Look.Text("Offline_Text");
            _placeTitle.Text = Look.Text("Offline_Folder");
            _placePath.Text = Short(_offline.Root);
            _placePath.ToolTip = _offline.Root;
            // A path reads from the left; only its side follows the page
            _placePath.FlowDirection = FlowDirection.LeftToRight;
            _placePath.TextAlignment = Look.Direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left;
            _change.Text = Look.Text("Offline_Change");
            _again.Text = Look.Text("Offline_Read");
            _open.Text = Look.Text(_offline.IsHere ? "Offline_Open" : "Offline_Create");
            OpenButton.Content = Look.Text(_offline.IsHere ? "Offline_Open" : "Offline_Create");
            for (int i = 0; i < 3; i++) { var step = (StatCard)Steps.Children[i]; step.Title = Look.Text("Offline_Step", i + 1); step.Value = Look.Text("Offline_Step" + (i + 1)); step.Text = Look.Text("Offline_Step" + (i + 1) + "_Text"); }
            if (_all != null) _all.Content = Look.Text("AppSection_All");
            foreach (var s in _sections) s.Value.Tab.Content = s.Value.Head.Title = NameOf(s.Key);
            foreach (var r in _rows) Write(r);
            Fill();
        }

        private void Write(Row r)
        {
            bool silent = r.Setup.Kind != SetupKind.Unknown;
            r.Card.Header = Mark(r.Setup.Name);
            r.Card.Description = Look.Size(r.Setup.Bytes) + " · " + Mark(Path.GetFileName(r.Setup.File)) + (r.Setup.Kind == SetupKind.Unknown ? " · " + Look.Text("Offline_AsIs") : "");
            r.Card.Tags(r.Says != null ? (r.Says(), r.Hue) : (Look.Text(silent ? "Offline_Silent" : "Offline_Window"), silent ? Hue.Quiet : Hue.Amber));
            r.Box.IsEnabled = !_working;
            System.Windows.Automation.AutomationProperties.SetName(r.Box, r.Setup.Name);
        }

        private void Dense()
        {
            foreach (var s in _sections) s.Value.Head.Dense = ViewSwitch.Dense;
            foreach (var r in _rows) r.Card.Dense = ViewSwitch.Dense;
        }

        private void Search_Changed(object sender, TextChangedEventArgs e) => Fill();

        private IEnumerable<Row> Seen => _rows.Where(r => (Search.Text.Trim().Length > 0 || (Sections.Chosen as string ?? "") == "" || r.Setup.Category == (string)Sections.Chosen) && PairList.Fits(r.Setup.Name + " " + NameOf(r.Setup.Category) + " " + r.Setup.Category, Search.Text));

        private void Fill()
        {
            bool none = _read && _rows.Count == 0;
            Empty.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
            List.Visibility = Sections.Visibility = Foot.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
            var seen = Seen.ToList();
            // A card can stand in one place only: all leave before any goes in
            foreach (var s in _sections) s.Value.Head.Rows.Clear();
            foreach (var r in seen) _sections[r.Setup.Category].Head.Rows.Add(r.Card);
            foreach (var s in _sections) { s.Value.Head.Badge = Look.Count("Unit_Apps", s.Value.Head.Rows.Count); s.Value.Head.Visibility = s.Value.Head.Rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed; }
            Groups.Share();
            Nothing.Visibility = _read && !none && seen.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Count();
        }

        private void Count()
        {
            if (_choosing) return;
            _turns.Keep(_rows.Where(r => r.Chosen).ToList());
            int chosen = _rows.Count(r => r.Chosen);
            foreach (var r in _rows) if (r.Chosen != Equals(r.Card.Tag, true)) { r.Card.Marked = r.Chosen; r.Card.Tag = r.Chosen; }
            foreach (var s in _sections)
            {
                var mine = _rows.Where(r => s.Value.Head.Rows.Contains(r.Card)).ToList();
                s.Value.Head.All.IsEnabled = !_working;
                s.Value.Head.All.IsChecked = mine.Count > 0 && mine.All(r => r.Chosen) ? true : mine.Any(r => r.Chosen) ? (bool?)null : false;
            }
            Job.Present(chosen > 0 || _working || _said != null);
            Job.Status = _said != null ? _said() : Look.Text(chosen > 0 ? "Apps_Ready" : "Apps_Choose");
            Job.Facts = Look.Text("Apps_Chosen", chosen);
            ListButton.Visibility = (_working ? !_stop && _turns.Left > 0 : chosen > 0) ? Visibility.Visible : Visibility.Collapsed;
            NoneButton.Visibility = chosen > 0 && !_working ? Visibility.Visible : Visibility.Collapsed;
            StopButton.Visibility = _working ? Visibility.Visible : Visibility.Collapsed;
            StopButton.IsEnabled = !_stop;
            GoButton.Content = _working ? Look.Text(_pause != null ? "Offline_Resume" : "Offline_Pause") : chosen > 0 ? Look.Text("Apps_InstallCount", chosen) : Look.Text("Install_Button");
            GoButton.IsEnabled = _working ? !_stop : chosen > 0;
            PlaceButton.IsEnabled = !_working;
        }

        // ---- The folder

        /// <summary>The end of a path says where it is; the beginning goes first when there is no room.</summary>
        private static string Short(string path)
        {
            var parts = path.TrimEnd('\\').Split('\\');
            return path.Length <= 32 || parts.Length < 4 ? path : parts[0] + "\\…\\" + string.Join("\\", parts, parts.Length - 2, 2);
        }

        private void Place_Click(object sender, RoutedEventArgs e) => _place.Toggle();

        private async void Open_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_offline.IsHere) { await Task.Run(() => _offline.Create()); Read(); }
#if MEASURE
                if (Program.Option("--fake") != null) return; // a test opens no windows
#endif
                Process.Start(new ProcessStartInfo(_offline.Root) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex) { Log.Error("Offline folder", ex); await Shell.Say(Look.Text("Failed"), ex.Message); }
        }

        private async void Change_Click(object sender, RoutedEventArgs e)
        {
            string chosen;
            try { chosen = FolderPicker.Ask(new System.Windows.Interop.WindowInteropHelper(Shell).Handle, Look.Text("Offline_Folder"), _offline.Root); }
            catch (Exception ex) { Log.Error("Folder window", ex); await Shell.Say(Look.Text("Failed"), ex.Message); return; }
            if (chosen == null) return;
            Settings.OfflineFolder = _offline.Root = chosen;
            _said = null;
            Job.Percent = 0;
            Write();
            Read();
        }

        // ---- Installing

        private void None_Click(object sender, RoutedEventArgs e)
        {
            _choosing = true;
            _said = null;
            foreach (var r in _rows) r.Box.IsChecked = false;
            _choosing = false;
            Count();
        }

        private async void List_Click(object sender, RoutedEventArgs e) => await Shell.Review(Look.Text("Turn_List"), Look.Text("Turn_Note"), _turns.List(), Look.Text("Close"), "AccentButtonStyle", asks: false);

        private void Stop_Click(object sender, RoutedEventArgs e) { _stop = true; _pause?.TrySetResult(true); Count(); }

        private async void Go_Click(object sender, RoutedEventArgs e)
        {
            if (_working)
            {
                if (_pause != null) { var held = _pause; _pause = null; Count(); held.TrySetResult(true); }
                else { _pause = new TaskCompletionSource<bool>(); Count(); }
                return;
            }
            if (_turns.Chosen.Count == 0) return;
            if (!await Shell.Review(Look.Text("Apps_InstallTitle"), Look.Text("Offline_AskText"), _turns.List(), Look.Text("Install_Button"), "AccentButtonStyle")) return;
            var chosen = _turns.Chosen.ToList();
            if (chosen.Count == 0) return;
            _working = true;
            _turns.Start(chosen);
            _stop = false;
            int good = 0, tried = 0;
            foreach (var r in chosen) { r.Says = () => Look.Text("Apps_Waiting"); r.Hue = Hue.Quiet; }
            foreach (var r in _rows) Write(r);
            Job.Percent = 0;
            Job.Start();
            try
            {
                while (_turns.Left > 0)
                {
                    if (_pause != null && !_stop) { _said = () => Look.Text("Offline_Paused"); Count(); await _pause.Task; }
                    if (_stop || !(_turns.Next() is Row r)) break;
                    int number = ++tried;
                    _said = () => Look.Text("Apps_Installing", Mark(r.Setup.Name), number, number + _turns.Left);
                    r.Says = () => Look.Text("Apps_InstallingNow");
                    r.Hue = Hue.Accent;
                    Write(r);
                    Count();
                    Job.Percent = 100.0 * (number - 0.5) / (number + _turns.Left);
                    var (result, no) = await Install(r);
                    if (no) { tried--; _stop = true; r.Says = null; Write(r); continue; } // the user said no to Windows: nothing more is asked
                    bool done = result == InstallResult.Done || result == InstallResult.Restart;
                    if (done) { good++; Note(r.Setup); }
                    r.Says = () => Look.Text("Result_" + result);
                    r.Hue = done || result == InstallResult.Already ? Hue.Green : result == InstallResult.Cancelled ? Hue.Amber : Hue.Red;
                    r.Box.IsChecked = false;
                    Write(r);
                    Job.Percent = 100.0 * number / (number + _turns.Left);
                }
            }
            finally
            {
                foreach (var r in _turns.End()) r.Says = null;
                Job.Stop();
                Job.Finish(good, tried);
                _working = false;
                _pause = null;
                _said = () => Look.Text("Apps_InstallDone", good, tried);
                foreach (var r in _rows) Write(r);
                Count();
            }
        }

        private static async Task<(InstallResult, bool No)> Install(Row r)
        {
            try
            {
                string code;
                if (Offline.NeedsAdmin) { code = await App.Admin.Ask(AdminTask.RunSetup, r.Setup.File); if (code == null) return (InstallResult.Cancelled, true); }
                else code = (await Task.Run(() => Offline.Run(r.Setup.File))).ToString();
                var result = Offline.Read(int.Parse(code));
                if (result == InstallResult.Failed) Log.Write("Offline " + r.Setup.Name + ": " + code);
                return (result, false);
            }
            catch (Exception ex) { Log.Error("Offline " + r.Setup.Name, ex); return (InstallResult.Failed, false); }
        }

        private static void Note(Setup setup)
        {
            try { History.Mine.Add(new Change { Kind = ChangeKind.Installed, Target = setup.Name, Name = setup.Name }); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
        }
    }
}
