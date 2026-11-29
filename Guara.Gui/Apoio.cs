namespace Guara.Gui;

/// <summary>Uma faixa de apoio mensal (espelha a página apoie.html do kit de marca).</summary>
public sealed record FaixaApoio(string Nome, string Valor, string Beneficio, string Link, bool Destaque);

/// <summary>Uma linha da seção de transparência de custos.</summary>
public sealed record CustoApoio(string Item, string Porque);

/// <summary>Uma forma de ajudar o projeto sem dinheiro.</summary>
public sealed record FormaDeAjudar(string Titulo, string Texto);

/// <summary>
/// Ponto único dos dados de apoio ao projeto. Tudo o que depende de conta
/// real (Pix, plataforma de apoio mensal, e-mail) está aqui — trocar aqui
/// basta para a tela Apoiar ficar correta.
/// </summary>
public static class Apoio
{
    // ==========================================================
    // PENDENTE: trocar pelos dados reais antes de distribuir.
    // Enquanto começar com "PENDENTE", a tela avisa que não está
    // configurado em vez de mostrar chave ou link inválido.
    // ==========================================================
    public const string ChavePix = "PENDENTE-chave-pix";
    public const string EmailContato = "PENDENTE-email-do-projeto";
    public const string PaginaApoio = "PENDENTE-url-da-pagina-de-apoio";
    public const string PaginaProjeto = "https://github.com/";

    public static readonly FaixaApoio[] Faixas =
    [
        new("Pegada", "R$ 5/mês", "Seu nome na lista de apoiadores do site.",
            "PENDENTE-link-apoio-mensal", false),
        new("Faro", "R$ 20/mês", "Seu nome na tela Sobre do programa e acesso antecipado às versões beta.",
            "PENDENTE-link-apoio-mensal", true),
        new("Território", "R$ 50/mês", "Tudo acima, canal direto com a equipe e voto no que priorizar.",
            "PENDENTE-link-apoio-mensal", false),
    ];

    /// <summary>Para onde vai o dinheiro (texto da seção de transparência).</summary>
    public static readonly CustoApoio[] Custos =
    [
        new("Servidores da base de ameaças", "hospedar e distribuir as listas de hashes"),
        new("Certificado de assinatura de código", "para o Windows não alertar contra o instalador"),
        new("Máquinas de análise", "testar e caçar falso positivo antes de cada versão"),
        new("Domínio, e-mail e site", "manter o projeto no ar"),
    ];

    /// <summary>Formas de ajudar sem dinheiro.</summary>
    public static readonly FormaDeAjudar[] SemDinheiro =
    [
        new("Enviar amostras", "Mandar hashes e arquivos novos para a base crescer."),
        new("Reportar engano", "Avisar quando o Guará errar. Cada correção protege milhares."),
        new("Testar a beta", "Rodar a versão nova e contar o que quebrou."),
        new("Divulgar", "Compartilhar, gravar tutorial, traduzir o programa."),
    ];

    /// <summary>True quando o dado ainda é um marcador, não um valor real.</summary>
    public static bool NaoConfigurado(string valor) =>
        string.IsNullOrWhiteSpace(valor) || valor.StartsWith("PENDENTE", StringComparison.Ordinal);

    /// <summary>Algum dado de apoio ainda falta configurar?</summary>
    public static bool FaltaConfigurar =>
        NaoConfigurado(ChavePix) || NaoConfigurado(PaginaApoio) ||
        Faixas.Any(f => NaoConfigurado(f.Link));
}
