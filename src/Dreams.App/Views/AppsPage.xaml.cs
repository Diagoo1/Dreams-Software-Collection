using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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

namespace Dreams.Views
{
    /// <summary>What is installed, and what can be. Only the rows that can be seen are drawn, so two hundred programs weigh as much as ten.</summary>
    public partial class AppsPage : UserControl, IPage
    {
        private sealed class Here { public InstalledProgram Program; public ImageSource Icon; public RowCard Card; public Button Button; }
        private sealed class New
        {
            public CatalogueEntry Entry; public RowCard Card;
            public readonly CheckBox Box = new CheckBox { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
            public readonly Button Site = new Button();
            public readonly TextBlock State = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            public bool IsHere; public Func<string> Says;
        }

        private static readonly Thickness RowMargin = new Thickness(32, 0, 32, 8);
        private List<Here> _here;
        private readonly List<New> _new = new List<New>();
        private readonly Dictionary<CatalogueSection, TextBlock> _titles = new Dictionary<CatalogueSection, TextBlock>();
        private readonly HashSet<string> _leaving = new HashSet<string>();
        private int _reading;
        private bool _asked, _working, _stop;
        private Func<string> _said;

        public AppsPage()
        {
            InitializeComponent();
            Sort.SelectedIndex = 0;
            Look.LanguageChanged += () => { foreach (var h in _here ?? new List<Here>()) Write(h); foreach (var n in _new) Write(n); Fill(); };
            IsVisibleChanged += (s, e) => { if (IsVisible) { ReadHere(); if (NewTab.IsChecked == true) ReadNew(); } };
            Fill();
        }

        FrameworkElement IPage.Sheet => Sheet;
        private MainWindow Window => (MainWindow)System.Windows.Window.GetWindow(this);
        private bool OnNew => NewTab.IsChecked == true;

        // ---- both lists

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            HereList.Visibility = Sort.Visibility = OnNew ? Visibility.Collapsed : Visibility.Visible;
            NewList.Visibility = OnNew ? Visibility.Visible : Visibility.Collapsed;
            GoButton.Visibility = OnNew && Winget.Real.IsHere ? Visibility.Visible : Visibility.Collapsed;
            if (OnNew) { MakeNew(); ReadNew(); }
            Fill();
            Look.Enter(OnNew ? NewList : HereList);
        }

        private void Search_Changed(object sender, TextChangedEventArgs e) => Fill();
        private void Sort_Changed(object sender, SelectionChangedEventArgs e) { if (IsInitialized) Fill(); }

