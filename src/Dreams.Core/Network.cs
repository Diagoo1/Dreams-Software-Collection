using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Dreams.Core
{
    /// <summary>What a server leaves out: nothing, harmful sites, advertisements, or also what is not for children.</summary>
    public enum DnsKind { Open, Safe, Ads, Family }

    public sealed class DnsProvider
    {
        public string Id, Name;
        public DnsKind Kind;
        public string[] V4, V6;
    }

    /// <summary>A connection that leads to a router now.</summary>
    public sealed class Adapter
    {
        public string Id, Name, Device, Gateway;
        public bool Wireless;
        /// <summary>It has an IPv6 address that reaches the internet, so names are asked over IPv6 too.</summary>
        public bool HasV6;
        public int Index4, Index6;
        /// <summary>The servers Windows uses at this moment, wherever they came from.</summary>
        public string[] Servers = new string[0];
    }

    public enum NetVerdict { Fine, NoAdapter, NoRouter, NoInternet, NoNames, LoginPage, NoWeb }

    public sealed class NetReport
    {
        public NetVerdict Verdict;
        /// <summary>Milliseconds; 0: works, without a time; -1: no answer.</summary>
        public int Router = -1, Internet = -1, Names = -1, Web = -1;
    }

    /// <summary>
    /// Reads and changes the DNS servers of a connection, and looks where a connection stops. A setting is written as "v4|v6", each a list
    /// with commas; nothing means automatic, and "=" means that this half is left as it is.
    /// </summary>
    public sealed class Network
    {
        public static Network Real { get; } = new Network();

        public static readonly DnsProvider[] Providers =
        {
            new DnsProvider { Id = "Cloudflare", Name = "Cloudflare", V4 = new[] { "1.1.1.1", "1.0.0.1" }, V6 = new[] { "2606:4700:4700::1111", "2606:4700:4700::1001" } },
            new DnsProvider { Id = "Google", Name = "Google", V4 = new[] { "8.8.8.8", "8.8.4.4" }, V6 = new[] { "2001:4860:4860::8888", "2001:4860:4860::8844" } },
            new DnsProvider { Id = "Quad9", Name = "Quad9", Kind = DnsKind.Safe, V4 = new[] { "9.9.9.9", "149.112.112.112" }, V6 = new[] { "2620:fe::fe", "2620:fe::9" } },
            new DnsProvider { Id = "OpenDNS", Name = "OpenDNS", Kind = DnsKind.Safe, V4 = new[] { "208.67.222.222", "208.67.220.220" }, V6 = new[] { "2620:119:35::35", "2620:119:53::53" } },
            new DnsProvider { Id = "CloudflareSafe", Name = "Cloudflare Security", Kind = DnsKind.Safe, V4 = new[] { "1.1.1.2", "1.0.0.2" }, V6 = new[] { "2606:4700:4700::1112", "2606:4700:4700::1002" } },
            new DnsProvider { Id = "AdGuard", Name = "AdGuard", Kind = DnsKind.Ads, V4 = new[] { "94.140.14.14", "94.140.15.15" }, V6 = new[] { "2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff" } },
            new DnsProvider { Id = "CloudflareFamily", Name = "Cloudflare Family", Kind = DnsKind.Family, V4 = new[] { "1.1.1.3", "1.0.0.3" }, V6 = new[] { "2606:4700:4700::1113", "2606:4700:4700::1003" } },
            new DnsProvider { Id = "AdGuardFamily", Name = "AdGuard Family", Kind = DnsKind.Family, V4 = new[] { "94.140.14.15", "94.140.15.16" }, V6 = new[] { "2a10:50c0::bad1:ff", "2a10:50c0::bad2:ff" } },
        };

        // Replaced in tests
        public Func<List<Adapter>> Adapters = ReadAdapters;
        public Func<string, bool, RegistryKey> Open = (id, v6) => Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\Tcpip{(v6 ? "6" : "")}\Parameters\Interfaces\{id}");
        public Func<string, int> Netsh = RunNetsh;
        public Func<bool> Flush = DnsFlushResolverCache;
        public Func<string, string, int, int> Ask = AskServer;
        public bool NeedsAdmin = true;
        public int Patience = 4000;

        // ---- What is set

        private string Value(string id, bool v6, string name)
        {
            using (var key = Open(id, v6)) return List(key?.GetValue(name) as string);
        }

        private static string List(string servers) => string.Join(",", (servers ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries));

        public string State(string id) => Value(id, false, "NameServer") + "|" + Value(id, true, "NameServer");

        /// <summary>The server that the router gives.</summary>
        public string Given(string id) => Value(id, false, "DhcpNameServer").Split(',')[0];

        /// <summary>Windows 11 can keep other servers for one Wi-Fi network. They win over the ordinary setting, and netsh does not reach them.</summary>
        public bool KeptByWindows(string id) => (Value(id, false, "ProfileNameServer") + Value(id, true, "ProfileNameServer")).Length > 0;

        public static DnsProvider Provider(string state)
        {
            var now = state.Split('|')[0].Split(',').OrderBy(s => s);
            return Providers.FirstOrDefault(p => p.V4.OrderBy(s => s).SequenceEqual(now));
        }

        // ---- Changing it

        /// <summary>The new setting. Servers of IPv6 are set only where IPv6 works, and none of an earlier choice stay behind.</summary>
        public string Plan(Adapter a, IEnumerable<string> v4, IEnumerable<string> v6)
        {
            string six = a.HasV6 ? string.Join(",", v6) : "";
            return string.Join(",", v4) + "|" + (six.Length == 0 && Value(a.Id, true, "NameServer").Length == 0 ? "=" : six);
        }

        /// <summary>What was there before, for only the halves that the plan touches.</summary>
        public string Before(string id, string plan)
        {
            string[] now = State(id).Split('|'), next = plan.Split('|');
            return (next[0] == "=" ? "=" : now[0]) + "|" + (next[1] == "=" ? "=" : now[1]);
        }

        /// <summary>A proper address for a server, or null. "1" and "1.1" are addresses for .NET, but surely a mistake here.</summary>
        public static string Address(string text)
        {
            text = (text ?? "").Trim();
            if (!IPAddress.TryParse(text, out var ip)) return null;
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                byte first = ip.GetAddressBytes()[0];
                return text.Split('.').Length == 4 && first != 0 && first < 224 ? ip.ToString() : null;
            }
            return ip.IsIPv6Multicast || ip.Equals(IPAddress.IPv6Any) ? null : ip.ToString();
        }

        /// <summary>Needs an administrator. If Windows does not take all of it, what was there comes back.</summary>
        public void Set(string id, string plan)
        {
            var a = Adapters().Find(x => x.Id == id) ?? throw new InvalidOperationException("This connection is not here now.");
            string[] parts = plan.Split('|');
            if (parts.Length != 2) throw new ArgumentException("Bad DNS setting.");
            for (int i = 0; i < 2; i++)
            {
                if (parts[i] == "=" || parts[i].Length == 0) continue;
                var list = parts[i].Split(',').Select(Address).ToArray();
                if (list.Length > 8 || list.Any(s => s == null || s.Contains(":") != (i == 1))) throw new ArgumentException("Bad DNS address.");
                parts[i] = string.Join(",", list);
            }
            if (KeptByWindows(id)) throw new InvalidOperationException("Windows keeps other DNS servers for this network.");
            string[] before = Before(id, plan).Split('|');
            try
            {
                Write(a, parts);
                Confirm(id, parts);
            }
            catch
            {
                try { Write(a, before); } catch (Exception ex) { Log.Error("DNS back", ex); }
                throw;
            }
            Flush();
        }

        private void Write(Adapter a, string[] parts)
        {
            for (int i = 0; i < 2; i++)
            {
                if (parts[i] == "=") continue;
                string family = i == 0 ? "ipv4" : "ipv6";
                int index = i == 0 ? a.Index4 : a.Index6;
                if (parts[i].Length == 0) { Do($"interface {family} set dnsservers name={index} source=dhcp"); continue; }
                var list = parts[i].Split(',');
                Do($"interface {family} set dnsservers name={index} source=static address={list[0]} register=primary validate=no");
                for (int n = 1; n < list.Length; n++) Do($"interface {family} add dnsservers name={index} address={list[n]} index={n + 1} validate=no");
            }
        }

        private void Do(string arguments) { int code = Netsh(arguments); if (code != 0) throw new InvalidOperationException("Windows refused the DNS setting (" + code + ")."); }

        private void Confirm(string id, string[] parts)
        {
            var wanted = parts.Where(p => p != "=").SelectMany(p => p.Split(',')).Where(s => s.Length > 0).ToArray();
            for (var clock = Stopwatch.StartNew(); ; Thread.Sleep(100))
            {
                var kept = State(id).Split('|');
                var used = Adapters().Find(x => x.Id == id)?.Servers ?? new string[0];
                if (Enumerable.Range(0, 2).All(i => parts[i] == "=" || parts[i] == kept[i]) && wanted.All(used.Contains)) return;
                if (clock.ElapsedMilliseconds > Patience) throw new InvalidOperationException("Windows did not take the new DNS servers.");
            }
        }

        /// <summary>Needs an administrator, and a restart after it.</summary>
        public void Reset() { int code = Netsh("winsock reset"); if (code != 0) throw new InvalidOperationException("Windows refused the reset (" + code + ")."); }

        // ---- Measuring

        /// <summary>The middle time of several questions, or -1 if the server does not answer reliably.</summary>
        public int Speed(string server)
        {
            var times = new List<int>();
            foreach (string name in new[] { "example.com", "www.wikipedia.org", "www.microsoft.com", "example.com", "www.wikipedia.org" })
            {
                int t = Ask(server, name, 1200);
                if (t >= 0) times.Add(t);
                else if (times.Count == 0) return -1;
            }
            times.Sort();
            return times.Count < 3 ? -1 : times[times.Count / 2];
        }

        public bool Answers(IEnumerable<string> servers) => servers.Any(s => Ask(s, "example.com", 1500) >= 0 || Ask(s, "www.microsoft.com", 1500) >= 0);

        /// <summary>Asks one server for one name, past the memory of Windows. Milliseconds, or -1.</summary>
        private static int AskServer(string server, string name, int wait) => AskServer(new IPEndPoint(IPAddress.Parse(server), 53), name, wait);

        public static int AskServer(IPEndPoint server, string name, int wait)
        {
            var question = new List<byte>();
            byte[] id = Guid.NewGuid().ToByteArray();
            question.AddRange(new byte[] { id[0], id[1], 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 });
            foreach (string part in name.Split('.')) { question.Add((byte)part.Length); question.AddRange(System.Text.Encoding.ASCII.GetBytes(part)); }
            question.AddRange(new byte[] { 0, 0, 1, 0, 1 });
            try
            {
                using (var s = new Socket(server.AddressFamily, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(server); // only this server can answer
                    var clock = Stopwatch.StartNew();
                    s.Send(question.ToArray());
                    var answer = new byte[2048];
                    while (true)
                    {
                        int left = wait - (int)clock.ElapsedMilliseconds;
                        if (left <= 0) return -1;
                        s.ReceiveTimeout = left;
                        int n = s.Receive(answer);
                        // The same question, an answer, no error, and at least one record in it
                        if (n > 12 && answer[0] == id[0] && answer[1] == id[1] && (answer[2] & 0x80) != 0)
                            return (answer[3] & 15) == 0 && (answer[6] | answer[7]) != 0 ? Math.Max(1, (int)clock.ElapsedMilliseconds) : -1;
                    }
                }
            }
            catch (SocketException) { return -1; }
        }

        // ---- Where the connection stops

        public NetReport Check(Adapter a)
        {
            var r = new NetReport { Verdict = NetVerdict.NoAdapter };
            if (a == null) return r;
            bool login = false;
            Task.WaitAll(
                Task.Run(() => r.Router = Knock(a.Gateway)),
                Task.Run(() => r.Internet = Math.Max(Reach("1.1.1.1"), Reach("8.8.8.8"))),
                Task.Run(() => r.Names = a.Servers.Take(3).Select(s => Ask(s, "www.microsoft.com", 1500)).FirstOrDefault(t => t >= 0) is int t && t > 0 ? t : Resolves() ? 0 : -1),
                Task.Run(() => r.Web = Page(out login)));
            Judge(r, login);
            return r;
        }

        /// <summary>What works further on proves what is before it: many routers do not answer when they are asked.</summary>
        public static void Judge(NetReport r, bool login)
        {
            if (r.Web >= 0) { r.Names = Math.Max(r.Names, 0); r.Internet = Math.Max(r.Internet, 0); }
            if (r.Internet >= 0 || login) r.Router = Math.Max(r.Router, 0);
            r.Verdict = r.Web >= 0 ? NetVerdict.Fine : login ? NetVerdict.LoginPage : r.Internet >= 0 ? (r.Names >= 0 ? NetVerdict.NoWeb : NetVerdict.NoNames) : r.Router >= 0 ? NetVerdict.NoInternet : NetVerdict.NoRouter;
        }

        private static int Knock(string address)
        {
            try
            {
                using (var ping = new Ping())
                    for (int i = 0; i < 2; i++) { var a = ping.Send(address, 1000); if (a.Status == IPStatus.Success) return Math.Max(1, (int)a.RoundtripTime); }
            }
            catch (PingException) { }
            return -1;
        }

        private static int Reach(string address)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    var clock = Stopwatch.StartNew();
                    var way = c.BeginConnect(address, 443, null, null);
                    if (!way.AsyncWaitHandle.WaitOne(2500)) return -1;
                    c.EndConnect(way);
                    return Math.Max(1, (int)clock.ElapsedMilliseconds);
                }
            }
            catch (SocketException) { return -1; }
        }

        private static bool Resolves()
        {
            var ask = Task.Run(() => { try { return Dns.GetHostAddresses("www.microsoft.com").Length > 0; } catch (SocketException) { return false; } });
            return ask.Wait(4000) && ask.Result;
        }

        /// <summary>The page Windows itself uses for this. Another answer means that a hotel or a café wants a sign-in first.</summary>
        private static int Page(out bool login)
        {
            login = false;
            try
            {
                var clock = Stopwatch.StartNew();
                var ask = (HttpWebRequest)WebRequest.Create("http://www.msftconnecttest.com/connecttest.txt");
                ask.Timeout = ask.ReadWriteTimeout = 6000;
                ask.AllowAutoRedirect = false;
                using (var answer = (HttpWebResponse)ask.GetResponse())
                using (var text = new StreamReader(answer.GetResponseStream()))
                {
                    var start = new char[64];
                    if (new string(start, 0, text.ReadBlock(start, 0, 64)).Trim() == "Microsoft Connect Test") return Math.Max(1, (int)clock.ElapsedMilliseconds);
                    login = answer.StatusCode == HttpStatusCode.OK || (int)answer.StatusCode / 100 == 3;
                }
            }
            catch (WebException ex) { login = (ex.Response as HttpWebResponse)?.StatusCode == (HttpStatusCode)511; ex.Response?.Dispose(); }
            catch (IOException) { }
            return -1;
        }

        // ---- Windows

        private static List<Adapter> ReadAdapters()
        {
            var all = new List<Adapter>();
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                // The DNS servers of a VPN belong to the VPN
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel || n.NetworkInterfaceType == NetworkInterfaceType.Ppp) continue;
                try
                {
                    var ip = n.GetIPProperties();
                    var gate = ip.GatewayAddresses.Select(g => g.Address).FirstOrDefault(g => g.AddressFamily == AddressFamily.InterNetwork && !g.Equals(IPAddress.Any));
                    if (gate == null || !n.Supports(NetworkInterfaceComponent.IPv4)) continue;
                    bool six = n.Supports(NetworkInterfaceComponent.IPv6);
                    all.Add(new Adapter
                    {
                        Id = n.Id, Name = n.Name, Device = n.Description, Gateway = gate.ToString(), Wireless = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                        Index4 = ip.GetIPv4Properties().Index, Index6 = six ? ip.GetIPv6Properties().Index : 0,
                        HasV6 = six && ip.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetworkV6) && ip.UnicastAddresses.Any(u => u.Address.AddressFamily == AddressFamily.InterNetworkV6 && (u.Address.GetAddressBytes()[0] & 0xE0) == 0x20),
                        Servers = ip.DnsAddresses.Select(d => d.ToString()).ToArray(),
                    });
                }
                catch (NetworkInformationException) { } // it went away while it was read
            }
            // The one that Windows uses for the internet comes first
            if (all.Count > 1 && GetBestInterface(0x01010101, out int best) == 0) all = all.OrderByDescending(a => a.Index4 == best).ToList();
            return all;
        }

        private static int RunNetsh(string arguments)
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), arguments) { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (!p.WaitForExit(20000)) { p.Kill(); return -1; }
                return p.ExitCode;
            }
        }

        [DllImport("dnsapi.dll")] private static extern bool DnsFlushResolverCache();
        [DllImport("iphlpapi.dll")] private static extern int GetBestInterface(uint address, out int index);
    }
}
