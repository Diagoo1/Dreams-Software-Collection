#if MEASURE
using System;
using Dreams.Core;

namespace Dreams
{
    /// <summary>A computer that does not exist, for the pictures of the README and the website: --sample 1</summary>
    internal static class Sample
    {
        public static bool On { get; } = Program.Option("--sample") != null;
        private const ulong G = 1024 * 1024 * 1024;

        public static void Start()
        {
            if (!On) return;
            SystemInfo.User = Program.Option("--lang") == "ar" ? "طارق" : "Tarek";
            SystemInfo.Processor = "Intel Core i7-14700K";
            SystemInfo.Board = "Dreams Desktop";
            SystemInfo.AskMemory = () => (13 * G + G / 2, 32 * G);
            SystemInfo.AskDisk = () => ("C:", 412 * G, 931 * G);
        }

        /// <summary>For the website, which takes the first page apart: where its cards stand, and the page without them: --parts <file></summary>
        public static void Parts(Views.HomePage page)
        {
            if (!On || Program.Option("--parts") == null) return;
            var window = System.Windows.Window.GetWindow(page);
            var lines = new System.Collections.Generic.List<string>();
            foreach (string name in new[] { "StoreLink", "CleanLink", "TweaksLink", "NetworkLink", "MemoryCard", "DiskCard", "LoadCard", "ChipCard", "BoardCard" })
            {
                var card = (System.Windows.FrameworkElement)page.FindName(name);
                var at = card.TransformToAncestor(window).TransformBounds(new System.Windows.Rect(0, 0, card.ActualWidth, card.ActualHeight));
                lines.Add(FormattableString.Invariant($"\"{name}\":[{at.X:0.##},{at.Y:0.##},{at.Width:0.##},{at.Height:0.##}]"));
                card.Opacity = 0;
            }
            System.IO.File.WriteAllText(Program.Option("--parts"), "{" + string.Join(",", lines) + "}");
        }

        public static void Show(Hardware f)
        {
            if (!On) return;
            (f.Cores, f.Threads, f.Megahertz) = (20, 28, 3400);
            f.Cards.Clear();
            f.Cards.Add(new GraphicsCard { Name = "NVIDIA GeForce RTX 4070", Bytes = 12 * (long)G });
            (f.Width, f.Height, f.Hertz, f.Screens) = (2560, 1440, 165, 1);
            (f.Maker, f.Model, f.Board, f.BoardSerial, f.BiosSerial, f.BiosVersion, f.BiosDate) = ("Dreams", "Desktop", "Z790", "SAMPLE-0001", "SAMPLE-0002", "1.20", "2026-03-14");
            (f.Host, f.User, f.Mac, f.Address, f.Installed) = ("DREAMS-PC", "Tarek", "00-00-5E-00-53-01", "192.0.2.10", "2026-01-10");
        }
    }
}
#endif
