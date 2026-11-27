using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Guara.Gui.Telas;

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
            txtStatus.Text = "A base de ameaças está vazia";
            txtStatusDetalhe.Text = "Importe uma lista na aba \"Base de ameaças\" para eu começar a proteger.";
            anelStatus.Stroke = (Brush)FindResource("GradienteAnelAtencao");
            glowStatus.Color = (Color)FindResource("GuaraDestaqueEscuro");
        }
        else
        {
            txtStatus.Text = "Seu PC está protegido";
            txtStatusDetalhe.Text = $"Conheço {Servico.Base.Total:N0} ameaças e estou de olho.";
            anelStatus.Stroke = (Brush)FindResource("GradienteAnelSeguro");
            glowStatus.Color = (Color)FindResource("GuaraSeguroEscuro");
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
