using System.Collections.Concurrent;
using System.Net;

namespace Guara.Core;

/// <summary>
/// Consulta a base do Guará pela internet, sem contar ao servidor quais
/// arquivos existem no computador.
///
/// Como: em vez de perguntar "você conhece o hash abc123…?", o programa manda
/// só os quatro primeiros dígitos ("abc1"), recebe de volta todos os hashes da
/// base que começam assim e faz a comparação final aqui dentro. O servidor vê
/// apenas o prefixo — que corresponde a um em cada 65.536 arquivos possíveis do
/// mundo — e não tem como saber se houve correspondência, nem se o prefixo veio
/// de um arquivo real ou de uma consulta qualquer.
///
/// É a mesma ideia que o Have I Been Pwned usa para conferir senhas vazadas.
/// </summary>
public sealed class ConsultaOnline : IDisposable
{
    /// <summary>Quantos dígitos hexadecimais do hash viajam até o servidor.</summary>
    public const int DigitosDoPrefixo = 4;

    private readonly HttpClient _http;
    private readonly bool _ehDono;
    private readonly ConcurrentDictionary<string, Balde> _cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Por quanto tempo um balde já baixado continua valendo.</summary>
    public TimeSpan ValidadeDoCache { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Teto de baldes guardados em memória.
    ///
    /// Numa varredura do disco inteiro o programa acaba pedindo quase todos os
    /// 65.536 baldes possíveis. Com uma base de milhões de hashes, cada balde
    /// passa de dezenas de KB — guardar todos consumiria vários GB de RAM num
    /// antivírus que se vende por ser leve. Ao estourar o teto, os mais antigos
    /// são descartados.
    /// </summary>
    public int MaximoDeBaldes { get; init; } = 4096;

    /// <summary>Nome reportado quando a base online reconhece o arquivo.</summary>
    public string Rotulo { get; init; } = "Guara.Online";

    public Uri EnderecoBase { get; }

    public ConsultaOnline(string enderecoBase, HttpClient? http = null)
    {
        EnderecoBase = new Uri(enderecoBase.TrimEnd('/') + "/", UriKind.Absolute);
        _ehDono = http is null;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Guara/1.0");
    }

    private sealed record Balde(HashSet<string> Hashes, DateTime BaixadoEm);

    /// <summary>
    /// Consulta os hashes de um arquivo. Null = a base online não reconhece.
    /// Lança <see cref="HttpRequestException"/> se não conseguir falar com o servidor —
    /// quem chama decide o que fazer sem rede.
    /// </summary>
    public async Task<Assinatura?> ConsultarAsync(ResultadoHash hashes, CancellationToken cancelamento = default)
    {
        var tipos = await TiposDaBaseAsync(cancelamento);

        // Do mais forte para o mais fraco: se o SHA-256 bate, é o veredito mais
        // confiável. Algoritmo que a base nem guarda é pulado — uma base só de
        // MD5 (as listas do VirusShare, por exemplo) custaria o triplo de
        // requisições se perguntássemos por SHA-256 e SHA-1 antes.
        foreach (var (algoritmo, hash, temNaBase) in new[]
                 {
                     ("SHA-256", hashes.Sha256, tipos.Sha256),
                     ("SHA-1", hashes.Sha1, tipos.Sha1),
                     ("MD5", hashes.Md5, tipos.Md5),
                 })
        {
            if (!temNaBase || string.IsNullOrEmpty(hash)) continue;
            var balde = await ObterBaldeAsync(hash[..DigitosDoPrefixo], cancelamento);
            if (balde.Contains(hash)) return new Assinatura(algoritmo, hash, Rotulo);
        }
        return null;
    }

    private (bool Md5, bool Sha1, bool Sha256)? _tipos;
    private readonly SemaphoreSlim _travaTipos = new(1, 1);

    /// <summary>Quais algoritmos a base guarda. Perguntado uma vez e guardado.</summary>
    private async Task<(bool Md5, bool Sha1, bool Sha256)> TiposDaBaseAsync(CancellationToken cancelamento)
    {
        if (_tipos is { } conhecido) return conhecido;

        await _travaTipos.WaitAsync(cancelamento);
        try
        {
            if (_tipos is { } jaVeio) return jaVeio;
            try
            {
                var corpo = await _http.GetStringAsync(new Uri(EnderecoBase, "api/estado"), cancelamento);
                using var json = System.Text.Json.JsonDocument.Parse(corpo);
                bool Tem(string nome) =>
                    json.RootElement.TryGetProperty(nome, out var v) && v.TryGetInt64(out var n) && n > 0;

                var achado = (Tem("md5"), Tem("sha1"), Tem("sha256"));
                // Servidor antigo, sem esses campos: pergunta por todos.
                _tipos = achado is (false, false, false) ? (true, true, true) : achado;
            }
            catch
            {
                // Sem resposta: tenta todos, em vez de deixar de consultar.
                _tipos = (true, true, true);
            }
            return _tipos.Value;
        }
        finally { _travaTipos.Release(); }
    }

    /// <summary>Busca (ou reaproveita do cache) o balde de hashes de um prefixo.</summary>
    private async Task<HashSet<string>> ObterBaldeAsync(string prefixo, CancellationToken cancelamento)
    {
        if (_cache.TryGetValue(prefixo, out var guardado)
            && DateTime.UtcNow - guardado.BaixadoEm < ValidadeDoCache)
            return guardado.Hashes;

        var resposta = await PedirComPacienciaAsync(prefixo, cancelamento);
        resposta.EnsureSuccessStatusCode();
        var corpo = await resposta.Content.ReadAsStringAsync(cancelamento);

        var conjunto = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var linha in corpo.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            conjunto.Add(linha);

        _cache[prefixo] = new Balde(conjunto, DateTime.UtcNow);
        if (_cache.Count > MaximoDeBaldes) PodarCache();
        return conjunto;
    }

    /// <summary>Descarta os baldes mais antigos até voltar a caber no teto.</summary>
    private void PodarCache()
    {
        // Mantém três quartos do teto, para não podar de novo a cada consulta.
        int manter = MaximoDeBaldes * 3 / 4;
        foreach (var velho in _cache.OrderBy(p => p.Value.BaixadoEm).Take(_cache.Count - manter))
            _cache.TryRemove(velho.Key, out _);
    }

    /// <summary>
    /// Pede o balde ao servidor. Se ele responder "muitas requisições", espera
    /// e tenta de novo — numa varredura isso acontece, e desistir aqui faria o
    /// arquivo passar sem ser verificado.
    /// </summary>
    private async Task<HttpResponseMessage> PedirComPacienciaAsync(string prefixo, CancellationToken cancelamento)
    {
        var endereco = new Uri(EnderecoBase, $"api/b/{prefixo}");
        HttpResponseMessage resposta = await _http.GetAsync(endereco, cancelamento);

        for (int tentativa = 0; tentativa < 4 && resposta.StatusCode == HttpStatusCode.TooManyRequests; tentativa++)
        {
            var espera = resposta.Headers.RetryAfter?.Delta
                         ?? TimeSpan.FromMilliseconds(400 * Math.Pow(2, tentativa));
            if (espera > TimeSpan.FromSeconds(30)) espera = TimeSpan.FromSeconds(30);

            resposta.Dispose();
            await Task.Delay(espera, cancelamento);
            resposta = await _http.GetAsync(endereco, cancelamento);
        }

        return resposta;
    }

    /// <summary>O servidor está respondendo?</summary>
    public async Task<bool> EstaNoArAsync(CancellationToken cancelamento = default)
    {
        try
        {
            var resposta = await _http.GetAsync(new Uri(EnderecoBase, "api/estado"), cancelamento);
            return resposta.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    /// <summary>Quantas ameaças a base online conhece. Null se não deu para perguntar.</summary>
    public async Task<long?> TotalDeAmeacasAsync(CancellationToken cancelamento = default)
    {
        try
        {
            var corpo = await _http.GetStringAsync(new Uri(EnderecoBase, "api/estado"), cancelamento);
            using var json = System.Text.Json.JsonDocument.Parse(corpo);
            return json.RootElement.TryGetProperty("hashes", out var total) ? total.GetInt64() : null;
        }
        catch { return null; }
    }

    public void EsquecerCache()
    {
        _cache.Clear();
        _tipos = null;
    }

    public void Dispose()
    {
        if (_ehDono) _http.Dispose();
    }
}
