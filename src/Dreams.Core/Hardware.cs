using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Dreams.Core
{
    public sealed class GraphicsCard { public string Name; public long Bytes; }

    /// <summary>The longer list of facts for the first page. Only the registry and Windows itself are asked; it needs no rights and takes some milliseconds.</summary>
    public sealed class Hardware
    {
        public int Cores, Threads, Megahertz;
        public List<GraphicsCard> Cards = new List<GraphicsCard>();
        public int Width, Height, Hertz, Bits, Screens;
        public string Maker = "", Model = "", Board = "", BoardSerial = "", BiosSerial = "", BiosVersion = "", BiosDate = "";
        public string Windows = "", Version = "", Host = Environment.MachineName, User = Environment.UserName, Mac = "", Address = "", Installed = "";
        /// <summary>Null on computers that do not have it.</summary>
        public bool? SecureBoot;

        public static Hardware Read()
        {
            var h = new Hardware { Threads = Environment.ProcessorCount };
            foreach (Action part in new Action[] { h.Chip, h.Graphics, h.Screen, h.Machine, h.System, h.Net })
                try { part(); } catch (Exception ex) { Log.Error("Hardware " + part.Method.Name, ex); } // one missing fact must not hide the others
            return h;
        }

        private static RegistryKey Open(string path)
        {
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32)) return root.OpenSubKey(path);
        }
        private static string Text(RegistryKey key, string name) => key?.GetValue(name)?.ToString().Trim() ?? "";

        private void Chip()
        {
            using (var key = Open(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) Megahertz = key?.GetValue("~MHz") as int? ?? 0;
            uint size = 0;
            GetLogicalProcessorInformation(IntPtr.Zero, ref size);
            var memory = Marshal.AllocHGlobal((int)size);
            try
            {
                if (!GetLogicalProcessorInformation(memory, ref size)) return;
                int one = IntPtr.Size == 8 ? 32 : 24;
                for (int i = 0; i + one <= size; i += one) if (Marshal.ReadInt32(memory, i + IntPtr.Size) == 0) Cores++; // 0: this entry is a core
            }
            finally { Marshal.FreeHGlobal(memory); }
        }

        private void Graphics()
        {
            foreach (string shown in SystemInfo.Graphics.Split(new[] { " + " }, StringSplitOptions.RemoveEmptyEntries)) Cards.Add(new GraphicsCard { Name = shown });
            using (var all = Open(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                foreach (string id in all?.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)) ?? new string[0])
                    using (var key = all.OpenSubKey(id))
                    {
                        string name = SystemInfo.Clean(Text(key, "DriverDesc")).Replace(" Laptop GPU", "");
                        var card = Cards.Find(c => c.Name == name);
                        object size = key.GetValue("HardwareInformation.qwMemorySize") ?? key.GetValue("HardwareInformation.MemorySize");
                        if (card == null || card.Bytes > 0) continue;
                        if (size is byte[] raw) card.Bytes = raw.Length >= 8 ? BitConverter.ToInt64(raw, 0) : raw.Length >= 4 ? BitConverter.ToUInt32(raw, 0) : 0;
                        else if (size != null) card.Bytes = Convert.ToInt64(size, CultureInfo.InvariantCulture) & (size is int ? uint.MaxValue : long.MaxValue);
                    }
        }

        private void Screen()
        {
            var mode = new byte[220];
            BitConverter.GetBytes((short)220).CopyTo(mode, 68); // its size stands after the two names
            if (EnumDisplaySettingsW(null, -1, mode)) (Bits, Width, Height, Hertz) = (BitConverter.ToInt32(mode, 168), BitConverter.ToInt32(mode, 172), BitConverter.ToInt32(mode, 176), BitConverter.ToInt32(mode, 184));
            Screens = GetSystemMetrics(80);
        }

        private void Machine()
        {
            using (var key = Open(@"HARDWARE\DESCRIPTION\System\BIOS"))
            {
                (Maker, Model, Board, BiosVersion) = (Text(key, "SystemManufacturer"), Text(key, "SystemProductName"), Text(key, "BaseBoardProduct"), Text(key, "BIOSVersion"));
                BiosDate = DateTime.TryParse(Text(key, "BIOSReleaseDate"), CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var d) ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "";
            }
            // The table of the BIOS itself: a header of 8 bytes, then blocks of numbers, each followed by its texts
            uint size = GetSystemFirmwareTable(0x52534D42, 0, null, 0);
            if (size == 0) return;
            var t = new byte[size];
            GetSystemFirmwareTable(0x52534D42, 0, t, size);
            for (int at = 8; at + 4 <= t.Length && t[at + 1] >= 4;)
            {
                int texts = at + t[at + 1], end = texts;
                while (end + 1 < t.Length && (t[end] != 0 || t[end + 1] != 0)) end++;
                string String(int offset)
                {
                    int n = offset < t[at + 1] && at + offset < t.Length ? t[at + offset] : 0;
                    var parts = Encoding.ASCII.GetString(t, texts, Math.Max(0, end - texts)).Split('\0');
                    return n > 0 && n <= parts.Length ? parts[n - 1].Trim() : "";
                }
                if (t[at] == 1) BiosSerial = String(7);
                if (t[at] == 2 && BoardSerial.Length == 0) BoardSerial = String(7);
                if (t[at] == 127) break;
                at = end + 2;
            }
        }

        private void System()
        {
            Windows = SystemInfo.Windows;
            using (var key = Open(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                Version = Text(key, "CurrentBuildNumber");
                if (key?.GetValue("UBR") is int more) Version += "." + more;
                if (key?.GetValue("InstallDate") is int since && since > 0) Installed = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(since).ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }
            using (var key = Open(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State")) if (key?.GetValue("UEFISecureBootEnabled") is int safe) SecureBoot = safe == 1;
        }

        private void Net()
        {
            var up = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(IPAddress.Any))).OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211).FirstOrDefault();
            if (up == null) return;
            Mac = string.Join(":", up.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2")));
            Address = up.GetIPProperties().UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "";
        }

        /// <summary>Whether Windows is activated; null if it does not say.</summary>
        public static bool? IsGenuine()
        {
            var windows = new Guid("55c92734-d682-4d71-983e-d6ec3f16059f");
            try { return SLIsGenuineLocal(ref windows, out int state, IntPtr.Zero) == 0 ? state == 0 : (bool?)null; }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException) { return null; }
        }

        /// <summary>The address that the internet sees, and its country. Asked only when the user presses the eye.</summary>
        public static (string Address, string Country) Outside()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create("https://www.cloudflare.com/cdn-cgi/trace");
            (request.Timeout, request.ReadWriteTimeout) = (6000, 6000);
            using (var answer = request.GetResponse())
            using (var reader = new global::System.IO.StreamReader(answer.GetResponseStream()))
            {
                var lines = reader.ReadToEnd().Split('\n').Select(l => l.Split(new[] { '=' }, 2)).Where(p => p.Length == 2).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1].Trim());
                return (lines.TryGetValue("ip", out var ip) ? ip : "", lines.TryGetValue("loc", out var loc) ? loc : "");
            }
        }

        public static int RunningServices() { var all = global::System.ServiceProcess.ServiceController.GetServices(); int n = 0; foreach (var s in all) using (s) if (s.Status == global::System.ServiceProcess.ServiceControllerStatus.Running) n++; return n; }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetLogicalProcessorInformation(IntPtr buffer, ref uint size);
        [DllImport("kernel32.dll")] private static extern uint GetSystemFirmwareTable(uint provider, uint table, byte[] buffer, uint size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettingsW(string device, int mode, byte[] result);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int what);
        [DllImport("slwga.dll")] private static extern int SLIsGenuineLocal(ref Guid program, out int state, IntPtr options);
    }

    /// <summary>
    /// How warm the computer and its graphics are, as Windows itself reads them; no driver of our own, and no rights. Many computers do not say.
    /// </summary>
    public sealed class Warmth : IDisposable
    {
        private IntPtr _query, _counter;

        /// <summary>The warmest zone of the board in degrees, or 0.</summary>
        public int Board()
        {
            try
            {
                if (_query == IntPtr.Zero)
                {
                    if (PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0) return 0;
                    if (PdhAddEnglishCounterW(_query, @"\Thermal Zone Information(*)\Temperature", IntPtr.Zero, out _counter) != 0) _counter = IntPtr.Zero;
                }
                if (_counter == IntPtr.Zero || PdhCollectQueryData(_query) != 0) return 0;
                uint size = 0;
                PdhGetFormattedCounterArrayW(_counter, 0x200, ref size, out uint count, IntPtr.Zero);
                if (size == 0) return 0;
                var memory = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (PdhGetFormattedCounterArrayW(_counter, 0x200, ref size, out count, memory) != 0) return 0;
                    double most = 0;
                    for (int i = 0; i < count; i++) most = Math.Max(most, BitConverter.Int64BitsToDouble(Marshal.ReadInt64(memory, i * 24 + 16))); // name, state, value: 24 bytes in both kinds of program
                    int degrees = (int)Math.Round(most - 273.15);
                    return degrees > 15 && degrees < 120 ? degrees : 0;
                }
                finally { Marshal.FreeHGlobal(memory); }
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException) { return 0; }
        }

        public void Dispose() { if (_query != IntPtr.Zero) PdhCloseQuery(_query); _query = _counter = IntPtr.Zero; }

        [StructLayout(LayoutKind.Sequential)] private struct Adapters { public int Count; public IntPtr List; }
        [StructLayout(LayoutKind.Sequential)] private struct Question { public uint Adapter; public int Kind; public IntPtr Data; public int Size; }

        /// <summary>The graphics cards and their degrees, the same reading that the Task Manager shows. Windows 10 (1809) and later.</summary>
        public static Dictionary<string, int> Graphics()
        {
            var all = new Dictionary<string, int>();
            if (Environment.OSVersion.Version.Build < 17763) return all;
            var list = new Adapters { Count = 16, List = Marshal.AllocHGlobal(16 * 20) };
            var data = Marshal.AllocHGlobal(2080);
            try
            {
                if (D3DKMTEnumAdapters2(ref list) != 0) return all;
                for (int i = 0; i < list.Count; i++)
                {
                    uint adapter = (uint)Marshal.ReadInt32(list.List, i * 20);
                    try
                    {
                        var ask = new Question { Adapter = adapter, Kind = 8, Data = data, Size = 2080 }; // its names in the registry
                        if (D3DKMTQueryAdapterInfo(ref ask) != 0) continue;
                        string name = SystemInfo.Clean(Marshal.PtrToStringUni(data) ?? "").Replace(" Laptop GPU", "");
                        for (int k = 0; k < 64; k += 8) Marshal.WriteInt64(data, k, 0);
                        ask = new Question { Adapter = adapter, Kind = 62, Data = data, Size = 64 }; // its readings
                        if (D3DKMTQueryAdapterInfo(ref ask) != 0) continue;
                        int degrees = Marshal.ReadInt32(data, 56) / 10;
                        if (degrees > 15 && degrees < 120) all[name] = degrees;
                    }
                    finally { D3DKMTCloseAdapter(ref adapter); }
                }
            }
            catch (EntryPointNotFoundException) { }
            finally { Marshal.FreeHGlobal(data); Marshal.FreeHGlobal(list.List); }
            return all;
        }

        [DllImport("gdi32.dll")] private static extern int D3DKMTEnumAdapters2(ref Adapters list);
        [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(ref Question question);
        [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(ref uint adapter);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQueryW(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
        [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(IntPtr query);
    }
}
