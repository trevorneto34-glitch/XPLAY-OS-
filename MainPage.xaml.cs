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

        private void ShowPanel(string page)
        {
            HomePanel.Visibility = Visibility.Collapsed;
            GamesPanel.Visibility = Visibility.Collapsed;
            SteamPanel.Visibility = Visibility.Collapsed;
            EpicPanel.Visibility = Visibility.Collapsed;
            GameSourcesPanel.Visibility = Visibility.Collapsed;
            LibraryPanel.Visibility = Visibility.Collapsed;
            SettingsPanel.Visibility = Visibility.Collapsed;

            SidebarOverlay.Visibility = Visibility.Collapsed;

            switch (page)
            {
                case "Home":
                    HomePanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Tela inicial";
                    break;

                case "Games":
                    GamesPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Meus jogos";
                    break;

                case "Steam":
                    SteamPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Área Steam";
                    break;

                case "Epic":
                    EpicPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Área Epic Games";
                    break;

                case "GameSources":
                    GameSourcesPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "XPLAY Game Sources";
                    break;

                case "Library":
                    LibraryPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Biblioteca";
                    break;

                case "Settings":
                    SettingsPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Configurações";
                    break;
            }
        }

        private void MenuToggle_Click(
            object sender,
            RoutedEventArgs e)
        {
            SidebarOverlay.Visibility =
                SidebarOverlay.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void CloseMenu_Click(
            object sender,
            RoutedEventArgs e)
        {
            SidebarOverlay.Visibility = Visibility.Collapsed;
        }

        private void Home_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Home");
        }

        private void Games_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Games");
        }

        private void Explore_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Games");
        }

        private void Steam_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Steam");
        }

        private void Epic_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Epic");
        }

        private void GameSources_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("GameSources");
        }

        private void Library_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Library");
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Settings");
        }
    }
}
