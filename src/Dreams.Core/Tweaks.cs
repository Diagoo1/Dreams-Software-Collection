using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Dreams.Core
{
    public enum TweakSection { Files, Taskbar, Looks, Speed, Privacy, Services, Network, System }
    /// <summary>What we would say to a friend: do it, as you like, know what stops first, or think twice.</summary>
    public enum Advice { Recommended, Optional, Careful, Risky }
    /// <summary>What it takes until a change is seen.</summary>
    public enum TweakNeeds { Nothing, Explorer, SignOut, Restart }

    /// <summary>One value in the registry. Off is what a fresh Windows has; null means that the value is not there.</summary>
    public sealed class TweakValue
    {
        public string Path, Name;
        public object On, Off;
        /// <summary>This key exists only for the tweak and goes with it.</summary>
        public string OwnKey;
        /// <summary>Not a plain registry value: a service, the power plan and the like. Live reads and writes it through Windows; null means that this computer does not have it.</summary>
        public string Live;
    }

    public sealed class Tweak
    {
        internal Tweak As(Advice advice) { Advice = advice; return this; }
        internal Tweak Until(int to) { To = to; return this; }
        internal Tweak NotOnHome() { NotHome = true; return this; }
        internal Tweak Not(int from, int to) { (GapFrom, GapTo) = (from, to); return this; }
        public string Id;
        public TweakSection Section;
        public bool Machine;
        public int From, To = int.MaxValue; // builds of Windows; 7601 is Windows 7 SP1
        public TweakNeeds Needs;
        public Advice Advice = Advice.Optional;
        /// <summary>These builds in the middle do not know it.</summary>
        public int GapFrom, GapTo;
        /// <summary>The Home edition of Windows does not obey it.</summary>
        public bool NotHome;
        public TweakValue[] Values;
    }

    /// <summary>
    /// The tweaks. Each one is a few values that Windows itself reads, so each can be read, set, checked and taken back exactly.
    /// Every name was looked for in the files of Windows 11 or in its policy definitions before it came in; what nothing reads stayed out.
    /// Nothing here touches Defender, the firewall, UAC, SmartScreen or updates.
    /// </summary>
    public sealed class Tweaks
    {
        private const string Cv = @"Software\Microsoft\Windows\CurrentVersion\", Advanced = Cv + @"Explorer\Advanced", Policy = @"Software\Policies\Microsoft\Windows\", Edge = @"Software\Policies\Microsoft\Edge";
        private const int W7 = 7601, W8 = 9200, W10 = 10240, W11 = 22000, Last10 = 21999;

        public static readonly Tweak[] All =
        {
            User("FileExtensions", TweakSection.Files, W7, TweakNeeds.Nothing, V(Advanced, "HideFileExt", 0, 1)).As(Advice.Recommended),
            User("HiddenFiles", TweakSection.Files, W7, TweakNeeds.Nothing, V(Advanced, "Hidden", 1, 2)),
            User("OpenThisPC", TweakSection.Files, W10, TweakNeeds.Nothing, V(Advanced, "LaunchTo", 1, null)),
            User("ClassicMenu", TweakSection.Files, W11, TweakNeeds.Explorer, new TweakValue { Path = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", Name = "", On = "", Off = null, OwnKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}" }),
            User("CompactRows", TweakSection.Files, W11, TweakNeeds.Nothing, V(Advanced, "UseCompactMode", 1, null)),
            User("TickBoxes", TweakSection.Files, W7, TweakNeeds.Explorer, V(Advanced, "AutoCheckSelect", 1, 0)),
            User("RestoreFolders", TweakSection.Files, W7, TweakNeeds.SignOut, V(Advanced, "PersistBrowsers", 1, null)),
            User("DesktopPc", TweakSection.Files, W7, TweakNeeds.Explorer, V(Cv + @"Explorer\HideDesktopIcons\NewStartPanel", "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", 0, null)),
            User("NoExplorerAds", TweakSection.Files, 14393, TweakNeeds.Nothing, V(Advanced, "ShowSyncProviderNotifications", 0, 1)).As(Advice.Recommended),
            User("ClipboardHistory", TweakSection.Files, 17763, TweakNeeds.Nothing, V(@"Software\Microsoft\Clipboard", "EnableClipboardHistory", 1, null)),
            User("FollowFolder", TweakSection.Files, W7, TweakNeeds.Nothing, V(Advanced, "NavPaneExpandToCurrentFolder", 1, null)),
            User("OwnProcess", TweakSection.Files, W7, TweakNeeds.Nothing, V(Advanced, "SeparateProcess", 1, 0)),
            User("DesktopFolder", TweakSection.Files, W7, TweakNeeds.Explorer, V(Cv + @"Explorer\HideDesktopIcons\NewStartPanel", "{59031A47-3F72-44A7-89C5-5595FE6B30EE}", 0, null)),
            User("HideGallery", TweakSection.Files, 22631, TweakNeeds.Explorer, V(@"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0, null)),
            User("NoCastMenu", TweakSection.Files, W7, TweakNeeds.Explorer, V(Cv + @"Shell Extensions\Blocked", "{7AD84985-87B4-4a16-BE58-8B72A5B390F7}", "", null)),

            User("TaskbarLeft", TweakSection.Taskbar, W11, TweakNeeds.Nothing, V(Advanced, "TaskbarAl", 0, null)),
            User("HideSearch", TweakSection.Taskbar, W10, TweakNeeds.Nothing, V(Cv + "Search", "SearchboxTaskbarMode", 0, null)),
            User("HideTaskView", TweakSection.Taskbar, W10, TweakNeeds.Nothing, V(Advanced, "ShowTaskViewButton", 0, null)),
            User("ClockSeconds", TweakSection.Taskbar, 14393, TweakNeeds.Explorer, V(Advanced, "ShowSecondsInSystemClock", 1, null)),
            User("EndTask", TweakSection.Taskbar, 22631, TweakNeeds.Nothing, V(Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1, null)).As(Advice.Recommended),
            User("TaskbarLabels", TweakSection.Taskbar, W7, TweakNeeds.Explorer, V(Advanced, "TaskbarGlomLevel", 2, 0)).Not(W11, 22630),
            User("NoBadges", TweakSection.Taskbar, 14393, TweakNeeds.Nothing, V(Advanced, "TaskbarBadges", 0, 1)),
            User("SmallTaskbar", TweakSection.Taskbar, W7, TweakNeeds.Explorer, V(Advanced, "TaskbarSmallIcons", 1, 0)).Until(Last10),
            User("AllTrayIcons", TweakSection.Taskbar, W7, TweakNeeds.Explorer, V(Cv + "Explorer", "EnableAutoTray", 0, 1)).Until(Last10),
            Everyone("HideNews", TweakSection.Taskbar, 19041, TweakNeeds.Explorer, V(Policy + "Windows Feeds", "EnableFeeds", 0, null)).Until(Last10).As(Advice.Recommended),
            User("HideMeetNow", TweakSection.Taskbar, 19041, TweakNeeds.Explorer, V(Cv + @"Policies\Explorer", "HideSCAMeetNow", 1, null)).Until(Last10).As(Advice.Recommended),
            User("HideCortana", TweakSection.Taskbar, 19041, TweakNeeds.Nothing, V(Advanced, "ShowCortanaButton", 0, null)).Until(Last10),
            User("HideChat", TweakSection.Taskbar, W11, TweakNeeds.Nothing, V(Advanced, "TaskbarMn", 0, null)).Until(22630).As(Advice.Recommended),
            User("AltTabWindows", TweakSection.Taskbar, 19042, TweakNeeds.Nothing, V(Advanced, "MultiTaskingAltTabFilter", 3, null)),
            User("NoSnapFlyout", TweakSection.Taskbar, W11, TweakNeeds.Nothing, V(Advanced, "EnableSnapAssistFlyout", 0, null), V(Advanced, "EnableSnapBar", 0, null)),

            User("DarkMode", TweakSection.Looks, 17763, TweakNeeds.Nothing, V(Cv + @"Themes\Personalize", "AppsUseLightTheme", 0, 1), V(Cv + @"Themes\Personalize", "SystemUsesLightTheme", 0, 1)),
            User("NoShake", TweakSection.Looks, W7, TweakNeeds.Explorer, V(Advanced, "DisallowShaking", 1, null)),
            User("TitleColor", TweakSection.Looks, W10, TweakNeeds.Nothing, V(@"Software\Microsoft\Windows\DWM", "ColorPrevalence", 1, 0)),
            User("SharpWallpaper", TweakSection.Looks, W10, TweakNeeds.SignOut, V(@"Control Panel\Desktop", "JPEGImportQuality", 100, null)),
            User("FullScrollbars", TweakSection.Looks, 17134, TweakNeeds.Nothing, V(@"Control Panel\Accessibility", "DynamicScrollbars", 0, null)),
            Everyone("ClearSignIn", TweakSection.Looks, 18362, TweakNeeds.Nothing, V(Policy + "System", "DisableAcrylicBackgroundOnLogon", 1, null)),

            User("NoTransparency", TweakSection.Speed, W10, TweakNeeds.Nothing, V(Cv + @"Themes\Personalize", "EnableTransparency", 0, 1)),
            User("FastMenus", TweakSection.Speed, W7, TweakNeeds.SignOut, V(@"Control Panel\Desktop", "MenuShowDelay", "100", "400")).As(Advice.Recommended),
            User("NoGameRecording", TweakSection.Speed, W10, TweakNeeds.Nothing, V(@"System\GameConfigStore", "GameDVR_Enabled", 0, 1), V(Cv + "GameDVR", "AppCaptureEnabled", 0, null)).As(Advice.Careful),
            User("RawMouse", TweakSection.Speed, W7, TweakNeeds.SignOut, V(@"Control Panel\Mouse", "MouseSpeed", "0", "1"), V(@"Control Panel\Mouse", "MouseThreshold1", "0", "6"), V(@"Control Panel\Mouse", "MouseThreshold2", "0", "10")),
            User("NoStickyKeys", TweakSection.Speed, W7, TweakNeeds.SignOut, V(@"Control Panel\Accessibility\StickyKeys", "Flags", "506", "510")).As(Advice.Recommended),
            User("LessAnimations", TweakSection.Speed, W7, TweakNeeds.SignOut, V(@"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", "1"), V(Advanced, "TaskbarAnimations", 0, 1)),
            User("WindowedGames", TweakSection.Speed, W11, TweakNeeds.Nothing, L("windowed", 1, 0)).As(Advice.Recommended),
            User("NoStartDelay", TweakSection.Speed, W8, TweakNeeds.SignOut, V(Cv + @"Explorer\Serialize", "StartupDelayInMSec", 0, null)),
            User("NoGameBarButton", TweakSection.Speed, 17763, TweakNeeds.Nothing, V(@"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0, null)),
            Everyone("NoOverlayPlanes", TweakSection.Speed, W10, TweakNeeds.Restart, V(@"Software\Microsoft\Windows\Dwm", "OverlayTestMode", 5, null)).As(Advice.Careful),
            Everyone("NoEdgeBackground", TweakSection.Speed, W10, TweakNeeds.Nothing, V(Edge, "StartupBoostEnabled", 0, null), V(Edge, "BackgroundModeEnabled", 0, null)),
            Everyone("NoBrowserModels", TweakSection.Speed, W10, TweakNeeds.Nothing, V(Edge, "GenAILocalFoundationalModelSettings", 1, null), V(@"Software\Policies\Google\Chrome", "GenAILocalFoundationalModelSettings", 1, null)),
            User("HighPerformance", TweakSection.Speed, W7, TweakNeeds.Nothing, L("plan", Live.Fast, Live.Balanced)).As(Advice.Careful),
            Everyone("Hags", TweakSection.Speed, 19041, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, 1)),
            Everyone("NoThrottling", TweakSection.Speed, 16299, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1, null)).As(Advice.Careful),
            Everyone("NoBackgroundApps", TweakSection.Speed, W10, TweakNeeds.Restart, V(Policy + "AppPrivacy", "LetAppsRunInBackground", 2, null)).As(Advice.Careful),
            Everyone("NoMemoryIntegrity", TweakSection.Speed, 17763, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0, 1)).As(Advice.Risky),

            User("NoAdId", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(Cv + "AdvertisingInfo", "Enabled", 0, null)).As(Advice.Recommended),
            User("NoSuggestions", TweakSection.Privacy, 14393, TweakNeeds.Nothing, new[] { "SystemPaneSuggestionsEnabled", "SoftLandingEnabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled" }.Select(n => V(Cv + "ContentDeliveryManager", n, 0, null)).ToArray()).As(Advice.Recommended),
            User("NoWebSearch", TweakSection.Privacy, 19041, TweakNeeds.SignOut, V(Cv + "Search", "BingSearchEnabled", 0, null)).As(Advice.Recommended),
            User("NoSearchHighlights", TweakSection.Privacy, 19044, TweakNeeds.Nothing, V(Cv + "SearchSettings", "IsDynamicSearchBoxEnabled", 0, null)).As(Advice.Recommended),
            User("NoSearchHistory", TweakSection.Privacy, 19041, TweakNeeds.Nothing, V(Cv + "SearchSettings", "IsDeviceSearchHistoryEnabled", 0, null)),
            User("NoCloudSearch", TweakSection.Privacy, 19041, TweakNeeds.Nothing, V(Cv + "SearchSettings", "IsMSACloudSearchEnabled", 0, null), V(Cv + "SearchSettings", "IsAADCloudSearchEnabled", 0, null)),
            User("NoSilentApps", TweakSection.Privacy, 14393, TweakNeeds.Nothing, new[] { "SilentInstalledAppsEnabled", "PreInstalledAppsEnabled", "OemPreInstalledAppsEnabled" }.Select(n => V(Cv + "ContentDeliveryManager", n, 0, null)).ToArray()).Until(Last10).As(Advice.Recommended),
            User("NoTypingInsights", TweakSection.Privacy, 18362, TweakNeeds.Nothing, V(@"Software\Microsoft\Input\Settings", "InsightsEnabled", 0, null)),
            Everyone("NoCloudClipboard", TweakSection.Privacy, 17763, TweakNeeds.SignOut, V(Policy + "System", "AllowCrossDeviceClipboard", 0, null)),
            Everyone("NoEdgePersonal", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(Edge, "PersonalizationReportingEnabled", 0, null)).As(Advice.Recommended),
            Everyone("NoEdgeSidebar", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(Edge, "HubsSidebarEnabled", 0, null)),
            Everyone("NoClickToDo", TweakSection.Privacy, 26100, TweakNeeds.Restart, V(Policy + "WindowsAI", "DisableClickToDo", 1, null)).NotOnHome(),
            Everyone("NoPaintAI", TweakSection.Privacy, 22621, TweakNeeds.Nothing, new[] { "DisableCocreator", "DisableGenerativeFill", "DisableImageCreator" }.Select(n => V(Cv + @"Policies\Paint", n, 1, null)).ToArray()),
            User("NoStartAds", TweakSection.Privacy, 22621, TweakNeeds.Nothing, V(Advanced, "Start_IrisRecommendations", 0, 1), V(Advanced, "Start_AccountNotifications", 0, 1)).As(Advice.Recommended),
            User("NoLockTips", TweakSection.Privacy, 14393, TweakNeeds.Nothing, V(Cv + "ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0, 1), V(Cv + "ContentDeliveryManager", "SubscribedContent-338387Enabled", 0, 1)).As(Advice.Recommended),
            User("NoFinishSetup", TweakSection.Privacy, 17763, TweakNeeds.Nothing, V(Cv + "UserProfileEngagement", "ScoobeSystemSettingEnabled", 0, 1)).As(Advice.Recommended),
            User("NoTailored", TweakSection.Privacy, 15063, TweakNeeds.Nothing, V(Cv + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, 1)).As(Advice.Recommended),
            User("NoFeedback", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0, null)).As(Advice.Recommended),
            User("NoLanguageList", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1, null)),
            User("NoAppTracking", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(Advanced, "Start_TrackProgs", 0, 1)),
            User("NoInk", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1, 0), V(@"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1, 0), V(@"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0, 1), V(@"Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0, 1)),
            User("NoRecentFiles", TweakSection.Privacy, W10, TweakNeeds.Nothing, V(Cv + "Explorer", "ShowRecent", 0, 1), V(Cv + "Explorer", "ShowFrequent", 0, 1)),
            Everyone("NoLocation", TweakSection.Privacy, 17134, TweakNeeds.Nothing, V(Cv + @"CapabilityAccessManager\ConsentStore\location", "Value", "Deny", "Allow")).As(Advice.Careful),
            Everyone("NoRecall", TweakSection.Privacy, 26100, TweakNeeds.Restart, V(Policy + "WindowsAI", "DisableAIDataAnalysis", 1, null)).As(Advice.Recommended).NotOnHome(),
            Everyone("LessDiagnostics", TweakSection.Privacy, W10, TweakNeeds.Restart, V(Policy + "DataCollection", "AllowTelemetry", 1, null)).As(Advice.Recommended),
            Everyone("NoActivityHistory", TweakSection.Privacy, 17134, TweakNeeds.Restart, V(Policy + "System", "PublishUserActivities", 0, null), V(Policy + "System", "UploadUserActivities", 0, null)).As(Advice.Recommended),
            Everyone("NoWidgets", TweakSection.Privacy, W11, TweakNeeds.Explorer, V(@"Software\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, null)).As(Advice.Optional),

            Services("SvcTelemetry", Advice.Recommended, 2, "DiagTrack"),
            Services("SvcMaps", Advice.Recommended, 2, "MapsBroker"),
            Services("SvcDemo", Advice.Recommended, 3, "RetailDemo"),
            Services("SvcFax", Advice.Optional, 3, "Fax"),
            Services("SvcErrors", Advice.Optional, 3, "WerSvc"),
            Services("SvcMedia", Advice.Optional, 3, "WMPNetworkSvc"),
            Services("SvcInsider", Advice.Optional, 3, "wisvc"),
            Services("SvcWebDav", Advice.Optional, 3, "WebClient"),
            Services("SvcPrint", Advice.Careful, 2, "Spooler"),
            Services("SvcSearch", Advice.Careful, 2, "WSearch"),
            Services("SvcSysMain", Advice.Careful, 2, "SysMain"),
            Services("SvcBluetooth", Advice.Careful, 3, "bthserv", "BTAGService", "BthAvctpSvc"),
            Services("SvcXbox", Advice.Careful, 3, "XblAuthManager", "XblGameSave", "XboxNetApiSvc", "XboxGipSvc"),
            Services("SvcRemote", Advice.Careful, 3, "TermService", "UmRdpService", "SessionEnv"),
            Services("SvcSmartCard", Advice.Careful, 3, "SCardSvr", "ScDeviceEnum", "SCPolicySvc"),
            Services("SvcFinger", Advice.Careful, 3, "WbioSrvc"),
            Services("SvcSensors", Advice.Careful, 3, "SensrSvc", "SensorService", "SensorDataService"),
            Services("SvcDevices", Advice.Careful, 3, "SSDPSRV", "upnphost"),

            Everyone("NoUpdateSharing", TweakSection.Network, W10, TweakNeeds.Restart, V(Policy + "DeliveryOptimization", "DODownloadMode", 0, null)).As(Advice.Recommended),
            Everyone("NoRemoteHelp", TweakSection.Network, W7, TweakNeeds.Nothing, V(@"System\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0, 1)).As(Advice.Recommended),
            Everyone("PreferIPv4", TweakSection.Network, W7, TweakNeeds.Restart, V(@"System\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents", 0x20, null)).As(Advice.Careful),
            Everyone("NoTeredo", TweakSection.Network, W7, TweakNeeds.Restart, V(Policy + @"TCPIP\v6Transition", "Teredo_State", "Disabled", null)).As(Advice.Careful),
            Everyone("NoLlmnr", TweakSection.Network, W7, TweakNeeds.Restart, V(@"Software\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0, null)).As(Advice.Careful),
            Everyone("OneDnsPath", TweakSection.Network, W8, TweakNeeds.Restart, V(@"Software\Policies\Microsoft\Windows NT\DNSClient", "DisableSmartNameResolution", 1, null)).As(Advice.Careful),

            Everyone("NoFastStartup", TweakSection.System, W8, TweakNeeds.Nothing, V(@"System\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0, 1)).As(Advice.Careful),
            User("NoAutoplay", TweakSection.System, W7, TweakNeeds.Nothing, V(Cv + @"Explorer\AutoplayHandlers", "DisableAutoplay", 1, 0)).As(Advice.Recommended),
            Everyone("RegistryCopies", TweakSection.System, 17134, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\Session Manager\Configuration Manager", "EnablePeriodicBackup", 1, null)).As(Advice.Recommended),
            User("CallVolume", TweakSection.System, W7, TweakNeeds.Nothing, V(@"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", 3, null)),
            User("QuietNotices", TweakSection.System, W10, TweakNeeds.Nothing, V(Cv + @"Notifications\Settings", "NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND", 0, null)),
            Everyone("NoStartSound", TweakSection.System, W11, TweakNeeds.Nothing, V(Cv + "EditionOverrides", "UserSetting_DisableStartupSound", 1, null)),
            Everyone("NoHibernate", TweakSection.System, W7, TweakNeeds.Nothing, L("hibernate", 0, 1)).As(Advice.Careful),
            Everyone("NoAutoRestart", TweakSection.System, W7, TweakNeeds.Nothing, V(@"System\CurrentControlSet\Control\CrashControl", "AutoReboot", 0, 1)),
            Everyone("NoWpbt", TweakSection.System, W8, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", 1, null)).As(Advice.Careful),
            Everyone("LongPaths", TweakSection.System, 14393, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1, 0)),
            Everyone("StatusMessages", TweakSection.System, W7, TweakNeeds.Nothing, V(Cv + @"Policies\System", "VerboseStatus", 1, null)),
            Everyone("CrashDetails", TweakSection.System, W8, TweakNeeds.Restart, V(@"System\CurrentControlSet\Control\CrashControl", "DisplayParameters", 1, null)),
        };

        private static TweakValue V(string path, string name, object on, object off) => new TweakValue { Path = path, Name = name, On = on, Off = off };
        private static TweakValue L(string live, object on, object off) => new TweakValue { Live = live, On = on, Off = off };
        private static Tweak Services(string id, Advice advice, int normal, params string[] names) => Everyone(id, TweakSection.Services, W7, TweakNeeds.Restart, names.Select(n => L("service:" + n, 4, normal)).ToArray()).As(advice);
        private static Tweak User(string id, TweakSection s, int from, TweakNeeds needs, params TweakValue[] values) => new Tweak { Id = id, Section = s, From = from, Needs = needs, Values = values };
        private static Tweak Everyone(string id, TweakSection s, int from, TweakNeeds needs, params TweakValue[] values) { var t = User(id, s, from, needs, values); t.Machine = true; return t; }

        public static Tweaks Real { get; } = new Tweaks();

        // The tests put their own place here
        public Func<string, object> ReadLive = Live.Read;
        public Action<string, object> WriteLive = Live.Write;
        public Func<bool, RegistryKey> Root = machine => RegistryKey.OpenBaseKey(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32);
        public int Build = Environment.OSVersion.Version.Build;
        public bool Home = IsHome();
        /// <summary>Windows calls its Home editions Core.</summary>
        private static bool IsHome()
        {
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
            using (var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return (key?.GetValue("EditionID") as string ?? "").StartsWith("Core");
        }

        /// <summary>
        /// Tweaks that go together for one use of the computer. Nothing risky is in them, and no two of a set work against each other;
        /// what a Windows does not know is left out there.
        /// </summary>
        public static readonly (string Key, string[] Ids)[] Sets =
        {
            // The full power plan and no recording are what most guides for games begin with; the rest keeps windows and sounds out of a game
            ("Games", new[] { "WindowedGames", "Hags", "HighPerformance", "NoGameRecording", "NoGameBarButton", "RawMouse", "NoStickyKeys", "LessAnimations", "NoTransparency", "QuietNotices", "NoEdgeBackground", "NoUpdateSharing" }),
            ("Office", new[] { "FileExtensions", "OpenThisPC", "RestoreFolders", "ClipboardHistory", "RegistryCopies", "NoStickyKeys", "CallVolume", "NoAutoplay", "HideNews", "HideChat", "NoWidgets", "NoWebSearch", "NoSearchHighlights", "NoSuggestions" }),
            ("Windows", new[] { "AltTabWindows", "TaskbarLabels", "EndTask", "NoShake", "OwnProcess", "RestoreFolders", "FollowFolder", "ClipboardHistory", "FastMenus" }),
            ("Privacy", new[] { "NoAdId", "NoTailored", "NoSuggestions", "NoFeedback", "NoAppTracking", "NoLanguageList", "NoInk", "NoTypingInsights", "NoWebSearch", "NoCloudSearch", "NoSearchHistory", "NoCloudClipboard", "NoActivityHistory", "LessDiagnostics", "NoRecall", "NoEdgePersonal", "NoRemoteHelp" }),
            ("Light", new[] { "LessAnimations", "NoTransparency", "FastMenus", "NoGameRecording", "NoEdgeBackground", "NoBrowserModels", "NoWidgets", "HideNews", "NoSilentApps", "NoSearchHighlights", "NoUpdateSharing", "LessDiagnostics" }),
            ("Code", new[] { "FileExtensions", "HiddenFiles", "LongPaths", "ClassicMenu", "OpenThisPC", "EndTask", "ClipboardHistory", "OwnProcess", "CrashDetails", "NoWebSearch" }),
        };

        /// <summary>Only what this Windows understands.</summary>
        public IEnumerable<Tweak> Fitting => All.Where(Fits);
        private bool Fits(Tweak t) => Build >= t.From && Build <= t.To && !(t.NotHome && Home) && !(Build >= t.GapFrom && Build <= t.GapTo) && (t.Values[0].Live == null || t.Values.Any(v => ReadLive(v.Live) != null));
        private Tweak Get(string id) => Array.Find(All, t => t.Id == id && Fits(t)) ?? throw new InvalidOperationException("This tweak is not for this Windows.");

        public bool IsOn(Tweak t)
        {
            using (var root = Root(t.Machine)) return t.Values.All(v => { object now = Read(root, v); return v.Live != null && now == null || Same(now, v.On); });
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
                    if (v.Live != null)
                    {
                        object now = ReadLive(v.Live);
                        if (now != null && values[i] != null && !Same(now, values[i])) WriteLive(v.Live, values[i]);
                        continue;
                    }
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

        private object Read(RegistryKey root, TweakValue v)
        {
            if (v.Live != null) return ReadLive(v.Live);
            using (var key = root.OpenSubKey(v.Path)) return key?.GetValue(v.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        private static bool Same(object a, object b) => a is int x && b is int y ? x == y : a is string s && b is string t && s == t;

        private string Pack(RegistryKey root, TweakValue v)
        {
            if (v.Live != null) { object now = ReadLive(v.Live); return now == null ? "-" : now is int n ? "d" + n : "s" + Uri.EscapeDataString((string)now); }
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
