using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using iNKORE.UI.WPF.Modern;
using Microsoft.Win32;

namespace Dreams
{
    /// <summary>What the user chose. Kept in the registry of the user.</summary>
    internal static class Settings
    {
        public const string Key = @"Software\Dreams Software Collection";

        public static string Language { get => Get("Language"); set => Set("Language", value); }
        public static string Theme { get => Get("Theme"); set => Set("Theme", value); }
        public static bool MenuFolded { get => Get("MenuFolded") == "1"; set => Set("MenuFolded", value ? "1" : "0"); }
        public static bool Motion { get => _motion ?? (_motion = Get("Motion") != "0").Value; set { _motion = value; Set("Motion", value ? "1" : "0"); } }
        private static bool? _motion;
        public static bool HideInstallCard { get => Get("HideInstallCard") == "1"; set => Set("HideInstallCard", value ? "1" : "0"); }

        public static void Clear()
        {
            Registry.CurrentUser.DeleteSubKeyTree(Key, false);
            System.Runtime.ProfileOptimization.StartProfile(null);
            try
            {
                // Only what the app wrote; the folder goes only if nothing else is in it
                foreach (var name in new[] { "log.txt", "history.txt", "start.profile" }) System.IO.File.Delete(System.IO.Path.Combine(Dreams.Core.Log.Folder, name));
                System.IO.Directory.Delete(Dreams.Core.Log.Folder);
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) { }
        }

        private static string Get(string name) { using (var key = Registry.CurrentUser.OpenSubKey(Key)) return key?.GetValue(name) as string ?? ""; }
        private static void Set(string name, string value) { using (var key = Registry.CurrentUser.CreateSubKey(Key)) key.SetValue(name, value); }
    }

    /// <summary>Colours, words and motion of the whole app.</summary>
    internal static class Look
    {
        public static readonly string[] Languages = { "ar", "en" };
        private static ResourceDictionary _colors, _words;

        public static event Action LanguageChanged;
        public static string Language { get; private set; }
        public static FlowDirection Direction => Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        /// <summary>No motion if Windows says so, or if there is no graphics card to draw it.</summary>
        public static bool CanMove => Settings.Motion && !_tooSlow && SystemParameters.ClientAreaAnimation && RenderCapability.Tier >> 16 > 0;

        private static bool _tooSlow;
        private static int _slowTimes;

        /// <summary>
        /// Watches the frames of one motion. If a computer cannot keep up three times in a row, motion goes off until the app is opened again:
        /// a clean jump is easier on the eye, and on the computer, than a motion in pieces.
        /// </summary>
        public static void Watch(int milliseconds)
        {
#if !MEASURE
            if (!CanMove) return;
            int frames = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            EventHandler tick = null;
            tick = (s, e) =>
            {
                frames++;
                if (clock.ElapsedMilliseconds < milliseconds) return;
                CompositionTarget.Rendering -= tick;
                _slowTimes = clock.Elapsed.TotalMilliseconds / frames > 45 ? _slowTimes + 1 : 0;
                if (_slowTimes < 3 || _tooSlow) return;
                _tooSlow = true;
                Core.Log.Write("Motion is off: this computer drew " + frames + " frames in " + clock.ElapsedMilliseconds + " ms.");
            };
            CompositionTarget.Rendering += tick;
#endif
        }

