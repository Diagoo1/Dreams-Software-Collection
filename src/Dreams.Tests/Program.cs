using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Threading;
using Dreams.Core;
using Microsoft.Win32;

/// <summary>Runs without rights and only in a temporary folder and a test key of the current user.</summary>
internal static class Program
{
    private static int _failed;

    private static int Main(string[] args)
    {
        string me = Assembly.GetExecutingAssembly().Location;
        if (args.Length == 3 && args[0] == "--worker") return AdminWorker.Run(args[1], int.Parse(args[2]), me, "1.0.0");
        if (args.Length == 1 && args[0] == "--sleep") { Thread.Sleep(4000); return 0; }

        // Plays winget, and an uninstaller, for the tests and for pictures of the window
        if (args.Length > 2 && (args[0] == "install" || args[0] == "list")) { File.AppendAllText(me + ".log", string.Join(" ", args) + "\r\n"); Thread.Sleep(args[0] == "install" ? 600 : 50); Console.WriteLine(new string('x', 100000)); return FakeWinget(args[0], args[2]); }
        if (args.Length > 2 && args[0] == "export") { File.WriteAllText(args[2], "{ \"Sources\": [ { \"Packages\": [ { \"PackageIdentifier\": \"7zip.7zip\" }, {\"PackageIdentifier\":\"Git.Git\"} ] } ] }"); return 1; }
        if (args.Length == 2 && args[0] == "--fake-uninstall") { Thread.Sleep(500); Registry.CurrentUser.DeleteSubKeyTree(args[1]); return 0; }

        string root = Path.Combine(Path.GetTempPath(), "DreamsTest-" + Guid.NewGuid().ToString("N"));
        string key = @"Software\DreamsTest-" + Guid.NewGuid().ToString("N");
        var place = new InstallPlace { Folder = Path.Combine(root, "Program Files", "Dreams"), StartMenu = Path.Combine(root, "Start"), Desktop = Path.Combine(root, "Desktop"), Hive = RegistryHive.CurrentUser, KeyPath = key };
        try
        {
            Installer.Install(place, me, "1.0.0", true);
            Check("install: exe, links, version", Installer.IsInstalled(place) && File.Exists(place.StartLink) && File.Exists(place.DesktopLink) && Installer.Version(place) == "1.0.0");

            Installer.Install(place, me, "1.0.1", false);
            Check("install over it: new version, desktop link kept, nothing left over", Installer.Version(place) == "1.0.1" && File.Exists(place.DesktopLink) && Directory.GetFiles(place.Folder).Length == 1);

            var broken = new InstallPlace { Folder = Path.Combine(root, "Broken"), StartMenu = Path.Combine(root, "file"), Desktop = place.Desktop, Hive = place.Hive, KeyPath = key + "-b" };
            File.WriteAllText(broken.StartMenu, "not a folder");
            Check("failed install throws", Throws(() => Installer.Install(broken, me, "1", false)));
            Check("failed install leaves nothing", !Directory.Exists(broken.Folder) && Installer.Version(broken) == null);

            File.Copy(typeof(Installer).Assembly.Location, Path.Combine(place.Folder, "Dreams.Core.dll"));
            string mine = Path.Combine(place.Folder, "my file.txt");
            File.WriteAllText(mine, "keep");
            using (var running = Process.Start(new ProcessStartInfo(place.Exe, "--sleep") { UseShellExecute = false, CreateNoWindow = true }))
            {
                Installer.Install(place, me, "1.0.2", false);
                Check("update while running", Installer.Version(place) == "1.0.2");
                running.WaitForExit();
            }
            using (var running = Process.Start(new ProcessStartInfo(place.Exe, "--sleep") { UseShellExecute = false, CreateNoWindow = true }))
            {
                Thread.Sleep(500);
                Check("uninstall while running is finished later", Installer.Uninstall(place));
                running.WaitForExit();
            }
            Check("the exe goes by itself", Until(() => !File.Exists(place.Exe)));
            Check("links and entry are gone", !File.Exists(place.StartLink) && !File.Exists(place.DesktopLink) && Installer.Version(place) == null);
            Thread.Sleep(1500);
            Check("a file of the user stays", File.Exists(mine));

            using (var session = new AdminSession(me, elevate: false))
            {
                string error = "";
                try { session.Run(AdminTask.Install).GetAwaiter().GetResult(); } catch (AdminException ex) { error = ex.Message; }
                Check("worker answers, and does nothing without rights", AdminWorker.IsAdmin ? error == "" : error == "No administrator rights." && session.IsOpen);
            }

            string name = "DreamsTest-" + Guid.NewGuid().ToString("N");
            using (var pipe = new NamedPipeServerStream(name))
            using (var worker = Process.Start(new ProcessStartInfo(me, $"--worker {name} 4") { UseShellExecute = false, CreateNoWindow = true }))
                Check("worker refuses a stranger", worker.WaitForExit(12000) && worker.ExitCode == 2);

            foreach (bool marks in new[] { true, false }) TestStartup(root, key, marks);
            TestTweaks(key);
            TestCleaner(Path.Combine(root, "clean"));
            TestPrograms(key, me);
            TestWinget(me, root);
            TestNetwork(key);
            TestHistory(Path.Combine(root, "history.txt"));

            Console.WriteLine($"     {SystemInfo.Windows} | {SystemInfo.Processor} | {SystemInfo.Graphics} | {SystemInfo.Board}");
            Check("system facts", SystemInfo.Windows.Contains("Windows") && SystemInfo.Processor != "" && SystemInfo.Memory().Total > 0 && SystemInfo.SystemDisk().Total > 0);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(key, false);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
        Console.WriteLine(_failed == 0 ? "ALL PASSED" : _failed + " FAILED");
        return _failed;
    }

    /// <summary>All five places, in a test key and temporary folders; with the marks of Windows 8 and later, and in the way of Windows 7.</summary>
    private static void TestStartup(string root, string key, bool marks)
    {
        string kind = marks ? "startup, marks: " : "startup, Windows 7: ", at = Path.Combine(root, "startup-" + marks), run = @"\Software\Microsoft\Windows\CurrentVersion\Run";
        string Place(bool machine, RegistryView view) => key + @"\" + marks + @"\" + (machine ? "machine" + (view == RegistryView.Registry32 ? "32" : "") : "user");
        var s = new Startup
        {
            HasMarks = marks, Root = (machine, view) => Registry.CurrentUser.CreateSubKey(Place(machine, view)),
            UserFolder = Path.Combine(at, "user"), CommonFolder = Path.Combine(at, "common"), UserAside = Path.Combine(at, "user aside"), CommonAside = Path.Combine(at, "common aside"),
        };
        Directory.CreateDirectory(s.UserFolder); Directory.CreateDirectory(s.CommonFolder);
        File.WriteAllText(Path.Combine(s.UserFolder, "desktop.ini"), ""); File.WriteAllText(Path.Combine(s.UserFolder, "a.cmd"), "rem"); File.WriteAllText(Path.Combine(s.CommonFolder, "b.cmd"), "rem");
        using (var k = Registry.CurrentUser.CreateSubKey(Place(false, RegistryView.Default) + run)) { k.SetValue("Mine", @"%SystemRoot%\notepad.exe /x", RegistryValueKind.ExpandString); k.SetValue("Number", 5); }
        using (var k = Registry.CurrentUser.CreateSubKey(Place(true, RegistryView.Registry64) + run)) k.SetValue("All", "\"C:\\No such\\app.exe\" -tray");
        using (var k = Registry.CurrentUser.CreateSubKey(Place(true, RegistryView.Registry32) + run)) k.SetValue("All", "old");

        var before = s.Read();
        Check(kind + "finds all five and nothing else", before.Count == 5 && before.TrueForAll(i => i.IsOn));
        foreach (var i in before) s.Set(i.Id, false);
        var off = s.Read();
        Check(kind + "all off, none lost", off.Count == 5 && off.TrueForAll(i => !i.IsOn));
        using (var k = Registry.CurrentUser.OpenSubKey(Place(false, RegistryView.Default) + run)) Check(kind + (marks ? "the entry stays" : "the entry is put aside"), k.GetValue("Mine") != null == marks && (int)k.GetValue("Number") == 5);
        s.Set("MachineRun32\nAll", true);
        Check(kind + "one on, its namesake stays off", s.Find("MachineRun32\nAll").IsOn && !s.Find("MachineRun\nAll").IsOn);
        foreach (var i in off) s.Set(i.Id, true);
        using (var k = Registry.CurrentUser.OpenSubKey(Place(false, RegistryView.Default) + run)) Check(kind + "back exactly as it was", (string)k.GetValue("Mine", null, RegistryValueOptions.DoNotExpandEnvironmentNames) == @"%SystemRoot%\notepad.exe /x" && k.GetValueKind("Mine") == RegistryValueKind.ExpandString && s.Read().TrueForAll(i => i.IsOn) && File.Exists(Path.Combine(s.UserFolder, "a.cmd")));
        Check(kind + "what is not in the list is refused", Throws(() => s.Set("MachineRun\nOther", false)) && Throws(() => s.Set("UserFolder\n..\\x", false)));
        Check(kind + "the program in a command", Startup.FileOf(@"%SystemRoot%\notepad.exe /x").EndsWith(@"\notepad.exe", StringComparison.OrdinalIgnoreCase) && Startup.FileOf("\"C:\\A b\\c.exe\" -d") == @"C:\A b\c.exe" && Startup.FileOf(@"C:\No such\a b.exe -d") == @"C:\No such\a b.exe");
    }

    private static string Put(string file, int days = 30, int size = 100)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, new byte[size]);
        Age(file, days);
        return file;
    }

    private static void Age(string path, int days)
    {
        var when = DateTime.UtcNow.AddDays(-days);
        if (Directory.Exists(path)) { Directory.SetCreationTimeUtc(path, when); Directory.SetLastWriteTimeUtc(path, when); }
        else { File.SetCreationTimeUtc(path, when); File.SetLastWriteTimeUtc(path, when); }
    }

    private static void Cmd(string line) { using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c " + line) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) p.WaitForExit(); }

    /// <summary>Everything in a folder of its own; the real places are never given to the cleaner here, and neither is the real recycle bin.</summary>
    private static void TestCleaner(string root)
    {
        int binItems = 3;
        string running = "";
        var c = new Cleaner
        {
            Local = root + @"\local", Windows = root + @"\windows", ProgramData = root + @"\data", IsRunning = n => n == running, WaitsForRestart = () => false,
            AskBin = () => new CleanResult { Files = binItems, Bytes = binItems * 10 }, EmptyBin = () => binItems = 0,
        };
        CleanResult Scan(string id) => c.Scan(Cleaner.Get(id));
        CleanResult Clean(string id) => c.Clean(Cleaner.Get(id));
        foreach (var job in Cleaner.All) if (job.Id != "Bin") { var r = c.Clean(job); if (r.Files + r.Left > 0 || r.Hidden) Check("clean: nothing there, " + job.Id, false); }

        // Temp
        string temp = c.Local + @"\Temp", outside = Put(root + @"\outside\victim.txt"), outFolder = Path.GetDirectoryName(outside);
        string old = Put(temp + @"\old.tmp"), fresh = Put(temp + @"\new.tmp", 0), rewritten = Put(temp + @"\rewritten.tmp");
        File.SetLastWriteTimeUtc(rewritten, DateTime.UtcNow);
        string unpacked = Put(temp + @"\unpacked.txt"); File.SetCreationTimeUtc(unpacked, DateTime.UtcNow); // old date, but made today
        string readOnly = Put(temp + @"\folder\deep\readonly.txt"); File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        string mixedOld = Put(temp + @"\mixed\old.txt"); Put(temp + @"\mixed\new.txt", 0);
        string app = Put(temp + @"\app\data.txt"), dll = Put(temp + @"\app\lib\a.dll");
        string runs = temp + @"\runs\sleep.exe"; Directory.CreateDirectory(temp + @"\runs"); File.Copy(Assembly.GetExecutingAssembly().Location, runs); File.Copy(typeof(Installer).Assembly.Location, temp + @"\runs\Dreams.Core.dll"); Age(runs, 30); Age(temp + @"\runs\Dreams.Core.dll", 30); string runsData = Put(temp + @"\runs\data.txt");
        Cmd("mklink /J \"" + temp + "\\link\" \"" + outFolder + "\"");
        Directory.CreateDirectory(temp + @"\haslink"); Cmd("mklink /J \"" + temp + "\\haslink\\in\" \"" + outFolder + "\"");
        string deep = @"\\?\" + temp + @"\long"; for (int i = 0; i < 8; i++) deep += "\\" + new string('x', 45);
        Directory.CreateDirectory(deep); File.WriteAllText(deep + @"\f.txt", "0123456789"); Age(deep + @"\f.txt", 30);
        for (string d = deep; d.Length > temp.Length + 5; d = d.Substring(0, d.LastIndexOf('\\'))) Age(d, 30);
        foreach (string d in new[] { "folder\\deep", "folder", "mixed", "app\\lib", "app", "runs", "haslink" }) Age(temp + "\\" + d, 30);
        Check("clean: the links of this test are there", File.Exists(temp + @"\link\victim.txt") && File.Exists(temp + @"\haslink\in\victim.txt"));

        long exe = new FileInfo(runs).Length + new FileInfo(temp + @"\runs\Dreams.Core.dll").Length;
        var seen = Scan("Temp");
        Check("clean: looking counts what is old, and deletes nothing", seen.Files == 8 && seen.Bytes == 510 + exe && File.Exists(old) && File.Exists(deep + @"\f.txt"));
        CleanResult done;
        using (var p = Process.Start(new ProcessStartInfo(runs, "--sleep") { UseShellExecute = false, CreateNoWindow = true }))
        using (File.Open(dll, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            done = Clean("Temp");
            Check("clean: a program that runs from a temporary folder keeps all of it", !p.HasExited && File.Exists(runs) && File.Exists(runsData) && File.Exists(app) && done.Left == 5);
            p.WaitForExit();
        }
        Check("clean: old, read-only and very deep ones go, with their folders", done.Files == 3 && done.Bytes == 210 && !File.Exists(old) && !Directory.Exists(temp + @"\folder") && !Directory.Exists(@"\\?\" + temp + @"\long"));
        Check("clean: what is new stays, and so does what is next to it", File.Exists(fresh) && File.Exists(rewritten) && File.Exists(unpacked) && File.Exists(mixedOld));
        Check("clean: links are not followed", File.Exists(outside) && Directory.Exists(temp + @"\link") && Directory.Exists(temp + @"\haslink\in"));
        string real = Files.RealFolder(temp);
        Check("clean: a path that leads out through a link is refused", !Files.Remove(real, real + @"\link\victim.txt", false) && File.Exists(outside));
        Check("clean: a path outside the place is refused", !Files.Remove(real, Files.RealFolder(outFolder) + @"\victim.txt", false) && File.Exists(outside));
        Clean("Temp");
        Check("clean: once the program is closed, its folder goes", !Directory.Exists(temp + @"\app") && !Directory.Exists(temp + @"\runs") && Directory.Exists(temp));

        // The place itself is a link
        Cmd("mklink /J \"" + c.Local + "\\D3DSCache\" \"" + outFolder + "\"");
        Check("clean: a place that is itself a link is left alone", File.Exists(c.Local + @"\D3DSCache\victim.txt") && Clean("Shaders").Files == 0 && File.Exists(outside));

        // Names
        string explorer = c.Local + @"\Microsoft\Windows\Explorer";
        Put(explorer + @"\thumbcache_96.db", 0); Put(explorer + @"\ExplorerStartupLog.etl"); Put(explorer + @"\sub\thumbcache_1.db"); Put(c.Windows + @"\MEMORY.DMP"); Put(c.Windows + @"\win.ini"); Put(c.Windows + @"\Logs\CBS\CBS.log"); Put(c.Windows + @"\Logs\CBS\CbsPersist_1.cab"); Put(c.Windows + @"\Minidump\a.dmp"); Put(c.Windows + @"\Minidump\a.dmp2");
        Check("clean: only the named files", Clean("Thumbnails").Files == 1 && File.Exists(explorer + @"\ExplorerStartupLog.etl") && File.Exists(explorer + @"\sub\thumbcache_1.db")
            && Clean("Reports").Files == 3 && File.Exists(c.Windows + @"\win.ini") && File.Exists(c.Windows + @"\Logs\CBS\CBS.log") && File.Exists(c.Windows + @"\Minidump\a.dmp2"));

        // Browsers
        string edge = c.Local + @"\Microsoft\Edge\User Data\Default";
        Put(edge + @"\Cache\Cache_Data\f_1", 0); Put(edge + @"\Code Cache\js\1", 0); Put(edge + @"\Network\Cookies", 0); Put(edge + @"\Login Data", 0); Put(edge + @"\History", 0);
        running = "msedge";
        var busy = Clean("Edge");
        Check("clean: an open browser is left alone", busy.Busy && busy.Files == 0 && File.Exists(edge + @"\Cache\Cache_Data\f_1") && Scan("Edge").Bytes == 200);
        running = "";
        Check("clean: a closed browser loses its cache and nothing else", Clean("Edge").Files == 2 && Directory.GetFiles(edge, "*", SearchOption.AllDirectories).Length == 3 && Directory.Exists(edge + @"\Cache"));
        Check("clean: only browsers that are here", c.Exists(Cleaner.Get("Edge")) && !c.Exists(Cleaner.Get("Chrome")));

        // Updates
        string update = Put(c.Windows + @"\SoftwareDistribution\Download\abc\x.cab", 30); Age(Path.GetDirectoryName(update), 30);
        string late = Put(c.Windows + @"\SoftwareDistribution\Download\def\x.cab", 5); Age(Path.GetDirectoryName(late), 5);
        c.WaitsForRestart = () => true;
        Check("clean: updates that wait for a restart stay", Clean("Updates").Busy && File.Exists(update));
        c.WaitsForRestart = () => false;
        Check("clean: only updates from long ago go", Clean("Updates").Files == 1 && !File.Exists(update) && File.Exists(late));

        var bin = Clean("Bin");
        Check("clean: the bin says what it held", bin.Files == 3 && bin.Bytes == 30 && bin.Left == 0);
        using (var stop = new CancellationTokenSource()) { Put(temp + @"\z.tmp"); stop.Cancel(); Check("clean: stopped means stopped", c.Clean(Cleaner.Get("Temp"), stop.Token).Files == 0 && File.Exists(temp + @"\z.tmp")); }
        var same = CleanResult.Unpack(new CleanResult { Bytes = 5000000000, Files = 2, Left = 3, Busy = true }.Pack());
        Check("clean: a result comes through the pipe whole", same.Bytes == 5000000000 && same.Files == 2 && same.Left == 3 && same.Busy && !same.Hidden);

        // So that the folder of the tests can be deleted without going through the links
        Directory.Delete(temp + @"\link"); Directory.Delete(temp + @"\haslink\in"); Directory.Delete(c.Local + @"\D3DSCache");
    }

    private static void TestNetwork(string key)
    {
        var net = new Network();
        FakeNetwork.Use(net, key);
        var a = net.Adapters()[0];
        Func<string, DnsProvider> get = id => Array.Find(Network.Providers, p => p.Id == id);
        var cloud = get("Cloudflare"); var google = get("Google");
        Check("network: automatic at first", net.State("test") == "|" && net.Given("test") == "192.168.1.1" && Network.Provider(net.State("test")) == null);
        string plan = net.Plan(a, cloud.V4, cloud.V6), before = net.Before("test", plan);
        net.Set("test", plan);
        Check("network: both halves are set, and the old names forgotten", net.State("test") == plan && Network.Provider(plan) == cloud && FakeNetwork.Said.Contains("flush"));
        net.Set("test", before);
        Check("network: undo brings back automatic", before == "|" && net.State("test") == "|");

        net.Set("test", plan);
        FakeNetwork.FailOn = "8.8.4.4";
        Check("network: a change that fails half way goes back", Throws(() => net.Set("test", net.Plan(a, google.V4, google.V6))) && net.State("test") == plan);
        FakeNetwork.FailOn = null; FakeNetwork.Deaf = true;
        Check("network: a change that Windows does not use goes back", Throws(() => net.Set("test", net.Plan(a, google.V4, google.V6))) && net.State("test") == plan);
        FakeNetwork.Deaf = false;
        a.HasV6 = false;
        Check("network: no servers of an earlier choice stay in IPv6", net.Plan(a, google.V4, google.V6) == "8.8.8.8,8.8.4.4|");
        net.Set("test", "|");
        Check("network: IPv6 is left alone where it is not used", net.Plan(a, google.V4, google.V6) == "8.8.8.8,8.8.4.4|=" && net.Before("test", "8.8.8.8|=") == "|=");

        int said = FakeNetwork.Said.Count;
        foreach (string bad in new[] { "8.8.8.8 & calc|=", "8.8|=", "0.0.0.0|=", "239.1.1.1|=", "2620:fe::fe|=", "=|8.8.8.8", "8.8.8.8", "8.8.8.8,|=" }) Check("network: refuses " + bad, Throws(() => net.Set("test", bad)));
        Check("network: refuses a connection that is not here", Throws(() => net.Set("other", plan)));
        using (var k = Registry.CurrentUser.CreateSubKey(key + @"\net4")) k.SetValue("ProfileNameServer", "5.5.5.5");
        Check("network: refuses where Windows keeps its own", net.KeptByWindows("test") && Throws(() => net.Set("test", plan)));
        Check("network: nothing was run for any of these", FakeNetwork.Said.Count == said);

        Check("network: speed, and a server that is silent", net.Speed("1.1.1.1") == 12 && net.Speed("203.0.113.1") == -1 && !net.Answers(new[] { "203.0.113.1" }));
        Check("network: verdicts", Verdict(-1, -1, -1, -1) == NetVerdict.NoRouter && Verdict(2, -1, -1, -1) == NetVerdict.NoInternet && Verdict(2, 9, -1, -1) == NetVerdict.NoNames && Verdict(2, 9, 9, -1) == NetVerdict.NoWeb
            && Verdict(-1, -1, -1, 9) == NetVerdict.Fine && Verdict(2, -1, 5, -1, true) == NetVerdict.LoginPage);

        // A DNS server of our own on this computer: a stranger's answer first, then the real one; and one that says "no such name"
        using (var server = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0)))
        {
            var at = (System.Net.IPEndPoint)server.Client.LocalEndPoint;
            var work = System.Threading.Tasks.Task.Run(() =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var from = new System.Net.IPEndPoint(0, 0);
                    byte[] q = server.Receive(ref from), wrong = (byte[])q.Clone();
                    q[2] |= 0x80; q[7] = (byte)(1 - i); q[3] = (byte)(i * 3);
                    wrong[0] ^= 1; wrong[2] |= 0x80;
                    server.Send(wrong, wrong.Length, from);
                    server.Send(q, q.Length, from);
                }
            });
            Check("network: a real question and answer", Network.AskServer(at, "example.com", 2000) > 0);
            Check("network: an answer without an address is none", Network.AskServer(at, "example.com", 2000) == -1);
            work.Wait(3000);
        }
    }

    private static NetVerdict Verdict(int router, int internet, int names, int web, bool login = false)
    {
        var r = new NetReport { Router = router, Internet = internet, Names = names, Web = web };
        Network.Judge(r, login);
        return r.Verdict;
    }

    private static int FakeWinget(string what, string id) => id == "Google.Chrome" ? unchecked((int)0x8A150107) : id == "Opera.Opera" && what == "list" ? unchecked((int)0x8A150014) : id == "Zoom.Zoom" ? unchecked((int)0x8A15010C) : 0;

    private static void TestWinget(string me, string root)
    {
        // A copy under another name, so that its notes are its own
        string folder = Path.Combine(root, "winget"); Directory.CreateDirectory(folder);
        string exe = Path.Combine(folder, "winget.exe");
        File.Copy(me, exe); File.Copy(typeof(Installer).Assembly.Location, Path.Combine(folder, "Dreams.Core.dll"));
        var w = new Winget { Exe = exe, Build = 26200 };
        var here = w.Installed();
        Check("winget: reads what is installed", here.Count == 2 && here.Contains("7zip.7zip") && here.Contains("git.git"));
        Check("winget: a real yes, and one that is not true", w.Install("VideoLAN.VLC", out int code) == InstallResult.Done && code == 0 && w.Install("Opera.Opera", out _) == InstallResult.Unsure);
        Check("winget: no network, and the user said no", w.Install("Google.Chrome", out code) == InstallResult.NoNetwork && (uint)code == 0x8A150107 && w.Install("Zoom.Zoom", out _) == InstallResult.Cancelled);
        string said = File.ReadAllText(exe + ".log");
        Check("winget: only its own source, exact names, and no terms of a source accepted", said.Contains("install --id VideoLAN.VLC -e --source winget") && !said.Contains("--accept-source"));
        Check("winget: an unknown code is a failure", Winget.Read(5) == InstallResult.Failed && Winget.Read(unchecked((int)0x8A150011)) == InstallResult.NotSafe);
        Check("winget: not on old Windows", !new Winget { Exe = exe, Build = 7601 }.IsHere && !new Winget { Exe = exe + "x", Build = 26200 }.IsHere && w.IsHere);
        var ids = new System.Collections.Generic.HashSet<string>();
        Check("catalogue: every name once, nothing in it that a command line could misread, every site safe", Array.TrueForAll(Catalogue.All, c => ids.Add(c.Id) && System.Text.RegularExpressions.Regex.IsMatch(c.Id, @"^[A-Za-z0-9.+-]+$") && !c.Id.StartsWith("-") && c.Site.StartsWith("https://")));
    }

    private static void TestPrograms(string key, string me)
    {
        const string list = @"\Software\Microsoft\Windows\CurrentVersion\Uninstall\";
        string Place(bool machine, RegistryView view) => key + @"\programs\" + (machine ? "machine" + (view == RegistryView.Registry32 ? "32" : "") : "user");
        var s = new Programs { Root = (machine, view) => Registry.CurrentUser.CreateSubKey(Place(machine, view)) };
        void Put(string place, string name, params object[] values) { using (var k = Registry.CurrentUser.CreateSubKey(key + @"\programs\" + place + list + name)) for (int i = 0; i < values.Length; i += 2) k.SetValue((string)values[i], values[i + 1]); }
        const string guid = "{12345678-1234-1234-1234-123456789ABC}";
        Put("machine", "App", "DisplayName", " Zeta ", "UninstallString", "\"C:\\A b\\un.exe\" /x \"y z\"", "EstimatedSize", 2048, "InstallDate", "20260131", "DisplayIcon", "\"C:\\A b\\app.exe\",-3", "Publisher", "P", "DisplayVersion", "1.2");
        Put("machine", guid, "DisplayName", "Msi", "WindowsInstaller", 1, "UninstallString", "MsiExec.exe /I" + guid, "InstallDate", "nonsense");
        Put("machine32", "Old", "DisplayName", "Msi two", "UninstallString", "MsiExec.exe /I" + guid);
        Put("user", "Mine", "DisplayName", "alpha", "UninstallString", "\"" + me + "\" --fake-uninstall \"" + key + @"\programs\user" + list + "Mine\"");
        Put("machine", "Hidden", "DisplayName", "H", "UninstallString", "x.exe", "SystemComponent", 1);
        Put("machine", "Part", "DisplayName", "H", "UninstallString", "x.exe", "ParentKeyName", "App");
        Put("machine", "Kb", "DisplayName", "H", "UninstallString", "x.exe", "ReleaseType", "Security Update");
        Put("machine", "Stuck", "DisplayName", "H"); Put("machine", "NoName", "UninstallString", "x.exe"); Put("machine", "Keep", "DisplayName", "H", "UninstallString", "x.exe", "NoRemove", 1);
        var all = s.Read();
        Check("programs: what Windows shows, by name", string.Join(",", all.ConvertAll(p => p.Name)) == "alpha,Msi,Msi two,Zeta");
        var z = all[3];
        Check("programs: all facts", z.File == @"C:\A b\un.exe" && z.Arguments == "/x \"y z\"" && z.Bytes == 2097152 && z.Date == new DateTime(2026, 1, 31) && z.IconFile == @"C:\A b\app.exe" && z.IconIndex == -3 && z.Publisher == "P" && z.Version == "1.2" && all[1].Date == null);
        Check("programs: Windows Installer is told to remove, not to change", all[1].Arguments == "/x " + guid && all[2].Arguments == "/x" + guid && File.Exists(all[1].File) && all[2].File == all[1].File);
        Check("programs: the uninstaller runs and the program goes", s.Exists(all[0].Id) && s.Remove(all[0], out _) && Until(() => !s.Exists(all[0].Id)) && s.Read().Count == 3);
    }

    private static void TestTweaks(string key)
    {
        RegistryKey Root(bool machine) => Registry.CurrentUser.CreateSubKey(key + @"\tweaks\" + (machine ? "machine" : "user"));
        var w7 = new Tweaks { Build = 7601, Root = Root };
        int few = System.Linq.Enumerable.Count(w7.Fitting);
        Check("tweaks: Windows 7 gets its own few (" + few + "), and refuses the rest", few >= 5 && few < 10 && Throws(() => w7.Set("ClassicMenu", true)));
        var t = new Tweaks { Build = 26200, Root = Root };
        string failed = "";
        foreach (var tweak in t.Fitting)
        {
            // From nothing, from the default of Windows, and from something else that a person has set
            foreach (int start in new[] { 0, 1, 2 })
            {
                using (var root = Root(tweak.Machine))
                    foreach (var v in tweak.Values)
                    {
                        if (start == 0) { using (var k = root.OpenSubKey(v.Path, true)) k?.DeleteValue(v.Name, false); if (v.OwnKey != null) root.DeleteSubKeyTree(v.OwnKey, false); continue; }
                        object put = start == 1 ? v.Off : v.On is int ? (object)7 : "x|%y";
                        if (put != null) using (var k = root.CreateSubKey(v.Path)) k.SetValue(v.Name, put);
                    }
                string before = t.Save(tweak.Id);
                bool was = t.IsOn(tweak);
                t.Set(tweak.Id, true); bool on = t.IsOn(tweak);
                t.Restore(tweak.Id, before);
                if (was || !on || t.Save(tweak.Id) != before || t.IsOn(tweak)) failed += " " + tweak.Id + start;
                t.Set(tweak.Id, true); t.Set(tweak.Id, false);
                if (t.IsOn(tweak)) failed += " " + tweak.Id + start + "off";
            }
        }
        Check("tweaks: all " + System.Linq.Enumerable.Count(t.Fitting) + " go on, come back exactly, and go off" + failed, failed == "");
        using (var root = Root(false)) Check("tweaks: the key made for the classic menu is gone", root.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}") == null);
        using (var root = Root(false)) using (var k = root.CreateSubKey(@"Control Panel\Mouse")) k.SetValue("MouseThreshold2", new byte[] { 1 }, RegistryValueKind.Binary);
        string first; using (var root = Root(false)) using (var k = root.OpenSubKey(@"Control Panel\Mouse")) first = k.GetValue("MouseSpeed") as string;
        Check("tweaks: a value of a strange kind is left alone, and so are its neighbours", Throws(() => t.Set("RawMouse", true)));
        using (var root = Root(false)) using (var k = root.OpenSubKey(@"Control Panel\Mouse")) Check("tweaks: nothing half done", k.GetValue("MouseSpeed") as string == first && k.GetValue("MouseThreshold2") is byte[]);
        Check("tweaks: broken saved text is refused", Throws(() => t.Restore("LongPaths", "")) && Throws(() => t.Restore("LongPaths", "d1|d2")) && Throws(() => t.Restore("LongPaths", "q1")));
        var ids = new System.Collections.Generic.HashSet<string>();
        Check("tweaks: every name once", Array.TrueForAll(Tweaks.All, x => ids.Add(x.Id)));
    }

    private static void TestHistory(string file)
    {
        var h = new History(file);
        Check("history: empty at first", h.Read().Count == 0);
        var one = new Change { Target = "UserRun\nA\tb", Name = "برنامج %41", Before = "on", After = "off" };
        h.Add(one);
        File.AppendAllText(file, "change\tcut");
        h.Add(new Change { Target = "x", Name = "second" });
        h.MarkUndone(one.Id);
        var all = h.Read();
        Check("history: newest first, a broken line does no harm", all.Count == 2 && all[0].Name == "second" && !all[0].Undone);
        Check("history: read as written, and undone", all[1].Target == one.Target && all[1].Name == one.Name && all[1].Undone && all[1].When == one.When);
    }

    private static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) _failed++; }
    private static bool Throws(Action action) { try { action(); return false; } catch (Exception) { return true; } }
    private static bool Until(Func<bool> done) { for (int i = 0; i < 40; i++) { if (done()) return true; Thread.Sleep(250); } return false; }
}
