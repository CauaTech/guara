using System.Text.Json;
using Guara.Core;

var pastaDados = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Guará");
var pastaBase = Path.Combine(pastaDados, "Base");
Directory.CreateDirectory(pastaBase);

// Endereço do servidor da base: o mesmo que a interface gráfica usa.
var enderecoServidor = LerEnderecoDoServidor();

return args switch
{
    ["scan", var caminho, .. var resto] => ComandoScan(caminho, resto),
    ["db", "add", var arquivo] => ComandoDbAdd(arquivo),
    ["db", "info"] => ComandoDbInfo(),
    ["db", "compilar", var saida, var rotulo, .. var listas] when listas.Length > 0
        => ComandoDbCompilar(saida, rotulo, listas),
    ["db", "instalar", var pacote] => ComandoDbInstalar(pacote),
    ["db", "indexar", var pastaAmostras, var saidaIdx, var rotuloIdx, .. var opcoesIdx]
        => ComandoDbIndexar(pastaAmostras, saidaIdx, rotuloIdx, opcoesIdx),
    ["quarentena", "listar"] => ComandoQuarentenaListar(),
    ["quarentena", "restaurar", var id] => ComandoQuarentenaRestaurar(id, null),
    ["quarentena", "restaurar", var id, var destino] => ComandoQuarentenaRestaurar(id, destino),
    ["quarentena", "excluir", var id] => ComandoQuarentenaExcluir(id),
    _ => Ajuda(),
};