        public static void Start()
        {
            ThemeManager.Current.ActualApplicationThemeChanged += (s, e) => SetColors();
            SetTheme(Program.Option("--theme") ?? Settings.Theme);
            SetColors();
            string language = Program.Option("--lang") ?? Settings.Language;
            SetLanguage(Languages.Contains(language) ? language : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar" ? "ar" : "en");
        }

        public static void SetTheme(string theme) =>
            ThemeManager.Current.ApplicationTheme = theme == "dark" ? ApplicationTheme.Dark : theme == "light" ? ApplicationTheme.Light : (ApplicationTheme?)null;

        public static void SetLanguage(string language)
        {
            Language = language;
            Swap(ref _words, $"Lang/{language}.xaml");
            LanguageChanged?.Invoke();
        }

        private static void SetColors()
        {
            bool dark = ThemeManager.Current.ActualApplicationTheme == ApplicationTheme.Dark;
            Swap(ref _colors, dark ? "Themes/Dark.xaml" : "Themes/Light.xaml");
            var accent = ((SolidColorBrush)_colors["BrandBrush"]).Color;
            if (ThemeManager.Current.AccentColor != accent) ThemeManager.Current.AccentColor = accent;
        }

        private static void Swap(ref ResourceDictionary old, string source)
        {
            var all = Application.Current.Resources.MergedDictionaries;
            var fresh = new ResourceDictionary { Source = new Uri("pack://application:,,,/" + source) };
            all.Add(fresh); // first in, then out: nothing is missing in between
            if (old != null) all.Remove(old);
            old = fresh;
        }

        public static string Text(string key) => Application.Current.TryFindResource(key) as string ?? key;
        public static string Text(string key, params object[] values) => string.Format(CultureInfo.InvariantCulture, Text(key), values);

        private static readonly IEasingFunction Ease = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
        private static IEasingFunction Frozen(CubicEase ease) { ease.Freeze(); return ease; }

        /// <summary>
        /// The one way anything moves here: from where it is now to where it should be, so a second press in the middle turns it round softly.
        /// The value itself is set at once, and without motion that is all that happens.
        /// </summary>
        public static void Move<T>(T what, DependencyProperty property, double to, int milliseconds, bool pixels = false) where T : DependencyObject, IAnimatable
        {
            double from = (double)what.GetValue(property);
            what.BeginAnimation(property, null);
            what.SetValue(property, to);
            if (milliseconds == 0 || !CanMove || double.IsNaN(from) || from == to) return;
            var ease = pixels ? new PixelEase { Steps = Math.Max(1, Math.Round(Math.Abs(to - from) * Scale)), EasingMode = EasingMode.EaseIn } : Ease;
            what.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        }

        /// <summary>The same slowing down, but only on whole pixels: letters between two pixels change their shape in every frame.</summary>
        private sealed class PixelEase : EasingFunctionBase
        {
            public double Steps;
            protected override double EaseInCore(double time) => Math.Round((1 - Math.Pow(1 - time, 3)) * Steps) / Steps;
            protected override Freezable CreateInstanceCore() => new PixelEase();
            protected override void CloneCore(Freezable source) { base.CloneCore(source); Steps = ((PixelEase)source).Steps; }
            protected override void CloneCurrentValueCore(Freezable source) { base.CloneCurrentValueCore(source); Steps = ((PixelEase)source).Steps; }
            protected override void GetAsFrozenCore(Freezable source) { base.GetAsFrozenCore(source); Steps = ((PixelEase)source).Steps; }
            protected override void GetCurrentValueAsFrozenCore(Freezable source) { base.GetCurrentValueAsFrozenCore(source); Steps = ((PixelEase)source).Steps; }
        }

        /// <summary>Pixels of the screen in one unit of the page. The window keeps it right.</summary>
        public static double Scale { get; set; } = 1;
        /// <summary>A size in the unit that suits it. The marks keep number and unit together inside Arabic.</summary>
        public static string Size(long bytes)
        {
            string[] units = { "KB", "MB", "GB", "TB" };
            double n = bytes / 1024.0; int u = 0;
            while (n >= 1000 && u < units.Length - 1) { n /= 1024; u++; }
            return "\u200E" + (n > 0 && n < 1 ? 1 : n).ToString(n >= 100 || u == 0 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture) + "\u00A0" + units[u] + "\u200E";
        }

        public static double Pixel(double value) => Math.Round(value * Scale) / Scale;

        /// <summary>A page comes in: a short fade and eight pixels up. It starts after the page has its layout, so the first frames are not lost.</summary>
        public static void Enter(FrameworkElement page)
        {
            if (!CanMove) return;
            if (!(page.RenderTransform is TranslateTransform shift) || shift.IsFrozen) page.RenderTransform = shift = new TranslateTransform();
            page.BeginAnimation(UIElement.OpacityProperty, null);
            page.Opacity = 0;
            page.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                shift.BeginAnimation(TranslateTransform.YProperty, null);
                shift.Y = 8;
                Move(page, UIElement.OpacityProperty, 1, 160);
                Move(shift, TranslateTransform.YProperty, 0, 160, true);
            }));
        }
    }
}
