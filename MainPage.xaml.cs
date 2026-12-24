using System;
using System.Globalization;
using Windows.Data.Json;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI;
using Windows.UI.Text;
using Windows.Web.Http;
using Windows.System;

namespace XPLAY_OS
{
    public sealed partial class MainPage : Page
    {
        private bool _steamCatalogLoaded = false;
        private bool _steamCatalogLoading = false;

        private StackPanel _steamContent;
        private TextBlock _steamStatus;

        public MainPage()
        {
            this.InitializeComponent();
            Loaded += MainPage_Loaded;
        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            await RefreshGameLibraryAsync();
        }

        private async void AddGame_Click(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            if (button != null) button.IsEnabled = false;

            GamesStatusText.Text = "Selecione um executável .EXE...";
            try
            {
                GameEntry imported = await GameLibraryService.ImportExecutableAsync();
                if (imported == null)
                {
                    GamesStatusText.Text = "Importação cancelada.";
                    return;
                }

                GamesStatusText.Text = "Pasta do jogo importada: " + imported.Name;
                await RefreshGameLibraryAsync();
            }
            catch (Exception ex)
            {
                GamesStatusText.Text = "Não foi possível importar o jogo: " + ex.Message;
            }
            finally
            {
                if (button != null) button.IsEnabled = true;
            }
        }

