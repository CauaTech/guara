using Sentinela.Core;

var pastaBase = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Sentinela", "Base");
Directory.CreateDirectory(pastaBase);

return args switch
{
    ["scan", var caminho, .. var resto] => ComandoScan(caminho, resto),
    ["db", "add", var arquivo] => ComandoDbAdd(arquivo),
    ["db", "info"] => ComandoDbInfo(),
    ["quarentena", "listar"] => ComandoQuarentenaListar(),
    ["quarentena", "restaurar", var id] => ComandoQuarentenaRestaurar(id, null),
    ["quarentena", "restaurar", var id, var destino] => ComandoQuarentenaRestaurar(id, destino),
    ["quarentena", "excluir", var id] => ComandoQuarentenaExcluir(id),
    _ => Ajuda(),
};

int ComandoScan(string caminho, string[] opcoesExtras)
{
    var baseAssinaturas = CarregarBase();
    if (baseAssinaturas.Total == 0)
    {
        Aviso("A base de assinaturas está vazia. Importe uma lista de hashes antes:");
        Console.WriteLine("  sentinela db add <arquivo-de-hashes.txt>");
        return 2;
    }

    bool quarentenar = opcoesExtras.Contains("--quarentena");
    long limiteBytes = 512L * 1024 * 1024;
    int idxLimite = Array.IndexOf(opcoesExtras, "--limite-mb");
    if (idxLimite >= 0 && idxLimite + 1 < opcoesExtras.Length && long.TryParse(opcoesExtras[idxLimite + 1], out var mb))
        limiteBytes = mb <= 0 ? 0 : mb * 1024 * 1024;

    Console.WriteLine($"Base carregada: {baseAssinaturas.Total:N0} assinaturas " +
        $"({baseAssinaturas.TotalSha256:N0} SHA-256, {baseAssinaturas.TotalSha1:N0} SHA-1, {baseAssinaturas.TotalMd5:N0} MD5)");
    Console.WriteLine($"Escaneando: {caminho}");
    Console.WriteLine();

    var scanner = new Scanner(baseAssinaturas);
    var relatorio = scanner.Escanear(caminho, new OpcoesScan
    {
        LimiteBytes = limiteBytes,
        AoEscanear = (arquivo, total) =>
        {
            // Console.WindowWidth estoura quando a saída é redirecionada (pipe/arquivo);
            // nesse caso a barra de progresso é simplesmente desligada.
            if (Console.IsOutputRedirected || total % 50 != 0) return;
            var nome = arquivo.Length > 70 ? "..." + arquivo[^67..] : arquivo;
            Console.Write($"\r[{total:N0}] {nome}".PadRight(Math.Max(Console.WindowWidth - 1, 1)));
        },
        AoDetectar = d =>
        {
            Console.WriteLine();
            Alerta($"AMEAÇA: {d.Caminho}");
            Console.WriteLine($"         {(d.Assinatura.NomeAmeaca.Length > 0 ? d.Assinatura.NomeAmeaca : "(sem nome na base)")} — detectado por {d.Assinatura.Algoritmo}");
        },
    });

    Console.WriteLine();
    Console.WriteLine();
    Console.WriteLine($"Arquivos escaneados: {relatorio.ArquivosEscaneados:N0} ({relatorio.BytesEscaneados / 1024.0 / 1024:N0} MB)");
    if (relatorio.ArquivosIgnorados > 0) Console.WriteLine($"Ignorados (acima do limite): {relatorio.ArquivosIgnorados:N0}");
    if (relatorio.Erros > 0) Console.WriteLine($"Inacessíveis: {relatorio.Erros:N0}");
    Console.WriteLine($"Tempo: {relatorio.Duracao.TotalSeconds:N1}s");

    if (relatorio.Deteccoes.Count == 0)
    {
        Ok("Nenhuma ameaça encontrada.");
        return 0;
    }

    Alerta($"{relatorio.Deteccoes.Count} ameaça(s) encontrada(s).");

    if (quarentenar)
    {
        var quarentena = new Quarentena();
        foreach (var deteccao in relatorio.Deteccoes)
        {
            try
            {
                var item = quarentena.Enviar(deteccao);
                Ok($"Quarentenado [{item.Id}]: {deteccao.Caminho}");
            }
            catch (Exception e)
            {
                Aviso($"Falha ao quarentenar {deteccao.Caminho}: {e.Message}");
            }
        }
    }
    else
    {
        Console.WriteLine("Rode com --quarentena para neutralizar os arquivos detectados.");
    }
    return 1;
}

