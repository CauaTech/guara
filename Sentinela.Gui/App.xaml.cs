using System.Windows;

namespace Sentinela.Gui;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Servico.Iniciar();
        base.OnStartup(e);
    }
}
