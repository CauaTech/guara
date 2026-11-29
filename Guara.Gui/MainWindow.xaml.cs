using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Guara.Gui.Telas;

namespace Guara.Gui;

/// <summary>Toda tela que precisa se atualizar ao ser exibida implementa isto.</summary>
public interface IAtualizavel { void Atualizar(); }

public partial class MainWindow : Window
{
    private readonly TelaInicio _telaInicio = new();
    private readonly TelaScan _telaScan = new();
    private readonly TelaQuarentena _telaQuarentena = new();
    private readonly TelaApoiar _telaApoiar = new();

    public MainWindow()
    {
        InitializeComponent();
        MostrarTela(_telaInicio);

        txtVersao.Text = "v" + (Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] ?? "0.1");

        _ = AtualizarEstadoDaConexaoAsync();
        // A base é remota: se a internet cair, a tela precisa parar de dizer
        // que está tudo bem.
        _relogioConexao.Tick += async (_, _) => await AtualizarEstadoDaConexaoAsync();
        _relogioConexao.Start();
    }

    private readonly DispatcherTimer _relogioConexao = new() { Interval = TimeSpan.FromSeconds(45) };

    private async Task AtualizarEstadoDaConexaoAsync()
    {
        if (Servico.Online is null)
        {
            pontoConexao.Background = (Brush)FindResource("CorTextoFraco");
            txtConexao.Text = "consulta desligada";
            return;
        }

        bool noAr = await Servico.ConferirConexaoAsync();
        pontoConexao.Background = (Brush)FindResource(noAr ? "CorSeguro" : "CorAviso");
        txtConexao.Text = noAr ? "base conectada" : "sem conexão com a base";
    }

    private void Menu_Checked(object sender, RoutedEventArgs e)
    {
        if (conteudo is null) return; // dispara durante o InitializeComponent
        UserControl tela = sender == menuScan ? _telaScan
                         : sender == menuQuarentena ? _telaQuarentena
                         : sender == menuApoiar ? _telaApoiar
                         : _telaInicio;
        MostrarTela(tela);
    }

    private void MostrarTela(UserControl tela)
    {
        conteudo.Content = tela;
        (tela as IAtualizavel)?.Atualizar();
    }

    /// <summary>Navega para a tela de scan já com um caminho preenchido (e opcionalmente inicia).</summary>
    public void IrParaScan(string caminho, bool iniciar)
    {
        menuScan.IsChecked = true;
        _telaScan.PrepararScan(caminho, iniciar);
    }

    /// <summary>Navega para a tela de verificação com vários lugares de uma vez.</summary>
    public void IrParaScanVarios(IReadOnlyList<string> caminhos, string rotulo)
    {
        menuScan.IsChecked = true;
        _telaScan.PrepararScanVarios(caminhos, rotulo);
    }

    /// <summary>Navega para a toca (quarentena) — usado pelas notificações.</summary>
    public void IrParaToca() => menuQuarentena.IsChecked = true;

    protected override void OnActivated(EventArgs e)
    {
        Bandeja.LimparAlerta();
        base.OnActivated(e);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (Servico.Config.MonitorarDownloads)
        {
            // A vigilância de Downloads está ligada: a janela se esconde na
            // bandeja em vez de encerrar o programa.
            e.Cancel = true;
            Hide();
            Bandeja.AvisarQueContinua();
        }
        else
        {
            Application.Current.Shutdown();
        }
        base.OnClosing(e);
    }

    private void Minimizar_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximizar_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();
}
