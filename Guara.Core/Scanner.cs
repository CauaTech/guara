using System.Diagnostics;

namespace Guara.Core;

/// <summary>Um arquivo detectado como ameaça durante o scan.</summary>
public sealed record Deteccao(string Caminho, ResultadoHash Hashes, Assinatura Assinatura);

/// <summary>
/// Resposta de uma consulta à base.
///
/// O tipo existe para separar "não está na base" de "não consegui perguntar".
/// Um simples null confundia os dois, e o scan acabava anunciando que o
/// arquivo estava limpo quando, na verdade, nem chegou a ser consultado.
/// </summary>
public readonly record struct RespostaConsulta(Assinatura? Assinatura, bool Verificado)
{
    /// <summary>Consultei e não está na base.</summary>
    public static RespostaConsulta Limpo { get; } = new(null, true);

    /// <summary>Não consegui consultar (rede fora, servidor recusando).</summary>
    public static RespostaConsulta NaoVerificado { get; } = new(null, false);

    /// <summary>Consultei e está na base.</summary>
    public static RespostaConsulta Ameaca(Assinatura assinatura) => new(assinatura, true);
}

/// <summary>
/// Resultado completo de uma varredura.
///
/// Os contadores são atualizados de várias threads ao mesmo tempo (a varredura
/// é paralela), por isso usam Interlocked em vez de incremento comum — sem
/// isso o total sai menor que o real, sem erro nenhum aparecer.
/// </summary>
public sealed class RelatorioScan
{
    private int _escaneados, _ignorados, _erros, _naoVerificados;
    private long _bytes;

    public int ArquivosEscaneados => _escaneados;
    public long BytesEscaneados => _bytes;
    public int ArquivosIgnorados => _ignorados;
    public int Erros => _erros;

    /// <summary>
    /// Arquivos lidos mas que não puderam ser consultados na base. Enquanto
    /// isso for maior que zero, o resultado "nada encontrado" é incompleto e
    /// precisa ser apresentado como tal.
    /// </summary>
    public int NaoVerificados => _naoVerificados;

    public bool Cancelado { get; internal set; }
    public TimeSpan Duracao { get; internal set; }

    private readonly List<Deteccao> _deteccoes = [];
    private readonly Lock _trava = new();

    /// <summary>Cópia das detecções, segura de percorrer enquanto o scan roda.</summary>
    public IReadOnlyList<Deteccao> Deteccoes
    {
        get { lock (_trava) return _deteccoes.ToArray(); }
    }

    internal int ContarEscaneado(long bytes)
    {
        Interlocked.Add(ref _bytes, bytes);
        return Interlocked.Increment(ref _escaneados);
    }

    internal void ContarIgnorado() => Interlocked.Increment(ref _ignorados);
    internal void ContarErro() => Interlocked.Increment(ref _erros);
    internal void ContarNaoVerificado() => Interlocked.Increment(ref _naoVerificados);

    internal void Adicionar(Deteccao deteccao)
    {
        lock (_trava) _deteccoes.Add(deteccao);
    }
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

    /// <summary>
    /// Consulta usada quando a base instalada não reconhece o arquivo — é por
    /// aqui que entra a base online. Deve ser síncrona: o scan já roda fora da
    /// thread de interface. Use <see cref="RespostaConsulta.NaoVerificado"/>
    /// quando não der para perguntar, para o relatório não dar o arquivo como
    /// limpo sem ter conferido.
    /// </summary>
    public Func<ResultadoHash, RespostaConsulta>? ConsultaAdicional { get; init; }

    /// <summary>
    /// Quantos arquivos processar ao mesmo tempo.
    ///
    /// Vale bem mais do que parece: cada arquivo é uma leitura de disco, um
    /// cálculo de hash e — quando a base é online — uma ida e volta de rede de
    /// uns 10 ms. Sequencialmente a máquina passa a maior parte do tempo
    /// esperando, sem fazer nada.
    /// </summary>
    public int Paralelismo { get; init; } = Math.Clamp(Environment.ProcessorCount, 2, 16);
}

/// <summary>
/// Varre arquivos e pastas comparando hashes contra a base de assinaturas.
/// Pastas inacessíveis são contadas como erro e puladas — o scan nunca para no meio.
/// </summary>
/// <param name="baseDeAssinaturas">
/// Base instalada, quando houver. Pode ser nula: nesse caso só vale a
/// <see cref="OpcoesScan.ConsultaAdicional"/> (a consulta à base online).
/// </param>
public sealed class Scanner(BaseDeAssinaturas? baseDeAssinaturas = null)
{
    /// <summary>
    /// Varre vários lugares de uma vez, somando tudo num relatório só.
    /// Um caminho que não existe mais é pulado — numa verificação do
    /// computador inteiro, não dá para parar tudo porque um pendrive saiu.
    /// </summary>
    public RelatorioScan EscanearVarios(IEnumerable<string> caminhos, OpcoesScan? opcoes = null)
    {
        opcoes ??= new OpcoesScan();
        var total = new RelatorioScan();
        var cronometro = Stopwatch.StartNew();

        foreach (var caminho in caminhos)
        {
            if (opcoes.Cancelamento.IsCancellationRequested) { total.Cancelado = true; break; }
            if (!File.Exists(caminho) && !Directory.Exists(caminho)) continue;

            var parcial = Escanear(caminho, opcoes, total);
            if (parcial.Cancelado) { total.Cancelado = true; break; }
        }

        cronometro.Stop();
        total.Duracao = cronometro.Elapsed;
        return total;
    }

