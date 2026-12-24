using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace Dreams.Controls
{
    /// <summary>What the tools of Windows can do for Windows: one card for each, with a ring that shows how far it is. Only what this version of Windows has.</summary>
    public sealed class CareCards : StackPanel
    {
        private sealed class Part { public CareJob Job; public RowCard Card; public Button Button; public Donut Ring; public TextBlock Number; public Grid Far; public Func<string> Says; }

        private readonly List<Part> _parts = new List<Part>();
        private readonly GroupHead _head = new GroupHead(SegoeFluentIcons.Repair) { Margin = new Thickness(0, 20, 0, 12) };
        private bool _running, _restart;

        public CareCards()
        {
            Children.Add(_head);
            var cards = new Columns { Least = 340, Gap = 12, Most = 3 };
            Children.Add(cards);
            foreach (CareJob job in Enum.GetValues(typeof(CareJob)))
            {
                if (!Care.Real.Fits(job)) continue;
                var part = new Part { Job = job, Button = new Button { VerticalAlignment = VerticalAlignment.Center }, Ring = new Donut { Thickness = 4 }, Number = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                part.Far = new Grid { Width = 44, Height = 44, Visibility = Visibility.Collapsed, Children = { part.Ring, part.Number } };
                part.Card = new RowCard { Icon = job == CareJob.Components ? SegoeFluentIcons.Package : job == CareJob.Repair ? SegoeFluentIcons.Health : SegoeFluentIcons.HardDrive, Radius = 16, Action = new Grid { Children = { part.Button, part.Far } } };
                System.Windows.Automation.AutomationProperties.SetAutomationId(part.Button, "Care" + job);
                part.Button.Click += (s, e) => Go(part);
                _parts.Add(part);
                cards.Children.Add(part.Card);
            }
            Write();
            Look.LanguageChanged += Write;
            IsVisibleChanged += async (s, e) => { if (!IsVisible) return; _restart = await Task.Run(() => Care.RestartWaiting()); Write(); };
        }

        private void Write()
        {
            _head.Title = Look.Text("Care");
            _head.Badge = "";
            foreach (var p in _parts)
            {
                p.Card.Header = Look.Text("Care_" + p.Job);
                p.Card.Description = p.Says?.Invoke() ?? Look.Text(_restart ? "Care_RestartFirst" : "Care_" + p.Job + "_Text");
                p.Button.Content = Look.Text("Care_" + p.Job + "_Go");
                p.Button.IsEnabled = !_running && !_restart;
                System.Windows.Automation.AutomationProperties.SetName(p.Button, p.Button.Content + ": " + p.Card.Header);
            }
        }

        private async void Go(Part p)
        {
            var window = (MainWindow)Window.GetWindow(this);
            if (_running || !await window.Ask(Look.Text("Care_" + p.Job), new TextBlock { Text = Look.Text("Care_" + p.Job + "_Ask"), TextWrapping = TextWrapping.Wrap }, Look.Text("Care_Start"), "AccentButtonStyle", Look.Text("Cancel"))) return;
            _running = true;
            var care = Care.Real;
            string end = "f -1";
            try
            {
                if (care.NeedsAdmin) { if (!await window.RunAdmin(AdminTask.CareBegin, p.Job.ToString())) return; }
                else care.Begin(p.Job.ToString());
                p.Says = () => Look.Text("Care_Working");
                Far(p, 0);
                p.Far.Visibility = Visibility.Visible;
                p.Button.Visibility = Visibility.Hidden; // its room stays, so nothing on the card moves
                Write();
                // Asked for, not waited for: meanwhile the rest of the app can be used
                while ((end = care.NeedsAdmin ? await App.Admin.Ask(AdminTask.CareLook) ?? "f -1" : care.Look()).StartsWith("r "))
                {
                    Far(p, int.Parse(end.Substring(2)));
                    await Task.Delay(1000);
                }
                p.Says = () => end == "d" ? Look.Text("Care_Done") : end == "s" ? Look.Text("Care_DoneRestart") : Look.Text("Care_Failed", Code(end));
                if (!end.StartsWith("f"))
                    try { History.Mine.Add(new Change { Kind = ChangeKind.Care, Target = p.Job.ToString() }); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
                window.ShowDisk();
            }
            catch (Exception ex) { Log.Error("Care", ex); p.Says = () => Look.Text("Care_Failed", ex.Message); }
            finally
            {
                _running = false;
                p.Far.Visibility = Visibility.Collapsed;
                p.Button.Visibility = Visibility.Visible;
                Write();
            }
        }

        private static void Far(Part p, int percent) { p.Ring.Show(percent, "MainBrush"); p.Number.Text = "\u200E" + percent + "%\u200E"; }
        /// <summary>The way Windows writes such numbers, so that they can be looked up.</summary>
        private static string Code(string end) { int code = int.Parse(end.Substring(2)); return "\u200E" + (Math.Abs((long)code) > 65535 ? "0x" + code.ToString("X8") : code.ToString()) + "\u200E"; }
    }
}
