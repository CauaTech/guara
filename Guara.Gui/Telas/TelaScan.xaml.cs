using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Guara.Core;

namespace Guara.Gui.Telas;

public partial class TelaScan : UserControl, IAtualizavel
{
    private readonly ObservableCollection<Deteccao> _deteccoes = [];
    private CancellationTokenSource? _cancelamento;

    /// <summary>
    /// Lugares da verificação atual quando são vários (rápida ou computador
    /// inteiro). Vazio = vale o caminho digitado na caixa.
    /// </summary>
    private IReadOnlyList<string> _varios = [];

    public TelaScan()
    {
        InitializeComponent();
        listaDeteccoes.ItemsSource = _deteccoes;
        txtCaminho.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    public void Atualizar() { }

    public void PrepararScan(string caminho, bool iniciar)
    {
        UsarCaminhoUnico(caminho);
        if (iniciar && _cancelamento is null)
            Escanear_Click(this, new RoutedEventArgs());
    }

    /// <summary>Prepara e inicia uma verificação em vários lugares de uma vez.</summary>
    public void PrepararScanVarios(IReadOnlyList<string> caminhos, string rotulo)
    {
        _varios = caminhos;
        txtCaminho.Text = rotulo;
        txtCaminho.IsReadOnly = true;
        listaLugares.ItemsSource = caminhos;
        listaLugares.Visibility = Visibility.Visible;
        if (_cancelamento is null) Escanear_Click(this, new RoutedEventArgs());
    }

    private void UsarCaminhoUnico(string caminho)
    {
        _varios = [];
        txtCaminho.Text = caminho;
        txtCaminho.IsReadOnly = false;
        listaLugares.Visibility = Visibility.Collapsed;
        listaLugares.ItemsSource = null;
    }

    private void Escolher_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a pasta para verificar" };
        if (dialogo.ShowDialog() != true) return;
        UsarCaminhoUnico(dialogo.FolderName);
    }

