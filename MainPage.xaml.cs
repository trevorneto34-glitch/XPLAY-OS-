
using System;
using System.IO;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using CloudPlayX.Runtime;

namespace CloudPlayX
{
    public sealed partial class MainPage : Page
    {
        public MainPage()
        {
            this.InitializeComponent();
        }

        private async void VerificarCompatibilidade_Click(
            object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker();

            picker.ViewMode = PickerViewMode.List;
            picker.SuggestedStartLocation =
                PickerLocationId.Downloads;

            picker.FileTypeFilter.Add(".exe");

            StorageFile file = await picker.PickSingleFileAsync();

            if (file == null)
                return;

            try
            {
                using (var stream = await file.OpenStreamForReadAsync())
                {
                    var resultado = PeHeaderReader.Read(stream);

                    ResultadoText.Text =
                        "Arquivo: " + file.Name + "\n" +
                        "Arquitetura: " + resultado.Architecture + "\n" +
                        "Formato: " +
                        (resultado.Is64Bit ? "PE32+" : "PE32") + "\n" +
                        "É DLL: " + resultado.IsDll + "\n" +
                        "Análise PE concluída.\n" +
                        "Compatibilidade ainda não verificada.";
                }
            }
            catch (Exception ex)
            {
                ResultadoText.Text =
                    "Não foi possível analisar o arquivo: " +
                    ex.Message;
            }
        }
    }
}
