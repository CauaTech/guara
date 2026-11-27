using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Guara.Core;

namespace Guara.Gui.Telas;

public partial class TelaScan : UserControl, IAtualizavel
{
    private readonly ObservableCollection<Deteccao> _deteccoes = [];
    private CancellationTokenSource? _cancelamento;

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
        txtCaminho.Text = caminho;
        if (iniciar && _cancelamento is null)
            Escanear_Click(this, new RoutedEventArgs());
    }

    private void Escolher_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a pasta para escanear" };
        if (dialogo.ShowDialog() == true) txtCaminho.Text = dialogo.FolderName;
    }

    private async void Escanear_Click(object sender, RoutedEventArgs e)
    {
        // Já tem scan rodando? Então o botão vira "cancelar".
        if (_cancelamento is not null) { _cancelamento.Cancel(); return; }

        var caminho = txtCaminho.Text.Trim();
        if (!File.Exists(caminho) && !Directory.Exists(caminho))
        {
            MessageBox.Show("Não encontrei esse caminho. Confira e tente de novo.", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Servico.Base.Total == 0)
        {
            MessageBox.Show("A base de ameaças está vazia. Importe uma lista na aba \"Base de ameaças\" para eu poder verificar.",
                "Guará", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _deteccoes.Clear();
        btnQuarentenarTudo.Visibility = Visibility.Collapsed;
        painelProgresso.Visibility = Visibility.Visible;
        txtResultadoTitulo.Text = "Verificando…";
        btnEscanear.Content = "⏹  Cancelar";
        _cancelamento = new CancellationTokenSource();

        var scanner = new Scanner(Servico.Base);
        var opcoes = new OpcoesScan
        {
            Cancelamento = _cancelamento.Token,
            AoEscanear = (arquivo, total) =>
            {
                if (total % 25 != 0) return;
                Dispatcher.BeginInvoke(() =>
                {
                    txtContagem.Text = $"{total:N0} arquivos";
                    txtArquivoAtual.Text = arquivo;
                });
            },
            AoDetectar = deteccao => Dispatcher.BeginInvoke(() => _deteccoes.Add(deteccao)),
        };

        RelatorioScan relatorio;
        try
        {
            relatorio = await Task.Run(() => scanner.Escanear(caminho, opcoes));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não consegui terminar a verificação: {ex.Message}", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally
        {
            _cancelamento.Dispose();
            _cancelamento = null;
            btnEscanear.Content = "▶  Verificar";
            painelProgresso.Visibility = Visibility.Collapsed;
        }

        txtResultadoTitulo.Text = relatorio switch
        {
            { Cancelado: true, Deteccoes.Count: 0 } =>
                "Verificação interrompida. O que já foi verificado continua valendo.",
            { Deteccoes.Count: 0 } =>
                $"Tudo limpo. Verifiquei {relatorio.ArquivosEscaneados:N0} arquivos em {FormatarDuracao(relatorio.Duracao)}.",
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