        private async System.Threading.Tasks.Task RefreshGameLibraryAsync()
        {
            var games = await GameLibraryService.GetGamesAsync();
            GamesListPanel.Children.Clear();

            if (games.Count == 0)
            {
                GamesListPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhum executável adicionado ainda.",
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 145, 161, 186)),
                    FontSize = 13,
                    Margin = new Thickness(0, 4, 0, 4)
                });
                return;
            }

            foreach (GameEntry game in games)
            {
                Border card = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(255, 20, 34, 54)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(255, 42, 65, 91)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12)
                };

                StackPanel details = new StackPanel();
                details.Children.Add(new TextBlock
                {
                    Text = game.Name,
                    Foreground = new SolidColorBrush(Colors.White),
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                });
                details.Children.Add(new TextBlock
                {
                    Text = "Pasta e dependências copiadas • execução ainda em integração",
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 110, 205, 235)),
                    FontSize = 12,
                    Margin = new Thickness(0, 4, 0, 0)
                });
                card.Child = details;
                GamesListPanel.Children.Add(card);
            }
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
                    StatusText.Text = "Catálogo Steam";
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
            object sender, RoutedEventArgs e)
        {
            SidebarOverlay.Visibility =
                SidebarOverlay.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void CloseMenu_Click(
            object sender, RoutedEventArgs e)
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

        private async void Steam_Click(
            object sender, RoutedEventArgs e)
        {
            ShowPanel("Steam");

            if (!_steamCatalogLoaded)
                await LoadSteamCatalogAsync();
        }

        private async void RefreshSteam_Click(
            object sender, RoutedEventArgs e)
        {
            await LoadSteamCatalogAsync();
        }

        private void Epic_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("Epic");
        }

        private void GameSources_Click(
            object sender, RoutedEventArgs e)
        {
            ShowPanel("GameSources");
        }

        private void Library_Click(
            object sender, RoutedEventArgs e)
        {
            ShowPanel("Library");
        }

        private void Settings_Click(
            object sender, RoutedEventArgs e)
        {
            ShowPanel("Settings");
        }

        private void PrepareSteamInterface()
        {
            SteamPanel.Children.Clear();

            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility =
                    ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility =
                    ScrollBarVisibility.Disabled
            };

            _steamContent = new StackPanel
            {
                Margin = new Thickness(12, 10, 12, 25)
            };

            TextBlock title = new TextBlock
            {
                Text = "STEAM",
                Foreground = new SolidColorBrush(
                    Colors.White),
                FontSize = 36,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 5, 0, 3)
            };

            TextBlock subtitle = new TextBlock
            {
                Text = "EXPLORE O UNIVERSO DOS JOGOS",
                Foreground = new SolidColorBrush(
                    Color.FromArgb(255, 25, 181, 254)),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 18)
            };

            Border hero = new Border
            {
                Background = new SolidColorBrush(
                    Color.FromArgb(255, 23, 36, 58)),
                CornerRadius = new CornerRadius(16),
                BorderBrush = new SolidColorBrush(
                    Color.FromArgb(255, 52, 75, 104)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 18)
            };

            StackPanel heroContent = new StackPanel();

            heroContent.Children.Add(new TextBlock
            {
                Text = "XPLAY GAME STORE",
                Foreground = new SolidColorBrush(
                    Color.FromArgb(255, 25, 181, 254)),
                FontSize = 12,
                FontWeight = FontWeights.Bold
            });

            heroContent.Children.Add(new TextBlock
            {
                Text = "Descubra seu próximo jogo.",
                Foreground = new SolidColorBrush(
                    Colors.White),
                FontSize = 25,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 8)
            });

            heroContent.Children.Add(new TextBlock
            {
                Text = "Explore jogos populares, novidades e ofertas da loja Steam.",
                Foreground = new SolidColorBrush(
                    Color.FromArgb(255, 176, 192, 213)),
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap
            });

            hero.Child = heroContent;

            _steamStatus = new TextBlock
            {
                Text = "Preparando catálogo...",
                Foreground = new SolidColorBrush(
                    Color.FromArgb(255, 175, 201, 232)),
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 12)
            };

            Button refresh = new Button
            {
                Content = "ATUALIZAR CATÁLOGO",
                Background = new SolidColorBrush(
                    Color.FromArgb(255, 25, 181, 254)),
                Foreground = new SolidColorBrush(
                    Colors.White),
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(16, 10, 16, 10),
                Margin = new Thickness(0, 0, 0, 18)
            };

            refresh.Click += RefreshSteam_Click;

            _steamContent.Children.Add(title);
            _steamContent.Children.Add(subtitle);
            _steamContent.Children.Add(hero);
            _steamContent.Children.Add(_steamStatus);
            _steamContent.Children.Add(refresh);

            scroll.Content = _steamContent;
            SteamPanel.Children.Add(scroll);
        }

        private async System.Threading.Tasks.Task LoadSteamCatalogAsync()
        {
            if (_steamCatalogLoading)
                return;

            _steamCatalogLoading = true;

            try
            {
                if (_steamContent == null)
                    PrepareSteamInterface();

                _steamStatus.Text =
                    "Conectando à loja Steam...";

                _steamCatalogLoaded = false;

                HttpClient client = new HttpClient();

                string url =
                    "https://store.steampowered.com/api/featuredcategories/?cc=br&l=brazilian";

                string response =
                    await client.GetStringAsync(new Uri(url));

                JsonObject root = JsonObject.Parse(response);

                AddSteamCategory(
                    root,
                    "top_sellers",
                    "MAIS VENDIDOS");

                AddSteamCategory(
                    root,
                    "new_releases",
                    "LANÇAMENTOS");

                AddSteamCategory(
                    root,
                    "specials",
                    "OFERTAS ESPECIAIS");

                _steamStatus.Text =
                    "Catálogo atualizado com dados da Steam.";

                _steamCatalogLoaded = true;
            }
            catch (Exception ex)
            {
                if (_steamContent == null)
                    PrepareSteamInterface();

                _steamStatus.Text =
                    "Não foi possível carregar a Steam. Verifique a conexão e tente novamente.";

                TextBlock error = new TextBlock
                {
                    Text = ex.Message,
                    Foreground = new SolidColorBrush(
                        Color.FromArgb(255, 255, 150, 150)),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 5, 0, 15)
                };

                _steamContent.Children.Add(error);
            }
            finally
            {
                _steamCatalogLoading = false;
            }
        }

        private void AddSteamCategory(
            JsonObject root,
            string categoryKey,
            string categoryTitle)
        {
            if (!root.ContainsKey(categoryKey))
                return;

            JsonObject category =
                root.GetNamedObject(categoryKey);

            if (!category.ContainsKey("items"))
                return;

            JsonArray items =
                category.GetNamedArray("items");

            if (items.Count == 0)
                return;

            TextBlock heading = new TextBlock
            {
                Text = categoryTitle,
                Foreground = new SolidColorBrush(
                    Color.FromArgb(255, 25, 181, 254)),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 18, 0, 12)
            };

            _steamContent.Children.Add(heading);

            foreach (IJsonValue value in items)
            {
                if (value.ValueType != JsonValueType.Object)
                    continue;

                JsonObject game = value.GetObject();

                string name = ReadString(game, "name");
                string imageUrl = ReadString(game, "header_image");
                string appId = ReadString(game, "id");

                if (string.IsNullOrWhiteSpace(name))
                    continue;

                Border card = new Border
                {
                    Background = new SolidColorBrush(
                        Color.FromArgb(255, 17, 26, 43)),
                    BorderBrush = new SolidColorBrush(
                        Color.FromArgb(255, 43, 62, 88)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(12),
                    Margin = new Thickness(0, 0, 0, 12)
                };

                StackPanel content = new StackPanel();

                if (!string.IsNullOrWhiteSpace(imageUrl))
                {
                    Image image = new Image
                    {
                        Height = 150,
                        Stretch = Stretch.UniformToFill,
                        HorizontalAlignment =
                            HorizontalAlignment.Stretch
                    };

                    try
                    {
                        image.Source = new BitmapImage(
                            new Uri(imageUrl));
                    }
                    catch
                    {
                    }

                    content.Children.Add(image);
                }

                content.Children.Add(new TextBlock
                {
                    Text = name,
                    Foreground = new SolidColorBrush(
                        Colors.White),
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 10, 0, 5)
                });

                string price = ReadPrice(game);
                string discount = ReadString(
                    game, "discount_percent");

                if (!string.IsNullOrWhiteSpace(price))
                {
                    content.Children.Add(new TextBlock
                    {
                        Text = price,
                        Foreground = new SolidColorBrush(
                            Color.FromArgb(255, 127, 255, 224)),
                        FontSize = 16,
                        FontWeight = FontWeights.Bold,
                        Margin = new Thickness(0, 3, 0, 5)
                    });
                }

                if (!string.IsNullOrWhiteSpace(discount) &&
                    discount != "0")
                {
                    content.Children.Add(new TextBlock
                    {
                        Text = "Desconto: " + discount + "%",
                        Foreground = new SolidColorBrush(
                            Color.FromArgb(255, 255, 190, 90)),
                        FontSize = 13,
                        Margin = new Thickness(0, 0, 0, 8)
                    });
                }

                Button openButton = new Button
                {
                    Content = "VER NA STEAM",
                    Background = new SolidColorBrush(
                        Color.FromArgb(255, 25, 181, 254)),
                    Foreground = new SolidColorBrush(
                        Colors.White),
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment =
                        HorizontalAlignment.Stretch,
                    Margin = new Thickness(0, 8, 0, 0),
                    Padding = new Thickness(12, 8, 12, 8)
                };

                string selectedAppId = appId;

                openButton.Click += async (sender, args) =>
                {
                    if (!string.IsNullOrWhiteSpace(selectedAppId))
                    {
                        await Launcher.LaunchUriAsync(
                            new Uri(
                                "https://store.steampowered.com/app/" +
                                selectedAppId + "/"));
                    }
                };

                content.Children.Add(openButton);

                card.Child = content;
                _steamContent.Children.Add(card);
            }
        }

        private string ReadString(
            JsonObject obj,
            string key)
        {
            if (!obj.ContainsKey(key))
                return "";

            IJsonValue value = obj.GetNamedValue(key);

            if (value.ValueType == JsonValueType.String)
                return value.GetString();

            if (value.ValueType == JsonValueType.Number)
                return value.GetNumber().ToString(
                    CultureInfo.InvariantCulture);

            return "";
        }

        private string ReadPrice(JsonObject game)
        {
            if (!game.ContainsKey("final_price"))
                return "";

            IJsonValue priceValue =
                game.GetNamedValue("final_price");

            if (priceValue.ValueType != JsonValueType.Number)
                return "";

            double cents = priceValue.GetNumber();

            if (cents <= 0)
                return "Gratuito";

            double reais = cents / 100.0;

            return reais.ToString(
                "C2",
                new CultureInfo("pt-BR"));
        }
    }
}
