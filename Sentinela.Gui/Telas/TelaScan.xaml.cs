using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Sentinela.Core;

namespace Sentinela.Gui.Telas;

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
            MessageBox.Show("Caminho não encontrado. Confira e tente de novo.", "Sentinela",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Servico.Base.Total == 0)
        {
            MessageBox.Show("A base de assinaturas está vazia. Importe uma lista de hashes na aba \"Base de hashes\".",
                "Sentinela", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _deteccoes.Clear();
        btnQuarentenarTudo.Visibility = Visibility.Collapsed;
        painelProgresso.Visibility = Visibility.Visible;
        txtResultadoTitulo.Text = "Escaneando…";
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
            MessageBox.Show($"Erro durante o scan: {ex.Message}", "Sentinela",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally
        {
            _cancelamento.Dispose();
            _cancelamento = null;
            btnEscanear.Content = "▶  Escanear";
            painelProgresso.Visibility = Visibility.Collapsed;
        }

        var cancelado = relatorio.Cancelado ? " (cancelado no meio)" : "";
        txtResultadoTitulo.Text = relatorio.Deteccoes.Count == 0
            ? $"✅ Nenhuma ameaça — {relatorio.ArquivosEscaneados:N0} arquivos em {relatorio.Duracao.TotalSeconds:N1}s{cancelado}"
            : $"🚨 {relatorio.Deteccoes.Count} ameaça(s) em {relatorio.ArquivosEscaneados:N0} arquivos{cancelado}";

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

        var mensagem = $"{ok} arquivo(s) neutralizado(s) e movido(s) para a quarentena.";
        if (falhas.Count > 0) mensagem += "\n\nFalhas:\n" + string.Join("\n", falhas);
        MessageBox.Show(mensagem, "Sentinela", MessageBoxButton.OK,
            falhas.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);

        if (_deteccoes.Count == 0)
        {
            btnQuarentenarTudo.Visibility = Visibility.Collapsed;
            txtResultadoTitulo.Text = "✅ Ameaças neutralizadas — veja a aba Quarentena";
        }
    }
}
