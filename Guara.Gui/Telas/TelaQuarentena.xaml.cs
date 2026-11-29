using System.IO;
using System.Windows;
using System.Windows.Controls;
using Guara.Core;

namespace Guara.Gui.Telas;

public partial class TelaQuarentena : UserControl, IAtualizavel
{
    public TelaQuarentena() => InitializeComponent();

    public void Atualizar()
    {
        var itens = Servico.Quarentena.Listar();
        lista.ItemsSource = itens;
        txtVazio.Visibility = itens.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private ItemQuarentena? Selecionado()
    {
        if (lista.SelectedItem is ItemQuarentena item) return item;
        MessageBox.Show("Selecione um item da lista primeiro.", "Guará",
            MessageBoxButton.OK, MessageBoxImage.Information);
        return null;
    }

    private void Restaurar_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not ItemQuarentena item) return;

        var nomeArquivo = Path.GetFileName(item.CaminhoOriginal);
        var pastaOriginal = Path.GetDirectoryName(item.CaminhoOriginal);
        var confirma = MessageBox.Show(
            $"Restaurar {nomeArquivo}?\n\n" +
            $"Ele volta para {pastaOriginal} e poderá rodar de novo. " +
            "Só restaure se você tem certeza de que o arquivo é seguro.",
            "Guará", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirma != MessageBoxResult.Yes) return;

        try
        {
            // Senão a vigilância de Downloads veria o arquivo "chegar" e o
            // mandaria de volta para a toca na hora.
            ProtecaoDownloads.IgnorarUmaVez(item.CaminhoOriginal);
            var destino = Servico.Quarentena.Restaurar(item.Id);
            MessageBox.Show($"Pronto, restaurei o arquivo para:\n{destino}", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Guará", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        Atualizar();
    }

    private void Excluir_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not ItemQuarentena item) return;

        var confirma = MessageBox.Show(
            $"Apagar {Path.GetFileName(item.CaminhoOriginal)} de vez?\n\nNão dá para desfazer.",
            "Guará", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirma != MessageBoxResult.Yes) return;

        try { Servico.Quarentena.Excluir(item.Id); }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Guará", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        Atualizar();
    }
}
