# Pictures of the app, taken on a hidden desktop: nothing shows on the screen and no focus is taken.
# Usage: powershell -ExecutionPolicy Bypass -File tools\ui-shots.ps1 -Out <folder> [-Exe path] [-Runs 'name|arguments|width|height|steps', ...]
param([string]$Out = "$PSScriptRoot\..\artifacts\shots", [string]$Exe = "$PSScriptRoot\..\artifacts\Dreams.exe",
    [switch]$Hardware, [string[]]$Runs = @('ar-dark|--lang ar --theme dark', 'ar-light|--lang ar --theme light', 'en-dark|--lang en --theme dark', 'settings-ar|--lang ar --theme dark --page settings', 'settings-en|--lang en --theme light --page settings', 'small-ar|--lang ar --theme dark|840|600'))
Add-Type -ReferencedAssemblies System.Drawing, UIAutomationClient, UIAutomationTypes, WindowsBase -TypeDefinition @'
using System; using System.Diagnostics; using System.Drawing; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Automation;
public static class Shots {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x,y,w,h,cx,cy,fill,flags; public short show, r2; public IntPtr r3,i,o,e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p,t; public int pid,tid; }
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
  delegate bool Enum(IntPtr w, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktopW(string n, IntPtr a, IntPtr b, int f, uint access, IntPtr s);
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
  static AutomationElement Find(IntPtr w, AutomationProperty by, string value) { for (int i = 0; i < 20; i++) { var e = AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants, new PropertyCondition(by, value)); if (e != null) return e; Thread.Sleep(100); } throw new Exception("not found: " + value); }
  // press:Name   check:Name   pick:BoxId:Name
  static void Do(IntPtr w, string[] s) {
    if (s[0] == "press") ((InvokePattern)Find(w, AutomationElement.NameProperty, s[1]).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    // hit:Name asks the window what is under that place; click:Name presses it with the messages Windows sends for a title bar
    if (s[0] == "hit" || s[0] == "click") { var r = Find(w, AutomationElement.NameProperty, s[1]).Current.BoundingRectangle; IntPtr at = new IntPtr(((int)(r.Y + r.Height / 2) << 16) | ((int)(r.X + r.Width / 2) & 0xFFFF)); IntPtr part = SendMessage(w, 0x84, IntPtr.Zero, at); Console.WriteLine("   " + s[1] + " is part " + part); if (s[0] == "click") { SendMessage(w, 0xA1, part, at); SendMessage(w, 0xA2, part, at); } }
    // moves the mouse for the window only: the real one stays where it is
    if (s[0] == "hover") { var r = Find(w, AutomationElement.NameProperty, s[1]).Current.BoundingRectangle; RECT o; GetWindowRect(w, out o); SendMessage(w, 0x200, IntPtr.Zero, new IntPtr(((int)(r.Y + r.Height / 2 - o.T) << 16) | ((int)(r.X + r.Width / 2 - o.L) & 0xFFFF))); }
    if (s[0] == "pressid") ((InvokePattern)Find(w, AutomationElement.AutomationIdProperty, s[1]).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    if (s[0] == "typeid") ((ValuePattern)Find(w, AutomationElement.AutomationIdProperty, s[1]).GetCurrentPattern(ValuePattern.Pattern)).SetValue(s[2]);
    if (s[0] == "selectid") ((SelectionItemPattern)Find(w, AutomationElement.AutomationIdProperty, s[1]).GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
    if (s[0] == "type") ((ValuePattern)Find(w, AutomationElement.NameProperty, s[1]).GetCurrentPattern(ValuePattern.Pattern)).SetValue(s[2]);
    if (s[0] == "toggle") ((TogglePattern)AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, s[1]), new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true))).GetCurrentPattern(TogglePattern.Pattern)).Toggle();
    if (s[0] == "select") ((SelectionItemPattern)AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, s[1]), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem))).GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
    if (s[0] == "pick") { var box = Find(w, AutomationElement.AutomationIdProperty, s[1]); ((ExpandCollapsePattern)box.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand(); Thread.Sleep(400); var item = box.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, s[2])); ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); ((ExpandCollapsePattern)box.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Collapse(); }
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
      Thread.Sleep(900); foreach (var step in steps.Split(new[]{";"}, StringSplitOptions.RemoveEmptyEntries)) { Do(window, step.Split(":"[0])); Thread.Sleep(700); } GetWindowRect(window, out r);
      using (var b = new Bitmap(r.R - r.L, r.B - r.T)) { using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(window, dc, 2); g.ReleaseHdc(dc); } if ((GetWindowLong(window, -20) & 0x400000) != 0) b.RotateFlip(RotateFlipType.RotateNoneFlipX); /* Windows copies right-to-left windows mirrored */ b.Save(file, System.Drawing.Imaging.ImageFormat.Png); }
      if (measure) Thread.Sleep(3000); p.Refresh(); var cpu = p.TotalProcessorTime; if (measure) Thread.Sleep(4000); p.Refresh();
      string info = "window+idle " + start + " ms, private " + p.PrivateMemorySize64 / 1048576 + " MB, cpu in 4 s " + (p.TotalProcessorTime - cpu).TotalMilliseconds + " ms, " + (r.R - r.L) + "x" + (r.B - r.T);
      PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero); if (!p.WaitForExit(5000)) { p.Kill(); info += ", DID NOT CLOSE"; } return info;
    } finally { if (!p.HasExited) p.Kill(); }
  }
}
'@
New-Item -ItemType Directory -Force $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path; $Out = (Resolve-Path $Out).Path
$drawing = if ($Hardware) { "" } else { "--software" }
foreach ($run in $Runs) { $r = $run.Split('|'); "$($r[0]): " + [Shots]::Take($Exe, "$($r[1]) $drawing", "$Out\$($r[0]).png", [int]$r[2], [int]$r[3], ($run -eq $Runs[0]), [string]$r[4]) }
