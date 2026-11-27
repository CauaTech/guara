using System.Windows;
using System.Windows.Controls;
using Sentinela.Core;

namespace Sentinela.Gui.Telas;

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
        MessageBox.Show("Selecione um item da lista primeiro.", "Sentinela",
            MessageBoxButton.OK, MessageBoxImage.Information);
        return null;
    }

    private void Restaurar_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not ItemQuarentena item) return;

        var confirma = MessageBox.Show(
            $"Esse arquivo foi detectado como:\n\n  {item.NomeAmeaca}\n\n" +
            "Restaure apenas se tiver certeza de que é um falso positivo.\n\nRestaurar mesmo assim?",
            "Sentinela — atenção", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirma != MessageBoxResult.Yes) return;

        try
        {
            var destino = Servico.Quarentena.Restaurar(item.Id);
            MessageBox.Show($"Restaurado para:\n{destino}", "Sentinela",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Sentinela", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        Atualizar();
    }

    private void Excluir_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not ItemQuarentena item) return;

        var confirma = MessageBox.Show(
            "Excluir definitivamente? Essa ação não pode ser desfeita.",
            "Sentinela", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirma != MessageBoxResult.Yes) return;

        try { Servico.Quarentena.Excluir(item.Id); }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Sentinela", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        Atualizar();
    }
}
