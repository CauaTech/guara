using System.Security.Cryptography;

namespace Sentinela.Core;

/// <summary>Hashes de um arquivo, calculados em uma única leitura do disco.</summary>
public sealed record ResultadoHash(string Md5, string Sha1, string Sha256);

public static class CalculadoraDeHash
{
    private const int TamanhoBuffer = 1024 * 1024; // 1 MB

    /// <summary>
    /// Calcula MD5, SHA-1 e SHA-256 lendo o arquivo uma única vez.
    /// Ler uma vez e alimentar os três algoritmos é muito mais rápido do que
    /// abrir o arquivo três vezes — o gargalo de um antivírus é o disco, não a CPU.
    /// </summary>
    public static ResultadoHash Calcular(string caminho)
    {
        using var md5 = MD5.Create();
        using var sha1 = SHA1.Create();
        using var sha256 = SHA256.Create();

        using var stream = new FileStream(
            caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            TamanhoBuffer, FileOptions.SequentialScan);

        var buffer = new byte[TamanhoBuffer];
        int lidos;
        while ((lidos = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            md5.TransformBlock(buffer, 0, lidos, null, 0);
            sha1.TransformBlock(buffer, 0, lidos, null, 0);
            sha256.TransformBlock(buffer, 0, lidos, null, 0);
        }

        md5.TransformFinalBlock([], 0, 0);
        sha1.TransformFinalBlock([], 0, 0);
        sha256.TransformFinalBlock([], 0, 0);

        return new ResultadoHash(
            Convert.ToHexStringLower(md5.Hash!),
            Convert.ToHexStringLower(sha1.Hash!),
            Convert.ToHexStringLower(sha256.Hash!));
    }
}
