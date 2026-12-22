using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace XPLAY_OS
{
    public sealed partial class MainPage : Page
    {
        public MainPage()
        {
            this.InitializeComponent();
        }

        private void Home_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "Bem-vindo à tela inicial do XPLAY-OS!";
        }

        private void Games_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "Área de jogos: biblioteca em desenvolvimento.";
        }

        private void Library_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "Sua biblioteca de jogos aparecerá aqui.";
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "Configurações do XPLAY-OS.";
        }
    }
}
