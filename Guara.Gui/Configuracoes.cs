namespace Guara.Gui;

/// <summary>Preferências da pessoa, persistidas em config.json.</summary>
public sealed class Configuracoes
{
    /// <summary>Vigiar a pasta Downloads e verificar arquivos novos.</summary>
    public bool MonitorarDownloads { get; set; } = true;

    /// <summary>
    /// Modo "perguntar antes": em vez de verificar sozinho, o Guará pergunta
    /// em uma notificação se deve verificar cada arquivo que chegar.
    /// </summary>
    public bool PerguntarAntesDeVerificar { get; set; }

    /// <summary>
    /// Consultar a base pela internet, além da base instalada. Assim não é
    /// preciso baixar nada: o que for aprovado no servidor vale na hora.
    /// A consulta não entrega quais arquivos existem aqui — só um pedaço do
    /// hash viaja (ver <see cref="Guara.Core.ConsultaOnline"/>).
    /// </summary>
    public bool UsarBaseOnline { get; set; } = true;

    /// <summary>
    /// Endereço do servidor da base. Para desenvolvimento local, troque em
    /// %LOCALAPPDATA%\Guará\config.json — o programa lê de lá.
    /// </summary>
    public string EnderecoServidor { get; set; } = "https://guara.thecorp.com.br";
}
