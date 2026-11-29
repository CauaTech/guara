using System.Text.Json;

namespace Guara.Core;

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
        "Guará", "Quarentena");

    private readonly string _pasta;

    public Quarentena(string? pasta = null)
    {
        _pasta = pasta ?? PastaPadrao;
        Directory.CreateDirectory(_pasta);
    }

    /// <summary>
    /// Move a detecção para a toca e apaga o original. Retorna o item criado.
    ///
    /// Se qualquer passo falhar, desfaz o que já tinha feito: ficar com a
    /// cópia isolada e o arquivo original ainda no lugar seria o pior
    /// resultado — a pessoa veria o item na toca e acharia que está protegida,
    /// com a ameaça intacta no disco.
    /// </summary>
    public ItemQuarentena Enviar(Deteccao deteccao)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        var destino = Path.Combine(_pasta, id + ".quar");
        var registro = Path.Combine(_pasta, id + ".json");

        var item = new ItemQuarentena(
            id,
            deteccao.Caminho,
            deteccao.Assinatura.NomeAmeaca,
            deteccao.Assinatura.Algoritmo,
            deteccao.Hashes.Sha256,
            DateTime.Now);

        try
        {
            CopiarComXor(deteccao.Caminho, destino);
            File.WriteAllText(registro,
                JsonSerializer.Serialize(item, JsonDoGuara.Default.ItemQuarentena));
            File.Delete(deteccao.Caminho);
        }
        catch
        {
            // Não deixa meio-termo para trás.
            try { if (File.Exists(destino)) File.Delete(destino); } catch { }
            try { if (File.Exists(registro)) File.Delete(registro); } catch { }
            throw;
        }

        return item;
    }

    /// <summary>
    /// Lista o que está na toca. Um registro ilegível é pulado em vez de
    /// derrubar a listagem: senão um único arquivo corrompido esconderia todos
    /// os outros itens, e a pessoa acharia que a quarentena esvaziou sozinha.
    /// </summary>
    public List<ItemQuarentena> Listar()
    {
        var itens = new List<ItemQuarentena>();
        foreach (var json in Directory.EnumerateFiles(_pasta, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize(File.ReadAllText(json),
                        JsonDoGuara.Default.ItemQuarentena) is { } item)
                    itens.Add(item);
            }
            catch (JsonException) { /* registro corrompido */ }
            catch (IOException) { /* em uso neste instante */ }
        }
        return [.. itens.OrderBy(i => i.DataQuarentena)];
    }

    /// <summary>
    /// Restaura um item para o caminho original (ou um destino alternativo).
    ///
    /// Confere o SHA-256 depois de restaurar: se o arquivo isolado tiver sido
    /// corrompido no disco, devolver o conteúdo errado seria pior do que
    /// recusar — e o original já não existe mais para comparar.
    /// </summary>
    public string Restaurar(string id, string? destinoAlternativo = null)
    {
        var quar = Path.Combine(_pasta, id + ".quar");
        var json = Path.Combine(_pasta, id + ".json");
        if (!File.Exists(quar) || !File.Exists(json))
            throw new FileNotFoundException($"Item '{id}' não existe na quarentena.");

        ItemQuarentena item;
        try
        {
            item = JsonSerializer.Deserialize(File.ReadAllText(json), JsonDoGuara.Default.ItemQuarentena)
                   ?? throw new InvalidDataException("registro vazio");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException(
                $"O registro do item '{id}' está ilegível, então não sei para onde ele deve voltar. " +
                $"O arquivo isolado continua em {quar}.", e);
        }

        var destino = destinoAlternativo ?? item.CaminhoOriginal;
        if (File.Exists(destino))
            throw new IOException($"Já existe um arquivo em {destino} — informe outro destino.");

        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        CopiarComXor(quar, destino); // XOR é simétrico: aplicar de novo restaura

        // Confere antes de descartar a cópia isolada.
        if (!string.IsNullOrEmpty(item.Sha256))
        {
            var agora = CalculadoraDeHash.Calcular(destino).Sha256;
            if (!string.Equals(agora, item.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(destino);
                throw new InvalidDataException(
                    $"O arquivo isolado não confere com o que foi guardado — ele foi corrompido " +
                    $"desde que entrou na toca. Não restaurei nada; o item continua lá.");
            }
        }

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
