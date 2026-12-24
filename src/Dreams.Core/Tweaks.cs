using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Dreams.Core
{
    public enum TweakSection { Files, Taskbar, Looks, Speed, Privacy, System }
    /// <summary>What it takes until a change is seen.</summary>
    public enum TweakNeeds { Nothing, Explorer, SignOut, Restart }

    /// <summary>One value in the registry. Off is what a fresh Windows has; null means that the value is not there.</summary>
    public sealed class TweakValue
    {
        public string Path, Name;
        public object On, Off;
        /// <summary>This key exists only for the tweak and goes with it.</summary>
        public string OwnKey;
    }

    public sealed class Tweak
    {
        public string Id;
        public TweakSection Section;
        public bool Machine;
        public int From, To = int.MaxValue; // builds of Windows; 7601 is Windows 7 SP1
        public TweakNeeds Needs;
        public TweakValue[] Values;
    }

    /// <summary>
    /// The tweaks. Each one is a few registry values that Windows itself reads, so each can be read, set, checked and taken back exactly.
    /// Nothing here touches protection: no Defender, firewall, UAC or updates.
    /// </summary>
    public sealed class Tweaks
    {
        private const string Cv = @"Software\Microsoft\Windows\CurrentVersion\", Advanced = Cv + @"Explorer\Advanced", Policy = @"Software\Policies\Microsoft\Windows\";
        private const int W7 = 7601, W8 = 9200, W10 = 10240, W11 = 22000;

        public static readonly Tweak[] All =
        {
            User("FileExtensions", TweakSection.Files, W7, TweakNeeds.Nothing, V(Advanced, "HideFileExt", 0, 1)),
            User("HiddenFiles", TweakSection.Files, W7, TweakNeeds.Nothing, V(Advanced, "Hidden", 1, 2)),
            User("OpenThisPC", TweakSection.Files, W10, TweakNeeds.Nothing, V(Advanced, "LaunchTo", 1, null)),
            User("ClassicMenu", TweakSection.Files, W11, TweakNeeds.Explorer, new TweakValue { Path = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", Name = "", On = "", Off = null, OwnKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}" }),
            User("CompactRows", TweakSection.Files, W11, TweakNeeds.Nothing, V(Advanced, "UseCompactMode", 1, null)),

            User("TaskbarLeft", TweakSection.Taskbar, W11, TweakNeeds.Nothing, V(Advanced, "TaskbarAl", 0, null)),
            User("HideSearch", TweakSection.Taskbar, W10, TweakNeeds.Nothing, V(Cv + "Search", "SearchboxTaskbarMode", 0, null)),
            User("HideTaskView", TweakSection.Taskbar, W10, TweakNeeds.Nothing, V(Advanced, "ShowTaskViewButton", 0, null)),
            User("ClockSeconds", TweakSection.Taskbar, 14393, TweakNeeds.Explorer, V(Advanced, "ShowSecondsInSystemClock", 1, null)),
            User("EndTask", TweakSection.Taskbar, 22631, TweakNeeds.Nothing, V(Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1, null)),

            User("DarkMode", TweakSection.Looks, 17763, TweakNeeds.Nothing, V(Cv + @"Themes\Personalize", "AppsUseLightTheme", 0, 1), V(Cv + @"Themes\Personalize", "SystemUsesLightTheme", 0, 1)),
            User("NoShake", TweakSection.Looks, W7, TweakNeeds.Explorer, V(Advanced, "DisallowShaking", 1, null)),

            User("NoTransparency", TweakSection.Speed, W10, TweakNeeds.Nothing, V(Cv + @"Themes\Personalize", "EnableTransparency", 0, 1)),
            User("FastMenus", TweakSection.Speed, W7, TweakNeeds.SignOut, V(@"Control Panel\Desktop", "MenuShowDelay", "100", "400")),
            User("NoGameRecording", TweakSection.Speed, W10, TweakNeeds.Nothing, V(@"System\GameConfigStore", "GameDVR_Enabled", 0, 1), V(Cv + "GameDVR", "AppCaptureEnabled", 0, null)),
            User("RawMouse", TweakSection.Speed, W7, TweakNeeds.SignOut, V(@"Control Panel\Mouse", "MouseSpeed", "0", "1"), V(@"Control Panel\Mouse", "MouseThreshold1", "0", "6"), V(@"Control Panel\Mouse", "MouseThreshold2", "0", "10")),
            User("NoStickyKeys", TweakSection.Speed, W7, TweakNeeds.SignOut, V(@"Control Panel\Accessibility\StickyKeys", "Flags", "506", "510")),

            User("NoAdId", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(Cv + "AdvertisingInfo", "Enabled", 0, null)),
            User("NoSuggestions", TweakSection.Privacy, 14393, TweakNeeds.Nothing, new[] { "SystemPaneSuggestionsEnabled", "SoftLandingEnabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled" }.Select(n => V(Cv + "ContentDeliveryManager", n, 0, null)).ToArray()),
            Everyone("LessDiagnostics", TweakSection.Privacy, W10, TweakNeeds.Restart, V(Policy + "DataCollection", "AllowTelemetry", 1, null)),
            Everyone("NoActivityHistory", TweakSection.Privacy, 17134, TweakNeeds.Restart, V(Policy + "System", "PublishUserActivities", 0, null), V(Policy + "System", "UploadUserActivities", 0, null)),
            Everyone("NoWidgets", TweakSection.Privacy, W11, TweakNeeds.Explorer, V(@"Software\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, null)),

            Everyone("NoFastStartup", TweakSection.System, W8, TweakNeeds.Nothing, V(@"System\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0, 1)),
            Everyone("LongPaths", TweakSection.System, 14393, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1, 0)),
            Everyone("StatusMessages", TweakSection.System, W7, TweakNeeds.Nothing, V(Cv + @"Policies\System", "VerboseStatus", 1, null)),
            Everyone("CrashDetails", TweakSection.System, W8, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\CrashControl", "DisplayParameters", 1, null)),
        };

        private static TweakValue V(string path, string name, object on, object off) => new TweakValue { Path = path, Name = name, On = on, Off = off };
        private static Tweak User(string id, TweakSection s, int from, TweakNeeds needs, params TweakValue[] values) => new Tweak { Id = id, Section = s, From = from, Needs = needs, Values = values };
        private static Tweak Everyone(string id, TweakSection s, int from, TweakNeeds needs, params TweakValue[] values) { var t = User(id, s, from, needs, values); t.Machine = true; return t; }

        public static Tweaks Real { get; } = new Tweaks();

        // The tests put their own place here
        public Func<bool, RegistryKey> Root = machine => RegistryKey.OpenBaseKey(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32);
        public int Build = Environment.OSVersion.Version.Build;

        /// <summary>Only what this Windows understands.</summary>
        public IEnumerable<Tweak> Fitting => All.Where(t => Build >= t.From && Build <= t.To);
        private Tweak Get(string id) => Fitting.FirstOrDefault(t => t.Id == id) ?? throw new InvalidOperationException("This tweak is not for this Windows.");

        public bool IsOn(Tweak t)
        {
            using (var root = Root(t.Machine)) return t.Values.All(v => Same(Read(root, v), v.On));
        }

        /// <summary>The values as they are, in one line of text. It is kept before every change and is all that is needed to go back.</summary>
        public string Save(string id)
        {
            var t = Get(id);
            using (var root = Root(t.Machine)) return string.Join("|", t.Values.Select(v => Pack(root, v)));
        }

        public void Set(string id, bool on)
        {
            var t = Get(id);
            Write(t, t.Values.Select(v => on ? v.On : v.Off).ToArray());
            if (IsOn(t) != on) throw new InvalidOperationException("Windows did not keep the change.");
        }

        /// <summary>Back to what Save kept. Only the values of this tweak can be reached, whatever the text says.</summary>
        public void Restore(string id, string saved)
        {
            var t = Get(id);
            var parts = saved.Split('|');
            if (parts.Length != t.Values.Length) throw new InvalidOperationException("The saved values do not fit this tweak.");
            Write(t, parts.Select(Unpack).ToArray());
            if (Save(id) != saved) throw new InvalidOperationException("Windows did not keep the change.");
        }

        private void Write(Tweak t, object[] values)
        {
            string before = Save(t.Id); // also refuses values of a kind that could not be brought back
            try { WriteAll(t, values); }
            catch
            {
                // Half a tweak is worse than none
                try { WriteAll(t, before.Split('|').Select(Unpack).ToArray()); } catch (Exception ex) { Log.Error("Tweak back " + t.Id, ex); }
                throw;
            }
        }

        private void WriteAll(Tweak t, object[] values)
        {
            using (var root = Root(t.Machine))
                for (int i = 0; i < values.Length; i++)
                {
                    var v = t.Values[i];
                    if (values[i] != null)
                        using (var key = root.CreateSubKey(v.Path)) key.SetValue(v.Name, values[i] is Expand e ? e.Text : values[i], values[i] is int ? RegistryValueKind.DWord : values[i] is Expand ? RegistryValueKind.ExpandString : RegistryValueKind.String);
                    else
                    {
                        using (var key = root.OpenSubKey(v.Path, true)) key?.DeleteValue(v.Name, false);
                        if (v.OwnKey != null) root.DeleteSubKeyTree(v.OwnKey, false);
                    }
                }
        }

        private sealed class Expand { public string Text; }

        private static object Read(RegistryKey root, TweakValue v)
        {
            using (var key = root.OpenSubKey(v.Path)) return key?.GetValue(v.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        private static bool Same(object a, object b) => a is int x && b is int y ? x == y : a is string s && b is string t && s == t;

        private static string Pack(RegistryKey root, TweakValue v)
        {
            using (var key = root.OpenSubKey(v.Path))
            {
                object now = key?.GetValue(v.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (now == null) return "-";
                switch (key.GetValueKind(v.Name))
                {
                    case RegistryValueKind.DWord: return "d" + (int)now;
                    case RegistryValueKind.String: return "s" + Uri.EscapeDataString((string)now);
                    case RegistryValueKind.ExpandString: return "e" + Uri.EscapeDataString((string)now);
                    default: throw new InvalidOperationException("This value has a kind that Windows does not use here, so it is left alone.");
                }
            }
        }

        private static object Unpack(string text)
        {
            if (text == "-") return null;
            string rest = text.Length > 0 ? text.Substring(1) : "";
            if (text.StartsWith("d") && int.TryParse(rest, out int number)) return number;
            if (text.StartsWith("s")) return Uri.UnescapeDataString(rest);
            if (text.StartsWith("e")) return new Expand { Text = Uri.UnescapeDataString(rest) };
            throw new InvalidOperationException("The saved values cannot be read.");
        }
    }
}
