using System.Diagnostics;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Navigation;

namespace Dreams.Views
{
    public partial class SettingsPage : UserControl, Controls.IPage
    {
        private readonly bool _ready;

        public SettingsPage()
        {
            InitializeComponent();
            Choose(ThemeBox, Settings.Theme);
            Choose(LanguageBox, Look.Language);
            ShowVersion();
            Look.LanguageChanged += ShowVersion;
            MotionSwitch.Show(Settings.Motion);
            MotionSwitch.Asked = on => { Settings.Motion = on; return System.Threading.Tasks.Task.FromResult(true); };
            _ready = true;
        }

        System.Windows.FrameworkElement Controls.IPage.Sheet => Sheet;
        private void ShowVersion() => VersionText.Text = Look.Text("Install_Version", "\u200E" + Program.VersionName + "\u200E");
        private static void Choose(ComboBox box, string tag) => box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == tag) ?? box.Items[0];
        private static string Chosen(ComboBox box) => (string)((ComboBoxItem)box.SelectedItem).Tag;

        private void Theme_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!_ready) return;
            Look.SetTheme(Settings.Theme = Chosen(ThemeBox));
        }

        private void Language_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!_ready) return;
            Look.SetLanguage(Settings.Language = Chosen(LanguageBox));
        }

        private void Open_Link(object sender, RequestNavigateEventArgs e) => Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
    }
}
