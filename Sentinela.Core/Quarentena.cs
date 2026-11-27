using System.Text.Json;

namespace Sentinela.Core;

/// <summary>Registro de um arquivo em quarentena (gravado como .json ao lado do .quar).</summary>
public sealed record ItemQuarentena(
    string Id,
    string CaminhoOriginal,
    string NomeAmeaca,
    string AlgoritmoDeteccao,
    string Sha256,
    DateTime DataQuarentena);

/// <summary>
/// Quarentena: neutraliza o arquivo detectado movendo-o para uma pasta isolada
/// com os bytes transformados por XOR — assim ele deixa de ser executável e
/// nenhum duplo-clique acidental consegue rodá-lo. A operação é reversível
/// (restaurar aplica o XOR de novo).
/// </summary>
public sealed class Quarentena
{
    private const byte ChaveXor = 0x55;

    public static readonly string PastaPadrao = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Sentinela", "Quarentena");

    private readonly string _pasta;

    public Quarentena(string? pasta = null)
    {
        _pasta = pasta ?? PastaPadrao;
        Directory.CreateDirectory(_pasta);
    }

    /// <summary>Move a detecção para a quarentena e apaga o original. Retorna o item criado.</summary>
    public ItemQuarentena Enviar(Deteccao deteccao)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        var destino = Path.Combine(_pasta, id + ".quar");

        CopiarComXor(deteccao.Caminho, destino);

        var item = new ItemQuarentena(
            id,
            deteccao.Caminho,
            deteccao.Assinatura.NomeAmeaca,
            deteccao.Assinatura.Algoritmo,
            deteccao.Hashes.Sha256,
            DateTime.Now);

        File.WriteAllText(
            Path.Combine(_pasta, id + ".json"),
            JsonSerializer.Serialize(item, new JsonSerializerOptions { WriteIndented = true }));

        File.Delete(deteccao.Caminho);
        return item;
    }

    public List<ItemQuarentena> Listar()
    {
        var itens = new List<ItemQuarentena>();
        foreach (var json in Directory.EnumerateFiles(_pasta, "*.json"))
        {
            var item = JsonSerializer.Deserialize<ItemQuarentena>(File.ReadAllText(json));
            if (item is not null) itens.Add(item);
        }
        return [.. itens.OrderBy(i => i.DataQuarentena)];
    }

    /// <summary>Restaura um item para o caminho original (ou um destino alternativo).</summary>
    public string Restaurar(string id, string? destinoAlternativo = null)
    {
        var quar = Path.Combine(_pasta, id + ".quar");
        var json = Path.Combine(_pasta, id + ".json");
        if (!File.Exists(quar) || !File.Exists(json))
            throw new FileNotFoundException($"Item '{id}' não existe na quarentena.");

        var item = JsonSerializer.Deserialize<ItemQuarentena>(File.ReadAllText(json))!;
        var destino = destinoAlternativo ?? item.CaminhoOriginal;

        if (File.Exists(destino))
            throw new IOException($"Já existe um arquivo em {destino} — informe outro destino.");

        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        CopiarComXor(quar, destino); // XOR é simétrico: aplicar de novo restaura
        File.Delete(quar);
        File.Delete(json);
        return destino;
    }

    /// <summary>Apaga definitivamente um item da quarentena.</summary>
    public void Excluir(string id)
    {
        var quar = Path.Combine(_pasta, id + ".quar");
        var json = Path.Combine(_pasta, id + ".json");
        if (!File.Exists(json))
            throw new FileNotFoundException($"Item '{id}' não existe na quarentena.");
        if (File.Exists(quar)) File.Delete(quar);
        File.Delete(json);
    }

    private static void CopiarComXor(string origem, string destino)
    {
        using var entrada = File.OpenRead(origem);
        using var saida = File.Create(destino);
        var buffer = new byte[1024 * 1024];
        int lidos;
        while ((lidos = entrada.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < lidos; i++) buffer[i] ^= ChaveXor;
            saida.Write(buffer, 0, lidos);
        }
    }
}