int ComandoScan(string caminho, string[] opcoesExtras)
{
    using var baseAssinaturas = CarregarBase();
    using var online = AbrirConsultaOnline();

    if (baseAssinaturas.Total == 0 && online is null)
    {
        Aviso("Não tenho base para comparar.");
        Console.WriteLine($"  Servidor configurado: {enderecoServidor}");
        Console.WriteLine("  Confira sua internet, ou instale um pacote com 'guara db instalar <pacote.gbase>'.");
        return 2;
    }

    bool quarentenar = opcoesExtras.Contains("--quarentena");
    long limiteBytes = 512L * 1024 * 1024;
    int idxLimite = Array.IndexOf(opcoesExtras, "--limite-mb");
    if (idxLimite >= 0 && idxLimite + 1 < opcoesExtras.Length && long.TryParse(opcoesExtras[idxLimite + 1], out var mb))
        limiteBytes = mb <= 0 ? 0 : mb * 1024 * 1024;

    if (online is not null) Console.WriteLine($"Base online: {enderecoServidor}");
    if (baseAssinaturas.Total > 0)
        Console.WriteLine($"Base instalada: {baseAssinaturas.Total:N0} assinaturas");
    Console.WriteLine($"Escaneando: {caminho}");
    Console.WriteLine();

    var scanner = new Scanner(baseAssinaturas.Total > 0 ? baseAssinaturas : null);
    var relatorio = scanner.Escanear(caminho, new OpcoesScan
    {
        LimiteBytes = limiteBytes,
        ConsultaAdicional = online is null ? null : hashes =>
        {
            try
            {
                var achado = online.ConsultarAsync(hashes).GetAwaiter().GetResult();
                return achado is null ? RespostaConsulta.Limpo : RespostaConsulta.Ameaca(achado);
            }
            catch { return RespostaConsulta.NaoVerificado; }
        },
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

    if (relatorio.NaoVerificados > 0)
        Aviso($"ATENÇÃO: {relatorio.NaoVerificados:N0} arquivo(s) não puderam ser consultados na base. " +
              "Sobre esses eu não sei dizer nada — o resultado abaixo está incompleto.");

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
    using var baseAssinaturas = CarregarBase();
    Console.WriteLine($"Pasta da base: {pastaBase}");

    var pacotes = Directory.GetFiles(pastaBase, "*" + FormatoBase.Extensao);
    var listas = Directory.GetFiles(pastaBase, "*.txt");
    if (pacotes.Length == 0 && listas.Length == 0)
    {
        Console.WriteLine("(vazia — use 'guara db add <arquivo>' ou 'guara db instalar <pacote.gbase>')");
        return 0;
    }

    foreach (var pacote in baseAssinaturas.Pacotes)
        Console.WriteLine($"  - {Path.GetFileName(pacote.Caminho)} · {pacote.Total:N0} hashes · " +
            $"{new FileInfo(pacote.Caminho).Length / 1024.0 / 1024:N0} MB · rótulo \"{pacote.Rotulo}\"");
    foreach (var f in listas)
        Console.WriteLine($"  - {Path.GetFileName(f)} ({new FileInfo(f).Length / 1024.0:N0} KB)");

    Console.WriteLine($"Total: {baseAssinaturas.Total:N0} assinaturas " +
        $"({baseAssinaturas.TotalEmPacotes:N0} em pacotes no disco, {baseAssinaturas.TotalEmTexto:N0} em listas na memória)");
    return 0;
}

int ComandoDbCompilar(string saida, string rotulo, string[] listas)
{
    var arquivos = new List<string>();
    foreach (var item in listas)
    {
        if (Directory.Exists(item))
            arquivos.AddRange(Directory.EnumerateFiles(item, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".md5", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)));
        else if (File.Exists(item)) arquivos.Add(item);
        else { Aviso($"Não encontrei: {item}"); return 2; }
    }

    if (arquivos.Count == 0) { Aviso("Nenhuma lista de hashes para compilar."); return 2; }

    if (!saida.EndsWith(FormatoBase.Extensao, StringComparison.OrdinalIgnoreCase))
        saida += FormatoBase.Extensao;

    Console.WriteLine($"Compilando {arquivos.Count} arquivo(s) em {saida}");
    Console.WriteLine($"Rótulo das detecções: \"{rotulo}\"");
    Console.WriteLine();

    RelatorioCompilacao relatorio;
    try
    {
        relatorio = CompiladorDeBase.Compilar(arquivos, saida, rotulo, progresso: mensagem =>
        {
            if (Console.IsOutputRedirected) { Console.WriteLine(mensagem); return; }
            Console.Write("\r" + mensagem.PadRight(Math.Max(Console.WindowWidth - 1, 1)));
        });
    }
    catch (Exception e) { Console.WriteLine(); Aviso(e.Message); return 2; }

    Console.WriteLine();
    Console.WriteLine();
    Console.WriteLine($"Linhas lidas:     {relatorio.LinhasLidas:N0}");
    Console.WriteLine($"Hashes válidos:   {relatorio.HashesValidos:N0}");
    if (relatorio.LinhasIgnoradas > 0)
        Console.WriteLine($"Linhas ignoradas: {relatorio.LinhasIgnoradas:N0} (comentário, cabeçalho ou formato desconhecido)");
    Console.WriteLine($"Repetidos:        {relatorio.Duplicados:N0} (descartados)");
    Console.WriteLine($"Únicos no pacote: {relatorio.TotalUnicos:N0} " +
        $"({relatorio.Sha256:N0} SHA-256, {relatorio.Sha1:N0} SHA-1, {relatorio.Md5:N0} MD5)");
    Console.WriteLine($"Tamanho:          {relatorio.BytesSaida / 1024.0 / 1024:N1} MB");
    Console.WriteLine($"Tempo:            {relatorio.Duracao.TotalSeconds:N1}s");
    Ok($"Pacote pronto: {saida}");
    return 0;
}

int ComandoDbIndexar(string pastaAmostras, string saida, string rotulo, string[] opcoesExtras)
{
    if (!Directory.Exists(pastaAmostras)) { Aviso($"Pasta não encontrada: {pastaAmostras}"); return 2; }

    int paralelismo = Math.Min(Environment.ProcessorCount, 8);
    int idx = Array.IndexOf(opcoesExtras, "--paralelo");
    if (idx >= 0 && idx + 1 < opcoesExtras.Length && int.TryParse(opcoesExtras[idx + 1], out var p) && p > 0)
        paralelismo = p;

    Console.WriteLine($"Indexando amostras de: {pastaAmostras}");
    Console.WriteLine($"Rótulo das detecções:  \"{rotulo}\"");
    Console.WriteLine($"Arquivos em paralelo:  {paralelismo}");
    Console.WriteLine();
    Aviso("ATENÇÃO: essa pasta contém malware de verdade.");
    Console.WriteLine("  - Não execute nada aí dentro.");
    Console.WriteLine("  - Se o antivírus do sistema estiver ativo, ele vai apagar as amostras");
    Console.WriteLine("    enquanto o Guará lê. Use uma máquina isolada ou exclua a pasta da");
    Console.WriteLine("    verificação em tempo real antes de indexar.");
    Console.WriteLine("  - Não deixe arquivo legítimo nessa pasta: o hash dele entraria na base");
    Console.WriteLine("    e viraria falso positivo para todo mundo.");
    Console.WriteLine();

    RelatorioIndexacao relatorio;
    try
    {
        relatorio = IndexadorDeAmostras.Indexar(pastaAmostras, saida, rotulo, new OpcoesIndexacao
        {
            Paralelismo = paralelismo,
            Progresso = mensagem =>
            {
                if (Console.IsOutputRedirected) { Console.WriteLine(mensagem); return; }
                Console.Write("\r" + mensagem.PadRight(Math.Max(Console.WindowWidth - 1, 1)));
            },
        });
    }
    catch (Exception e) { Console.WriteLine(); Aviso(e.Message); return 2; }

    Console.WriteLine();
    Console.WriteLine();
    Console.WriteLine($"Amostras lidas:   {relatorio.ArquivosLidos:N0} ({relatorio.BytesLidos / 1024.0 / 1024 / 1024:N1} GB)");
    if (relatorio.ArquivosVazios > 0)
        Console.WriteLine($"Vazios pulados:   {relatorio.ArquivosVazios:N0} (indexar arquivo de 0 byte criaria falso positivo)");
    if (relatorio.ArquivosComErro > 0)
    {
        Aviso($"Com erro:         {relatorio.ArquivosComErro:N0} (provavelmente apagados pelo antivírus do sistema)");
        foreach (var erro in relatorio.Erros) Console.WriteLine($"    {erro}");
    }
    Console.WriteLine($"Hashes gerados:   {relatorio.Pacote.HashesValidos:N0} (3 por amostra)");
    Console.WriteLine($"Repetidos:        {relatorio.Pacote.Duplicados:N0} (descartados)");
    Console.WriteLine($"Únicos no pacote: {relatorio.Pacote.TotalUnicos:N0} " +
        $"({relatorio.Pacote.Sha256:N0} SHA-256, {relatorio.Pacote.Sha1:N0} SHA-1, {relatorio.Pacote.Md5:N0} MD5)");
    Console.WriteLine($"Tamanho:          {relatorio.Pacote.BytesSaida / 1024.0 / 1024:N1} MB");
    Console.WriteLine($"Tempo:            {relatorio.Duracao.TotalMinutes:N1} min");
    Ok($"Pacote pronto: {saida}");
    return 0;
}

int ComandoDbInstalar(string pacote)
{
    if (!File.Exists(pacote)) { Aviso($"Arquivo não encontrado: {pacote}"); return 2; }

    try
    {
        using var teste = new BaseBinaria(pacote);
        Console.WriteLine($"Pacote válido: {teste.Total:N0} hashes · rótulo \"{teste.Rotulo}\"");
    }
    catch (Exception e) { Aviso(e.Message); return 2; }

    var destino = Path.Combine(pastaBase, Path.GetFileName(pacote));
    File.Copy(pacote, destino, overwrite: true);
    Ok($"Instalado em {destino}");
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
    baseAssinaturas.CarregarPasta(pastaBase);
    return baseAssinaturas;
}

/// <summary>Abre a consulta à base do servidor, ou null se ele não responder.</summary>
ConsultaOnline? AbrirConsultaOnline()
{
    try
    {
        var consulta = new ConsultaOnline(enderecoServidor);
        return consulta.EstaNoArAsync().GetAwaiter().GetResult() ? consulta : null;
    }
    catch { return null; }
}

/// <summary>Lê o endereço do servidor do mesmo config.json da interface gráfica.</summary>
string LerEnderecoDoServidor()
{
    var doAmbiente = Environment.GetEnvironmentVariable("GUARA_SERVIDOR");
    if (!string.IsNullOrWhiteSpace(doAmbiente)) return doAmbiente;

    try
    {
        var arquivo = Path.Combine(pastaDados, "config.json");
        if (File.Exists(arquivo))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(arquivo));
            if (json.RootElement.TryGetProperty("EnderecoServidor", out var valor)
                && valor.GetString() is { Length: > 0 } endereco)
                return endereco;
        }
    }
    catch { /* configuração ilegível: cai no padrão */ }

    return "http://localhost:5080";
}

