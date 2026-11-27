using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Sentinela.Gui.Telas;

public partial class TelaInicio : UserControl, IAtualizavel
{
    public TelaInicio() => InitializeComponent();

    public void Atualizar()
    {
        numAssinaturas.Text = Servico.Base.Total.ToString("N0");
        numQuarentena.Text = Servico.Quarentena.Listar().Count.ToString("N0");

        var estado = Servico.Estado;
        if (estado.UltimoScan is DateTime data)
        {
            txtUltimoScan.Text = data.ToString("dd/MM HH:mm");
            txtUltimoScanDetalhe.Text = $"{estado.UltimoTotalArquivos:N0} arquivos, {estado.UltimoTotalAmeacas} ameaça(s)";
        }
        else
        {
            txtUltimoScan.Text = "nunca";
            txtUltimoScanDetalhe.Text = "";
        }

        if (Servico.Base.Total == 0)
        {
            txtStatus.Text = "Base de assinaturas vazia";
            txtStatusDetalhe.Text = "Importe uma lista de hashes na aba \"Base de hashes\" para ativar a detecção.";
            iconeStatus.Text = "⚠️";
            aroStatus.BorderBrush = (Brush)FindResource("CorAviso");
            aroStatus.Background = Brushes.Transparent;
        }
        else
        {
            txtStatus.Text = "Pronto para proteger";
            txtStatusDetalhe.Text = $"{Servico.Base.Total:N0} assinaturas carregadas em memória.";
            iconeStatus.Text = "🛡️";
            aroStatus.BorderBrush = (Brush)FindResource("CorAcento");
            aroStatus.Background = (Brush)FindResource("CorAcentoEscuro");
        }
    }

    private void EscanearDownloads_Click(object sender, RoutedEventArgs e)
    {
        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        ((MainWindow)Window.GetWindow(this)!).IrParaScan(downloads, iniciar: true);
    }

    private void EscolherPasta_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a pasta para escanear" };
        if (dialogo.ShowDialog() == true)
            ((MainWindow)Window.GetWindow(this)!).IrParaScan(dialogo.FolderName, iniciar: true);
    }
}
