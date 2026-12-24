using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Dreams.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Views
{
    /// <summary>Looks first and shows every size. Nothing is chosen beforehand; what is chosen waits in the bar below, and nothing goes before a review that names it.</summary>
    public partial class CleanPage : UserControl, IPage
    {
        private sealed class Row
        {
            public CleanJob Job; public CleanResult Found;
            public RowCard Card;
            public readonly CheckBox Box = new CheckBox { IsEnabled = false, VerticalAlignment = VerticalAlignment.Center };
            /// <summary>It is being cleaned now.</summary>
            public bool Now;
            /// <summary>There is something to say about it; what is clean already is only named at the end of its card.</summary>
            public bool Counts => Found == null || Found.Files > 0 || Found.Hidden || Found.Busy;
            public bool Chosen => Box.IsChecked == true;
            public string Name => Job.Program != null ? "\u200E" + Job.Program + "\u200E" : Look.Text("Clean_" + Job.Id);
        }

        private sealed class Group
        {
            public CleanSection Section; public Row[] Rows;
            public Block Card;
            public CheckBox All => Card.All;
            public long Bytes => Rows.Sum(r => r.Found?.Bytes ?? 0);
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<Group> _groups = new List<Group>();
        private CancellationTokenSource _stop;
        private bool _looking, _seen, _open, _working, _choosing;
        private Func<string> _said;
        private long _gone;

        public CleanPage()
        {
            InitializeComponent();
            foreach (var section in Cleaner.All.Where(Cleaner.Real.Exists).GroupBy(j => j.Section).OrderBy(g => g.Key))
            {
                var group = new Group { Section = section.Key, Rows = section.Select(j => new Row { Job = j }).ToArray(), Card = new Block(PictureOf(section.Key), "Step_" + _groups.Count % Paint.Steps) };
                foreach (var row in group.Rows)
                {
                    row.Card = Block.Row(row.Box);
                    var picture = row.Job.Program == null ? null : StorePage.PictureNamed(row.Job.Program);
                    row.Card.Icon = PictureOf(section.Key);
                    row.Card.Picture = picture;
                    if (row.Job.Program == null) row.Card.NoIcon = true;
                    row.Box.Checked += (s, e) => { _done = false; if (!_working && _said != null) { _said = null; Job.Percent = 0; } Count(); };
                    row.Box.Unchecked += (s, e) => Count();
                    _rows.Add(row);
                }
                group.All.Click += (s, e) => { bool on = group.All.IsChecked == true; Choose(group.Rows, r => on); };
                Groups.Children.Add(group.Card);
                _groups.Add(group);
            }
            Write();
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (!IsVisible || _stop != null) return; _said = null; _done = false; Refresh(); };
        }

        FrameworkElement IPage.Sheet => Sheet;

        private static FontIconData PictureOf(CleanSection s)
        {
            switch (s)
            {
                case CleanSection.Windows: return SegoeFluentIcons.PC1;
                case CleanSection.Browsers: return SegoeFluentIcons.Globe;
                case CleanSection.Programs: return SegoeFluentIcons.AllApps;
                case CleanSection.Games: return SegoeFluentIcons.Game;
                case CleanSection.Privacy: return SegoeFluentIcons.Shield;
                default: return SegoeFluentIcons.Delete;
            }
        }

        private void Write()
        {
            foreach (var g in _groups) { g.Card.Title = Look.Text("CleanSection_" + g.Section); }
            foreach (var r in _rows) Show(r);
            Tidy();
            Count();
        }

        /// <summary>The rows come when all has been looked at, all at once, so nothing jumps while it looks. What is clean already takes one line, not a row each.</summary>
        private void Tidy()
        {
            foreach (var g in _groups)
            {
                var rows = _open ? g.Rows.Where(r => r.Counts).ToList() : new List<Row>();
                if (!rows.Select(r => r.Card).SequenceEqual(g.Card.Rows.Cast<RowCard>()))
                {
                    g.Card.Rows.Clear();
                    foreach (var r in rows) g.Card.Rows.Add(r.Card);
                }
                var clean = g.Rows.Where(r => !r.Counts).Select(r => r.Name).ToList();
                g.Card.Foot = !_open ? Look.Text("CleanSection_" + g.Section + "_Text") : clean.Count > 0 ? Look.Text("Clean_Already", string.Join(Look.Language == "ar" ? "، " : ", ", clean)) : "";
            }
            Groups.Share();
        }

        private void Show(Row r)
        {
            var notes = new List<string> { Look.Text(r.Job.Section == CleanSection.Browsers ? "Clean_Browser_Text" : r.Job.Program != null ? "Clean_Program_Text" : "Clean_" + r.Job.Id + "_Text") };
            if (r.Found?.Busy == true) notes.Insert(0, Look.Text(r.Job.Program != null ? "Clean_Open" : "Clean_Restart"));
            r.Card.Header = r.Name;
            r.Card.Description = string.Join(" · ", notes);
            System.Windows.Automation.AutomationProperties.SetName(r.Box, r.Name);
            var tags = new List<(string, Hue)>();
            if (r.Now) tags.Add((Look.Text("Clean_Now"), Hue.Accent));
            else if (r.Found != null) tags.Add((Amount(r.Found), r.Found.Files > 0 ? Hue.Accent : Hue.Quiet));
            if (r.Found?.Busy == true) tags.Add((Look.Text("Clean_Busy"), Hue.Amber));
            else if (r.Job.Suggested && r.Found?.Files > 0) tags.Add((Look.Text("Clean_Suggested"), Hue.Green));
            r.Card.Tags(tags.ToArray());
            r.Box.IsEnabled = r.Found != null && !r.Found.Busy && (r.Found.Files > 0 || r.Found.Hidden);
            if (!r.Box.IsEnabled) r.Box.IsChecked = false;
        }

        private static string Amount(CleanResult found) => found.Hidden ? Look.Text("Clean_Hidden") : found.Files == 0 ? Look.Text("Clean_Nothing") : found.Bytes == 0 ? Look.Count("Unit_Items", found.Files) : Look.Size(found.Bytes);

        private double _percent;
        /// <summary>Cleaning has just ended; the ring stays full and green until something else is chosen.</summary>
        private bool _done;
        private double Percent { set { _percent = value; if (_working) Job.Percent = value; Count(); } }

        private void Count()
        {
            if (_choosing) return;
            long all = _rows.Sum(r => r.Found?.Bytes ?? 0), chosen = _rows.Where(r => r.Chosen).Sum(r => r.Found.Bytes);
            foreach (var r in _rows) if (r.Chosen != Equals(r.Card.Tag, true)) { r.Card.Marked = r.Chosen; r.Card.Tag = r.Chosen; }
            foreach (var g in _groups)
            {
                g.Card.Badge = g.Rows.All(r => r.Found == null) ? "" : g.Bytes > 0 ? Look.Size(g.Bytes) : g.Rows.Any(r => r.Found?.Files > 0) ? Look.Count("Unit_Items", g.Rows.Sum(r => r.Found?.Files ?? 0)) : Look.Text("Clean_Nothing"); // lists of names have no size
                g.All.Visibility = _open && g.Rows.Any(r => r.Counts) ? Visibility.Visible : Visibility.Collapsed;
                g.All.IsEnabled = g.Rows.Any(r => r.Box.IsEnabled);
                // A line in the box: some of it is chosen, not all
                g.All.IsChecked = g.All.IsEnabled && g.Rows.Where(r => r.Box.IsEnabled || r.Found?.Bytes > 0).All(r => r.Chosen) ? true : g.Rows.Any(r => r.Chosen) ? (bool?)null : false;
            }
            Head.Text = Look.Text("Clean_Text");
            bool busy = _stop != null;
            int number = _rows.Count(r => r.Chosen);
            StatusText.Text = Look.Text(_working ? "Clean_Busy_Now" : _looking && !_seen ? "Clean_Looking" : all == 0 ? "Clean_AllClean" : "Clean_What");
            FactsText.Text = Look.Text(_looking && !_seen ? "Clean_Wait" : "Clean_Pick");
            bool moving = _working || _looking && !_seen;
            CircleText.Text = _working ? "\u200E" + _percent.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%\u200E" : Look.Size(all);
            CircleWord.Text = Look.Text(_working ? "Clean_Now" : moving ? "Clean_Scan" : "Clean_Can");
            // While it looks, the ring closes with what has been found, and stays closed. What is chosen then stays bright
            if (_working) Circle.Show(_percent, "MainBrush");
            else if (_done) Circle.Show(100, "Fill_Green");
            else Circle.Show(_groups.Select(g => (double)g.Bytes).ToArray(), _groups.Select(g => (double)g.Rows.Where(r => r.Chosen).Sum(r => r.Found.Bytes)).ToArray(), moving ? _percent : 100);
            var able = _rows.Where(r => r.Box.IsEnabled).ToList();
            SuggestButton.IsEnabled = !busy && able.Any(r => r.Job.Suggested && !r.Chosen);
            Job.Present(number > 0 || _working || _said != null);
            Job.Status = _said != null ? _said() : Look.Text("Clean_Chosen", number, Look.Size(chosen));
            Job.Facts = _working || _said != null ? "" : Look.Text("Clean_NotYet");
            BackButton.Content = Look.Text(number > 0 ? "Apps_ChooseNone" : "Close");
            BackButton.Visibility = _working ? Visibility.Collapsed : Visibility.Visible;
            BackButton.IsEnabled = ReviewButton.IsEnabled = !busy;
            ReviewButton.Visibility = number > 0 && !_working ? Visibility.Visible : Visibility.Collapsed;
            StopButton.Visibility = _working ? Visibility.Visible : Visibility.Collapsed;
            StopButton.IsEnabled = _working && !_stop.IsCancellationRequested;
            LookButton.IsEnabled = !busy && !_looking;
            Groups.IsHitTestVisible = !busy;
        }

        private void Storage_Click(object sender, RoutedEventArgs e)
        {
            // Windows 10 and later show there what fills the disk; before that there is only its own cleaner
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.OSVersion.Version.Major >= 10 ? "ms-settings:storagesense" : "cleanmgr.exe") { UseShellExecute = true })?.Dispose(); }
            catch (Exception ex) { Log.Error("Storage page", ex); }
        }
        private void Look_Click(object sender, RoutedEventArgs e) { _said = null; _done = false; _seen = false; _percent = 0; foreach (var r in _rows) { r.Found = null; Show(r); } Refresh(); }

        private async void Refresh()
        {
            if (_looking) return;
            _looking = true;
            Count();
            try
            {
                ((MainWindow)Application.Current.MainWindow)?.ShowDisk();
                int done = 0;
                foreach (var r in _rows)
                {
                    var found = await Task.Run(() => Cleaner.Real.Scan(r.Job));
                    if (_stop != null) return; // cleaning has begun and looks again when it ends
                    // What an administrator has seen is worth more than a closed door
                    if (!found.Hidden || r.Found == null) r.Found = found;
                    Show(r);
                    done++;
                    if (!_seen) Percent = 100.0 * done / _rows.Count;
                }
                _seen = true;
                bool first = !_open;
                _open = true;
                Tidy();
                if (first && IsVisible) Look.Enter(Groups);
            }
            catch (Exception ex) { Log.Error("Clean scan", ex); }
            finally { _looking = false; Count(); }
        }

        private void Choose(IEnumerable<Row> rows, Func<Row, bool> on)
        {
            _choosing = true;
            foreach (var r in rows) r.Box.IsChecked = r.Box.IsEnabled && on(r);
            _choosing = false;
            Count();
        }

        private void Suggest_Click(object sender, RoutedEventArgs e) => Choose(_rows.Where(r => r.Job.Suggested), r => true);
        private void Back_Click(object sender, RoutedEventArgs e) { _said = null; _done = false; Job.Percent = 0; Choose(_rows, r => false); }
        private void Stop_Click(object sender, RoutedEventArgs e) { _stop?.Cancel(); Count(); }

        private async void Review_Click(object sender, RoutedEventArgs e)
        {
            if (_stop != null) return;
            var window = (MainWindow)Window.GetWindow(this);
            var chosen = _rows.Where(r => r.Chosen).ToList();
            _stop = new CancellationTokenSource();
            _said = null;
            _done = false;
            long bytes = 0; int left = 0, good = 0; bool began = false;
            try
            {
                Count();
                // Sizes that only an administrator can see come before the question, not after it
                foreach (var r in chosen.Where(r => r.Found.Hidden).ToList())
                {
                    var found = await window.AskAdmin(AdminTask.CleanScan, r.Job.Id);
                    if (found == null) { r.Box.IsChecked = false; chosen.Remove(r); continue; }
                    r.Found = CleanResult.Unpack(found);
                    Show(r);
                    if (r.Found.Files == 0) chosen.Remove(r);
                }
                if (chosen.Count == 0 || !await Sure(window, chosen)) return;
                chosen = chosen.Where(r => r.Chosen).ToList(); // some may have been taken out in the review
                if (chosen.Count == 0) return;
                began = _working = true;
                Percent = 0;
                Job.Start();
                long all = Math.Max(1, chosen.Sum(r => r.Found.Bytes + 1)), before = 0;
                Interlocked.Exchange(ref _gone, 0);
                var beat = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                beat.Tick += (s, a) => Percent = Math.Min(99, 100.0 * (before + Interlocked.Read(ref _gone)) / all);
                beat.Start();
                try {
                foreach (var r in chosen)
                {
                    if (_stop.IsCancellationRequested) break;
                    _said = () => Look.Text("Clean_Working", r.Name);
                    r.Now = true;
                    Show(r);
                    Count();
                    long expected = r.Found.Bytes + 1;
                    CleanResult done;
                    var token = _stop.Token;
                    try
                    {
                        if (r.Job.Machine)
                        {
                            string answer = await window.AskAdmin(AdminTask.Clean, r.Job.Id);
                            if (answer == null) continue;
                            done = CleanResult.Unpack(answer);
                        }
                        else done = await Task.Run(() => Cleaner.Real.Clean(r.Job, token, size => Interlocked.Add(ref _gone, size)));
                    }
                    catch (Exception ex) { Log.Error("Clean " + r.Job.Id, ex); await window.Say(Look.Text("Failed"), ex.Message); continue; }
                    finally { r.Now = false; Show(r); }
                    good++;
                    before += expected;
                    Interlocked.Exchange(ref _gone, 0);
                    bytes += done.Bytes;
                    left += done.Left;
                    r.Box.IsChecked = false;
                    r.Found = done.Busy ? done : new CleanResult();
                    Show(r);
                    try { if (done.Files > 0) History.Mine.Add(new Change { Kind = ChangeKind.Clean, Target = r.Job.Id, Name = r.Job.Program ?? "", After = done.Bytes.ToString() }); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
                }
                }
                finally { beat.Stop(); }
                _done = bytes > 0 && !_stop.IsCancellationRequested;
            }
            catch (Exception ex) { Log.Error("Clean", ex); }
            finally
            {
                _stop.Dispose();
                _stop = null;
                _working = false;
                if (began) { Job.Percent = 100; Job.Finish(good, chosen.Count); }
                _said = began ? () => Look.Text("Clean_Done", Look.Size(bytes)) + (left > 0 ? " " + Look.Text("Clean_Left", left) : "") : (Func<string>)null;
                Count();
            }
            if (!began) return;
            while (_looking) await Task.Delay(50); // a look that was broken off is just ending
            Refresh();
        }

        private Task<bool> Sure(MainWindow window, List<Row> chosen)
        {
            var list = new StepList(chosen.Select(r => new Step
            {
                Name = r.Name, Place = Look.Text("CleanSection_" + r.Job.Section), Word = Amount(r.Found), Icon = PictureOf(r.Job.Section), Picture = r.Job.Program == null ? null : StorePage.PictureNamed(r.Job.Program),
                Risk = r.Job.Section == CleanSection.Yours ? Look.Text("Clean_" + r.Job.Id + "_Text") : null, Back = () => r.Box.IsChecked = false
            }));
            return window.Review(Look.Text("Clean_Sure"), Look.Text("Clean_Forever"), list, Look.Text("Clean_Delete"), "DangerButton", () => Look.Text("Clean_Total", Look.Size(chosen.Where(r => r.Chosen).Sum(r => r.Found.Bytes))));
        }
    }
}