        private bool Fits(string words)
        {
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            return Search.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(w => compare.IndexOf(words, w, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
        }

        private void Fill()
        {
            var rows = new List<UIElement>();
            if (OnNew)
                foreach (var section in _new.GroupBy(n => n.Entry.Section))
                {
                    string title = Look.Text("AppSection_" + section.Key);
                    var fit = section.Where(n => Fits(title + " " + n.Entry.Name + " " + n.Card.Description)).ToList();
                    if (fit.Count == 0) continue;
                    _titles[section.Key].Text = title;
                    rows.Add(_titles[section.Key]);
                    rows.AddRange(fit.Select(n => n.Card));
                }
            else if (_here != null)
            {
                IEnumerable<Here> all = _here;
                if (Sort.SelectedIndex == 1) all = all.OrderByDescending(h => h.Program.Bytes);
                if (Sort.SelectedIndex == 2) all = all.OrderByDescending(h => h.Program.Date ?? DateTime.MinValue);
                rows.AddRange(all.Where(h => Fits(h.Program.Name + " " + h.Program.Publisher)).Select(h => h.Card));
            }
            if (rows.Count == 0 && (OnNew || _here != null)) rows.Add(new TextBlock { Text = Look.Text("Tweaks_Nothing"), Style = (Style)FindResource("Muted"), Margin = new Thickness(34, 16, 34, 0) });
            (OnNew ? NewList : HereList).ItemsSource = rows;
            Count();
        }

        private void Count()
        {
            if (!OnNew) { Summary.Text = _here == null ? Look.Text("Apps_Reading") : Look.Text("Apps_Count", _here.Count); return; }
            int chosen = _new.Count(n => n.Box.IsChecked == true);
            Summary.Text = _said != null ? _said() : Look.Text(Winget.Real.IsHere ? "Apps_FromMakers" : Winget.Real.Fits ? "Apps_NoWinget" : "Apps_OldWindows");
            GoButton.Content = _working ? Look.Text("Apps_StopAfter") : chosen > 0 ? Look.Text("Apps_InstallCount", chosen) : Look.Text("Install_Button");
            GoButton.IsEnabled = _working ? !_stop : chosen > 0;
        }

        private static void SetPicture(RowCard card, ImageSource icon)
        {
            if (icon == null) return;
            var picture = new Image { Source = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            card.Picture = picture;
        }

        private static string Mark(string latin) => "\u200E" + latin + "\u200E";

        // ---- what is installed

        private async void ReadHere()
        {
            int mine = ++_reading;
            List<Here> all;
            var known = (_here ?? new List<Here>()).ToDictionary(h => h.Program.Id);
            try
            {
                all = await Task.Run(() => Programs.Real.Read().Select(p =>
                    // A row that is already there keeps its place and its picture
                    known.TryGetValue(p.Id, out var old) && old.Program.Name == p.Name && old.Program.Version == p.Version && old.Program.Bytes == p.Bytes ? old : new Here { Program = p, Icon = FileIcon.Of(p.IconFile, p.IconIndex) }).ToList());
            }
            catch (Exception ex) { Log.Error("Programs", ex); return; }
            if (mine != _reading || _here != null && _here.SequenceEqual(all)) return;
            foreach (var h in all.Where(h => h.Card == null))
            {
                h.Button = new Button();
                h.Card = new RowCard { Icon = SegoeFluentIcons.AllApps, Action = h.Button, Margin = RowMargin, MaxWidth = 1400 };
                SetPicture(h.Card, h.Icon);
                h.Button.Click += (s, e) => Remove(h);
                Write(h);
            }
            _here = all;
            if (!OnNew) Fill();
        }

        private void Write(Here h)
        {
            var p = h.Program;
            var facts = new List<string>();
            if (p.Publisher.Length > 0) facts.Add(Mark(p.Publisher));
            if (p.Version.Length > 0) facts.Add(Mark(p.Version));
            if (p.Bytes > 0) facts.Add(Look.Size(p.Bytes));
            if (p.Date is DateTime d) facts.Add(Mark(d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
            h.Card.Header = Mark(p.Name);
            h.Card.Description = string.Join(" · ", facts);
            bool leaving = _leaving.Contains(p.Id);
            h.Button.Content = Look.Text(leaving ? "Apps_Leaving" : "Uninstall_Button");
            h.Button.IsEnabled = !leaving;
            System.Windows.Automation.AutomationProperties.SetName(h.Button, Look.Text("Uninstall_Button") + " " + p.Name);
        }

        /// <summary>The uninstaller is a program of its own: it often starts a copy of itself and ends. So what counts is whether Windows still lists the program.</summary>
        private async void Remove(Here h)
        {
            var p = h.Program;
            var window = Window;
            if (!await window.Ask(Look.Text("Apps_RemoveTitle", Mark(p.Name)), Words("Apps_RemoveText"), Look.Text("Uninstall_Button"), "DangerButton", Look.Text("Cancel"))) return;
            if (!_leaving.Add(p.Id)) return;
            Write(h);
            try
            {
                Process process = null;
                if (!await Task.Run(() => Programs.Real.Remove(p, out process))) return;
                using (process)
                {
                    int calm = 0;
                    for (int second = 0; second < 1800; second++)
                    {
                        await Task.Delay(1000);
                        if (!await Task.Run(() => Programs.Real.Exists(p.Id)))
                        {
                            Note(ChangeKind.Removed, p.Id, p.Name);
                            _here.Remove(h);
                            if (!OnNew) Fill();
                            return;
                        }
                        bool open = false;
                        try { open = process != null && !process.HasExited; } catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }
                        // Closed for a while and still listed: the user changed their mind, or it goes on by itself; both may press again
                        if (!open && ++calm == 8) { _leaving.Remove(p.Id); Write(h); }
                        if (calm > 300 || calm >= 8 && _leaving.Contains(p.Id)) return;
                    }
                }
            }
            catch (Exception ex) { Log.Error("Remove program", ex); await window.Say(Look.Text("Failed"), ex.Message); }
            finally { if (_leaving.Remove(p.Id)) Write(h); }
        }

        private static TextBlock Words(string key) => new TextBlock { Text = Look.Text(key), TextWrapping = TextWrapping.Wrap };

        private static void Note(ChangeKind kind, string target, string name)
        {
            try { History.Mine.Add(new Change { Kind = kind, Target = target, Name = name }); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
        }

        // ---- what can be installed

        private void MakeNew()
        {
            if (_new.Count > 0) return;
            bool winget = Winget.Real.IsHere;
            foreach (var entry in Catalogue.All)
            {
                if (!_titles.ContainsKey(entry.Section)) _titles[entry.Section] = new TextBlock { Style = (Style)FindResource("Section"), MaxWidth = 1400, Margin = new Thickness(34, _titles.Count == 0 ? 6 : 18, 34, 10) };
                var n = new New { Entry = entry };
                n.Card = new RowCard { Icon = SegoeFluentIcons.AllApps, Margin = RowMargin, MaxWidth = 1400, Action = winget ? new StackPanel { Orientation = Orientation.Horizontal, Children = { n.State, n.Box } } : (object)n.Site };
                SetPicture(n.Card, PictureOf(entry.Id));
                n.Box.Checked += (s, e) => Count();
                n.Box.Unchecked += (s, e) => Count();
                n.Site.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(entry.Site) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) { Log.Error("Site", ex); } };
                _new.Add(n);
                Write(n);
            }
        }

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

        private void Write(New n)
        {
            n.Card.Header = Mark(n.Entry.Name);
            n.Card.Description = Look.Text("App_" + n.Entry.Id);
            n.Site.Content = Look.Text("Apps_Site");
            n.State.Text = n.Says != null ? n.Says() : n.IsHere ? Look.Text("Apps_IsHere") : "";
            n.State.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            n.Box.IsEnabled = !n.IsHere && !_working;
            if (n.IsHere) n.Box.IsChecked = false;
            System.Windows.Automation.AutomationProperties.SetName(n.Box, n.Entry.Name);
        }

        /// <summary>Asks winget once; it takes some seconds, and nothing waits for it.</summary>
        private async void ReadNew()
        {
            if (_asked || !Winget.Real.IsHere) return;
            _asked = true;
            try
            {
                var here = await Task.Run(() => Winget.Real.Installed());
                foreach (var n in _new.Where(n => here.Contains(n.Entry.Id))) { n.IsHere = true; Write(n); }
                Count();
            }
            catch (Exception ex) { Log.Error("Winget list", ex); }
        }

        private async void Go_Click(object sender, RoutedEventArgs e)
        {
            if (_working) { _stop = true; Count(); return; }
            var chosen = _new.Where(n => n.Box.IsChecked == true).ToList();
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = Mark(string.Join(", ", chosen.Select(n => n.Entry.Name))), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
            body.Children.Add(Words("Apps_InstallText"));
            if (chosen.Count == 0 || _working || !await Window.Ask(Look.Text("Apps_InstallTitle"), body, Look.Text("Install_Button"), "AccentButtonStyle", Look.Text("Cancel"))) return;
            _working = true;
            _stop = false;
            int good = 0, tried = 0;
            foreach (var n in chosen) n.Says = () => Look.Text("Apps_Waiting");
            foreach (var n in _new) Write(n);
            foreach (var n in chosen)
            {
                if (_stop) { n.Says = null; Write(n); continue; }
                int number = ++tried;
                _said = () => Look.Text("Apps_Installing", Mark(n.Entry.Name), number, chosen.Count);
                n.Says = () => Look.Text("Apps_InstallingNow");
                Write(n);
                Count();
                InstallResult result;
                int code = 0;
                try { result = await Task.Run(() => Winget.Real.Install(n.Entry.Id, out code)); }
                catch (Exception ex) { Log.Error("Install " + n.Entry.Id, ex); result = InstallResult.Failed; }
                bool here = result == InstallResult.Done || result == InstallResult.Restart;
                if (here) { good++; Note(ChangeKind.Installed, n.Entry.Id, n.Entry.Name); }
                else Log.Write("Install " + n.Entry.Id + ": " + result + " 0x" + code.ToString("X8"));
                n.IsHere = here || result == InstallResult.Already;
                n.Says = () => Look.Text("Result_" + result);
                n.Box.IsChecked = false;
                Write(n);
            }
            _working = false;
            _said = () => Look.Text("Apps_InstallDone", good, tried);
            foreach (var n in _new) Write(n);
            Count();
            ReadHere();
        }
    }
}
