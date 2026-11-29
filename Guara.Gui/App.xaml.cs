using System.Windows;

namespace Guara.Gui;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Servico.Iniciar();

        // O app vive na bandeja: fechar a janela não encerra (sai pelo menu da bandeja).
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Bandeja.Iniciar();
        ProtecaoDownloads.Iniciar();

        // Com --bandeja (usado no "iniciar com o Windows") o Guará nasce
        // escondido, só com o ícone perto do relógio.
        var janela = new MainWindow();
        MainWindow = janela;
        if (!e.Args.Contains("--bandeja")) janela.Show();

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Bandeja.Encerrar();
        base.OnExit(e);
    }
}
