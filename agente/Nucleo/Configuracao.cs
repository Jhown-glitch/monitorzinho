namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Constantes e caminhos do agente. Tudo que é dado do usuário (tokens,
/// grade do deck, senha do OBS) mora em %AppData%\Bastidor, fora do
/// repositório.
/// </summary>
internal static class Configuracao
{
    /// <summary>Porta do servidor local (8765 é do monitorzinho antigo).</summary>
    public const int Porta = 8766;

    /// <summary>Versão do protocolo falado com o app (ver protocolo/PROTOCOLO.md).</summary>
    public const int VersaoProtocolo = 1;

    /// <summary>
    /// Versão do agente, mostrada na apresentação ("ola") e comparada
    /// com a release mais nova na atualização automática. Vem da versão
    /// embutida no executável: o workflow de release injeta a da tag
    /// (vX.Y.Z) e a compilação comum usa a do .csproj (0.2.0).
    /// </summary>
    public static string VersaoAgente
    {
        get
        {
            var versao = typeof(Configuracao).Assembly.GetName().Version;
            return versao is null
                ? "0.0.0"
                : $"{versao.Major}.{versao.Minor}.{versao.Build}";
        }
    }

    /// <summary>Nome amigável deste PC, anunciado na descoberta e no "ola".</summary>
    public static string NomeDoPc => Environment.MachineName;

    /// <summary>Pasta de dados locais: %AppData%\Bastidor (criada se não existir).</summary>
    public static string PastaDeDados
    {
        get
        {
            var pasta = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Bastidor");
            Directory.CreateDirectory(pasta);
            return pasta;
        }
    }

    /// <summary>Arquivo com os aparelhos pareados e seus tokens (nunca vai pro GitHub).</summary>
    public static string ArquivoDeAparelhos => Path.Combine(PastaDeDados, "aparelhos.json");

    /// <summary>Arquivo com a grade de atalhos do deck, editável pelo usuário.</summary>
    public static string ArquivoDoDeck => Path.Combine(PastaDeDados, "deck.json");

    /// <summary>Arquivo com a senha do OBS ({"senha":"..."}), nunca vai pro GitHub.</summary>
    public static string ArquivoDoObs => Path.Combine(PastaDeDados, "obs.json");

    /// <summary>
    /// Arquivo da conta do Spotify (client_id do usuário e autorização
    /// cifrada com DPAPI), nunca vai pro GitHub.
    /// </summary>
    public static string ArquivoDoSpotify => Path.Combine(PastaDeDados, "spotify.json");

    /// <summary>
    /// Preferências da janela do agente (abrir ao iniciar, comportamento
    /// do X e da atualização automática), editáveis na janela principal.
    /// </summary>
    public static string ArquivoDePreferencias =>
        Path.Combine(PastaDeDados, "preferencias.json");

    /// <summary>
    /// Pasta do backup da versão anterior do agente, guardado antes de
    /// cada atualização para poder voltar se a nova der problema.
    /// </summary>
    public static string PastaDeBackup => Path.Combine(PastaDeDados, "backup");

    /// <summary>Log simples do agente, para diagnosticar sem janela aberta.</summary>
    public static string ArquivoDeLog => Path.Combine(PastaDeDados, "agente.log");

    /// <summary>Escreve uma linha no log local; falhar no log nunca derruba o agente.</summary>
    public static void RegistrarLog(string mensagem)
    {
        try
        {
            File.AppendAllText(ArquivoDeLog,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {mensagem}{Environment.NewLine}");
        }
        catch
        {
            // Log é ajuda, não obrigação.
        }
    }
}
