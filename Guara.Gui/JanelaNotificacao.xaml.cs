using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Guara.Gui;

/// <summary>
/// Notificação do Guará: janelinha no canto inferior direito, com a cara da
/// marca. Usada pela proteção de Downloads. Segue as regras dos textos da
/// interface: diz o que aconteceu, o que o Guará já fez e o que a pessoa pode
/// fazer — sem tom de medo.
/// </summary>
public partial class JanelaNotificacao : Window
{
    private static readonly List<JanelaNotificacao> _abertas = [];
    private DispatcherTimer? _timer;

    private JanelaNotificacao(string titulo, string texto, string? arquivo)
    {
        InitializeComponent();
        txtTitulo.Text = titulo;
        txtTexto.Text = texto;
        if (arquivo is not null)
        {
            txtArquivo.Text = arquivo;
            txtArquivo.Visibility = Visibility.Visible;
        }
        Loaded += (_, _) => Posicionar();
        Closed += (_, _) => { _abertas.Remove(this); Reposicionar(); };
    }

    // ===== Variantes =====

    /// <summary>Modo "perguntar antes": arquivo novo chegou, quer que eu verifique?</summary>
    public static void MostrarPergunta(string caminho)
    {
        var janela = new JanelaNotificacao(
            "Arquivo novo em Downloads",
            $"Quer que eu verifique {Path.GetFileName(caminho)} contra a base de ameaças?",
            caminho);
        janela.ComFaixa("CorAviso");
        janela.ComBotao("Verificar", primario: true, fecharDepois: true,
            () => _ = ProtecaoDownloads.VerificarAsync(caminho));
        janela.ComBotao("Agora não", primario: false, fecharDepois: true, null);
        janela.Abrir(autoFecharSegundos: 45);
    }

    /// <summary>Verificado e limpo — aviso discreto que some sozinho.</summary>
    public static void MostrarLimpo(string caminho)
    {
        var janela = new JanelaNotificacao(
            "Verificado, tudo certo",
            $"{Path.GetFileName(caminho)} não está na base de ameaças.",
            null);
        janela.ComFaixa("CorSeguro");
        janela.Abrir(autoFecharSegundos: 6);
    }

    /// <summary>Ameaça detectada e já isolada na toca.</summary>
    public static void MostrarAmeaca(string caminho, string nomeAmeaca)
    {
        var ameaca = string.IsNullOrWhiteSpace(nomeAmeaca) ? "uma ameaça conhecida" : nomeAmeaca;
        var janela = new JanelaNotificacao(
            "Ameaça levada para a toca",
            $"{Path.GetFileName(caminho)} está na base de ameaças ({ameaca}). " +
            "Levei para a toca (quarentena): ele está isolado e nada foi apagado. Você decide o que fazer.",
            caminho);
        janela.ComFaixa("CorPerigo");
        janela.ComBotao("Ver a toca", primario: true, fecharDepois: true, AbrirToca);
        janela.ComBotao("Fechar", primario: false, fecharDepois: true, null);
        janela.Abrir(autoFecharSegundos: 0); // fica até a pessoa decidir
    }

    /// <summary>Ameaça detectada mas o arquivo não pôde ser movido (em uso).</summary>
    public static void MostrarAmeacaPresa(string caminho, string nomeAmeaca)
    {
        var ameaca = string.IsNullOrWhiteSpace(nomeAmeaca) ? "uma ameaça conhecida" : nomeAmeaca;
        var janela = new JanelaNotificacao(
            "Encontrei uma ameaça, mas não consegui movê-la",
            $"{Path.GetFileName(caminho)} está na base de ameaças ({ameaca}) e não consegui " +
            "levá-lo para a toca porque ele está aberto. Não execute esse arquivo; feche o programa " +
            "que está usando e verifique a pasta de novo.",
            caminho);
        janela.ComFaixa("CorPerigo");
        janela.ComBotao("Verificar Downloads", primario: true, fecharDepois: true,
            () => AbrirScan(ProtecaoDownloads.PastaDownloads));
        janela.ComBotao("Fechar", primario: false, fecharDepois: true, null);
        janela.Abrir(autoFecharSegundos: 0);
    }

