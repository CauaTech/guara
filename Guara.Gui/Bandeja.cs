using System.Windows;
using Forms = System.Windows.Forms;

namespace Guara.Gui;

/// <summary>
/// Ícone na bandeja do sistema (perto do relógio), com os ícones oficiais do
/// kit de marca: protegido, alerta (item novo na toca) e pausado. Mantém o
/// Guará vivo quando a janela é fechada, para a proteção de Downloads
/// continuar funcionando.
/// </summary>
public static class Bandeja
{
    private static Forms.NotifyIcon? _icone;
    private static System.Drawing.Icon? _protegido, _alerta, _pausado;
    private static Forms.ToolStripMenuItem? _itemVigiar;
    private static bool _sincronizando;
    private static bool _alertaAtivo;
    private static bool _jaAvisouQueContinua;

    public static void Iniciar()
    {
        _protegido = CarregarIcone("bandeja-protegido.ico");
        _alerta = CarregarIcone("bandeja-alerta.ico");
        _pausado = CarregarIcone("bandeja-pausado.ico");

        var menu = new Forms.ContextMenuStrip();

        var abrir = new Forms.ToolStripMenuItem("Abrir o Guará");
        abrir.Click += (_, _) => AbrirJanela();
        menu.Items.Add(abrir);
        menu.Items.Add(new Forms.ToolStripSeparator());

        _itemVigiar = new Forms.ToolStripMenuItem("Vigiar a pasta Downloads")
        {
            CheckOnClick = true,
            Checked = Servico.Config.MonitorarDownloads,
        };
        _itemVigiar.CheckedChanged += (_, _) =>
        {
            if (_sincronizando) return;
            Servico.Config.MonitorarDownloads = _itemVigiar.Checked;
            Servico.SalvarConfig();
            ProtecaoDownloads.AplicarConfiguracao();
            AtualizarEstado();
        };
        menu.Items.Add(_itemVigiar);
        menu.Items.Add(new Forms.ToolStripSeparator());

        var sair = new Forms.ToolStripMenuItem("Sair do Guará");
        sair.Click += (_, _) => Application.Current.Dispatcher.Invoke(Application.Current.Shutdown);
        menu.Items.Add(sair);

        _icone = new Forms.NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _icone.DoubleClick += (_, _) => AbrirJanela();
        AtualizarEstado();
    }

    /// <summary>Reflete configuração e alerta no ícone e na dica.</summary>
    public static void AtualizarEstado()
    {
        if (_icone is null) return;
        _sincronizando = true;
        if (_itemVigiar is not null) _itemVigiar.Checked = Servico.Config.MonitorarDownloads;
        _sincronizando = false;

        if (_alertaAtivo)
        {
            _icone.Icon = _alerta;
            _icone.Text = "Guará Antivírus · item novo na toca";
        }
        else if (Servico.Config.MonitorarDownloads)
        {
            _icone.Icon = _protegido;
            _icone.Text = "Guará Antivírus · vigiando Downloads";
        }
        else
        {
            _icone.Icon = _pausado;
            _icone.Text = "Guará Antivírus · vigilância pausada";
        }
    }

    /// <summary>Há item novo na toca que a pessoa ainda não viu.</summary>
    public static void MarcarAlerta()
    {
        _alertaAtivo = true;
        AtualizarEstado();
    }

    /// <summary>A pessoa abriu o Guará: o alerta foi visto.</summary>
    public static void LimparAlerta()
    {
        if (!_alertaAtivo) return;
        _alertaAtivo = false;
        AtualizarEstado();
    }

    /// <summary>Balãozinho na primeira vez que a janela é fechada para a bandeja.</summary>
    public static void AvisarQueContinua()
    {
        if (_jaAvisouQueContinua || _icone is null) return;
        _jaAvisouQueContinua = true;
        _icone.ShowBalloonTip(4000, "O Guará continua aqui",
            "Estou na bandeja, vigiando sua pasta Downloads. Clique duas vezes para abrir.",
            Forms.ToolTipIcon.None);
    }

    public static void Encerrar()
    {
        if (_icone is null) return;
        _icone.Visible = false;
        _icone.Dispose();
        _icone = null;
    }

    private static void AbrirJanela() => Application.Current.Dispatcher.Invoke(() =>
    {
        if (Application.Current.MainWindow is not MainWindow janela) return;
        janela.Show();
        if (janela.WindowState == WindowState.Minimized) janela.WindowState = WindowState.Normal;
        janela.Activate();
    });

    private static System.Drawing.Icon CarregarIcone(string nome)
    {
        // O stream fica vivo junto com o ícone (System.Drawing.Icon pode ler depois).
        var recurso = Application.GetResourceStream(
            new Uri($"pack://application:,,,/Recursos/{nome}"))!;
        return new System.Drawing.Icon(recurso.Stream);
    }
}
