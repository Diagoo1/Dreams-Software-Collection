using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Dreams.Core;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace Dreams.Controls
{
    /// <summary>A card that follows the language and what was done with administrator rights.</summary>
    public abstract class LiveCard : RowCard
    {
        protected static MainWindow Shell => (MainWindow)Application.Current.MainWindow;

        protected LiveCard(FontIconData icon)
        {
            Icon = icon;
            Loaded += (s, e) => { Draw(); Look.LanguageChanged += Draw; Shell.StateChangedByAdmin += Draw; };
            Unloaded += (s, e) => { Look.LanguageChanged -= Draw; Shell.StateChangedByAdmin -= Draw; };
        }

        protected abstract void Draw();

        protected static Button Press(string key, System.Action action, bool main = false)
        {
            var button = new Button { Content = Look.Text(key), Margin = new Thickness(8, 0, 0, 0) };
            if (main) button.SetResourceReference(StyleProperty, "AccentButtonStyle");
            button.Click += (s, e) => action();
            return button;
        }

        protected static StackPanel Row(params UIElement[] parts)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var part in parts) row.Children.Add(part);
            return row;
        }
    }

    public sealed class AdminCard : LiveCard
    {
        public AdminCard() : base(SegoeFluentIcons.Shield) { }

        protected override void Draw()
        {
            bool open = App.Admin.IsOpen;
            Header = Look.Text("Admin_Title");
            Description = Look.Text(open ? "Admin_On" : "Admin_Off");
            Action = open ? (object)new TextBlock { Text = Look.Text("Admin_Granted"), FontWeight = FontWeights.SemiBold } : Press("Admin_Ask", async () => await Shell.RunAdmin(AdminTask.Hello));
        }
    }

    public sealed class InstallCard : LiveCard
    {
        private bool _done;

        /// <summary>On the first page it can be put away; in Settings it always stays.</summary>
        public bool CanHide { get; set; }

        public InstallCard() : base(SegoeFluentIcons.Download) { }

        protected override void Draw()
        {
            var place = InstallPlace.Machine;
            bool installed = Installer.IsInstalled(place), here = Installer.RunsFrom(place, Program.Exe);
            Visibility = CanHide && !_done && (installed || Settings.HideInstallCard) ? Visibility.Collapsed : Visibility.Visible;

            if (_done && installed)
            {
                Header = Look.Text("Install_Done");
                Description = Look.Text("Install_DoneText");
                Action = Press("Install_Open", OpenInstalled, true);
            }
            else if (installed)
            {
                Header = Look.Text("Install_Here");
                Description = Look.Text("Install_Version", Installer.Version(place));
                var remove = Press("Uninstall_Button", () => Shell.AskUninstall());
                Action = here ? Row(remove) : Row(remove, Press("Install_Update", () => Install(false), true));
            }
            else
            {
                Header = Look.Text("Install_Title");
                Description = Look.Text("Install_Text");
                var desktop = new CheckBox { Content = Look.Text("Install_Desktop"), VerticalAlignment = VerticalAlignment.Center };
                var row = Row(desktop);
                if (CanHide) row.Children.Add(Press("Install_Later", () => { Settings.HideInstallCard = true; Draw(); }));
                row.Children.Add(Press("Install_Button", () => Install(desktop.IsChecked == true), true));
                Action = row;
            }
        }

        private async void Install(bool desktop)
        {
            _done = await Shell.RunAdmin(desktop ? AdminTask.InstallWithDesktop : AdminTask.Install);
            Draw();
        }

        private static void OpenInstalled()
        {
            Process.Start(new ProcessStartInfo(InstallPlace.Machine.Exe, "--wait " + Process.GetCurrentProcess().Id) { UseShellExecute = true })?.Dispose();
            Shell.Close();
        }
    }
}
