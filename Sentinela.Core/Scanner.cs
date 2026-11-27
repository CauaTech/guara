using System.Diagnostics;

namespace Sentinela.Core;

/// <summary>Um arquivo detectado como ameaça durante o scan.</summary>
public sealed record Deteccao(string Caminho, ResultadoHash Hashes, Assinatura Assinatura);

/// <summary>Resultado completo de uma varredura.</summary>
public sealed class RelatorioScan
{
    public int ArquivosEscaneados { get; internal set; }
    public long BytesEscaneados { get; internal set; }
    public int ArquivosIgnorados { get; internal set; }
    public int Erros { get; internal set; }
    public bool Cancelado { get; internal set; }
    public TimeSpan Duracao { get; internal set; }
    public List<Deteccao> Deteccoes { get; } = [];
}

public sealed class OpcoesScan
{
    /// <summary>Arquivos maiores que isso são pulados (0 = sem limite).</summary>
    public long LimiteBytes { get; init; } = 512L * 1024 * 1024; // 512 MB

    /// <summary>Chamado a cada arquivo, antes de escanear (para barra de progresso).</summary>
    public Action<string, int>? AoEscanear { get; init; }

    /// <summary>Chamado imediatamente quando uma ameaça é encontrada.</summary>
    public Action<Deteccao>? AoDetectar { get; init; }

    /// <summary>Permite cancelar a varredura no meio (usado pela interface gráfica).</summary>
    public CancellationToken Cancelamento { get; init; }
}

/// <summary>
/// Varre arquivos e pastas comparando hashes contra a base de assinaturas.
/// Pastas inacessíveis são contadas como erro e puladas — o scan nunca para no meio.
/// </summary>
public sealed class Scanner(BaseDeAssinaturas baseDeAssinaturas)
{
    public RelatorioScan Escanear(string caminho, OpcoesScan? opcoes = null)
    {
        opcoes ??= new OpcoesScan();
        var relatorio = new RelatorioScan();
        var cronometro = Stopwatch.StartNew();

        if (File.Exists(caminho))
        {
            EscanearArquivo(new FileInfo(caminho), relatorio, opcoes);
        }
        else if (Directory.Exists(caminho))
        {
            // Pilha manual em vez de recursão: sobrevive a "acesso negado"
            // em subpastas sem derrubar a enumeração inteira.
            var pilha = new Stack<DirectoryInfo>();
            pilha.Push(new DirectoryInfo(caminho));

            while (pilha.Count > 0)
            {
                if (opcoes.Cancelamento.IsCancellationRequested) { relatorio.Cancelado = true; break; }
                var pasta = pilha.Pop();
                try
                {
                    foreach (var sub in pasta.EnumerateDirectories())
                    {
                        // não escaneia a própria quarentena nem links simbólicos (evita loops)
                        if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if (string.Equals(sub.FullName, Quarentena.PastaPadrao, StringComparison.OrdinalIgnoreCase)) continue;
                        pilha.Push(sub);
                    }
                    foreach (var arquivo in pasta.EnumerateFiles())
                    {
                        if (opcoes.Cancelamento.IsCancellationRequested) { relatorio.Cancelado = true; break; }
                        EscanearArquivo(arquivo, relatorio, opcoes);
                    }
                }
                catch (UnauthorizedAccessException) { relatorio.Erros++; }
                catch (IOException) { relatorio.Erros++; }
            }
        }
        else
        {
            throw new FileNotFoundException($"Caminho não encontrado: {caminho}");
        }

        cronometro.Stop();
        relatorio.Duracao = cronometro.Elapsed;
        return relatorio;
    }

    private void EscanearArquivo(FileInfo arquivo, RelatorioScan relatorio, OpcoesScan opcoes)
    {
        if (opcoes.LimiteBytes > 0 && arquivo.Length > opcoes.LimiteBytes)
        {
            relatorio.ArquivosIgnorados++;
            return;
        }

        opcoes.AoEscanear?.Invoke(arquivo.FullName, relatorio.ArquivosEscaneados);

        try
        {
            var hashes = CalculadoraDeHash.Calcular(arquivo.FullName);
            relatorio.ArquivosEscaneados++;
            relatorio.BytesEscaneados += arquivo.Length;

            var assinatura = baseDeAssinaturas.Consultar(hashes);
            if (assinatura is not null)
            {
                var deteccao = new Deteccao(arquivo.FullName, hashes, assinatura);
                relatorio.Deteccoes.Add(deteccao);
                opcoes.AoDetectar?.Invoke(deteccao);
            }
        }
        catch (UnauthorizedAccessException) { relatorio.Erros++; }
        catch (IOException) { relatorio.Erros++; }
    }
}
