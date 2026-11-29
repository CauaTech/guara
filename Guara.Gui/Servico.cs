using System.IO;
using System.Text.Json;
using Guara.Core;

namespace Guara.Gui;

/// <summary>Estado persistido entre execuções (último scan etc.).</summary>
public sealed class EstadoApp
{
    public DateTime? UltimoScan { get; set; }
    public int UltimoTotalArquivos { get; set; }
    public int UltimoTotalAmeacas { get; set; }
}

/// <summary>
/// Ponto único de acesso da interface ao núcleo: consulta à base, quarentena
/// e estado persistido.
///
/// A base não fica no computador: o Guará pergunta ao servidor, mandando só um
/// pedaço do hash. Assim o que é aprovado lá passa a valer na hora, sem
/// ninguém precisar baixar nada — e sem o servidor descobrir quais arquivos
/// existem aqui.
/// </summary>
public static class Servico
{
    public static readonly string PastaDados = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Guará");

    private static readonly string ArquivoEstado = Path.Combine(PastaDados, "estado.json");
    private static readonly string ArquivoConfig = Path.Combine(PastaDados, "config.json");

    public static Quarentena Quarentena { get; } = new();
    public static EstadoApp Estado { get; private set; } = new();
    public static Configuracoes Config { get; private set; } = new();

    /// <summary>
    /// Consulta à base pela internet. Fica nulo quando a pessoa desliga a
    /// opção ou quando o endereço configurado não é válido.
    /// </summary>
    public static ConsultaOnline? Online { get; private set; }

    /// <summary>Houve falha de rede na última consulta?</summary>
    public static bool SemConexao { get; private set; }

    /// <summary>
    /// Consulta à base em versão síncrona, para o Scanner usar. Devolve null
    /// quando não há rede, marcando <see cref="SemConexao"/> — quem chama
    /// decide como avisar a pessoa.
    /// </summary>
    public static RespostaConsulta ConsultarSincrono(ResultadoHash hashes)
    {
        if (Online is not { } online) return RespostaConsulta.NaoVerificado;
        try
        {
            var achado = online.ConsultarAsync(hashes).GetAwaiter().GetResult();
            SemConexao = false;
            return achado is null ? RespostaConsulta.Limpo : RespostaConsulta.Ameaca(achado);
        }
        catch
        {
            SemConexao = true;
            return RespostaConsulta.NaoVerificado;
        }
    }

    /// <summary>Recria a consulta online conforme a configuração atual.</summary>
    public static void AplicarConfiguracaoOnline()
    {
        Online?.Dispose();
        Online = null;
        SemConexao = false;
        if (!Config.UsarBaseOnline) return;

        try
        {
            Online = new ConsultaOnline(Config.EnderecoServidor);
        }
        catch (UriFormatException)
        {
            // Endereço inválido: fica sem consulta até a pessoa corrigir.
        }
    }

    public static void MarcarSemConexao() => SemConexao = true;
    public static void MarcarConexaoOk() => SemConexao = false;

    /// <summary>Confere se o servidor da base está respondendo.</summary>
    public static async Task<bool> ConferirConexaoAsync()
    {
        if (Online is not { } online) return false;
        bool noAr = await online.EstaNoArAsync();
        SemConexao = !noAr;
        return noAr;
    }

    public static void Iniciar()
    {
        Directory.CreateDirectory(PastaDados);
        try
        {
            if (File.Exists(ArquivoEstado))
                Estado = JsonSerializer.Deserialize<EstadoApp>(File.ReadAllText(ArquivoEstado)) ?? new EstadoApp();
        }
        catch { Estado = new EstadoApp(); }
        try
        {
            if (File.Exists(ArquivoConfig))
                Config = JsonSerializer.Deserialize<Configuracoes>(File.ReadAllText(ArquivoConfig)) ?? new Configuracoes();
        }
        catch { Config = new Configuracoes(); }

        AplicarConfiguracaoOnline();
    }

    public static void SalvarConfig()
    {
        try
        {
            File.WriteAllText(ArquivoConfig,
                JsonSerializer.Serialize(Config, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* preferência é conveniência; falha ao salvar não pode derrubar o app */ }
    }

    public static void SalvarEstado()
    {
        try
        {
            File.WriteAllText(ArquivoEstado,
                JsonSerializer.Serialize(Estado, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* estado é conveniência; falha ao salvar não pode derrubar o app */ }
    }
}
