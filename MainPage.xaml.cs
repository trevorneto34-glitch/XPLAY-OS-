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

        private StackPanel _hydraContent;
        private TextBlock _hydraStatus;
        private bool _hydraLoading = false;

        private void PrepareHydraInterface()
        {
            GameSourcesPanel.Children.Clear();

            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            _hydraContent = new StackPanel
            {
                Margin = new Thickness(12, 10, 12, 25)
            };

            _hydraContent.Children.Add(new TextBlock
            {
                Text = "GAMES ZOOCERS  /  HYDRA LIBRARY",
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 8)
            });

            _hydraStatus = new TextBlock
            {
                Text = "Pronto para carregar as fontes da Hydra Library.",
                Foreground = new SolidColorBrush(Color.FromArgb(255, 175, 201, 232)),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            _hydraContent.Children.Add(_hydraStatus);

            Button refresh = new Button
            {
                Content = "ATUALIZAR FONTES HYDRA",
                Background = new SolidColorBrush(Color.FromArgb(255, 25, 181, 254)),
                Foreground = new SolidColorBrush(Colors.White),
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(16, 10, 16, 10),
                Margin = new Thickness(0, 0, 0, 15)
            };
            refresh.Click += async (sender, args) => await LoadHydraSourcesAsync();
            _hydraContent.Children.Add(refresh);

            scroll.Content = _hydraContent;
            GameSourcesPanel.Children.Add(scroll);
        }

        private async void GameSources_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel("GameSources");
            if (_hydraContent == null)
                PrepareHydraInterface();

            if (_hydraContent.Children.Count <= 2)
                await LoadHydraSourcesAsync();
        }

        private async System.Threading.Tasks.Task LoadHydraSourcesAsync()
        {
            if (_hydraLoading)
                return;

            _hydraLoading = true;
            try
            {
                if (_hydraContent == null)
                    PrepareHydraInterface();

                _hydraStatus.Text = "Consultando o catálogo oficial de fontes da Hydra Library...";
                RemoveHydraDynamicItems();

                using (HttpClient client = new HttpClient())
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("XPLAY-OS/2.0");
                    string response = await client.GetStringAsync(
                        new Uri("https://api.hydralibrary.com/sources?page=1&limit=100"));

                    JsonObject root = JsonObject.Parse(response);
                    if (!root.ContainsKey("sources") ||
                        root.GetNamedValue("sources").ValueType != JsonValueType.Array)
                    {
                        _hydraStatus.Text = "A API respondeu, mas não retornou a lista 'sources' esperada.";
                        return;
                    }

                    JsonArray sources = root.GetNamedArray("sources");
                    int shown = 0;

                    foreach (IJsonValue item in sources)
                    {
                        if (item.ValueType != JsonValueType.Object)
                            continue;

                        JsonObject source = item.GetObject();
                        string name = GetJsonString(source, "title");
                        if (string.IsNullOrWhiteSpace(name))
                            name = GetJsonString(source, "name");
                        string url = GetJsonString(source, "url");

                        if (string.IsNullOrWhiteSpace(url) ||
                            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                            !url.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                            continue;

                        AddHydraSourceCard(name, url, source);
                        shown++;
                    }

                    _hydraStatus.Text = "Fontes recebidas da Hydra Library: " +
                        shown.ToString(CultureInfo.InvariantCulture) +
                        ". Selecione uma fonte para carregar os jogos.";
                }
            }
            catch (Exception ex)
            {
                _hydraStatus.Text = "Falha ao consultar Hydra Library: " + ex.Message;
            }
            finally
            {
                _hydraLoading = false;
            }
        }

        private void RemoveHydraDynamicItems()
        {
            if (_hydraContent == null)
                return;

            while (_hydraContent.Children.Count > 2)
                _hydraContent.Children.RemoveAt(2);
        }

        private void AddHydraSourceCard(string name, string url, JsonObject source)
        {
            if (string.IsNullOrWhiteSpace(name))
                name = "Fonte Hydra";

            Border card = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(255, 17, 26, 43)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(255, 43, 62, 88)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(15),
                Margin = new Thickness(0, 0, 0, 10)
            };

            StackPanel body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = name,
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap
            });

            string status = "";
            if (source.ContainsKey("status") &&
                source.GetNamedValue("status").ValueType == JsonValueType.Array)
            {
                JsonArray statuses = source.GetNamedArray("status");
                foreach (IJsonValue statusValue in statuses)
                {
                    if (statusValue.ValueType == JsonValueType.String)
                    {
                        if (status.Length > 0) status += " • ";
                        status += statusValue.GetString();
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                body.Children.Add(new TextBlock
                {
                    Text = status,
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 145, 161, 186)),
                    FontSize = 12,
                    Margin = new Thickness(0, 5, 0, 5),
                    TextWrapping = TextWrapping.Wrap
                });
            }

            Button open = new Button
            {
                Content = "CARREGAR JOGOS DESTA FONTE",
                Background = new SolidColorBrush(Color.FromArgb(255, 25, 181, 254)),
                Foreground = new SolidColorBrush(Colors.White),
                Padding = new Thickness(13, 8, 13, 8),
                Margin = new Thickness(0, 10, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            string selectedName = name;
            string selectedUrl = url;
            open.Click += async (sender, args) =>
                await LoadHydraGamesAsync(selectedName, selectedUrl);

            body.Children.Add(open);
            card.Child = body;
            _hydraContent.Children.Add(card);
        }

        private async System.Threading.Tasks.Task LoadHydraGamesAsync(string sourceName, string sourceUrl)
        {
            try
            {
                _hydraStatus.Text = "Lendo o JSON da fonte: " + sourceName;
                RemoveHydraDynamicItems();

                using (HttpClient client = new HttpClient())
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("XPLAY-OS/2.0");
                    string response = await client.GetStringAsync(new Uri(sourceUrl));
                    JsonObject root = JsonObject.Parse(response);

                    string jsonName = GetJsonString(root, "name");
                    if (string.IsNullOrWhiteSpace(jsonName))
                        jsonName = sourceName;

                    if (!root.ContainsKey("downloads") ||
                        root.GetNamedValue("downloads").ValueType != JsonValueType.Array)
                    {
                        _hydraStatus.Text = "O JSON foi aberto, mas não contém a lista 'downloads' no formato Hydra.";
                        return;
                    }

                    JsonArray downloads = root.GetNamedArray("downloads");
                    int shown = 0;

                    _hydraContent.Children.Add(new TextBlock
                    {
                        Text = jsonName + "  •  " + downloads.Count.ToString(CultureInfo.InvariantCulture) + " entradas",
                        Foreground = new SolidColorBrush(Color.FromArgb(255, 77, 217, 255)),
                        FontSize = 18,
                        FontWeight = FontWeights.Bold,
                        Margin = new Thickness(0, 12, 0, 12),
                        TextWrapping = TextWrapping.Wrap
                    });

                    foreach (IJsonValue item in downloads)
                    {
                        if (item.ValueType != JsonValueType.Object)
                            continue;

                        JsonObject game = item.GetObject();
                        string title = GetJsonString(game, "title");
                        if (string.IsNullOrWhiteSpace(title))
                            continue;

                        string size = GetJsonString(game, "fileSize");
                        string date = GetJsonString(game, "uploadDate");

                        Border gameCard = new Border
                        {
                            Background = new SolidColorBrush(Color.FromArgb(255, 17, 26, 43)),
                            BorderBrush = new SolidColorBrush(Color.FromArgb(255, 43, 62, 88)),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(12),
                            Padding = new Thickness(14),
                            Margin = new Thickness(0, 0, 0, 10)
                        };

                        StackPanel gameBody = new StackPanel();
                        gameBody.Children.Add(new TextBlock
                        {
                            Text = title,
                            Foreground = new SolidColorBrush(Colors.White),
                            FontSize = 16,
                            FontWeight = FontWeights.Bold,
                            TextWrapping = TextWrapping.Wrap
                        });

                        string metadata = size;
                        if (!string.IsNullOrWhiteSpace(date))
                            metadata += (metadata.Length > 0 ? " • " : "") + date;

                        if (!string.IsNullOrWhiteSpace(metadata))
                        {
                            gameBody.Children.Add(new TextBlock
                            {
                                Text = metadata,
                                Foreground = new SolidColorBrush(Color.FromArgb(255, 145, 161, 186)),
                                FontSize = 12,
                                Margin = new Thickness(0, 5, 0, 8)
                            });
                        }

                        if (game.ContainsKey("uris") &&
                            game.GetNamedValue("uris").ValueType == JsonValueType.Array)
                        {
                            JsonArray uris = game.GetNamedArray("uris");
                            foreach (IJsonValue uriValue in uris)
                            {
                                if (uriValue.ValueType != JsonValueType.String)
                                    continue;

                                string downloadUri = uriValue.GetString();
                                if (string.IsNullOrWhiteSpace(downloadUri))
                                    continue;

                                Button linkButton = new Button
                                {
                                    Content = "ABRIR LINK DE DOWNLOAD",
                                    Background = new SolidColorBrush(Color.FromArgb(255, 30, 91, 76)),
                                    Foreground = new SolidColorBrush(Colors.White),
                                    Padding = new Thickness(12, 8, 12, 8),
                                    Margin = new Thickness(0, 5, 0, 0),
                                    HorizontalAlignment = HorizontalAlignment.Stretch
                                };

                                string selectedUri = downloadUri;
                                linkButton.Click += async (sender, args) =>
                                {
                                    Uri parsed;
                                    if (Uri.TryCreate(selectedUri, UriKind.Absolute, out parsed) &&
                                        (parsed.Scheme == "http" || parsed.Scheme == "https"))
                                    {
                                        await Launcher.LaunchUriAsync(parsed);
                                    }
                                    else
                                    {
                                        _hydraStatus.Text = "Este tipo de link não pode ser aberto diretamente pelo XPLAY OS: " + selectedUri;
                                    }
                                };
                                gameBody.Children.Add(linkButton);
                            }
                        }

                        gameCard.Child = gameBody;
                        _hydraContent.Children.Add(gameCard);
                        shown++;
                    }

                    _hydraStatus.Text = "JSON carregado: " + sourceName + ". Jogos listados: " +
                        shown.ToString(CultureInfo.InvariantCulture) +
                        ". Abrir um link ainda não instala nem executa o jogo.";
                }
            }
            catch (Exception ex)
            {
                _hydraStatus.Text = "Não foi possível ler o JSON da fonte: " + ex.Message;
            }
        }

        private string GetJsonString(JsonObject obj, string key)
        {
            if (!obj.ContainsKey(key))
                return "";

            IJsonValue value = obj.GetNamedValue(key);
            if (value.ValueType == JsonValueType.String)
                return value.GetString();
            if (value.ValueType == JsonValueType.Number)
                return value.GetNumber().ToString(CultureInfo.InvariantCulture);
            return "";
        }
    }
}
