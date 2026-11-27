using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Guara.Core;

namespace Guara.Gui.Telas;

public partial class TelaBase : UserControl, IAtualizavel
{
    public sealed record LinhaArquivo(string Nome, string Info);

    public TelaBase() => InitializeComponent();

    public void Atualizar()
    {
        var b = Servico.Base;
        txtResumo.Text = $"{b.Total:N0} ameaças conhecidas";
        txtDetalhe.Text = $"{b.TotalSha256:N0} SHA-256 · {b.TotalSha1:N0} SHA-1 · {b.TotalMd5:N0} MD5 — pasta: {Servico.PastaBase}";

        var linhas = Directory.EnumerateFiles(Servico.PastaBase, "*.txt")
            .Select(f => new FileInfo(f))
            .Select(f => new LinhaArquivo(f.Name, $"{f.Length / 1024.0:N0} KB · {f.LastWriteTime:dd/MM/yyyy}"))
            .ToList();
        listaArquivos.ItemsSource = linhas;
        txtVazio.Visibility = linhas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Importar_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Escolha o arquivo de hashes",
            Filter = "Listas de hashes (*.txt;*.csv;*.hash)|*.txt;*.csv;*.hash|Todos os arquivos (*.*)|*.*",
        };
        if (dialogo.ShowDialog() != true) return;

        // valida antes de importar
        var teste = new BaseDeAssinaturas();
        int validas;
        try { validas = teste.CarregarArquivo(dialogo.FileName); }
        catch (Exception ex)
        {
            MessageBox.Show($"Não consegui ler o arquivo: {ex.Message}", "Guará",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        if (validas == 0)
        {
            MessageBox.Show("Não encontrei nenhum hash válido nesse arquivo.\n\n" +
                "O formato que eu entendo: um hash por linha (MD5, SHA-1 ou SHA-256), " +
                "opcionalmente seguido de vírgula e o nome da ameaça.",
                "Guará", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // a base só carrega .txt — normaliza a extensão na cópia
        var destino = Path.Combine(Servico.PastaBase,
            Path.GetFileNameWithoutExtension(dialogo.FileName) + ".txt");
        File.Copy(dialogo.FileName, destino, overwrite: true);
        Servico.RecarregarBase();
        Atualizar();

        MessageBox.Show($"Importei {validas:N0} assinaturas. Agora conheço {Servico.Base.Total:N0} ameaças.", "Guará",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void AbrirPasta_Click(object sender, RoutedEventArgs e)
        => Process.Start("explorer.exe", Servico.PastaBase);
}
