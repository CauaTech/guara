using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Guara.Gui.Telas;

/// <summary>
/// Tela "Apoiar": Pix, faixas de apoio mensal, transparência de custos e
/// formas de ajudar sem dinheiro. Segue o tom do kit de marca — sem chantagem
/// e sem prometer proteção extra a quem apoia. Os dados ficam em <see cref="Apoio"/>.
/// </summary>
public partial class TelaApoiar : UserControl, IAtualizavel
{
    public TelaApoiar()
    {
        InitializeComponent();
        listaFaixas.ItemsSource = Apoio.Faixas;
        listaCustos.ItemsSource = Apoio.Custos;
        listaAjuda.ItemsSource = Apoio.SemDinheiro;
    }

    public void Atualizar()
    {
        var pixPendente = Apoio.NaoConfigurado(Apoio.ChavePix);
        txtPix.Text = pixPendente ? "chave Pix ainda não configurada" : Apoio.ChavePix;
        btnCopiarPix.IsEnabled = !pixPendente;

        btnPagina.IsEnabled = !Apoio.NaoConfigurado(Apoio.PaginaApoio);
        txtContato.Text = Apoio.NaoConfigurado(Apoio.EmailContato)
            ? ""
            : $"Empresas e ONGs: {Apoio.EmailContato}";

        avisoConfig.Visibility = Apoio.FaltaConfigurar ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CopiarPix_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(Apoio.ChavePix);
            btnCopiarPix.Content = "Chave copiada";
        }
        catch
        {
            // A área de transferência pode estar presa por outro programa.
            btnCopiarPix.Content = "Não consegui copiar";
        }
    }

    private void Apoiar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string link }) Abrir(link);
    }

    private void AbrirPagina_Click(object sender, RoutedEventArgs e) => Abrir(Apoio.PaginaApoio);

    private static void Abrir(string destino)
    {
        if (Apoio.NaoConfigurado(destino))
        {
            MessageBox.Show(
                "Este link ainda não foi configurado. Preencha os dados de apoio em Guara.Gui/Apoio.cs.",
                "Guará", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(destino) { UseShellExecute = true });
        }
        catch
        {
            MessageBox.Show($"Não consegui abrir o navegador. O endereço é:\n{destino}", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
