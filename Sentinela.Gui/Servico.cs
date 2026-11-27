using System.IO;
using System.Text.Json;
using Sentinela.Core;

namespace Sentinela.Gui;

/// <summary>Estado persistido entre execuções (último scan etc.).</summary>
public sealed class EstadoApp
{
    public DateTime? UltimoScan { get; set; }
    public int UltimoTotalArquivos { get; set; }
    public int UltimoTotalAmeacas { get; set; }
}

/// <summary>
/// Ponto único de acesso da interface ao núcleo: base de assinaturas carregada,
/// quarentena e estado persistido.
/// </summary>
public static class Servico
{
    public static readonly string PastaDados = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sentinela");

    public static readonly string PastaBase = Path.Combine(PastaDados, "Base");

    private static readonly string ArquivoEstado = Path.Combine(PastaDados, "estado.json");

    public static BaseDeAssinaturas Base { get; private set; } = new();
    public static Quarentena Quarentena { get; } = new();
    public static EstadoApp Estado { get; private set; } = new();

    public static void Iniciar()
    {
        Directory.CreateDirectory(PastaBase);
        RecarregarBase();
        try
        {
            if (File.Exists(ArquivoEstado))
                Estado = JsonSerializer.Deserialize<EstadoApp>(File.ReadAllText(ArquivoEstado)) ?? new EstadoApp();
        }
        catch { Estado = new EstadoApp(); }
    }

    public static void RecarregarBase()
    {
        var nova = new BaseDeAssinaturas();
        foreach (var arquivo in Directory.EnumerateFiles(PastaBase, "*.txt"))
            nova.CarregarArquivo(arquivo);
        Base = nova;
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