    /// <summary>Chegou arquivo novo mas a consulta à base está desligada.</summary>
    public static void MostrarBaseVazia()
    {
        var janela = new JanelaNotificacao(
            "Chegou arquivo novo, mas não posso verificar",
            "A consulta à base está desligada, então não tenho com o que comparar. " +
            "Ligue \"Consultar a base pela internet\" na tela Início.",
            null);
        janela.ComFaixa("CorAviso");
        janela.ComBotao("Abrir o Guará", primario: true, fecharDepois: true, AbrirPrincipal);
        janela.Abrir(autoFecharSegundos: 20);
    }

    /// <summary>
    /// Chegou arquivo novo e não deu para consultar a base. Dizer "limpo" aqui
    /// seria mentir, então o aviso é explícito.
    /// </summary>
    public static void MostrarSemConexao(string caminho)
    {
        var janela = new JanelaNotificacao(
            "Não consegui verificar esse arquivo",
            $"Estou sem conexão com a base, então não sei dizer se {Path.GetFileName(caminho)} " +
            "é seguro. Quando a internet voltar, verifique a pasta Downloads.",
            caminho);
        janela.ComFaixa("CorAviso");
        janela.ComBotao("Verificar agora", primario: true, fecharDepois: true,
            () => AbrirScan(ProtecaoDownloads.PastaDownloads));
        janela.ComBotao("Fechar", primario: false, fecharDepois: true, null);
        janela.Abrir(autoFecharSegundos: 30);
    }

    // ===== Montagem =====

    private void ComFaixa(string recursoCor) => faixa.Background = (Brush)FindResource(recursoCor);

    private void ComBotao(string rotulo, bool primario, bool fecharDepois, Action? acao)
    {
        var botao = new Button
        {
            Content = rotulo,
            Style = (Style)FindResource(primario ? "BotaoPrimario" : "BotaoFantasma"),
            FontSize = 12,
            Padding = new Thickness(14, 7, 14, 7),
            Margin = painelBotoes.Children.Count == 0 ? new Thickness(0) : new Thickness(10, 0, 0, 0),
        };
        botao.Click += (_, _) =>
        {
            acao?.Invoke();
            if (fecharDepois) Close();
        };
        painelBotoes.Children.Add(botao);
        painelBotoes.Visibility = Visibility.Visible;
    }

    private void Abrir(int autoFecharSegundos)
    {
        // No máximo 4 na tela: a mais antiga sai para a nova entrar.
        if (_abertas.Count >= 4) _abertas[0].Close();
        _abertas.Add(this);

        if (autoFecharSegundos > 0)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(autoFecharSegundos) };
            _timer.Tick += (_, _) => Close();
            _timer.Start();
        }
        Show();
    }

    private void Posicionar()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 4;
        double topo = area.Bottom - 4;
        foreach (var janela in _abertas)
        {
            topo -= janela.ActualHeight;
            janela.Left = Left;
            janela.Top = topo;
        }
    }

    private static void Reposicionar()
    {
        if (_abertas.Count > 0) _abertas[^1].Posicionar();
    }

    private void Fechar_Click(object sender, RoutedEventArgs e)
    {
        _timer?.Stop();
        Close();
    }

    // ===== Navegação =====

    private static void AbrirPrincipal()
    {
        if (Application.Current.MainWindow is not MainWindow janela) return;
        janela.Show();
        if (janela.WindowState == WindowState.Minimized) janela.WindowState = WindowState.Normal;
        janela.Activate();
    }

    private static void AbrirToca()
    {
        AbrirPrincipal();
        (Application.Current.MainWindow as MainWindow)?.IrParaToca();
    }

    private static void AbrirScan(string caminho)
    {
        AbrirPrincipal();
        (Application.Current.MainWindow as MainWindow)?.IrParaScan(caminho, iniciar: true);
    }
}
