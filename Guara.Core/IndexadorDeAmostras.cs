using System.Diagnostics;

namespace Guara.Core;

/// <summary>Resumo da indexação de uma pasta de amostras.</summary>
public sealed class RelatorioIndexacao
{
    public int ArquivosLidos { get; internal set; }
    public int ArquivosVazios { get; internal set; }
    public int ArquivosComErro { get; internal set; }
    public long BytesLidos { get; internal set; }
    public TimeSpan Duracao { get; internal set; }
    public RelatorioCompilacao Pacote { get; internal set; } = new();

    /// <summary>Primeiros erros encontrados, para mostrar à pessoa (não guarda todos).</summary>
    public List<string> Erros { get; } = [];
}

public sealed class OpcoesIndexacao
{
    /// <summary>Quantos arquivos processar ao mesmo tempo.</summary>
    public int Paralelismo { get; init; } = Math.Min(Environment.ProcessorCount, 8);

    /// <summary>Chamado de tempos em tempos com uma linha de status.</summary>
    public Action<string>? Progresso { get; init; }

    public CancellationToken Cancelamento { get; init; }
}

/// <summary>
/// Varre uma pasta de amostras de malware e gera o pacote .gbase com os hashes
/// de cada arquivo (MD5, SHA-1 e SHA-256 numa única leitura de disco).
///
/// É o caminho para quem baixa os torrents do VirusShare: em vez de subir
/// dezenas de GB de amostras, gera-se aqui um pacote de poucas centenas de MB
/// com o que o antivírus realmente precisa saber.
///
/// Dois cuidados que o código toma sozinho, porque errar neles cria falso
/// positivo em massa no computador de quem usa o Guará:
///   - arquivo vazio é pulado (o hash de um arquivo de 0 byte marcaria como
///     ameaça todo arquivo vazio do mundo);
///   - arquivos repetidos entre torrents entram uma vez só.
/// </summary>
public static class IndexadorDeAmostras
{
    public static RelatorioIndexacao Indexar(
        string pastaDeAmostras,
        string saida,
        string rotulo,
        OpcoesIndexacao? opcoes = null)
    {
        opcoes ??= new OpcoesIndexacao();
        if (!Directory.Exists(pastaDeAmostras))
            throw new DirectoryNotFoundException($"Pasta não encontrada: {pastaDeAmostras}");

        var relatorio = new RelatorioIndexacao();
        var cronometro = Stopwatch.StartNew();
        using var construtor = new ConstrutorDePacote(rotulo);

        opcoes.Progresso?.Invoke("Listando arquivos…");
        var arquivos = Directory.EnumerateFiles(pastaDeAmostras, "*", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        });

        int lidos = 0, vazios = 0, erros = 0;
        long bytes = 0;
        var travaErros = new Lock();

        try
        {
            Parallel.ForEach(
                arquivos,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = opcoes.Paralelismo,
                    CancellationToken = opcoes.Cancelamento,
                },
                arquivo =>
                {
                    try
                    {
                        var info = new FileInfo(arquivo);
                        if (info.Length == 0)
                        {
                            Interlocked.Increment(ref vazios);
                            return;
                        }

                        var hashes = CalculadoraDeHash.Calcular(arquivo);
                        construtor.AdicionarTodos(hashes);

                        Interlocked.Add(ref bytes, info.Length);
                        int total = Interlocked.Increment(ref lidos);
                        if (total % 2000 == 0)
                            opcoes.Progresso?.Invoke(
                                $"{total:N0} amostras lidas · {bytes / 1024.0 / 1024 / 1024:N1} GB…");
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                    {
                        // Acontece bastante quando o antivírus do sistema apaga
                        // ou tranca a amostra enquanto o Guará a está lendo.
                        Interlocked.Increment(ref erros);
                        lock (travaErros)
                            if (relatorio.Erros.Count < 10)
                                relatorio.Erros.Add($"{Path.GetFileName(arquivo)}: {e.Message}");
                    }
                });
        }
        catch (OperationCanceledException)
        {
            // segue adiante e grava o que já foi lido
        }

        relatorio.ArquivosLidos = lidos;
        relatorio.ArquivosVazios = vazios;
        relatorio.ArquivosComErro = erros;
        relatorio.BytesLidos = bytes;

        opcoes.Progresso?.Invoke("Ordenando e removendo repetidos…");
        relatorio.Pacote = construtor.Finalizar(saida, opcoes.Cancelamento);
        relatorio.Duracao = cronometro.Elapsed;
        return relatorio;
    }
}
