using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Navigation;
using Dreams.Controls;
using Dreams.Core;

namespace Dreams.Views
{
    /// <summary>The app, whether there is a newer one, and who made it.</summary>
    public partial class AboutPage : UserControl, IPage
    {
        public AboutPage()
        {
            InitializeComponent();
            Write();
            Colours();
            Look.LanguageChanged += Write;
            Look.ColorsChanged += Colours;
        }

        FrameworkElement IPage.Sheet => Sheet;
        private MainWindow Shell => (MainWindow)Window.GetWindow(this);

        private void Write()
        {
            VersionText.Text = Look.Text("Install_Version", "\u200E" + Program.VersionName + "\u200E");
            CodeMark.HorizontalAlignment = Look.Direction == FlowDirection.RightToLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right; // the outer side of the card
        }

        /// <summary>The cover melts into the card.</summary>
        private void Colours()
        {
            Color card = ((SolidColorBrush)FindResource("CardBrush")).Color, clear = Color.FromArgb(0, card.R, card.G, card.B);
            Fade.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(clear, 0.35), new GradientStop(card, 1) }, 90);
        }

        private async void Update_Click(object sender, RoutedEventArgs e)
        {
            UpdateButton.IsEnabled = false;
            Release found = null;
            bool asked = false;
            try { found = await Task.Run(() => Release.Newer(Program.VersionName)); asked = true; }
            catch (Exception ex) { Log.Error("Update", ex); }
            UpdateButton.IsEnabled = true;
            if (!asked) await Shell.Say(Look.Text("Update_Failed"), Look.Text("Update_FailedText"));
            else if (found == null) await Shell.Say(Look.Text("Update_None"), Look.Text("Update_NoneText", "\u200E" + Program.VersionName + "\u200E"));
            else if (await Shell.Ask(Look.Text("Update_New", "\u200E" + found.Version + "\u200E"), new TextBlock { Text = Look.Text("Update_NewText"), TextWrapping = TextWrapping.Wrap }, Look.Text("Update_Open"), "AccentButtonStyle", Look.Text("Cancel"))) Look.Open(Release.Page);
        }

        private void Go_Click(object sender, RoutedEventArgs e) => Look.Open((string)((Button)sender).Tag);
        private void Data_Click(object sender, RoutedEventArgs e) => Look.Open(Log.Folder);
        private void Open_Link(object sender, RequestNavigateEventArgs e) => Look.Open(e.Uri.AbsoluteUri);
    }
}
