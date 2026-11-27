using System.Windows;
using System.Windows.Controls;
using Guara.Gui.Telas;

namespace Guara.Gui;

/// <summary>Toda tela que precisa se atualizar ao ser exibida implementa isto.</summary>
public interface IAtualizavel { void Atualizar(); }

public partial class MainWindow : Window
{
    private readonly TelaInicio _telaInicio = new();
    private readonly TelaScan _telaScan = new();
    private readonly TelaQuarentena _telaQuarentena = new();
    private readonly TelaBase _telaBase = new();

    public MainWindow()
    {
        InitializeComponent();
        MostrarTela(_telaInicio);
    }

    private void Menu_Checked(object sender, RoutedEventArgs e)
    {
        if (conteudo is null) return; // dispara durante o InitializeComponent
        UserControl tela = sender == menuScan ? _telaScan
                         : sender == menuQuarentena ? _telaQuarentena
                         : sender == menuBase ? _telaBase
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

    private void Minimizar_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximizar_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();
}
