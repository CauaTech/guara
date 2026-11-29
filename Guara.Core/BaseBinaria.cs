using System.Buffers;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace Guara.Core;

/// <summary>
/// Um pacote de base compilado (.gbase) aberto para consulta.
///
/// O arquivo é mapeado em memória e consultado por busca binária, sem ser copiado
/// para dentro do processo: uma base de 1 GB consome praticamente nada de RAM do
/// Guará — o sistema operacional pagina sob demanda as poucas páginas que a busca
/// toca (cerca de 27 saltos para 70 milhões de hashes).
/// </summary>
public sealed unsafe class BaseBinaria : IDisposable
{
    private readonly MemoryMappedFile _mapa;
    private readonly MemoryMappedViewAccessor _vista;
    private readonly byte* _inicio;

    private readonly byte* _md5;
    private readonly byte* _sha1;
    private readonly byte* _sha256;

    public string Caminho { get; }
    public string Rotulo { get; }
    public int TotalMd5 { get; }
    public int TotalSha1 { get; }
    public int TotalSha256 { get; }
    public long Total => (long)TotalMd5 + TotalSha1 + TotalSha256;

    public BaseBinaria(string caminho)
    {
        Caminho = caminho;
        var tamanhoArquivo = new FileInfo(caminho).Length;
        if (tamanhoArquivo < 24)
            throw new InvalidDataException($"'{Path.GetFileName(caminho)}' não é um pacote de base válido (muito curto).");

        _mapa = MemoryMappedFile.CreateFromFile(caminho, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
        _vista = _mapa.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        _vista.SafeMemoryMappedViewHandle.AcquirePointer(ref _inicio);

        var cabecalho = new ReadOnlySpan<byte>(_inicio, 24);
        if (!cabecalho[..8].SequenceEqual(FormatoBase.Assinatura))
        {
            Dispose();
            throw new InvalidDataException($"'{Path.GetFileName(caminho)}' não é um pacote de base do Guará.");
        }

        TotalMd5 = BitConverter.ToInt32(cabecalho[8..12]);
        TotalSha1 = BitConverter.ToInt32(cabecalho[12..16]);
        TotalSha256 = BitConverter.ToInt32(cabecalho[16..20]);
        int tamanhoRotulo = BitConverter.ToInt32(cabecalho[20..24]);

        if (TotalMd5 < 0 || TotalSha1 < 0 || TotalSha256 < 0 || tamanhoRotulo is < 0 or > 4096)
        {
            Dispose();
            throw new InvalidDataException($"'{Path.GetFileName(caminho)}' tem cabeçalho inconsistente.");
        }

        Rotulo = tamanhoRotulo == 0
            ? ""
            : Encoding.UTF8.GetString(new ReadOnlySpan<byte>(_inicio + 24, tamanhoRotulo));

        long offset = 24 + tamanhoRotulo;
        _md5 = _inicio + offset;
        offset += (long)TotalMd5 * FormatoBase.TamanhoMd5;
        _sha1 = _inicio + offset;
        offset += (long)TotalSha1 * FormatoBase.TamanhoSha1;
        _sha256 = _inicio + offset;
        offset += (long)TotalSha256 * FormatoBase.TamanhoSha256;

        if (offset > tamanhoArquivo)
        {
            Dispose();
            throw new InvalidDataException(
                $"'{Path.GetFileName(caminho)}' está incompleto: o cabeçalho anuncia mais hashes do que o arquivo tem. " +
                "Pode ter sido cortado no meio de um download.");
        }
    }

    /// <summary>Consulta os três hashes de um arquivo. Null = não está nesta base.</summary>
    public Assinatura? Consultar(ResultadoHash hashes)
    {
        Span<byte> bytes = stackalloc byte[FormatoBase.TamanhoSha256];

        if (TotalSha256 > 0 && TentarConverter(hashes.Sha256, bytes[..FormatoBase.TamanhoSha256])
            && Contem(_sha256, TotalSha256, FormatoBase.TamanhoSha256, bytes[..FormatoBase.TamanhoSha256]))
            return new Assinatura("SHA-256", hashes.Sha256, Rotulo);

        if (TotalSha1 > 0 && TentarConverter(hashes.Sha1, bytes[..FormatoBase.TamanhoSha1])
            && Contem(_sha1, TotalSha1, FormatoBase.TamanhoSha1, bytes[..FormatoBase.TamanhoSha1]))
            return new Assinatura("SHA-1", hashes.Sha1, Rotulo);

        if (TotalMd5 > 0 && TentarConverter(hashes.Md5, bytes[..FormatoBase.TamanhoMd5])
            && Contem(_md5, TotalMd5, FormatoBase.TamanhoMd5, bytes[..FormatoBase.TamanhoMd5]))
            return new Assinatura("MD5", hashes.Md5, Rotulo);

        return null;
    }

    /// <summary>
    /// Percorre todos os hashes do pacote, em bytes. Usado para importar um
    /// pacote já pronto para dentro de outro lugar (o banco do servidor, por
    /// exemplo). Cada item é uma cópia nova, segura de guardar.
    /// </summary>
    public IEnumerable<byte[]> TodosOsHashes()
    {
        for (int i = 0; i < TotalMd5; i++) yield return Copiar(0, i);
        for (int i = 0; i < TotalSha1; i++) yield return Copiar(1, i);
        for (int i = 0; i < TotalSha256; i++) yield return Copiar(2, i);
    }

    /// <summary>Copia um hash do arquivo mapeado para um vetor novo.</summary>
    private byte[] Copiar(int bloco, int indice)
    {
        var (inicio, tamanho) = bloco switch
        {
            0 => ((IntPtr)_md5, FormatoBase.TamanhoMd5),
            1 => ((IntPtr)_sha1, FormatoBase.TamanhoSha1),
            _ => ((IntPtr)_sha256, FormatoBase.TamanhoSha256),
        };
        var destino = new byte[tamanho];
        new ReadOnlySpan<byte>((byte*)inicio + (long)indice * tamanho, tamanho).CopyTo(destino);
        return destino;
    }

    private static bool TentarConverter(string hex, Span<byte> destino) =>
        Convert.FromHexString(hex, destino, out _, out var escritos) == OperationStatus.Done
        && escritos == destino.Length;

    /// <summary>Busca binária num bloco ordenado de hashes de tamanho fixo.</summary>
    private static bool Contem(byte* bloco, int quantidade, int tamanho, ReadOnlySpan<byte> alvo)
    {
        int baixo = 0, alto = quantidade - 1;
        while (baixo <= alto)
        {
            int meio = baixo + (alto - baixo) / 2;
            var atual = new ReadOnlySpan<byte>(bloco + (long)meio * tamanho, tamanho);
            int comparacao = atual.SequenceCompareTo(alvo);
            if (comparacao == 0) return true;
            if (comparacao < 0) baixo = meio + 1;
            else alto = meio - 1;
        }
        return false;
    }

    public void Dispose()
    {
        if (_inicio is not null) _vista.SafeMemoryMappedViewHandle.ReleasePointer();
        _vista?.Dispose();
        _mapa?.Dispose();
    }
}
