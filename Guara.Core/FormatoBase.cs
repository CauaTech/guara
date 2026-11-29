using System.Text;

namespace Guara.Core;

/// <summary>
/// Formato do pacote de base compilado (.gbase).
///
/// Por que existe: uma lista de hashes em texto gasta 33 bytes por MD5 e, carregada
/// num dicionário, passa de 100 bytes por hash em RAM — 70 milhões de hashes ficariam
/// perto de 10 GB e simplesmente não cabem. Aqui cada MD5 ocupa 16 bytes em disco,
/// os blocos ficam ordenados, e a consulta é busca binária direto no arquivo mapeado
/// em memória: o processo não carrega a base, o sistema pagina só o que a busca toca.
///
/// Leiaute:
///   0   "GUARADB1"         8 bytes ASCII
///   8   qtdMd5             int32 little-endian
///   12  qtdSha1            int32
///   16  qtdSha256          int32
///   20  tamanhoRotulo      int32
///   24  rótulo             UTF-8, tamanhoRotulo bytes (nome reportado na detecção)
///   ... bloco MD5          qtdMd5    × 16 bytes, ordenado, sem repetição
///       bloco SHA-1        qtdSha1   × 20 bytes, ordenado, sem repetição
///       bloco SHA-256      qtdSha256 × 32 bytes, ordenado, sem repetição
///
/// O rótulo é um nome por pacote (ex.: "VirusShare") em vez de um nome por hash:
/// guardar o nome de cada ameaça custaria mais espaço que os próprios hashes.
/// </summary>
public static class FormatoBase
{
    public const string Extensao = ".gbase";
    public static readonly byte[] Assinatura = "GUARADB1"u8.ToArray();

    public const int TamanhoMd5 = 16;
    public const int TamanhoSha1 = 20;
    public const int TamanhoSha256 = 32;

    /// <summary>Tamanho em bytes do cabeçalho, já contando o rótulo.</summary>
    public static int TamanhoCabecalho(string rotulo) => 24 + Encoding.UTF8.GetByteCount(rotulo);

    /// <summary>Converte o comprimento de um hash em hexadecimal no tamanho em bytes (0 = não reconhecido).</summary>
    public static int TamanhoPorHex(int comprimentoHex) => comprimentoHex switch
    {
        32 => TamanhoMd5,
        40 => TamanhoSha1,
        64 => TamanhoSha256,
        _ => 0,
    };
}
