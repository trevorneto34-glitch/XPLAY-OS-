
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
            ResultadoText.Text = "Selecionando arquivo...";

            var picker = new FileOpenPicker();
            picker.ViewMode = PickerViewMode.List;
            picker.SuggestedStartLocation =
                PickerLocationId.Downloads;

            picker.FileTypeFilter.Add(".exe");

            StorageFile file =
                await picker.PickSingleFileAsync();

            if (file == null)
            {
                ResultadoText.Text =
                    "Nenhum arquivo selecionado.";
                return;
            }

            try
            {
                using (var stream = await file.OpenReadAsync())
                using (var netStream = stream.AsStreamForRead())
                {
                    var resultado =
                        PeHeaderReader.Read(netStream);

                    ResultadoText.Text =
                        "Arquivo: " + file.Name + "\n" +
                        "Arquitetura: " +
                        resultado.Architecture + "\n" +
                        "Formato: " +
                        (resultado.Is64Bit ? "PE32+" : "PE32") + "\n" +
                        "É DLL: " + resultado.IsDll + "\n\n" +
                        "Análise PE concluída.\n" +
                        "Compatibilidade ainda não verificada.";
                }
            }
            catch (Exception ex)
            {
                ResultadoText.Text =
                    "Erro na análise: " + ex.Message;
            }
        }
    }
}