int Ajuda()
{
    Console.WriteLine("""
        Guará — antivírus open source por assinaturas

        Uso:
          guara scan <caminho> [--quarentena] [--limite-mb N]
              Escaneia um arquivo ou pasta (recursivo).
              --quarentena   neutraliza automaticamente o que for detectado
              --limite-mb N  pula arquivos maiores que N MB (padrão 512; 0 = sem limite)

          guara db add <arquivo>    importa uma lista de hashes (.txt) para a base local
          guara db info             mostra o estado da base de assinaturas

          guara db compilar <saida.gbase> <rótulo> <listas...>
              Transforma listas gigantes de hashes num pacote compacto.
              Aceita arquivos .txt/.csv/.md5/.zip ou pastas inteiras.
              Ordena, remove repetidos e grava 16 bytes por MD5 (em vez de 33).
              Ex.: guara db compilar virusshare.gbase VirusShare D:\listas

          guara db indexar <pasta-de-amostras> <saida.gbase> <rótulo> [--paralelo N]
              Varre uma pasta de amostras de malware e gera o pacote com os
              hashes delas. É o caminho para os torrents do VirusShare: em vez
              de guardar 50 GB de amostras, fica um pacote de algumas centenas
              de MB. Desligue o antivírus do sistema para essa pasta antes.

          guara db instalar <pacote.gbase>
              Confere e instala um pacote compilado na base local.

          guara quarentena listar
          guara quarentena restaurar <id> [novo-destino]
          guara quarentena excluir <id>

        Códigos de saída: 0 = limpo, 1 = ameaças encontradas, 2 = erro de uso.
        """);
    return 0;
}

void Ok(string msg) { Console.ForegroundColor = ConsoleColor.Green; Console.WriteLine(msg); Console.ResetColor(); }
void Aviso(string msg) { Console.ForegroundColor = ConsoleColor.Yellow; Console.WriteLine(msg); Console.ResetColor(); }
void Alerta(string msg) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine(msg); Console.ResetColor(); }
