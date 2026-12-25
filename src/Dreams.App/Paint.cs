using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Dreams
{
    /// <summary>
    /// Every colour of the app, worked out from two choices of the user: the accent, one colour or two, and the colour behind everything.
    /// Surfaces are quiet, icons have one light colour, and the accent itself is only for what is chosen, switched on or running.
    /// Green, amber and red are left for what they mean.
    /// </summary>
    internal static class Paint
    {
        public const string First = "#5CCBEA", Second = "#3B9EE5";

        public static readonly string[] Colors = { "#5CC8FF", "#3B82F6", "#6366F1", "#8B5CF6", "#D946EF", "#EC4899", "#F43F5E", "#FB923C", "#D4AF37", "#22C55E", "#14B8A6", "#94A3B8" };
        public static readonly string[,] Gradients =
        {
            { First, Second }, { "#22D3EE", "#4ADE80" }, { "#5CC8FF", "#8B5CF6" }, { "#8B5CF6", "#EC4899" }, { "#F43F5E", "#FB923C" }, { "#3B82F6", "#14B8A6" },
            { "#D4AF37", "#EF4444" }, { "#6366F1", "#22D3EE" }, { "#94A3B8", "#475569" }, { "#EC4899", "#FBBF24" }, { "#5EEAD4", "#6366F1" }, { "#A3E635", "#0EA5E9" },
        };
        /// <summary>The same as for the accent, and then the deep ones that only a background needs.</summary>
        public static readonly string[] Grounds = Colors.Concat(new[] { "#000000", "#26262B", "#1E3A5F", "#3B1D5E", "#5A1F35", "#1D4D3A" }).ToArray();

        /// <summary>How many tones a bar of several parts can have.</summary>
        public const int Steps = 6;

        public static ResourceDictionary Make(bool dark)
        {
            var all = new ResourceDictionary();
            Color white = System.Windows.Media.Colors.White, black = System.Windows.Media.Colors.Black;
            Color start = Parse(Settings.Accent, Parse(First, white));
            Color a = Fit(start, dark), b = Fit(Parse(Settings.Accent2, Settings.Accent.Length == 0 ? Parse(Second, white) : start), dark);
            // Two colours run down the page; the frame of the window has the first, and what lies on the page takes the middle
            Color top = Ground(Settings.Ground, dark), foot = Settings.Ground2.Length > 0 ? Ground(Settings.Ground2, dark) : top, ground = Mix(top, foot, 0.5);
            Color Page(Color c) => dark ? Mix(c, white, 0.03) : Mix(c, black, 0.022);
            Color card = dark ? Mix(ground, white, 0.078) : Mix(ground, white, 0.94);
            Color text = dark ? Rgb(0xF6F6F7) : Rgb(0x1B1D21), muted = dark ? Mix(ground, white, 0.66) : Mix(ground, black, 0.64);

            Solid("WindowBrush", top);
            Add("PageBrush", new LinearGradientBrush(Page(top), Page(foot), 90));
            Solid("CardBrush", card);
            Solid("ListBrush", dark ? Mix(ground, white, 0.085) : white);
            Solid("FrameBrush", dark ? Mix(ground, white, 0.17) : Mix(ground, black, 0.1)); // not see-through: what is behind a panel must not shine through its edge
            Solid("LineBrush", Thin(dark ? white : black, dark ? 0.1 : 0.09));
            Solid("EdgeBrush", dark ? Thin(black, 0.14) : Thin(black, 0.05));
            Solid("ChipBrush", Thin(dark ? white : black, dark ? 0.07 : 0.055));
            // Half clear, so they fit a page, a card and a chosen card alike
            Solid("InsetBrush", Thin(dark ? white : black, 0.045));
            Solid("FieldBrush", Thin(dark ? white : black, dark ? 0.065 : 0.05));
            Solid("FieldOnBrush", dark ? Mix(ground, white, 0.14) : white);
            Solid("TrackBrush", Thin(dark ? white : black, dark ? 0.13 : 0.1));
            // The scroll bar: a grey with a breath of the accent, and the accent itself under the mouse
            Solid("ThumbBrush", Thin(Mix(dark ? white : black, a, 0.3), dark ? 0.3 : 0.26));
            Add("ThumbOnBrush", new LinearGradientBrush(a, b, 90));
            Solid("TileBrush", Thin(dark ? white : black, dark ? 0.055 : 0.045));
            Solid("TextBrush", text);
            Solid("MutedBrush", muted);
            Solid("DangerBrush", dark ? Rgb(0xFF8A80) : Rgb(0xC62828));

            Solid("BrandBrush", a);
            Solid("IconBrush", dark ? Mix(a, white, 0.6) : Mix(a, Rgb(0x2C3440), 0.5));
            Solid("OnMainBrush", Math.Min(Contrast(white, a), Contrast(white, b)) >= 3.6 ? white : Mix(a, black, 0.86));
            Way("MainBrush", a, b);
            Way("SoftBrush", Thin(a, dark ? 0.24 : 0.19), Thin(b, dark ? 0.24 : 0.19));
            Way("MarkedBrush", Mix(card, a, dark ? 0.14 : 0.12), Mix(card, b, dark ? 0.09 : 0.07));
            Way("BannerBrush", Mix(a, dark ? ground : white, dark ? 0.72 : 0.62), Mix(b, dark ? ground : white, dark ? 0.86 : 0.8));
            Color page = Page(Mix(top, foot, 0.2));
            var fade = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Thin(page, 0), 0.4), new GradientStop(page, 1) }, new Point(0, 0), new Point(0, 1));
            Add("BannerFadeBrush", fade);
            Add("FootFadeBrush", new LinearGradientBrush(new GradientStopCollection { new GradientStop(Thin(Page(foot), 0), 0), new GradientStop(Page(foot), 0.55) }, new Point(0, 0), new Point(0, 1)));

            Add("SideFadeBrush", new LinearGradientBrush(new GradientStopCollection { new GradientStop(Thin(page, 0), 0), new GradientStop(page, 0.6) }, new Point(0, 0), new Point(1, 0)));

            // Which word means what
            Tone("Quiet", muted, Thin(dark ? white : black, dark ? 0.08 : 0.06), muted, muted);
            Tone("Accent", a, Thin(a, 0.16), a, b);
            Tone("Green", dark ? Rgb(0x6FD79A) : Rgb(0x15803D), Thin(Rgb(0x22C55E), 0.15), Rgb(0x16A34A), Rgb(0x4ADE80));
            Tone("Amber", dark ? Rgb(0xF2C14E) : Rgb(0x8F5B05), Thin(Rgb(0xEAB308), 0.17), Rgb(0xD97706), Rgb(0xFBBF24));
            Tone("Violet", dark ? Rgb(0xC4B1FF) : Rgb(0x6D3FD1), Thin(Rgb(0x8B5CF6), 0.17), Rgb(0x7C3AED), Rgb(0xA78BFA));
            Tone("Red", dark ? Rgb(0xF88B8B) : Rgb(0xC81E1E), Thin(Rgb(0xEF4444), 0.17), Rgb(0xDC2626), Rgb(0xF05252));

            // The parts of one bar: from the accent to its neighbour, each a little quieter
            Color far = Apart(a, b) >= 35 ? b : Fit(Turn(a, 48), dark);
            for (int i = 0; i < Steps; i++) Solid("Step_" + i, Mix(Mix(a, far, i / (Steps - 1.0)), card, i * 0.04));

            // The shortcuts of the first page: the ground of a card, a little lighter at the top
            Add("LinkBrush", new LinearGradientBrush(Mix(card, white, dark ? 0.045 : 1), card, 90));

            // Each shortcut has a colour of its own, all equally quiet
            var links = dark ? new[] { 0x6DB5E3, 0x72C2A0, 0xA79CE2, 0xD9B273 } : new[] { 0x2F7CB0, 0x2C8560, 0x6A5CBC, 0x94671F };
            for (int i = 0; i < links.Length; i++) { Solid("Link_" + i, Rgb(links[i])); Solid("LinkTint_" + i, Thin(Rgb(links[i]), dark ? 0.17 : 0.14)); }

            // The ready sets of tweaks: a colour for each, quiet on the ground and full in its picture
            foreach (var (key, light, night) in new[] { ("Games", 0x6D5BD0, 0x9C8CF2), ("Office", 0x2F78C4, 0x6BAAF0), ("Windows", 0x178A8A, 0x4CC2BE), ("Privacy", 0x2E8B57, 0x68C48D), ("Light", 0xC2553F, 0xEE8B78), ("Code", 0xB04A86, 0xE286BC) })
            {
                Color own = Rgb(dark ? night : light);
                Solid("SetInk_" + key, own);
                Solid("SetGround_" + key, Mix(card, own, dark ? 0.13 : 0.1));
                Solid("SetOn_" + key, Mix(card, own, dark ? 0.3 : 0.25));
                Solid("SetPill_" + key, Thin(own, 0.17));
            }

            // The same surfaces inside the controls of iNKORE
            Solid("TextFillColorSecondaryBrush", muted);
            Color sheet = dark ? Mix(Mix(ground, white, 0.035), a, 0.035) : white;
            Solid("ContentDialogBackground", sheet);
            Solid("ContentDialogTopOverlay", Thin(white, 0)); // iNKORE lays a grey veil over it
            // A row on such a window: as flat as the rows on our cards
            Color row = dark ? Mix(sheet, white, 0.05) : Mix(white, black, 0.045); // the look of InsetBrush, but not see-through: a held row passes over the others
            Solid("RowBrush", row);
            Way("RowOnBrush", Mix(row, a, dark ? 0.2 : 0.17), Mix(row, b, dark ? 0.14 : 0.11));
            Solid("ContentDialogSmokeFill", Thin(black, 0.45));
            return all;

            void Add(string key, Brush brush) { brush.Freeze(); all[key] = brush; }
            void Solid(string key, Color color) => Add(key, new SolidColorBrush(color));
            void Way(string key, Color from, Color to) => Add(key, new LinearGradientBrush(from, to, new Point(0, 0), new Point(1, 1)));
            void Tone(string name, Color ink, Color tint, Color from, Color to) { Solid("Hue_" + name, ink); Solid("Tint_" + name, tint); Way("Fill_" + name, from, to); }
        }

        /// <summary>The colour behind everything: a quiet grey, or the user's own made dark or light enough for the look.</summary>
        public static Color Ground(string chosen, bool dark)
        {
            if (chosen.Length == 0) return Rgb(dark ? 0x202020 : 0xF3F3F4);
            var (h, s, l) = ToHsl(Parse(chosen, Rgb(0x202020)));
            return dark ? FromHsl(h, Math.Min(s, 0.6), Math.Min(l, 0.17)) : FromHsl(h, Math.Min(s, 0.6), Math.Max(l, 0.93));
        }

        /// <summary>Black or white, whichever can be read on this colour.</summary>
        public static Color On(Color c) => Contrast(System.Windows.Media.Colors.White, c) >= 3.2 ? System.Windows.Media.Colors.White : Rgb(0x0B1B26);

        public static Color Parse(string text, Color otherwise)
        {
            text = (text ?? "").Trim().TrimStart('#');
            return text.Length == 6 && int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int n) ? Rgb(n) : otherwise;
        }
        public static string Hex(Color c) => "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");

        // ---- Colour arithmetic

        private static Color Rgb(int v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        private static Color Thin(Color c, double alpha) => Color.FromArgb((byte)Math.Round(255 * alpha), c.R, c.G, c.B);
        private static Color Mix(Color a, Color b, double share)
        {
            byte Part(byte x, byte y) => (byte)Math.Round(x + (y - x) * share);
            return Color.FromRgb(Part(a.R, b.R), Part(a.G, b.G), Part(a.B, b.B));
        }

        private static double Luminance(Color c)
        {
            double Part(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
        }

        private static double Contrast(Color a, Color b)
        {
            double x = Luminance(a), y = Luminance(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        /// <summary>The same colour, darker on white or lighter on black until words in it can be read.</summary>
        private static Color Fit(Color c, bool dark)
        {
            var (h, s, l) = ToHsl(c);
            var back = dark ? Rgb(0x323232) : System.Windows.Media.Colors.White;
            for (int i = 0; i < 100 && Contrast(c, back) < 4.6; i++) c = FromHsl(h, s, l = Math.Max(0, Math.Min(1, l + (dark ? 0.01 : -0.01))));
            return c;
        }

        private static Color Turn(Color c, double degrees) { var (h, s, l) = ToHsl(c); return FromHsl((h + degrees + 360) % 360, s * 0.8, l); }
        private static double Apart(Color a, Color b) { double d = Math.Abs(ToHsl(a).H - ToHsl(b).H) % 360; return Math.Min(d, 360 - d); }

        public static (double H, double S, double L) ToHsl(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min, l = (max + min) / 2;
            if (d == 0) return (0, 0, l);
            double h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            return (h * 60, d / (1 - Math.Abs(2 * l - 1)), l);
        }

        public static Color FromHsl(double h, double s, double l)
        {
            double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
            double r, g, b;
            switch ((int)(h / 60) % 6) { case 0: (r, g, b) = (c, x, 0.0); break; case 1: (r, g, b) = (x, c, 0.0); break; case 2: (r, g, b) = (0.0, c, x); break; case 3: (r, g, b) = (0.0, x, c); break; case 4: (r, g, b) = (x, 0.0, c); break; default: (r, g, b) = (c, 0.0, x); break; }
            byte Part(double v) => (byte)Math.Round(255 * Math.Max(0, Math.Min(1, v + m)));
            return Color.FromRgb(Part(r), Part(g), Part(b));
        }
    }
}