    private async void Escanear_Click(object sender, RoutedEventArgs e)
    {
        // Já tem scan rodando? Então o botão vira "cancelar".
        if (_cancelamento is not null) { _cancelamento.Cancel(); return; }

        var caminho = txtCaminho.Text.Trim();
        if (_varios.Count == 0 && !File.Exists(caminho) && !Directory.Exists(caminho))
        {
            MessageBox.Show("Não encontrei esse caminho. Confira e tente de novo.", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Servico.Online is null)
        {
            MessageBox.Show("A consulta à base está desligada. Ligue \"Consultar a base pela " +
                "internet\" na tela Início para eu poder verificar.",
                "Guará", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!await Servico.ConferirConexaoAsync())
        {
            MessageBox.Show("Não consegui falar com a base. Confira sua internet e tente de novo.\n\n" +
                "Sem a base eu não tenho como dizer se um arquivo é seguro.",
                "Guará", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _deteccoes.Clear();
        btnQuarentenarTudo.Visibility = Visibility.Collapsed;
        painelProgresso.Visibility = Visibility.Visible;
        txtResultadoTitulo.Text = "Verificando…";
        btnEscanear.Content = "⏹  Cancelar";
        _cancelamento = new CancellationTokenSource();

        // A varredura roda em várias threads, e todas querem atualizar a tela.
        // Em vez de cada uma empurrar uma atualização (o que entope a fila da
        // interface e trava a janela), elas só guardam o estado mais recente
        // aqui, e um relógio pinta a tela num ritmo que o olho acompanha.
        string ultimoArquivo = "";
        int ultimoTotal = 0;
        var relogio = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        relogio.Tick += (_, _) =>
        {
            txtContagem.Text = $"{Volatile.Read(ref ultimoTotal):N0} arquivos";
            txtArquivoAtual.Text = Volatile.Read(ref ultimoArquivo);
        };
        relogio.Start();

        var scanner = new Scanner();
        var opcoes = new OpcoesScan
        {
            Cancelamento = _cancelamento.Token,
            ConsultaAdicional = Servico.ConsultarSincrono,
            AoEscanear = (arquivo, total) =>
            {
                Volatile.Write(ref ultimoArquivo, arquivo);
                Volatile.Write(ref ultimoTotal, total);
            },
            AoDetectar = deteccao => Dispatcher.BeginInvoke(() => _deteccoes.Add(deteccao)),
        };

        var lugares = _varios.Count > 0 ? _varios : [caminho];

        RelatorioScan relatorio;
        try
        {
            relatorio = await Task.Run(() => scanner.EscanearVarios(lugares, opcoes));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não consegui terminar a verificação: {ex.Message}", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally
        {
            relogio.Stop();
            _cancelamento.Dispose();
            _cancelamento = null;
            btnEscanear.Content = "▶  Verificar";
            painelProgresso.Visibility = Visibility.Collapsed;
        }

        // "Tudo limpo" só vale se tudo foi realmente consultado. Se a base
        // ficou fora do ar no meio, o resultado é incompleto e tem que dizer isso.
        bool incompleto = relatorio.NaoVerificados > 0;

        txtResultadoTitulo.Text = relatorio switch
        {
            { Cancelado: true, Deteccoes.Count: 0 } =>
                "Verificação interrompida. O que já foi verificado continua valendo.",
            { Deteccoes.Count: 0 } when incompleto =>
                $"Verifiquei {relatorio.ArquivosEscaneados - relatorio.NaoVerificados:N0} de " +
                $"{relatorio.ArquivosEscaneados:N0} arquivos e não achei ameaça. " +
                $"Fiquei sem resposta da base em {relatorio.NaoVerificados:N0} — esses eu não sei dizer.",
            { Deteccoes.Count: 0 } =>
                $"Tudo limpo. Verifiquei {relatorio.ArquivosEscaneados:N0} arquivos em {FormatarDuracao(relatorio.Duracao)}.",
            _ when incompleto =>
                $"Encontrei {relatorio.Deteccoes.Count} ameaça(s). Atenção: {relatorio.NaoVerificados:N0} " +
                "arquivos ficaram sem resposta da base e podem esconder outras.",
            _ =>
                $"Encontrei {relatorio.Deteccoes.Count} ameaça(s) em {relatorio.ArquivosEscaneados:N0} arquivos. Nada foi apagado.",
        };

        btnQuarentenarTudo.Visibility = relatorio.Deteccoes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        Servico.Estado.UltimoScan = DateTime.Now;
        Servico.Estado.UltimoTotalArquivos = relatorio.ArquivosEscaneados;
        Servico.Estado.UltimoTotalAmeacas = relatorio.Deteccoes.Count;
        Servico.SalvarEstado();
    }

    private void QuarentenarTudo_Click(object sender, RoutedEventArgs e)
    {
        int ok = 0;
        var falhas = new List<string>();
        foreach (var deteccao in _deteccoes.ToList())
        {
            try
            {
                Servico.Quarentena.Enviar(deteccao);
                _deteccoes.Remove(deteccao);
                ok++;
            }
            catch (Exception ex) { falhas.Add($"{deteccao.Caminho}: {ex.Message}"); }
        }

        var mensagem = $"Levei {ok} arquivo(s) para a toca (quarentena). Eles estão isolados e nada foi apagado.";
        if (falhas.Count > 0) mensagem += "\n\nNão consegui mover:\n" + string.Join("\n", falhas);
        MessageBox.Show(mensagem, "Guará", MessageBoxButton.OK,
            falhas.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);

        if (_deteccoes.Count == 0)
        {
            btnQuarentenarTudo.Visibility = Visibility.Collapsed;
            txtResultadoTitulo.Text = "Ameaças isoladas na toca. Veja a aba Toca para decidir o que fazer com elas.";
        }
    }

    private static string FormatarDuracao(TimeSpan duracao) =>
        duracao.TotalSeconds < 60
            ? $"{duracao.TotalSeconds:N0} s"
            : $"{(int)duracao.TotalMinutes} min {duracao.Seconds} s";
}
