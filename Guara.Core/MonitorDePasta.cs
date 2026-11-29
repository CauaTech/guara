using System.Collections.Concurrent;

namespace Guara.Core;

/// <summary>
/// Vigia uma pasta (recursivamente) e avisa quando um arquivo novo de tipo
/// arriscado termina de ser gravado — pensado para a pasta Downloads.
/// Navegadores baixam com nome temporário (.crdownload, .part) e renomeiam no
/// fim, por isso escuta criação E renomeação, e espera o arquivo parar de
/// crescer antes de avisar.
/// </summary>
public sealed class MonitorDePasta : IDisposable
{
    /// <summary>Tipos que valem uma verificação automática ao chegar.</summary>
    public static readonly HashSet<string> ExtensoesDeRisco = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".scr", ".com", ".pif", ".msi", ".msix", ".appx",
        ".bat", ".cmd", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh",
        ".jar", ".hta", ".lnk", ".iso", ".img", ".vhd",
        ".zip", ".rar", ".7z",
    };

    private readonly FileSystemWatcher _vigia;
    private readonly ConcurrentDictionary<string, byte> _emEspera = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Disparado (em thread de fundo) quando um arquivo novo está pronto para ser verificado.</summary>
    public event Action<string>? ArquivoPronto;

    public string Pasta { get; }

    public MonitorDePasta(string pasta)
    {
        Pasta = pasta;
        _vigia = new FileSystemWatcher(pasta)
        {
            IncludeSubdirectories = true,
            InternalBufferSize = 64 * 1024,
            NotifyFilter = NotifyFilters.FileName,
        };
        _vigia.Created += (_, e) => Chegou(e.FullPath);
        _vigia.Renamed += (_, e) => Chegou(e.FullPath);
    }

    /// <summary>Liga/desliga a vigilância sem destruir o objeto.</summary>
    public bool Ativo
    {
        get => _vigia.EnableRaisingEvents;
        set => _vigia.EnableRaisingEvents = value;
    }

    private void Chegou(string caminho)
    {
        if (!ExtensoesDeRisco.Contains(Path.GetExtension(caminho))) return;
        if (!_emEspera.TryAdd(caminho, 0)) return; // já tem uma espera em andamento para ele

        _ = Task.Run(async () =>
        {
            try
            {
                if (await EsperarFicarEstavel(caminho))
                    ArquivoPronto?.Invoke(caminho);
            }
            catch { /* vigilância nunca pode derrubar o app */ }
            finally { _emEspera.TryRemove(caminho, out _); }
        });
    }

    /// <summary>
    /// Espera o arquivo parar de crescer e ficar legível (até ~30 s).
    /// Retorna false se ele sumiu no meio (ex.: download cancelado).
    /// </summary>
    private static async Task<bool> EsperarFicarEstavel(string caminho)
    {
        long tamanhoAnterior = -1;
        for (int tentativa = 0; tentativa < 60; tentativa++)
        {
            await Task.Delay(500);
            try
            {
                var info = new FileInfo(caminho);
                if (!info.Exists) return false;
                if (info.Length == tamanhoAnterior)
                {
                    // Tamanho estável: confirma que dá para abrir para leitura.
                    using (File.Open(caminho, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete)) { }
                    return true;
                }
                tamanhoAnterior = info.Length;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch (IOException) { /* ainda em uso; tenta de novo */ }
            catch (UnauthorizedAccessException) { /* idem */ }
        }
        return File.Exists(caminho); // desistiu de esperar: avisa mesmo assim
    }

    public void Dispose() => _vigia.Dispose();
}
