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
    /// <summary>Looks first and shows every size. Nothing is chosen beforehand, and nothing goes before a question that names it.</summary>
    public partial class CleanPage : UserControl, IPage
    {
        private sealed class Row
        {
            public CleanJob Job; public RowCard Card; public CleanResult Found;
            public readonly TextBlock Size = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 14, 0) };
            public readonly CheckBox Box = new CheckBox { MinWidth = 0, IsEnabled = false, VerticalAlignment = VerticalAlignment.Center };
            public bool Chosen => Box.IsChecked == true;
            public string Name => Job.Program != null ? "\u200E" + Job.Program + "\u200E" : Look.Text("Clean_" + Job.Id);
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly Dictionary<CleanSection, TextBlock> _titles = new Dictionary<CleanSection, TextBlock>();
        private CancellationTokenSource _stop;
        private bool _looking, _seen, _working;
        private Func<string> _said;

        public CleanPage()
        {
            InitializeComponent();
            foreach (var section in Cleaner.All.Where(Cleaner.Real.Exists).GroupBy(j => j.Section))
            {
                var title = new TextBlock { Style = (Style)FindResource("Section") };
                _titles[section.Key] = title;
                List.Children.Add(title);
                foreach (var job in section)
                {
                    var row = new Row { Job = job };
                    row.Card = new RowCard { Icon = IconOf(job), Action = new StackPanel { Orientation = Orientation.Horizontal, Children = { row.Size, row.Box } }, Margin = new Thickness(0, 0, 0, 8) };
                    row.Box.Checked += (s, e) => Count();
                    row.Box.Unchecked += (s, e) => Count();
                    _rows.Add(row);
                    List.Children.Add(row.Card);
                }
            }
            Write();
            Look.LanguageChanged += Write;
            IsVisibleChanged += (s, e) => { if (!IsVisible || _stop != null) return; _said = null; Refresh(); };
        }

        FrameworkElement IPage.Sheet => Sheet;

        private static FontIconData IconOf(CleanJob job) =>
            job.Section == CleanSection.Browsers ? SegoeFluentIcons.Globe : job.Id == "Bin" ? SegoeFluentIcons.Delete : job.Id == "Thumbnails" ? SegoeFluentIcons.Photo2 :
            job.Id == "Shaders" ? SegoeFluentIcons.Game : job.Id == "Updates" ? SegoeFluentIcons.Download : job.Id == "Crashes" || job.Id == "Reports" ? SegoeFluentIcons.Document : SegoeFluentIcons.Folder;

        private void Write()
        {
            foreach (var t in _titles) t.Value.Text = Look.Text("CleanSection_" + t.Key);
            foreach (var r in _rows) Show(r);
            Count();
        }

        private void Show(Row r)
        {
            var notes = new List<string> { Look.Text(r.Job.Section == CleanSection.Browsers ? "Clean_Browser_Text" : "Clean_" + r.Job.Id + "_Text") };
            if (r.Found?.Busy == true) notes.Insert(0, Look.Text(r.Job.Program != null ? "Clean_Open" : "Clean_Restart"));
            if (r.Job.Machine) notes.Add(Look.Text("Startup_Everyone"));
            r.Card.Header = r.Name;
            r.Card.Description = string.Join(" · ", notes);
            System.Windows.Automation.AutomationProperties.SetName(r.Box, r.Name);
            r.Size.Text = r.Found == null ? "" : r.Found.Hidden ? Look.Text("Clean_Hidden") : r.Found.Files == 0 ? Look.Text("Clean_Nothing") : Look.Size(r.Found.Bytes);
            r.Size.SetResourceReference(TextBlock.ForegroundProperty, r.Found?.Files > 0 ? "TextBrush" : "MutedBrush");
            r.Box.IsEnabled = r.Found != null && !r.Found.Busy && (r.Found.Files > 0 || r.Found.Hidden);
            if (!r.Box.IsEnabled) r.Box.IsChecked = false;
        }

        private void Count()
        {
            long all = _rows.Sum(r => r.Found?.Bytes ?? 0), chosen = _rows.Where(r => r.Chosen).Sum(r => r.Found.Bytes);
            Summary.Text = _said != null ? _said() : _looking && !_seen ? Look.Text("Clean_Looking") : Look.Text("Clean_Found", Look.Size(all));
            bool busy = _stop != null;
            GoButton.Content = _working ? Look.Text("Clean_Stop") : chosen > 0 ? Look.Text("Clean_Go", Look.Size(chosen)) : Look.Text("Clean_Verb");
            GoButton.IsEnabled = busy ? _working && !_stop.IsCancellationRequested : _rows.Any(r => r.Chosen);
            SuggestButton.IsEnabled = !busy && _rows.Any(r => r.Job.Suggested && r.Box.IsEnabled);
            List.IsHitTestVisible = !busy;
        }

        private async void Refresh()
        {
            if (_looking) return;
            _looking = true;
            try
            {
                foreach (var r in _rows)
                {
                    var found = await Task.Run(() => Cleaner.Real.Scan(r.Job));
                    if (_stop != null) return; // cleaning has begun and looks again when it ends
                    // What an administrator has seen is worth more than a closed door
                    if (!found.Hidden || r.Found == null) r.Found = found;
                    Show(r);
                    if (!_seen) Count();
                }
                _seen = true;
            }
            catch (Exception ex) { Log.Error("Clean scan", ex); }
            finally { _looking = false; Count(); }
        }

        private void Suggest_Click(object sender, RoutedEventArgs e)
        {
            foreach (var r in _rows) r.Box.IsChecked = r.Job.Suggested && r.Box.IsEnabled;
        }

        private async void Go_Click(object sender, RoutedEventArgs e)
        {
            if (_stop != null) { _stop.Cancel(); Count(); return; }
            var window = (MainWindow)Window.GetWindow(this);
            var chosen = _rows.Where(r => r.Chosen).ToList();
            _stop = new CancellationTokenSource();
            _said = null;
            long bytes = 0; int left = 0; bool began = false;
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
                if (_stop.IsCancellationRequested || chosen.Count == 0 || !await Sure(window, chosen)) return;
                began = _working = true;
                foreach (var r in chosen)
                {
                    if (_stop.IsCancellationRequested) break;
                    _said = () => Look.Text("Clean_Working", r.Name);
                    Count();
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
                        else done = await Task.Run(() => Cleaner.Real.Clean(r.Job, token));
                    }
                    catch (Exception ex) { Log.Error("Clean " + r.Job.Id, ex); await window.Say(Look.Text("Failed"), ex.Message); continue; }
                    bytes += done.Bytes;
                    left += done.Left;
                    r.Box.IsChecked = false;
                    r.Found = done.Busy ? done : new CleanResult();
                    Show(r);
                    try { if (done.Files > 0) History.Mine.Add(new Change { Kind = ChangeKind.Clean, Target = r.Job.Id, Name = r.Job.Program ?? "", After = done.Bytes.ToString() }); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
                }
            }
            catch (Exception ex) { Log.Error("Clean", ex); }
            finally
            {
                _stop.Dispose();
                _stop = null;
                _working = false;
                _said = began ? () => Look.Text("Clean_Done", Look.Size(bytes)) + (left > 0 ? " " + Look.Text("Clean_Left", left) : "") : (Func<string>)null;
                Count();
            }
            if (!began) return;
            while (_looking) await Task.Delay(50); // a look that was broken off is just ending
            Refresh();
        }

        private static Task<bool> Sure(MainWindow window, List<Row> chosen)
        {
            var body = new StackPanel();
            foreach (var r in chosen)
            {
                var size = new TextBlock { Text = Look.Size(r.Found.Bytes), Margin = new Thickness(24, 0, 0, 0) };
                DockPanel.SetDock(size, Dock.Right);
                body.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { size, new TextBlock { Text = r.Name, TextTrimming = TextTrimming.CharacterEllipsis } } });
            }
            body.Children.Add(new TextBlock { Text = Look.Text("Clean_Forever"), Style = (Style)window.FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
            return window.Ask(Look.Text("Clean_Sure", Look.Size(chosen.Sum(r => r.Found.Bytes))), body, Look.Text("Clean_Delete"), "DangerButton", Look.Text("Cancel"));
        }
    }
}
