namespace Guara.Core;

/// <summary>
/// Onde varrer em cada tipo de verificação.
/// </summary>
public static class LocaisDeVarredura
{
    /// <summary>
    /// Verificação rápida: as pastas onde arquivo baixado e anexo de e-mail
    /// costumam parar. Cobre a maior parte do risco real em poucos minutos.
    /// </summary>
    public static List<string> Rapida()
    {
        var pastas = new List<string>();
        void Juntar(Environment.SpecialFolder pasta) => Juntar2(Environment.GetFolderPath(pasta));
        void Juntar2(string caminho)
        {
            if (!string.IsNullOrEmpty(caminho) && Directory.Exists(caminho)
                && !pastas.Contains(caminho, StringComparer.OrdinalIgnoreCase))
                pastas.Add(caminho);
        }

        var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Juntar2(Path.Combine(perfil, "Downloads"));
        Juntar(Environment.SpecialFolder.Desktop);
        Juntar(Environment.SpecialFolder.MyDocuments);
        Juntar2(Path.GetTempPath());
        Juntar2(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft", "Windows", "Start Menu", "Programs", "Startup"));
        return pastas;
    }

    /// <summary>
    /// Verificação completa: todos os discos fixos da máquina. Unidades de rede
    /// e CD ficam de fora — varrer rede pela rede seria lento sem necessidade.
    /// </summary>
    public static List<string> Computador()
    {
        var discos = new List<string>();
        foreach (var unidade in DriveInfo.GetDrives())
        {
            try
            {
                if (unidade.DriveType != DriveType.Fixed || !unidade.IsReady) continue;
                discos.Add(unidade.RootDirectory.FullName);
            }
            catch (IOException) { /* unidade sumiu entre listar e abrir */ }
        }
        return discos;
    }
}
