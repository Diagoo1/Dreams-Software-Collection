using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Dreams.Core;
using Microsoft.Win32;

/// <summary>A connection that lives in a test key of the current user. Also part of the measuring build of the app, never of the real one.</summary>
internal static class FakeNetwork
{
    public static readonly List<string> Said = new List<string>();
    public static string FailOn;
    public static bool Deaf;

    public static void Use(Network net, string root)
    {
        Func<bool, RegistryKey> key = v6 => Registry.CurrentUser.CreateSubKey(root + @"\net" + (v6 ? "6" : "4"));
        using (var k = key(false)) k.SetValue("DhcpNameServer", "192.168.1.1");
        net.Open = (id, v6) => key(v6);
        net.NeedsAdmin = false;
        net.Patience = 300;
        net.Flush = () => { Said.Add("flush"); return true; };
        net.Adapters = () =>
        {
            string state = net.State("test");
            var used = Deaf ? new string[0] : state.Split('|', ',').Where(s => s.Length > 0).ToArray();
            return new List<Adapter> { new Adapter { Id = "test", Name = "Wi-Fi", Device = "Sample Wireless Adapter", Gateway = "192.168.1.1", Wireless = true, HasV6 = true, Index4 = 16, Index6 = 16, Servers = used.Length > 0 ? used : new[] { "192.168.1.1" } } };
        };
        net.Ask = (server, name, wait) => server.StartsWith("203.") ? -1 : server.StartsWith("9.") ? 48 : server.StartsWith("1.") ? 12 : 27;
        net.Netsh = line =>
        {
            Said.Add(line);
            if (FailOn != null && line.Contains(FailOn)) return 1;
            var m = Regex.Match(line, @"^interface ipv([46]) (set|add) dnsservers name=16 (?:source=(dhcp|static) ?)?(?:address=(\S+))?");
            if (!m.Success) return line == "winsock reset" ? 0 : 1;
            using (var k = key(m.Groups[1].Value == "6"))
                k.SetValue("NameServer", m.Groups[3].Value == "dhcp" ? "" : m.Groups[2].Value == "set" ? m.Groups[4].Value : k.GetValue("NameServer") + "," + m.Groups[4].Value);
            return 0;
        };
    }
}
