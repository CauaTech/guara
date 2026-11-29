using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Guara.Core;
using Microsoft.Win32;

namespace Guara.Gui.Telas;

public partial class TelaInicio : UserControl, IAtualizavel
{
    private bool _sincronizando;

    public TelaInicio() => InitializeComponent();

    public void Atualizar()
    {
        _sincronizando = true;
        chkMonitorar.IsChecked = Servico.Config.MonitorarDownloads;
        chkPerguntar.IsChecked = Servico.Config.PerguntarAntesDeVerificar;
        chkOnline.IsChecked = Servico.Config.UsarBaseOnline;
        _sincronizando = false;
        AtualizarTextoMonitor();

        numAssinaturas.Text = "…";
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

        if (Servico.Online is null)
        {
            MostrarAtencao("A consulta à base está desligada",
                "Sem ela eu não tenho com o que comparar seus arquivos. " +
                "Marque \"Consultar a base pela internet\" aqui ao lado.");
            numAssinaturas.Text = "—";
            return;
        }

        // Estado provisório até o servidor responder.
        MostrarProtegido("Conferindo a base…");
        _ = ConferirBaseAsync();
    }

    /// <summary>
    /// A base vive no servidor, então o estado real só é conhecido depois de
    /// falar com ele. Enquanto isso a tela não pode afirmar que está tudo bem.
    /// </summary>
    private async Task ConferirBaseAsync()
    {
        if (Servico.Online is not { } online) return;

        var total = await online.TotalDeAmeacasAsync();

        if (total is null)
        {
            Servico.MarcarSemConexao();
            MostrarAtencao("Estou sem conexão com a base",
                "Não consigo falar com o servidor, então não sei dizer se um arquivo é " +
                "seguro. Confira sua internet — assim que voltar, eu volto a proteger.");
            numAssinaturas.Text = "—";
            return;
        }

        Servico.MarcarConexaoOk();
        numAssinaturas.Text = total.Value.ToString("N0");
        MostrarProtegido($"Consulto {total.Value:N0} ameaças na base, sempre atualizada." +
            (Servico.Config.MonitorarDownloads
                ? " Estou vigiando sua pasta Downloads."
                : " A vigilância de Downloads está pausada."));
    }

    private void MostrarProtegido(string detalhe)
    {
        txtStatus.Text = "Seu PC está protegido";
        txtStatusDetalhe.Text = detalhe;
        anelStatus.Stroke = (Brush)FindResource("GradienteAnelSeguro");
        glowStatus.Color = (Color)FindResource("GuaraSeguroEscuro");
    }

    private void MostrarAtencao(string titulo, string detalhe)
    {
        txtStatus.Text = titulo;
        txtStatusDetalhe.Text = detalhe;
        anelStatus.Stroke = (Brush)FindResource("GradienteAnelAtencao");
        glowStatus.Color = (Color)FindResource("GuaraDestaqueEscuro");
    }

    private void Monitor_Mudou(object sender, RoutedEventArgs e)
    {
        if (_sincronizando) return;
        Servico.Config.MonitorarDownloads = chkMonitorar.IsChecked == true;
        Servico.Config.PerguntarAntesDeVerificar = chkPerguntar.IsChecked == true;
        Servico.Config.UsarBaseOnline = chkOnline.IsChecked == true;
        Servico.SalvarConfig();
        Servico.AplicarConfiguracaoOnline();
        ProtecaoDownloads.AplicarConfiguracao();
        Bandeja.AtualizarEstado();
        AtualizarTextoMonitor();
        Atualizar();
    }

    private void AtualizarTextoMonitor()
    {
        chkPerguntar.IsEnabled = chkMonitorar.IsChecked == true;
        txtMonitorDetalhe.Text = chkMonitorar.IsChecked != true
            ? "Vigilância desligada. Arquivos novos em Downloads não serão verificados."
            : chkPerguntar.IsChecked == true
                ? "Quando chegar arquivo novo em Downloads, pergunto antes de verificar."
                : "Verifico cada arquivo novo que chegar na pasta Downloads. Ameaça vai para a toca na hora.";
    }

    /// <summary>O anel do meio da tela é o atalho para a verificação rápida.</summary>
    private void Anel_Click(object sender, RoutedEventArgs e) => IniciarRapida();

    private void VerificacaoRapida_Click(object sender, RoutedEventArgs e) => IniciarRapida();

    private void IniciarRapida() =>
        ((MainWindow)Window.GetWindow(this)!).IrParaScanVarios(
            LocaisDeVarredura.Rapida(), "Verificação rápida");

    private void VerificarComputador_Click(object sender, RoutedEventArgs e)
    {
        var discos = LocaisDeVarredura.Computador();
        if (discos.Count == 0)
        {
            MessageBox.Show("Não encontrei nenhum disco para verificar.", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirma = MessageBox.Show(
            $"Verificar o computador inteiro ({string.Join(", ", discos)})?\n\n" +
            "Isso lê todos os arquivos do disco e consulta cada um na base, então " +
            "costuma levar bastante tempo. Dá para cancelar no meio, e o que já foi " +
            "verificado continua valendo.\n\n" +
            "Pode seguir usando o computador normalmente.",
            "Guará", MessageBoxButton.OKCancel, MessageBoxImage.Information);
        if (confirma != MessageBoxResult.OK) return;

        ((MainWindow)Window.GetWindow(this)!).IrParaScanVarios(discos, "Computador inteiro");
    }

    private void EscolherPasta_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a pasta para verificar" };
        if (dialogo.ShowDialog() == true)
            ((MainWindow)Window.GetWindow(this)!).IrParaScan(dialogo.FolderName, iniciar: true);
    }
}