    public RelatorioScan Escanear(string caminho, OpcoesScan? opcoes = null)
        => Escanear(caminho, opcoes, null);

    private RelatorioScan Escanear(string caminho, OpcoesScan? opcoes, RelatorioScan? acumulado)
    {
        opcoes ??= new OpcoesScan();
        var relatorio = acumulado ?? new RelatorioScan();
        var cronometro = Stopwatch.StartNew();

        if (File.Exists(caminho))
        {
            EscanearArquivo(new FileInfo(caminho), relatorio, opcoes);
        }
        else if (Directory.Exists(caminho))
        {
            // A enumeração fica numa thread só (percorrer pasta é barato e
            // sequencial por natureza); o caro — ler, hashear e consultar —
            // roda em paralelo.
            try
            {
                Parallel.ForEach(
                    EnumerarArquivos(caminho, relatorio, opcoes),
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Max(opcoes.Paralelismo, 1),
                        CancellationToken = opcoes.Cancelamento,
                    },
                    arquivo => EscanearArquivo(arquivo, relatorio, opcoes));
            }
            catch (OperationCanceledException)
            {
                relatorio.Cancelado = true;
            }
        }
        else
        {
            throw new FileNotFoundException($"Caminho não encontrado: {caminho}");
        }

        cronometro.Stop();
        // Quando faz parte de uma varredura maior, quem soma o tempo é o
        // EscanearVarios — aqui só o caso de um caminho só.
        if (acumulado is null) relatorio.Duracao = cronometro.Elapsed;
        return relatorio;
    }

    /// <summary>
    /// Percorre a árvore de pastas sem recursão, para sobreviver a "acesso
    /// negado" numa subpasta sem derrubar a varredura inteira. Devolve os
    /// arquivos aos poucos, conforme encontra.
    /// </summary>
    private static IEnumerable<FileInfo> EnumerarArquivos(
        string raiz, RelatorioScan relatorio, OpcoesScan opcoes)
    {
        var pilha = new Stack<DirectoryInfo>();
        pilha.Push(new DirectoryInfo(raiz));

        while (pilha.Count > 0)
        {
            if (opcoes.Cancelamento.IsCancellationRequested) yield break;
            var pasta = pilha.Pop();

            FileInfo[] arquivos;
            try
            {
                foreach (var sub in pasta.EnumerateDirectories())
                {
                    // Não entra na própria quarentena nem segue link simbólico
                    // (evita andar em círculo).
                    if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (string.Equals(sub.FullName, Quarentena.PastaPadrao, StringComparison.OrdinalIgnoreCase)) continue;
                    pilha.Push(sub);
                }
                arquivos = pasta.GetFiles();
            }
            catch (UnauthorizedAccessException) { relatorio.ContarErro(); continue; }
            catch (IOException) { relatorio.ContarErro(); continue; }

            foreach (var arquivo in arquivos)
            {
                if (opcoes.Cancelamento.IsCancellationRequested) yield break;
                yield return arquivo;
            }
        }
    }

    /// <summary>
    /// Processa um arquivo. Roda em várias threads ao mesmo tempo, então tudo
    /// aqui passa pelos contadores atômicos do relatório.
    /// </summary>
    private void EscanearArquivo(FileInfo arquivo, RelatorioScan relatorio, OpcoesScan opcoes)
    {
        long tamanho;
        try
        {
            tamanho = arquivo.Length;
        }
        catch (IOException) { relatorio.ContarErro(); return; }

        if (opcoes.LimiteBytes > 0 && tamanho > opcoes.LimiteBytes)
        {
            relatorio.ContarIgnorado();
            return;
        }

        try
        {
            var hashes = CalculadoraDeHash.Calcular(arquivo.FullName);
            int total = relatorio.ContarEscaneado(tamanho);
            opcoes.AoEscanear?.Invoke(arquivo.FullName, total);

            var assinatura = baseDeAssinaturas?.Consultar(hashes);
            if (assinatura is null && opcoes.ConsultaAdicional is { } consultar)
            {
                var resposta = consultar(hashes);
                if (!resposta.Verificado) relatorio.ContarNaoVerificado();
                assinatura = resposta.Assinatura;
            }

            if (assinatura is not null)
            {
                var deteccao = new Deteccao(arquivo.FullName, hashes, assinatura);
                relatorio.Adicionar(deteccao);
                opcoes.AoDetectar?.Invoke(deteccao);
            }
        }
        catch (UnauthorizedAccessException) { relatorio.ContarErro(); }
        catch (IOException) { relatorio.ContarErro(); }
    }
}
