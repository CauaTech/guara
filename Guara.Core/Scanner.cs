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

/// <summary>Resultado completo de uma varredura.</summary>
public sealed class RelatorioScan
{
    public int ArquivosEscaneados { get; internal set; }
    public long BytesEscaneados { get; internal set; }
    public int ArquivosIgnorados { get; internal set; }
    public int Erros { get; internal set; }

    /// <summary>
    /// Arquivos lidos mas que não puderam ser consultados na base. Enquanto
    /// isso for maior que zero, o resultado "nada encontrado" é incompleto e
    /// precisa ser apresentado como tal.
    /// </summary>
    public int NaoVerificados { get; internal set; }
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

    /// <summary>
    /// Consulta usada quando a base instalada não reconhece o arquivo — é por
    /// aqui que entra a base online. Deve ser síncrona: o scan já roda fora da
    /// thread de interface. Use <see cref="RespostaConsulta.NaoVerificado"/>
    /// quando não der para perguntar, para o relatório não dar o arquivo como
    /// limpo sem ter conferido.
    /// </summary>
    public Func<ResultadoHash, RespostaConsulta>? ConsultaAdicional { get; init; }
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
        // Quando faz parte de uma varredura maior, quem soma o tempo é o
        // EscanearVarios — aqui só o caso de um caminho só.
        if (acumulado is null) relatorio.Duracao = cronometro.Elapsed;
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

            var assinatura = baseDeAssinaturas?.Consultar(hashes);
            if (assinatura is null && opcoes.ConsultaAdicional is { } consultar)
            {
                var resposta = consultar(hashes);
                if (!resposta.Verificado) relatorio.NaoVerificados++;
                assinatura = resposta.Assinatura;
            }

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
