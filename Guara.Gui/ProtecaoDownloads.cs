using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Windows;
using Guara.Core;

namespace Guara.Gui;

/// <summary>
/// Começo da fase 3: vigia a pasta Downloads e, quando chega arquivo de tipo
/// arriscado, verifica contra a base (ou pergunta antes, conforme a
/// configuração). Ameaça encontrada vai direto para a toca e a pessoa é
/// avisada por notificação.
/// </summary>
public static class ProtecaoDownloads
{
    public static readonly string PastaDownloads = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    private static MonitorDePasta? _monitor;
    private static readonly ConcurrentDictionary<string, DateTime> _ignorar = new(StringComparer.OrdinalIgnoreCase);
    private static bool _avisouBaseVazia;

    public static bool Disponivel => _monitor is not null;

    public static void Iniciar()
    {
        try
        {
            if (!Directory.Exists(PastaDownloads)) return;
            _monitor = new MonitorDePasta(PastaDownloads);
            _monitor.ArquivoPronto += AoChegarArquivo;
            AplicarConfiguracao();
        }
        catch { /* ficar sem vigilância é degradação aceitável, não queda */ }
    }

    /// <summary>Liga/desliga a vigilância conforme <see cref="Configuracoes.MonitorarDownloads"/>.</summary>
    public static void AplicarConfiguracao()
    {
        if (_monitor is not null) _monitor.Ativo = Servico.Config.MonitorarDownloads;
    }

    /// <summary>
    /// Não verificar este caminho quando ele aparecer (ex.: arquivo que a
    /// pessoa acabou de restaurar da toca — senão ele voltaria para a toca).
    /// </summary>
    public static void IgnorarUmaVez(string caminho) => _ignorar[caminho] = DateTime.Now;

    private static void AoChegarArquivo(string caminho) // chega em thread de fundo
    {
        if (_ignorar.TryRemove(caminho, out var quando) && DateTime.Now - quando < TimeSpan.FromMinutes(2))
            return;

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (Servico.Online is null)
            {
                if (_avisouBaseVazia) return;
                _avisouBaseVazia = true;
                JanelaNotificacao.MostrarBaseVazia();
                return;
            }

            if (Servico.Config.PerguntarAntesDeVerificar)
                JanelaNotificacao.MostrarPergunta(caminho);
            else
                _ = VerificarAsync(caminho);
        });
    }

    /// <summary>Verifica um arquivo; ameaça vai direto para a toca. Chamar na thread de interface.</summary>
    public static async Task VerificarAsync(string caminho)
    {
        ResultadoHash hashes;
        try
        {
            hashes = await Task.Run(() => CalculadoraDeHash.Calcular(caminho));
        }
        catch { return; } // sumiu ou ficou ilegível no meio: não há o que afirmar

        if (Servico.Online is not { } online) return;

        Assinatura? assinatura;
        try
        {
            assinatura = await online.ConsultarAsync(hashes);
            Servico.MarcarConexaoOk();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // Sem rede não dá para afirmar nada sobre o arquivo. Dizer "limpo"
            // aqui seria mentir, então o aviso é explícito.
            Servico.MarcarSemConexao();
            JanelaNotificacao.MostrarSemConexao(caminho);
            return;
        }

        if (assinatura is null)
        {
            JanelaNotificacao.MostrarLimpo(caminho);
            return;
        }

        try
        {
            Servico.Quarentena.Enviar(new Deteccao(caminho, hashes, assinatura));
            Bandeja.MarcarAlerta();
            JanelaNotificacao.MostrarAmeaca(caminho, assinatura.NomeAmeaca);
        }
        catch
        {
            Bandeja.MarcarAlerta();
            JanelaNotificacao.MostrarAmeacaPresa(caminho, assinatura.NomeAmeaca);
        }
    }
}