int ComandoDbAdd(string arquivo)
{
    if (!File.Exists(arquivo)) { Aviso($"Arquivo não encontrado: {arquivo}"); return 2; }

    var teste = new BaseDeAssinaturas();
    int validas = teste.CarregarArquivo(arquivo);
    if (validas == 0)
    {
        Aviso("Nenhum hash válido nesse arquivo. Formato esperado: um hash por linha (MD5, SHA-1 ou SHA-256), opcionalmente seguido de vírgula e o nome da ameaça.");
        return 2;
    }

    var destino = Path.Combine(pastaBase, Path.GetFileName(arquivo));
    File.Copy(arquivo, destino, overwrite: true);
    Ok($"{validas:N0} assinaturas importadas de {Path.GetFileName(arquivo)}.");
    Console.WriteLine($"Base local: {pastaBase}");
    return 0;
}

int ComandoDbInfo()
{
    var baseAssinaturas = CarregarBase();
    Console.WriteLine($"Pasta da base: {pastaBase}");
    var arquivos = Directory.GetFiles(pastaBase, "*.txt");
    if (arquivos.Length == 0) { Console.WriteLine("(vazia — use 'sentinela db add <arquivo>')"); return 0; }
    foreach (var f in arquivos)
        Console.WriteLine($"  - {Path.GetFileName(f)} ({new FileInfo(f).Length / 1024.0:N0} KB)");
    Console.WriteLine($"Total em memória: {baseAssinaturas.Total:N0} assinaturas " +
        $"({baseAssinaturas.TotalSha256:N0} SHA-256, {baseAssinaturas.TotalSha1:N0} SHA-1, {baseAssinaturas.TotalMd5:N0} MD5)");
    return 0;
}

int ComandoQuarentenaListar()
{
    var itens = new Quarentena().Listar();
    if (itens.Count == 0) { Console.WriteLine("Quarentena vazia."); return 0; }
    foreach (var item in itens)
    {
        Console.WriteLine($"[{item.Id}] {item.DataQuarentena:dd/MM/yyyy HH:mm}");
        Console.WriteLine($"   Origem:  {item.CaminhoOriginal}");
        Console.WriteLine($"   Ameaça:  {(item.NomeAmeaca.Length > 0 ? item.NomeAmeaca : "(sem nome)")} ({item.AlgoritmoDeteccao})");
        Console.WriteLine($"   SHA-256: {item.Sha256}");
    }
    return 0;
}

int ComandoQuarentenaRestaurar(string id, string? destino)
{
    try
    {
        var caminho = new Quarentena().Restaurar(id, destino);
        Aviso($"Restaurado para: {caminho}");
        Aviso("ATENÇÃO: esse arquivo foi detectado como ameaça. Restaure apenas se tiver certeza de que é um falso positivo.");
        return 0;
    }
    catch (Exception e) { Aviso(e.Message); return 2; }
}

int ComandoQuarentenaExcluir(string id)
{
    try
    {
        new Quarentena().Excluir(id);
        Ok($"Item [{id}] excluído definitivamente.");
        return 0;
    }
    catch (Exception e) { Aviso(e.Message); return 2; }
}

BaseDeAssinaturas CarregarBase()
{
    var baseAssinaturas = new BaseDeAssinaturas();
    foreach (var arquivo in Directory.EnumerateFiles(pastaBase, "*.txt"))
        baseAssinaturas.CarregarArquivo(arquivo);
    return baseAssinaturas;
}

int Ajuda()
{
    Console.WriteLine("""
        Sentinela — antivírus open source por assinaturas

        Uso:
          sentinela scan <caminho> [--quarentena] [--limite-mb N]
              Escaneia um arquivo ou pasta (recursivo).
              --quarentena   neutraliza automaticamente o que for detectado
              --limite-mb N  pula arquivos maiores que N MB (padrão 512; 0 = sem limite)

          sentinela db add <arquivo>    importa uma lista de hashes de malware
          sentinela db info             mostra o estado da base de assinaturas

          sentinela quarentena listar
          sentinela quarentena restaurar <id> [novo-destino]
          sentinela quarentena excluir <id>

        Códigos de saída: 0 = limpo, 1 = ameaças encontradas, 2 = erro de uso.
        """);
    return 0;
}

void Ok(string msg) { Console.ForegroundColor = ConsoleColor.Green; Console.WriteLine(msg); Console.ResetColor(); }
void Aviso(string msg) { Console.ForegroundColor = ConsoleColor.Yellow; Console.WriteLine(msg); Console.ResetColor(); }
void Alerta(string msg) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine(msg); Console.ResetColor(); }
