namespace Dreams.Core
{
    public enum CatalogueSection { Browsers, Chat, Media, Tools, Office, Design, Games, Work, Needed }

    public sealed class CatalogueEntry
    {
        /// <summary>The name in the list of winget, checked there on 24 December 2026.</summary>
        public readonly string Id;
        public readonly CatalogueSection Section;
        public readonly string Name, Site;
        public CatalogueEntry(string id, CatalogueSection section, string name, string site) => (Id, Section, Name, Site) = (id, section, name, site);
    }

    /// <summary>The programs the app offers. Each from its maker, none with extras.</summary>
    public static class Catalogue
    {
        public static readonly CatalogueEntry[] All =
        {
            new CatalogueEntry("Google.Chrome", CatalogueSection.Browsers, "Google Chrome", "https://www.google.com/chrome/"),
            new CatalogueEntry("Mozilla.Firefox", CatalogueSection.Browsers, "Mozilla Firefox", "https://www.mozilla.org/firefox/"),
            new CatalogueEntry("Brave.Brave", CatalogueSection.Browsers, "Brave", "https://brave.com/"),
            new CatalogueEntry("Opera.Opera", CatalogueSection.Browsers, "Opera", "https://www.opera.com/"),
            new CatalogueEntry("Vivaldi.Vivaldi", CatalogueSection.Browsers, "Vivaldi", "https://vivaldi.com/"),
            new CatalogueEntry("Telegram.TelegramDesktop", CatalogueSection.Chat, "Telegram", "https://desktop.telegram.org/"),
            new CatalogueEntry("Discord.Discord", CatalogueSection.Chat, "Discord", "https://discord.com/"),
            new CatalogueEntry("Zoom.Zoom", CatalogueSection.Chat, "Zoom", "https://zoom.us/"),
            new CatalogueEntry("Microsoft.Teams", CatalogueSection.Chat, "Microsoft Teams", "https://www.microsoft.com/microsoft-teams/"),
            new CatalogueEntry("VideoLAN.VLC", CatalogueSection.Media, "VLC", "https://www.videolan.org/vlc/"),
            new CatalogueEntry("MPC-BE.MPC-BE", CatalogueSection.Media, "MPC-BE", "https://github.com/Aleksoid1978/MPC-BE"),
            new CatalogueEntry("Spotify.Spotify", CatalogueSection.Media, "Spotify", "https://www.spotify.com/"),
            new CatalogueEntry("OBSProject.OBSStudio", CatalogueSection.Media, "OBS Studio", "https://obsproject.com/"),
            new CatalogueEntry("HandBrake.HandBrake", CatalogueSection.Media, "HandBrake", "https://handbrake.fr/"),
            new CatalogueEntry("Audacity.Audacity", CatalogueSection.Media, "Audacity", "https://www.audacityteam.org/"),
            new CatalogueEntry("ShareX.ShareX", CatalogueSection.Media, "ShareX", "https://getsharex.com/"),
            new CatalogueEntry("7zip.7zip", CatalogueSection.Tools, "7-Zip", "https://www.7-zip.org/"),
            new CatalogueEntry("RARLab.WinRAR", CatalogueSection.Tools, "WinRAR", "https://www.win-rar.com/"),
            new CatalogueEntry("voidtools.Everything", CatalogueSection.Tools, "Everything", "https://www.voidtools.com/"),
            new CatalogueEntry("Microsoft.PowerToys", CatalogueSection.Tools, "PowerToys", "https://github.com/microsoft/PowerToys"),
            new CatalogueEntry("qBittorrent.qBittorrent", CatalogueSection.Tools, "qBittorrent", "https://www.qbittorrent.org/"),
            new CatalogueEntry("AntibodySoftware.WizTree", CatalogueSection.Tools, "WizTree", "https://diskanalyzer.com/"),
            new CatalogueEntry("Rufus.Rufus", CatalogueSection.Tools, "Rufus", "https://rufus.ie/"),
            new CatalogueEntry("AnyDesk.AnyDesk", CatalogueSection.Tools, "AnyDesk", "https://anydesk.com/"),
            new CatalogueEntry("Bitwarden.Bitwarden", CatalogueSection.Tools, "Bitwarden", "https://bitwarden.com/"),
            new CatalogueEntry("CPUID.CPU-Z", CatalogueSection.Tools, "CPU-Z", "https://www.cpuid.com/softwares/cpu-z.html"),
            new CatalogueEntry("CrystalDewWorld.CrystalDiskInfo", CatalogueSection.Tools, "CrystalDiskInfo", "https://crystalmark.info/"),
            new CatalogueEntry("REALiX.HWiNFO", CatalogueSection.Tools, "HWiNFO", "https://www.hwinfo.com/"),
            new CatalogueEntry("TheDocumentFoundation.LibreOffice", CatalogueSection.Office, "LibreOffice", "https://www.libreoffice.org/"),
            new CatalogueEntry("Adobe.Acrobat.Reader.64-bit", CatalogueSection.Office, "Adobe Acrobat Reader", "https://get.adobe.com/reader/"),
            new CatalogueEntry("SumatraPDF.SumatraPDF", CatalogueSection.Office, "SumatraPDF", "https://www.sumatrapdfreader.org/"),
            new CatalogueEntry("Notion.Notion", CatalogueSection.Office, "Notion", "https://www.notion.com/"),
            new CatalogueEntry("Obsidian.Obsidian", CatalogueSection.Office, "Obsidian", "https://obsidian.md/"),
            new CatalogueEntry("dotPDN.PaintDotNet", CatalogueSection.Design, "Paint.NET", "https://www.getpaint.net/"),
            new CatalogueEntry("GIMP.GIMP.3", CatalogueSection.Design, "GIMP", "https://www.gimp.org/"),
            new CatalogueEntry("KDE.Krita", CatalogueSection.Design, "Krita", "https://krita.org/"),
            new CatalogueEntry("Inkscape.Inkscape", CatalogueSection.Design, "Inkscape", "https://inkscape.org/"),
            new CatalogueEntry("BlenderFoundation.Blender", CatalogueSection.Design, "Blender", "https://www.blender.org/"),
            new CatalogueEntry("IrfanSkiljan.IrfanView", CatalogueSection.Design, "IrfanView", "https://www.irfanview.com/"),
            new CatalogueEntry("Valve.Steam", CatalogueSection.Games, "Steam", "https://store.steampowered.com/about/"),
            new CatalogueEntry("EpicGames.EpicGamesLauncher", CatalogueSection.Games, "Epic Games", "https://store.epicgames.com/"),
            new CatalogueEntry("ElectronicArts.EADesktop", CatalogueSection.Games, "EA app", "https://www.ea.com/ea-app"),
            new CatalogueEntry("Ubisoft.Connect", CatalogueSection.Games, "Ubisoft Connect", "https://www.ubisoft.com/ubisoft-connect"),
            new CatalogueEntry("GOG.Galaxy", CatalogueSection.Games, "GOG Galaxy", "https://www.gog.com/galaxy"),
            new CatalogueEntry("Microsoft.VisualStudioCode", CatalogueSection.Work, "Visual Studio Code", "https://code.visualstudio.com/"),
            new CatalogueEntry("Notepad++.Notepad++", CatalogueSection.Work, "Notepad++", "https://notepad-plus-plus.org/"),
            new CatalogueEntry("Git.Git", CatalogueSection.Work, "Git", "https://git-scm.com/"),
            new CatalogueEntry("GitHub.GitHubDesktop", CatalogueSection.Work, "GitHub Desktop", "https://desktop.github.com/"),
            new CatalogueEntry("OpenJS.NodeJS.LTS", CatalogueSection.Work, "Node.js", "https://nodejs.org/"),
            new CatalogueEntry("Python.Python.3.14", CatalogueSection.Work, "Python", "https://www.python.org/"),
            new CatalogueEntry("Microsoft.VCRedist.2015+.x64", CatalogueSection.Needed, "Visual C++ 2015+ (x64)", "https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist"),
            new CatalogueEntry("Microsoft.VCRedist.2015+.x86", CatalogueSection.Needed, "Visual C++ 2015+ (x86)", "https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist"),
            new CatalogueEntry("Microsoft.DotNet.DesktopRuntime.10", CatalogueSection.Needed, ".NET Desktop Runtime 10", "https://dotnet.microsoft.com/download"),
        };
    }
}
