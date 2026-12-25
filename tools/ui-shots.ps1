# Pictures of the app, taken on a hidden desktop: nothing shows on the screen and no focus is taken.
# Usage: powershell -ExecutionPolicy Bypass -File tools\ui-shots.ps1 -Out <folder> [-Exe path] [-Runs 'name|arguments|width|height|steps', ...] [-Scale 2]
# -Scale needs the measuring build with --layers: the app then draws itself, sharp in any size, and an open panel is also saved alone as name-card.png
param([string]$Out = "$PSScriptRoot\..\.work\shots", [string]$Exe = "$PSScriptRoot\..\artifacts\Dreams.exe",
    [switch]$Hardware, [double]$Scale = 1, [string[]]$Runs = @('ar-dark|--lang ar --theme dark', 'ar-light|--lang ar --theme light', 'en-dark|--lang en --theme dark', 'settings-ar|--lang ar --theme dark --page settings', 'settings-en|--lang en --theme light --page settings', 'small-ar|--lang ar --theme dark|840|600'))
Add-Type -ReferencedAssemblies System.Drawing, UIAutomationClient, UIAutomationTypes, WindowsBase -TypeDefinition @'
using System; using System.Diagnostics; using System.Drawing; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Automation;
public static class Shots {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x,y,w,h,cx,cy,fill,flags; public short show, r2; public IntPtr r3,i,o,e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p,t; public int pid,tid; }
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
  delegate bool Enum(IntPtr w, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktopW(string n, IntPtr a, IntPtr b, int f, uint access, IntPtr s);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int what, out int value, int size);
  [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
  [DllImport("user32.dll", SetLastError=true)] static extern bool SetThreadDesktop(IntPtr d);
  [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
  [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr d, Enum f, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out RECT r);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr w, IntPtr dc, uint f);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr w, int m, IntPtr a, IntPtr b);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool i, uint f, IntPtr e, string dir, ref SI si, out PI pi);
  public static string Take(string exe, string args, string file, int width, int height, bool measure, string steps) {
    string result = ""; var t = new Thread(() => { try { result = Run(exe, args, file, width, height, measure, steps); } catch (Exception ex) { result = ex.ToString(); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return result; }
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int i);
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, IntPtr b);
  // an open list or panel is a window of its own
  static AutomationElement InPopup(IntPtr main, AutomationProperty by, string value) {
    int mine; GetWindowThreadProcessId(main, out mine); AutomationElement found = null;
    EnumDesktopWindows(GetThreadDesktop(GetCurrentThreadId()), (w, l) => { int id; GetWindowThreadProcessId(w, out id); if (w == main || id != mine || !IsWindowVisible(w)) return true; found = AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants, new PropertyCondition(by, value)); return found == null; }, IntPtr.Zero);
    return found;
  }
  [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  static AutomationElement Find(IntPtr w, AutomationProperty by, string value) { for (int i = 0; i < 20; i++) { var e = AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants, new PropertyCondition(by, value)); if (e != null) return e; e = InPopup(w, by, value); if (e != null) return e; Thread.Sleep(100); } throw new Exception("not found: " + value); }
  // press:Name   check:Name   pick:BoxId:Name
  static void Do(IntPtr w, string[] s) {
    if (s[0] == "press") ((InvokePattern)Find(w, AutomationElement.NameProperty, s[1]).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    // hit:Name asks the window what is under that place; click:Name presses it with the messages Windows sends for a title bar
    if (s[0] == "hit" || s[0] == "click") { var r = Find(w, AutomationElement.NameProperty, s[1]).Current.BoundingRectangle; IntPtr at = new IntPtr(((int)(r.Y + r.Height / 2) << 16) | ((int)(r.X + r.Width / 2) & 0xFFFF)); IntPtr part = SendMessage(w, 0x84, IntPtr.Zero, at); Console.WriteLine("   " + s[1] + " is part " + part); if (s[0] == "click") { SendMessage(w, 0xA1, part, at); SendMessage(w, 0xA2, part, at); } }
    // moves the mouse for the window only: the real one stays where it is
    if (s[0] == "hover" || s[0] == "hoverid") { var r = Find(w, s[0] == "hoverid" ? AutomationElement.AutomationIdProperty : AutomationElement.NameProperty, s[1]).Current.BoundingRectangle; RECT o; GetWindowRect(w, out o); SendMessage(w, 0x200, IntPtr.Zero, new IntPtr(((int)(r.Y + r.Height / 2 - o.T) << 16) | ((int)(r.X + r.Width / 2 - o.L) & 0xFFFF))); }
    // key sends the window a key by its number
    if (s[0] == "key") PostMessage(w, 0x100, new IntPtr(int.Parse(s[1])), IntPtr.Zero);
    // top says whether the window stands above the others
    if (s[0] == "top") Console.WriteLine("   on top: " + ((GetWindowLong(w, -20) & 8) != 0));
    // sweep asks what is under every tenth pixel of the window, as the mouse of a restless hand would
    if (s[0] == "sweep") { RECT o; GetWindowRect(w, out o); int n = 0; for (int y = o.T; y < o.B; y += 10) for (int x = o.L; x < o.R; x += 10) { SendMessage(w, 0x84, IntPtr.Zero, new IntPtr((y << 16) | (x & 0xFFFF))); n++; } Console.WriteLine("   asked at " + n + " places"); }
    if (s[0] == "pressid") ((InvokePattern)Find(w, AutomationElement.AutomationIdProperty, s[1]).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    if (s[0] == "typeid") ((ValuePattern)Find(w, AutomationElement.AutomationIdProperty, s[1]).GetCurrentPattern(ValuePattern.Pattern)).SetValue(s[2]);
    if (s[0] == "selectid") ((SelectionItemPattern)Find(w, AutomationElement.AutomationIdProperty, s[1]).GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
    if (s[0] == "type") ((ValuePattern)Find(w, AutomationElement.NameProperty, s[1]).GetCurrentPattern(ValuePattern.Pattern)).SetValue(s[2]);
    if (s[0] == "toggle") { AutomationElement e = null; for (int i = 0; e == null && i < 30; i++) { if (i > 0) Thread.Sleep(100); e = AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, s[1]), new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true))); } if (e == null) throw new Exception("not found: " + s[1]); ((TogglePattern)e.GetCurrentPattern(TogglePattern.Pattern)).Toggle(); }
    if (s[0] == "select") ((SelectionItemPattern)AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, s[1]), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem))).GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
    // move:x:y puts the window there; under:BoxId says where the open list of a box stands: how far below its field it begins, or above it
    if (s[0] == "move") SetWindowPos(w, IntPtr.Zero, int.Parse(s[1]), int.Parse(s[2]), 0, 0, 0x15);
    if (s[0] == "under") { var f = Find(w, AutomationElement.AutomationIdProperty, s[1]); var b = f.Current.BoundingRectangle; double top = 1e9, end = -1e9, left = 0, right = 0; foreach (AutomationElement i in f.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem))) { var r = i.Current.BoundingRectangle; if (r.IsEmpty || i.Current.IsOffscreen) continue; top = Math.Min(top, r.Top); end = Math.Max(end, r.Bottom); left = r.Left - b.Left; right = b.Right - r.Right; } Console.WriteLine("   " + s[1] + " field " + b.Top + "-" + b.Bottom + ", rows " + top + "-" + end + (top >= b.Bottom ? " UNDER by " + (top - b.Bottom) : end <= b.Top ? " ABOVE by " + (b.Top - end) : " ON THE FIELD") + ", sides " + left + " " + right); }
    // open:BoxId leaves the list of a box open, for the picture; scroll:Id:percent moves a list
    if (s[0] == "open") ((ExpandCollapsePattern)Find(w, AutomationElement.AutomationIdProperty, s[1]).GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand();
    if (s[0] == "scroll") foreach (AutomationElement e in AutomationElement.FromHandle(w).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty, true))) { var p = (ScrollPattern)e.GetCurrentPattern(ScrollPattern.Pattern); if (p.Current.VerticallyScrollable && !e.Current.IsOffscreen && e.Current.BoundingRectangle.Height > 200) { p.SetScrollPercent(-1, double.Parse(s[1])); break; } }
    if (s[0] == "pick") { var box = Find(w, AutomationElement.AutomationIdProperty, s[1]); ((ExpandCollapsePattern)box.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand(); Thread.Sleep(400); var item = box.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, s[2])); ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); ((ExpandCollapsePattern)box.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Collapse(); }
  }
  // A window with a shadow is half clear, and a picture of it from outside is black there. The measuring build gives its own (--layers)
  public static double Scale = 1;
  static string Folder { get { return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DreamsLayers"); } }
  static void Ask(string args) { if (!args.Contains("--layers") || !System.IO.Directory.Exists(Folder)) return; string ask = System.IO.Path.Combine(Folder, "ask"); System.IO.File.WriteAllText(ask + ".new", Scale.ToString(System.Globalization.CultureInfo.InvariantCulture)); System.IO.File.Move(ask + ".new", ask); for (int i = 0; i < 150 && System.IO.File.Exists(ask); i++) Thread.Sleep(50); }
  static Bitmap Layer(IntPtr w, int width, int height) {
    string own = System.IO.Path.Combine(Folder, w.ToInt64() + ".png");
    if (System.IO.File.Exists(own)) using (var from = new Bitmap(own)) { var copy = new Bitmap(from.Width, from.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(copy)) g.DrawImage(from, 0, 0, from.Width, from.Height); return copy; }
    var o = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(o)) { IntPtr dc = g.GetHdc(); PrintWindow(w, dc, 2); g.ReleaseHdc(dc); } if ((GetWindowLong(w, -20) & 0x400000) != 0) o.RotateFlip(RotateFlipType.RotateNoneFlipX); return o;
  }
  static void Large(IntPtr desk, IntPtr window, int pid, RECT r, string file) {
    float k = (float)Scale; int x0 = 0, y0 = 0, x1 = r.R - r.L, y1 = r.B - r.T, n = 0; var all = new System.Collections.Generic.List<Tuple<Bitmap, int, int>>();
    EnumDesktopWindows(desk, (w, l) => { int id; GetWindowThreadProcessId(w, out id); RECT q; if (w != window && id == pid && IsWindowVisible(w) && GetWindowRect(w, out q) && q.R - q.L > 20 && q.B - q.T > 20 && System.IO.File.Exists(System.IO.Path.Combine(Folder, w.ToInt64() + ".png"))) { all.Add(Tuple.Create(Layer(w, 1, 1), q.L - r.L, q.T - r.T)); x0 = Math.Min(x0, q.L - r.L); y0 = Math.Min(y0, q.T - r.T); x1 = Math.Max(x1, q.R - r.L); y1 = Math.Max(y1, q.B - r.T); n++; } return true; }, IntPtr.Zero);
    using (var main = Layer(window, 1, 1)) using (var b = new Bitmap((int)((x1 - x0) * k), (int)((y1 - y0) * k))) { using (var g = Graphics.FromImage(b)) {
      g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TranslateTransform(-x0 * k, -y0 * k); float d = 20 * k, W = main.Width - 1, H = main.Height - 1;
      using (var path = new System.Drawing.Drawing2D.GraphicsPath()) using (var brush = new TextureBrush(main)) { path.AddArc(0, 0, d, d, 180, 90); path.AddArc(W - d, 0, d, d, 270, 90); path.AddArc(W - d, H - d, d, d, 0, 90); path.AddArc(0, H - d, d, d, 90, 90); path.CloseFigure(); g.FillPath(brush, path); }
      foreach (var p in all) g.DrawImage(p.Item1, p.Item2 * k, p.Item3 * k, p.Item1.Width, p.Item1.Height); }
      b.Save(file, System.Drawing.Imaging.ImageFormat.Png); if (n == 1) all[0].Item1.Save(file.Replace(".png", "-card.png"), System.Drawing.Imaging.ImageFormat.Png); }
    foreach (var p in all) p.Item1.Dispose();
  }
  static string Run(string exe, string args, string file, int width, int height, bool measure, string steps) {
    string name = "DreamsShots" + Process.GetCurrentProcess().Id; IntPtr desk = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
    if (desk == IntPtr.Zero || !SetThreadDesktop(desk)) return "no desktop";
    SetThreadDpiAwarenessContext(new IntPtr(-4));
    var si = new SI { desktop = name }; si.cb = Marshal.SizeOf(si); PI pi; var watch = Stopwatch.StartNew();
    if (!CreateProcessW(exe, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref si, out pi)) return "no start " + Marshal.GetLastWin32Error();
    using (var p = Process.GetProcessById(pi.pid)) try {
      IntPtr window = IntPtr.Zero; RECT r = new RECT();
      while (window == IntPtr.Zero && watch.ElapsedMilliseconds < 15000 && !p.HasExited) { EnumDesktopWindows(desk, (w, l) => { int id; GetWindowThreadProcessId(w, out id); RECT q; if (id == pi.pid && IsWindowVisible(w) && GetWindowRect(w, out q) && q.R - q.L > 300) { window = w; return false; } return true; }, IntPtr.Zero); Thread.Sleep(15); }
      if (window == IntPtr.Zero) return "no window, exited=" + p.HasExited;
      try { p.WaitForInputIdle(8000); } catch (InvalidOperationException) { } long start = watch.ElapsedMilliseconds;
      if (width > 0) SetWindowPos(window, IntPtr.Zero, 0, 0, width, height, 0x14);
      Thread.Sleep(900); foreach (var step in steps.Split(new[]{";"}, StringSplitOptions.RemoveEmptyEntries)) { Do(window, step.Split(":"[0])); Thread.Sleep(700); } GetWindowRect(window, out r); Ask(args);
      if (Scale != 1) Large(desk, window, pi.pid, r, file); else using (var b = new Bitmap(r.R - r.L, r.B - r.T)) { using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(window, dc, 2); g.ReleaseHdc(dc); } if ((GetWindowLong(window, -20) & 0x400000) != 0) b.RotateFlip(RotateFlipType.RotateNoneFlipX); /* Windows copies right-to-left windows mirrored */ 
        // Open lists are windows of their own: they go on top where they stand
        EnumDesktopWindows(desk, (w, l) => { int id; GetWindowThreadProcessId(w, out id); RECT q; if (w != window && id == pi.pid && IsWindowVisible(w) && GetWindowRect(w, out q) && q.R - q.L > 20 && q.B - q.T > 20) using (var o = Layer(w, q.R - q.L, q.B - q.T)) { using (var g = Graphics.FromImage(b)) g.DrawImage(o, q.L - r.L, q.T - r.T); } return true; }, IntPtr.Zero);
        b.Save(file, System.Drawing.Imaging.ImageFormat.Png); }
      if (measure) Thread.Sleep(3000); p.Refresh(); var cpu = p.TotalProcessorTime; if (measure) Thread.Sleep(4000); p.Refresh();
      string info = "window+idle " + start + " ms, private " + p.PrivateMemorySize64 / 1048576 + " MB, cpu in 4 s " + (p.TotalProcessorTime - cpu).TotalMilliseconds + " ms, " + (r.R - r.L) + "x" + (r.B - r.T); int cloaked; if (DwmGetWindowAttribute(window, 14, out cloaked, 4) == 0 && (cloaked & 1) != 0) info += ", STILL HIDDEN";
      PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero); if (!p.WaitForExit(5000)) { p.Kill(); info += ", DID NOT CLOSE"; } return info;
    } finally { if (!p.HasExited) p.Kill(); }
  }
}
'@
New-Item -ItemType Directory -Force $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path; $Out = (Resolve-Path $Out).Path
[Shots]::Scale = $Scale
$drawing = if ($Hardware) { "" } else { "--software" }
if (!($Runs -match '--welcome')) { $drawing += " --no-welcome" }
foreach ($run in $Runs) { $r = $run.Split('|'); "$($r[0]): " + [Shots]::Take($Exe, "$($r[1]) $drawing", "$Out\$($r[0]).png", [int]$r[2], [int]$r[3], ($run -eq $Runs[0]), [string]$r[4]) }
