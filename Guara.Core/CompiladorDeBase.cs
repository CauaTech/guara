using System.IO.Compression;

namespace Guara.Core;

/// <summary>
/// Transforma listas de hashes em texto (VirusShare, MalwareBazaar, etc.) num
/// único pacote .gbase compacto, ordenado e sem repetição.
///
/// É aqui que o peso some: listas em texto viram binário com metade do tamanho,
/// e o que é duplicado entre as fontes é descartado na máquina de quem publica —
/// não na VPS nem no computador de quem usa o Guará.
/// </summary>
public static class CompiladorDeBase
{
    /// <summary>Extensões tratadas como lista de hashes ao varrer uma pasta.</summary>
    public static readonly string[] ExtensoesDeLista = [".txt", ".csv", ".md5", ".sha1", ".sha256", ".zip"];

    /// <summary>
    /// Compila as listas em um pacote .gbase.
    /// </summary>
    /// <param name="entradas">Arquivos .txt/.csv/.md5 ou .zip contendo listas de hashes.</param>
    /// <param name="saida">Caminho do .gbase a criar.</param>
    /// <param name="rotulo">Nome reportado nas detecções deste pacote (ex.: "VirusShare").</param>
    /// <param name="progresso">Chamado de tempos em tempos com uma linha de status.</param>
    public static RelatorioCompilacao Compilar(
        IEnumerable<string> entradas,
        string saida,
        string rotulo,
        Action<string>? progresso = null,
        CancellationToken cancelamento = default)
    {
        var cronometro = System.Diagnostics.Stopwatch.StartNew();
        using var construtor = new ConstrutorDePacote(rotulo);

        long linhas = 0, ignoradas = 0;

        foreach (var entrada in entradas)
        {
            cancelamento.ThrowIfCancellationRequested();
            progresso?.Invoke($"Lendo {Path.GetFileName(entrada)}…");

            foreach (var linha in LerLinhas(entrada))
            {
                cancelamento.ThrowIfCancellationRequested();
                linhas++;

                if (!construtor.AdicionarHex(ExtrairHash(linha))) ignoradas++;

                if (linhas % 2_000_000 == 0)
                    progresso?.Invoke($"{linhas:N0} linhas lidas, {construtor.HashesRecebidos:N0} hashes…");
            }
        }

        progresso?.Invoke("Ordenando e removendo repetidos…");
        var relatorio = construtor.Finalizar(saida, cancelamento);
        relatorio.LinhasLidas = linhas;
        relatorio.LinhasIgnoradas = ignoradas;
        relatorio.Duracao = cronometro.Elapsed;
        return relatorio;
    }

    /// <summary>Lê as linhas de um arquivo de lista, abrindo .zip quando for o caso.</summary>
    private static IEnumerable<string> LerLinhas(string caminho)
    {
        if (!caminho.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var linha in File.ReadLines(caminho)) yield return linha;
            yield break;
        }

        using var zip = ZipFile.OpenRead(caminho);
        foreach (var entrada in zip.Entries)
        {
            if (entrada.Length == 0) continue;
            using var fluxo = entrada.Open();
            using var leitor = new StreamReader(fluxo);
            while (leitor.ReadLine() is { } linha) yield return linha;
        }
    }

    /// <summary>
    /// Pega o hash no começo da linha. Aceita "hash", "hash,nome", "hash;nome",
    /// "hash nome" e campos entre aspas (CSV do MalwareBazaar). Comentário com # é ignorado.
    /// </summary>
    private static ReadOnlySpan<char> ExtrairHash(ReadOnlySpan<char> linha)
    {
        linha = linha.Trim();
        if (linha.Length == 0 || linha[0] == '#') return default;
        if (linha[0] == '"') linha = linha[1..];

        int fim = linha.IndexOfAny(',', ';', '\t');
        int espaco = linha.IndexOf(' ');
        if (espaco >= 0 && (fim < 0 || espaco < fim)) fim = espaco;
        int aspas = linha.IndexOf('"');
        if (aspas >= 0 && (fim < 0 || aspas < fim)) fim = aspas;

        return fim < 0 ? linha : linha[..fim];
    }
}
