namespace Guara.Core;

/// <summary>Resultado de uma consulta à base: qual algoritmo bateu e o nome da ameaça, se conhecido.</summary>
public sealed record Assinatura(string Algoritmo, string Hash, string NomeAmeaca);

/// <summary>
/// Base de assinaturas em memória. Carrega listas de hashes de malware
/// (MD5, SHA-1 e SHA-256, identificados pelo comprimento) e responde
/// consultas em tempo constante via dicionário.
///
/// Formatos aceitos por linha (linhas com # são comentário):
///   hash
///   hash,NomeDaAmeaca
///   hash;NomeDaAmeaca
///   hash NomeDaAmeaca
/// </summary>
public sealed class BaseDeAssinaturas : IDisposable
{
    private readonly Dictionary<string, string> _md5 = new();
    private readonly Dictionary<string, string> _sha1 = new();
    private readonly Dictionary<string, string> _sha256 = new();

    /// <summary>
    /// Pacotes .gbase abertos. São consultados por busca binária no arquivo
    /// mapeado em memória, então milhões de hashes não ocupam RAM do processo.
    /// </summary>
    private readonly List<BaseBinaria> _pacotes = [];

    public long TotalMd5 => _md5.Count + _pacotes.Sum(p => (long)p.TotalMd5);
    public long TotalSha1 => _sha1.Count + _pacotes.Sum(p => (long)p.TotalSha1);
    public long TotalSha256 => _sha256.Count + _pacotes.Sum(p => (long)p.TotalSha256);

    /// <summary>Hashes vindos de listas .txt carregadas em memória.</summary>
    public int TotalEmTexto => _md5.Count + _sha1.Count + _sha256.Count;

    /// <summary>Hashes vindos de pacotes .gbase (ficam em disco).</summary>
    public long TotalEmPacotes => _pacotes.Sum(p => p.Total);

    public long Total => TotalEmTexto + TotalEmPacotes;

    public IReadOnlyList<BaseBinaria> Pacotes => _pacotes;

    /// <summary>Abre um pacote .gbase para consulta.</summary>
    public void CarregarPacote(string caminho) => _pacotes.Add(new BaseBinaria(caminho));

    /// <summary>
    /// Carrega tudo o que houver na pasta: pacotes .gbase e listas .txt.
    /// Retorna quantos hashes passaram a ser conhecidos.
    /// </summary>
    public long CarregarPasta(string pasta)
    {
        if (!Directory.Exists(pasta)) return 0;
        long antes = Total;
        foreach (var pacote in Directory.EnumerateFiles(pasta, "*" + FormatoBase.Extensao))
            CarregarPacote(pacote);
        foreach (var lista in Directory.EnumerateFiles(pasta, "*.txt"))
            CarregarArquivo(lista);
        return Total - antes;
    }

    /// <summary>Carrega um arquivo de hashes. Retorna quantas assinaturas válidas foram adicionadas.</summary>
    public int CarregarArquivo(string caminho)
    {
        int adicionadas = 0;
        foreach (var linhaBruta in File.ReadLines(caminho))
        {
            var linha = linhaBruta.Trim();
            if (linha.Length == 0 || linha.StartsWith('#')) continue;

            // separa "hash" de um possível nome de ameaça
            string hash = linha;
            string nome = "";
            int separador = linha.IndexOfAny([',', ';', '\t', ' ']);
            if (separador > 0)
            {
                hash = linha[..separador];
                nome = linha[(separador + 1)..].Trim().Trim('"');
            }

            hash = hash.ToLowerInvariant();
            if (!EhHexadecimal(hash)) continue;

            var destino = hash.Length switch
            {
                32 => _md5,
                40 => _sha1,
                64 => _sha256,
                _ => null,
            };
            if (destino is null) continue;

            if (destino.TryAdd(hash, nome)) adicionadas++;
        }
        return adicionadas;
    }

    /// <summary>Consulta os três hashes de um arquivo contra a base. Null = arquivo limpo.</summary>
    public Assinatura? Consultar(ResultadoHash hashes)
    {
        // Listas em texto primeiro: são as menores e trazem o nome exato da ameaça.
        if (_sha256.TryGetValue(hashes.Sha256, out var nome))
            return new Assinatura("SHA-256", hashes.Sha256, nome);
        if (_sha1.TryGetValue(hashes.Sha1, out nome))
            return new Assinatura("SHA-1", hashes.Sha1, nome);
        if (_md5.TryGetValue(hashes.Md5, out nome))
            return new Assinatura("MD5", hashes.Md5, nome);

        foreach (var pacote in _pacotes)
            if (pacote.Consultar(hashes) is { } achado) return achado;

        return null;
    }

    public void Dispose()
    {
        foreach (var pacote in _pacotes) pacote.Dispose();
        _pacotes.Clear();
    }

    private static bool EhHexadecimal(string s)
    {
        foreach (var c in s)
            if (c is not ((>= '0' and <= '9') or (>= 'a' and <= 'f'))) return false;
        return true;
    }
}
