using System;
using System.Windows;
using System.Windows.Controls;
using Dreams.Core;
using Dreams.Views;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Dreams.Controls;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams
{
    public partial class MainWindow : Window
    {
        private const double RoomForMenu = 980;
        private readonly System.Collections.Generic.Dictionary<object, FrameworkElement> _pages = new System.Collections.Generic.Dictionary<object, FrameworkElement>();
        private FrameworkElement _page;
        private Thickness _room;
        private bool _asking, _wide;
        private readonly TranslateTransform _cover = new TranslateTransform(), _coverBody = new TranslateTransform();
        private readonly ScaleTransform _zoom = new ScaleTransform(1, 1);
        private readonly TranslateTransform _straight = new TranslateTransform();
        private double _from;

        public MainWindow()
        {
            InitializeComponent();
            // Old laptops have 768 lines, and the taskbar takes some of them
            Height = Math.Min(Height, SystemParameters.WorkArea.Height - 16);
            Width = Math.Min(Width, SystemParameters.WorkArea.Width - 16);
            Root.FlowDirection = Look.Direction;
            Look.LanguageChanged += () => Root.FlowDirection = Look.Direction;
            _page = PageOf(HomeItem);
            Cover.RenderTransform = Corner.RenderTransform = _cover;
            CoverBody.RenderTransform = _coverBody;
            Root.LayoutTransform = _zoom;
            Body.RenderTransform = _straight;
            Body.SizeChanged += (s, e) => Straighten();
            Menu.OpennessChanged += FollowMenu;
            Fit(new Size(Width, Height), true);
            string start = Program.Option("--page");
            Menu.SelectedItem = start == "settings" ? SettingsItem : start == "about" ? AboutItem : start == "clean" ? CleanItem : start == "store" ? StoreItem : start == "offline" ? OfflineItem : start == "tweaks" ? TweaksItem : start == "network" ? NetworkItem : start == "history" ? HistoryItem : HomeItem;
            SizeChanged += (s, e) => Fit(e.NewSize, false);
            StateChanged += (s, e) => FitScreen();
            SayLine();
            Look.LanguageChanged += SayLine;
            Topmost = Settings.OnTop;
            ShowButtons();
            Look.ColorsChanged += ShowButtons;
            Activated += (s, e) => { Header.Opacity = 1; ShowDisk(); };
            Look.LanguageChanged += ShowDisk;
            SizeChanged += (s, e) => ShowRoom();
            Deactivated += (s, e) => Header.Opacity = 0.6;
            // The other pages are made ready one by one while nothing else happens, so opening one does not stop the motion
            void Ready() => Prepare(new System.Collections.Generic.Queue<object>(new object[] { CleanItem, StoreItem, TweaksItem, OfflineItem, NetworkItem, SettingsItem, HistoryItem, AboutItem }));
            if (Settings.Welcome && Array.IndexOf(Program.Args, "--no-welcome") < 0 && Array.IndexOf(Program.Args, "--uninstall") < 0) Greet(Ready);
            else Seen += Ready;
        }

        private Welcome _welcome;
        /// <summary>The welcome lies over the whole window until the pages are ready. A key sends it away, as a press does.</summary>
        private void Greet(Action ready)
        {
            Front.Child = _welcome = new Welcome();
            // The first drawing of the whole app takes half a second, more on a weak computer. The window does not wait for it: it opens with
            // the welcome alone, and what is behind comes piece by piece when the welcome stands still
            var behind = new System.Collections.Generic.Queue<UIElement>(new UIElement[] { Header, Cover, Pages });
            foreach (var piece in behind) piece.Visibility = Visibility.Collapsed;
            void Next()
            {
                if (behind.Count == 0) { ready(); return; }
                behind.Dequeue().Visibility = Visibility.Visible;
                Controls.Welcome.AfterFrames(2, () => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Next)));
            }
            _welcome.Calm += Next;
            _welcome.Going += () => { while (behind.Count > 0) behind.Dequeue().Visibility = Visibility.Visible; };
            _welcome.Gone += () => { Front.Child = _welcome = null; };
            Seen += _welcome.Begin;
            PreviewKeyDown += (s, e) => { if (_welcome == null || e.Key == System.Windows.Input.Key.System) return; e.Handled = true; _welcome.Leave(); };
            Closed += (s, e) => _welcome?.Stop();
        }

        /// <summary>In a low window the entries need the room more than the card does.</summary>
        private void ShowRoom()
        {
            var seen = ActualHeight / _zoom.ScaleY >= 750 ? Visibility.Visible : Visibility.Collapsed;
            if (MenuDisk.Visibility != seen) MenuDisk.Visibility = seen;
        }

        internal void ShowDisk()
        {
            try
            {
                var disk = SystemInfo.SystemDisk();
                double full = 100.0 * disk.Used / Math.Max(1, disk.Total);
                MenuDiskName.Text = Look.Text("Home_Disk", "\u200E" + disk.Name + "\u200E");
                MenuDiskFree.Text = Look.Text("Clean_Free", Look.Size((long)(disk.Total - disk.Used)));
                MenuDiskBar.Hue = full >= 90 ? Hue.Amber : Hue.Accent;
                MenuDiskBar.Show(full);
                System.Windows.Automation.AutomationProperties.SetName(MenuDisk, MenuDiskName.Text + " " + MenuDiskFree.Text);
            }
            catch (System.IO.IOException ex) { Log.Error("Disk", ex); }
        }
        private void MenuDisk_Click(object sender, RoutedEventArgs e) => Menu.SelectedItem = CleanItem;

        private void Prepare(System.Collections.Generic.Queue<object> items) => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            _welcome?.Show(1 - items.Count / 8.0);
            if (items.Count == 0) return;
            object item = items.Dequeue();
            var page = PageOf(item);
            // Hidden things are laid out, collapsed ones are not: so the first opening finds everything in its place
            if (page != _page && page.Visibility == Visibility.Collapsed)
            {
                page.Visibility = Visibility.Hidden;
                page.UpdateLayout();
                page.Visibility = Visibility.Collapsed;
            }
            Prepare(items);
        }));

        private FrameworkElement PageOf(object item)
        {
            if (_pages.TryGetValue(item, out var page)) return page;
            page = item == SettingsItem ? new SettingsPage() : item == AboutItem ? new AboutPage() : item == CleanItem ? new CleanPage() : item == StoreItem ? new StorePage() : item == OfflineItem ? new OfflinePage() : item == TweaksItem ? new TweaksPage() : item == NetworkItem ? new NetworkPage() : item == HistoryItem ? (FrameworkElement)new HistoryPage() : new HomePage();
            ((IPage)page).Sheet.Margin = _room;
            if (item != HomeItem) page.Visibility = Visibility.Collapsed;
            Pages.Children.Add(page);
            page.ApplyTemplate();
            return _pages[item] = page;
        }

        /// <summary>
        /// A large window shows everything larger, in steps of a tenth, and gives the rest of its width to the page.
        /// In a wide window the page leaves room for the menu; in a narrow one the menu opens over the page.
        /// </summary>
        private void Fit(Size window, bool first)
        {
            double zoom = Math.Max(1, Math.Min(1.6, Math.Floor(Math.Min(window.Width / 1280, window.Height / 800) * 10) / 10));
            if (zoom != _zoom.ScaleX)
            {
                _zoom.ScaleX = _zoom.ScaleY = zoom;
                WindowChrome.GetWindowChrome(this).CaptionHeight = 52 * zoom;
            }
            Look.Zoom = zoom;
            Look.Scale = zoom * (PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1);
            bool wide = window.Width / zoom >= RoomForMenu;
            Look.SetRoom(window.Width / zoom - SideMenu.Narrow - (wide ? SideMenu.Slide : 0) - 64);
            if (wide == _wide && !first) return;
            _wide = wide;
            Fold(!wide || Settings.MenuFolded, false);
        }

        /// <summary>
        /// WPF rounds places before the zoom, not after it, so in a large window the page could begin on half a pixel,
        /// and the banner showed as a thin line above the menu. This moves the page down to the next whole pixel.
        /// </summary>
        private void Straighten()
        {
            if (!(PresentationSource.FromVisual(this) is PresentationSource source)) return;
            _straight.Y = 0;
            double y = Body.TransformToAncestor(this).Transform(new Point()).Y * source.CompositionTarget.TransformToDevice.M22;
            // The hundredth: 72 may come out as 71.99999, and that already touches the pixel above
            _straight.Y = (Math.Ceiling(y - 0.001) + 0.01 - y) / Look.Scale;
        }

        /// <summary>The page always fills what the menu leaves free.</summary>
        internal void Fold(bool fold, bool move)
        {
            void Room()
            {
                _room = new Thickness(_wide && !fold ? SideMenu.Slide : 0, 0, 0, 0);
                ((IPage)_page).Sheet.Margin = _room; // the hidden pages take it when they show: laying them all out here held the motion back
            }
            _from = Menu.Openness;
            if (move && _wide && Look.CanMove) Flow.Begin(_page, Room);
            else { Flow.Step(1); Room(); }
            if (move) Look.Watch(220);
            Menu.Open(!fold, move);
            if (!move) FollowMenu();
        }

        /// <summary>Everything beside the menu takes its place from the one number of the menu.</summary>
        private void FollowMenu()
        {
            double open = Menu.Openness, to = Menu.IsOpen ? 1 : 0;
            _cover.X = -Look.Pixel(SideMenu.Slide * (1 - open));
            _coverBody.X = -_cover.X;
            MenuLine.ScaleX = 1 - 0.45 * open; // three lines while it is closed, two and a half while it is open
            Flow.Step(to == _from || open == to ? 1 : (open - _from) / (to - _from));
            Shade.Opacity = _wide ? 0 : open;
            Shade.IsHitTestVisible = !_wide && Menu.IsOpen;
        }

        private void Shade_Press(object sender, System.Windows.Input.MouseButtonEventArgs e) => Fold(true, true);

        private void Menu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Menu.SelectedItem == null) return;
            FrameworkElement page = PageOf(Menu.SelectedItem);
            if (page == _page) return;
            Flow.Step(1);
            _page.Visibility = Visibility.Collapsed;
            _page = page;
            SayLine();
            ((IPage)page).Sheet.Margin = _room;
            page.Visibility = Visibility.Visible;
            Look.Watch(180);
            Look.Enter(page);
            if (!_wide) Fold(true, true);
        }

        /// <summary>The line in the header speaks about the page that is open.</summary>
        private void SayLine() => Line.Say("Say_" + ((FrameworkElement)Menu.SelectedItem).Name.Replace("Item", ""));

        private void MenuButton_Click(object sender, RoutedEventArgs e)
        {
            Fold(Menu.IsOpen, true);
            if (_wide) Settings.MenuFolded = !Menu.IsOpen;
        }

        /// <summary>Another page of the app, by the name of its entry in the menu.</summary>
        internal void Open(string entry) { Menu.SelectedItem = FindName(entry); }
        /// <summary>Settings has a switch for it too.</summary>
        internal void KeepOnTop(bool on)
        {
            Settings.OnTop = Topmost = on;
            // WPF alone writes it down but does not always tell Windows
            SetWindowPos(new WindowInteropHelper(this).Handle, (IntPtr)(on ? -1 : -2), 0, 0, 0, 0, 0x13);
            ShowButtons();
        }
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        private void ShowButtons()
        {
            PinButton.IsOn = Settings.OnTop;
            PinButton.Icon = Settings.OnTop ? iNKORE.UI.WPF.Modern.Common.IconKeys.SegoeFluentIcons.Pinned : iNKORE.UI.WPF.Modern.Common.IconKeys.SegoeFluentIcons.Pin;
            ThemeButton.Icon = Look.IsDark ? iNKORE.UI.WPF.Modern.Common.IconKeys.SegoeFluentIcons.Brightness : iNKORE.UI.WPF.Modern.Common.IconKeys.SegoeFluentIcons.QuietHours;
        }

        private void Pin_Click(object sender, RoutedEventArgs e) => KeepOnTop(!Settings.OnTop);
        private void Theme_Click(object sender, RoutedEventArgs e) => Look.SetTheme(Settings.Theme = Look.IsDark ? "light" : "dark");
        private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
        private void Maximize_Click(object sender, RoutedEventArgs e) { if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this); else SystemCommands.MaximizeWindow(this); }
        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var source = (HwndSource)PresentationSource.FromVisual(this);
            source.CompositionTarget.BackgroundColor = ((SolidColorBrush)FindResource("WindowBrush")).Color; // no white flash before the first frame
            Look.ColorsChanged += () => source.CompositionTarget.BackgroundColor = ((SolidColorBrush)FindResource("WindowBrush")).Color;
            source.AddHook(Messages);
            HideUntilDrawn(source.Handle);
        }

        private bool _drawn;
        /// <summary>The window is on the screen with its first picture.</summary>
        private event Action Seen;
        /// <summary>
        /// Windows shows a window before anything is drawn in it, and that empty moment is white. So the window stays unseen until its first picture is there.
        /// Windows 7 cannot hide it that way; there the empty window has at least the colour of the app.
        /// </summary>
        private void HideUntilDrawn(IntPtr handle)
        {
            int on = 1, off = 0;
            bool hidden = Environment.OSVersion.Version >= new Version(6, 2) && DwmSetWindowAttribute(handle, Cloak, ref on, 4) == 0;
            void Show()
            {
                if (_drawn) return;
                _drawn = true;
#if MEASURE
                Program.Mark("seen", true);
#endif
                if (hidden) DwmSetWindowAttribute(handle, Cloak, ref off, 4);
                Seen?.Invoke();
            }
            ContentRendered += (s, e) =>
            {
                // The first picture is on its way to the screen; two frames later it has arrived
                int frames = 0;
                EventHandler tick = null;
                tick = (a, b) => { if (++frames < 3) return; CompositionTarget.Rendering -= tick; Show(); };
                CompositionTarget.Rendering += tick;
            };
            // Whatever happens, a window that nobody can see must not remain
            var late = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            late.Tick += (s, e) => { late.Stop(); Show(); };
            late.Start();
        }
        private const int Cloak = 13;
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect4 rect);
        [DllImport("user32.dll")] private static extern int FillRect(IntPtr dc, ref Rect4 rect, IntPtr brush);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(int color);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);

        /// <summary>Windows makes a maximised window larger than the screen by its hidden edges. This much of it must stay empty.</summary>
        private void FitScreen()
        {
            bool max = WindowState == WindowState.Maximized;
            MaximizeButton.Shape = (Geometry)FindResource(max ? "RestoreShape" : "MaximizeShape");
            MaximizeButton.SetResourceReference(ToolTipProperty, max ? "Window_Restore" : "Window_Maximize");
            MaximizeButton.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, max ? "Window_Restore" : "Window_Maximize");
            var room = new Thickness();
            var handle = new WindowInteropHelper(this).Handle;
            var screen = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (max && GetWindowRect(handle, out Rect4 w) && GetMonitorInfo(MonitorFromWindow(handle, 2), ref screen))
            {
                var s = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
                room = new Thickness(Math.Max(0, screen.Work.Left - w.Left) * s.M11, Math.Max(0, screen.Work.Top - w.Top) * s.M22, Math.Max(0, w.Right - screen.Work.Right) * s.M11, Math.Max(0, w.Bottom - screen.Work.Bottom) * s.M22);
            }
            Root.Margin = room;
        }

        /// <summary>Windows 11 shows its window layouts over the middle button only if it is told that the button is there.</summary>
        private IntPtr Messages(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == 0x14 && !_drawn && GetClientRect(window, out Rect4 all)) // the ground, before the first picture
            {
                Color c = ((SolidColorBrush)FindResource("WindowBrush")).Color;
                IntPtr brush = CreateSolidBrush(c.R | c.G << 8 | c.B << 16);
                FillRect(w, ref all, brush);
                DeleteObject(brush);
                handled = true;
                return (IntPtr)1;
            }
            const int HitTest = 0x84, Moved = 0xA0, Down = 0xA1, Up = 0xA2, Left = 0x2A2, OnMaximize = 9;
            if (message == HitTest && Environment.OSVersion.Version.Build >= 22000)
            {
                // The place alone answers it. Asking what stands there gave a word of a text at times, which is no picture on the screen, and the app fell
                bool on = PresentationSource.FromVisual(MaximizeButton) != null && new Rect(MaximizeButton.RenderSize).Contains(MaximizeButton.PointFromScreen(new Point(unchecked((short)(long)l), unchecked((short)((long)l >> 16)))));
                MaximizeButton.Hot = on;
                if (on) { handled = true; return (IntPtr)OnMaximize; }
            }
            else if (message == Left || message == Moved && (int)w != OnMaximize) MaximizeButton.Hot = false;
            else if ((message == Down || message == Up) && (int)w == OnMaximize)
            {
                handled = true;
                if (message == Up) MaximizeButton.Press();
            }
            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)] private struct Rect4 { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect4 Whole, Work; public int Flags; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect4 rect);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        public void BringUp()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        /// <summary>Starts from Settings, or from the list of apps in Windows.</summary>
        public async void AskUninstall()
        {
            if (_asking) return;
            _asking = true;
            try
            {
                BringUp();
                if (Program.Option("--show") != "uninstall" && !Installer.IsInstalled(InstallPlace.Machine)) { await Say(Look.Text("Uninstall_None"), ""); return; }
                var settings = new CheckBox { Content = Look.Text("Uninstall_Settings"), Margin = new Thickness(0, 12, 0, 0) };
                var text = new TextBlock { Text = Look.Text("Uninstall_Text"), TextWrapping = TextWrapping.Wrap };
                if (!await Ask(Look.Text("Uninstall_Title"), new StackPanel { Children = { text, settings } }, Look.Text("Uninstall_Button"), "DangerButton", Look.Text("Cancel")) || !await RunAdmin(AdminTask.Uninstall)) return;
                if (settings.IsChecked == true) Settings.Clear();
                if (Installer.RunsFrom(InstallPlace.Machine, Program.Exe)) Close();
            }
            catch (Exception ex) { Log.Error("Uninstall", ex); }
            finally { _asking = false; }
        }

        /// <summary>One way to do a task with rights; says so if it did not happen.</summary>
        public async System.Threading.Tasks.Task<bool> RunAdmin(AdminTask task, string subject = "") => await AskAdmin(task, subject) != null;

        /// <summary>The answer of the task, or null if it did not happen.</summary>
        public async System.Threading.Tasks.Task<string> AskAdmin(AdminTask task, string subject = "")
        {
            Body.IsHitTestVisible = false;
            string problem = null, answer = null;
            try { if ((answer = await App.Admin.Ask(task, subject)) == null) problem = Look.Text("Admin_No"); }
            catch (Exception ex) { Log.Error("Admin", ex); problem = ex.Message; }
            finally { Body.IsHitTestVisible = true; }
            StateChangedByAdmin?.Invoke();
            if (problem == null) return answer;
            await Say(Look.Text("Failed"), problem);
            return null;
        }

        public async System.Threading.Tasks.Task<bool> SetStartup(string id, string name, bool on, string undoes = null)
        {
            try
            {
                var item = await System.Threading.Tasks.Task.Run(() => Startup.Machine.Find(id));
                if (item == null) { await Say(Look.Text("Failed"), Look.Text("Startup_Gone")); return false; }
                if (!item.NeedsAdmin) await System.Threading.Tasks.Task.Run(() => Startup.Machine.Set(id, on));
                else if (!await RunAdmin(on ? AdminTask.StartupOn : AdminTask.StartupOff, id)) return false;
            }
            catch (Exception ex) { Log.Error("Startup change", ex); await Say(Look.Text("Failed"), ex.Message); return false; }
            try
            {
                if (undoes != null) History.Mine.MarkUndone(undoes);
                else History.Mine.Add(new Change { Kind = ChangeKind.Startup, Target = id, Name = name, Before = on ? "off" : "on", After = on ? "on" : "off" });
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
            return true;
        }

        /// <summary>Turns a tweak on or off; with an earlier change, brings back exactly what was there before it.</summary>
        public async System.Threading.Tasks.Task<bool> SetTweak(Tweak tweak, bool on, Change undoes = null)
        {
            string before;
            try
            {
                before = await System.Threading.Tasks.Task.Run(() => Tweaks.Real.Save(tweak.Id));
                if (tweak.Machine)
                {
                    if (!await RunAdmin(undoes != null ? AdminTask.TweakBack : on ? AdminTask.TweakOn : AdminTask.TweakOff, undoes != null ? tweak.Id + "\n" + undoes.Before : tweak.Id)) return false;
                }
                else await System.Threading.Tasks.Task.Run(() => { if (undoes != null) Tweaks.Real.Restore(tweak.Id, undoes.Before); else Tweaks.Real.Set(tweak.Id, on); });
            }
            catch (Exception ex) { Log.Error("Tweak " + tweak.Id, ex); await Say(Look.Text("Failed"), ex.Message); return false; }
            if (Program.Option("--fake") == null) _ = System.Threading.Tasks.Task.Run(() => Desktop.SettingsChanged());
            try
            {
                if (undoes != null) History.Mine.MarkUndone(undoes.Id);
                else History.Mine.Add(new Change { Kind = ChangeKind.Tweak, Target = tweak.Id, Name = tweak.Id, Before = before, After = on ? "on" : "off" });
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
            return true;
        }

        /// <summary>Changes the DNS servers of a connection; with an earlier change, the plan is what was there before it.</summary>
        public async System.Threading.Tasks.Task<bool> SetDns(string id, string plan, string name, Change undoes = null)
        {
            string before;
            var net = Network.Real;
            try
            {
                var state = await System.Threading.Tasks.Task.Run(() => (Here: net.Adapters().Exists(a => a.Id == id), Kept: net.KeptByWindows(id), Before: net.Before(id, plan)));
                if (!state.Here) { await Say(Look.Text("Failed"), Look.Text("Net_Gone")); return false; }
                if (state.Kept) { await Say(Look.Text("Net_Kept"), Look.Text("Net_KeptText")); return false; }
                before = state.Before;
                if (net.NeedsAdmin) { if (!await RunAdmin(AdminTask.DnsSet, id + "\n" + plan)) return false; }
                else await System.Threading.Tasks.Task.Run(() => net.Set(id, plan));
            }
            catch (Exception ex) { Log.Error("DNS", ex); await Say(Look.Text("Failed"), ex.Message); return false; }
            Keep(undoes, new Change { Kind = ChangeKind.Dns, Target = id, Name = name, Before = before, After = plan });
            return true;
        }

        public async System.Threading.Tasks.Task<bool> ResetNetwork()
        {
            if (Network.Real.NeedsAdmin) { if (!await RunAdmin(AdminTask.NetReset)) return false; }
            else await System.Threading.Tasks.Task.Run(() => Network.Real.Reset());
            Keep(null, new Change { Kind = ChangeKind.NetReset });
            return true;
        }

        private static void Keep(Change undoes, Change change)
        {
            try { if (undoes != null) History.Mine.MarkUndone(undoes.Id); else History.Mine.Add(change); }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) { Log.Error("History", ex); }
        }

        public System.Threading.Tasks.Task<bool> Undo(Change change)
        {
            if (change.Kind == ChangeKind.Dns) return SetDns(change.Target, change.Before, change.Name, change);
            if (change.Kind == ChangeKind.Startup) return SetStartup(change.Target, change.Name, change.Before == "on", change.Id);
            var tweak = Array.Find(Tweaks.All, t => t.Id == change.Target);
            return tweak == null ? System.Threading.Tasks.Task.FromResult(false) : SetTweak(tweak, false, change);
        }

        public event Action StateChangedByAdmin;

        internal System.Threading.Tasks.Task Say(string title, string text) =>
            Ask(title, text.Length == 0 ? null : new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, Look.Text("Close"), "AccentButtonStyle", null);

        /// <summary>What was chosen, one under the other, before anything is done; each can still be taken out, and an empty list closes itself.</summary>
        internal System.Threading.Tasks.Task<bool> Review(string title, string note, StepList list, string main, string style, Func<string> total = null, bool asks = true)
        {
            var words = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) };
            words.SetResourceReference(StyleProperty, "Muted");
            void Say() => words.Text = total == null ? note : total() + " " + note;
            Say();
            list.Changed += Say;
            list.Emptied += () => CloseAsk();
            bool ends = style == "DangerButton";
            var count = new Tag { Hue = ends ? Hue.Red : Hue.Accent, Margin = new Thickness(10, 2, 0, 0) };
            void Count() => count.Text = list.Children.Count.ToString();
            Count();
            list.Changed += Count;
            var tile = new Tile { Side = 40, Icon = ends ? SegoeFluentIcons.Delete : list.Ordered ? SegoeFluentIcons.Download : SegoeFluentIcons.CheckList, Hue = ends ? Hue.Red : Hue.Accent, Margin = new Thickness(0, 0, 12, 0) };
            // The bar has a place of its own beside the rows, in the margin of the window, so the rows end where the buttons do
            var view = new ScrollViewer { MaxHeight = 352, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, -18, 0), Content = new Border { Child = list, Padding = new Thickness(0, 0, 18, 0) } };
            return Ask(title, new StackPanel { Width = 440, Children = { words, view } }, main, style, asks ? Look.Text("Cancel") : null, null, tile, count);
        }

        /// <summary>Closes the open question with "no".</summary>
        internal Action CloseAsk { get; private set; }

        /// <summary>The one question window of the app: buttons as wide as their words, at the end, the main one last. Esc is always "no".</summary>
        internal async System.Threading.Tasks.Task<bool> Ask(string title, UIElement body, string main, string style, string cancel, Control first = null, UIElement before = null, UIElement after = null)
        {
            bool yes = false;
            var dialog = new ContentDialog { Owner = this, FlowDirection = Look.Direction, IsShadowEnabled = false, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(0) };
            Look.Letters(dialog);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
            var content = new StackPanel { MinWidth = 360, MaxWidth = 480, LayoutTransform = _zoom };
            var name = new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var head = new StackPanel { Orientation = before == null ? Orientation.Vertical : Orientation.Horizontal, Margin = new Thickness(0, 0, 0, before == null ? 10 : 14) };
            if (before != null) head.Children.Add(before);
            head.Children.Add(name);
            if (after != null) head.Children.Add(after);
            content.Children.Add(head);
            if (body != null) content.Children.Add(body);
            if (cancel != null)
            {
                var no = new Button { Content = cancel, IsCancel = true, Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 8, 0) };
                no.Click += (s, e) => dialog.Hide();
                dialog.Opened += (s, e) => (first ?? no).Focus();
                buttons.Children.Add(no);
            }
            var go = new Button { Content = main, IsCancel = cancel == null, IsDefault = first != null, Padding = new Thickness(18, 8, 18, 8) };
            go.SetResourceReference(StyleProperty, style);
            System.Windows.Automation.AutomationProperties.SetAutomationId(go, cancel == null ? "AskClose" : "AskGo");
            go.Click += (s, e) => { yes = true; dialog.Hide(); };
            buttons.Children.Add(go);
            content.Children.Add(buttons);
            dialog.Content = content;
            CloseAsk = dialog.Hide;
            await dialog.ShowAsync();
            return yes;
        }
    }
}
