using System.Diagnostics;
using System.Text.Json.Nodes;
using Bastidor.Agente.Nucleo;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Bastidor.Agente.Midia;

/// <summary>
/// Módulo de mídia (Spotify): estado em tempo real e comandos.
/// - Estado vem da sessão de mídia do Windows (SMTC): faixa, artista,
///   capa, posição, duração e tocando/pausado.
/// - Se o SMTC falhar, cai para o título da janela do Spotify
///   ("Artista - Música"), igual ao monitorzinho antigo.
/// - Comandos apertam as teclas de mídia do Windows; volume usa as
///   teclas de volume (passos de ~2), guardando o último valor pedido.
/// Um erro aqui nunca derruba o agente: o estado vira "fechado"/"erro".
/// </summary>
internal sealed class ModuloMidia : IDisposable
{
    private readonly System.Threading.Timer _relogio;
    private string _ultimaAssinatura = "";
    private int _ultimoVolumePedido = 50;

    /// <summary>Disparado quando o estado muda (dados prontos para o protocolo).</summary>
    public event Action<JsonObject>? EstadoMudou;

    public ModuloMidia()
    {
        // Confere a cada 2 segundos; só avisa o app quando algo muda.
        _relogio = new System.Threading.Timer(
            _ => _ = ConferirAsync(), null, TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    /// <summary>Retrato atual do estado, para mandar logo após a conexão.</summary>
    public async Task<JsonObject> EstadoAtualAsync() => await LerEstadoAsync();

    /// <summary>
    /// Executa um comando de mídia. Devolve null se deu certo,
    /// ou a mensagem de erro em português simples.
    /// </summary>
    public string? ExecutarComando(string comando, JsonObject? dados)
    {
        try
        {
            switch (comando)
            {
                case "play":
                case "pausar":
                    // A tecla de mídia alterna play/pausa; o app manda o
                    // comando conforme o estado que ele já está vendo.
                    Teclas.Apertar(Teclas.MediaPlayPausa);
                    break;
                case "proxima":
                    Teclas.Apertar(Teclas.MediaProxima);
                    break;
                case "anterior":
                    Teclas.Apertar(Teclas.MediaAnterior);
                    break;
                case "volume":
                    AjustarVolume(dados);
                    break;
                default:
                    return $"Comando de mídia desconhecido: {comando}";
            }
            // Confere logo em seguida para o app ver o resultado sem esperar.
            _ = Task.Delay(600).ContinueWith(_ => ConferirAsync());
            return null;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro no comando de mídia '{comando}': {ex.Message}");
            return "Não consegui executar o comando no PC.";
        }
    }

    private void AjustarVolume(JsonObject? dados)
    {
        // Aceita valor absoluto (0-100) ou delta (+10/-10).
        int alvo;
        if (dados?["volume"] is JsonValue valor && valor.TryGetValue<int>(out var absoluto))
            alvo = Math.Clamp(absoluto, 0, 100);
        else if (dados?["delta"] is JsonValue deltaValor && deltaValor.TryGetValue<int>(out var delta))
            alvo = Math.Clamp(_ultimoVolumePedido + delta, 0, 100);
        else
            return;

        // Cada toque na tecla de volume mexe ~2 pontos no Windows.
        var diferenca = alvo - _ultimoVolumePedido;
        var toques = (int)Math.Round(Math.Abs(diferenca) / 2.0);
        if (toques > 0)
            Teclas.ApertarVezes(diferenca > 0 ? Teclas.VolumeMais : Teclas.VolumeMenos, toques);
        _ultimoVolumePedido = alvo;
    }

    private async Task ConferirAsync()
    {
        try
        {
            var estado = await LerEstadoAsync();
            // Assinatura sem a posição (que muda toda hora) para não
            // inundar o app; a posição vai junto quando algo mais muda
            // e no retrato inicial da conexão.
            var assinatura = string.Join("|",
                estado["aberto"], estado["tocando"], estado["musica"],
                estado["artista"], estado["duracao"]);
            if (assinatura == _ultimaAssinatura) return;
            _ultimaAssinatura = assinatura;
            EstadoMudou?.Invoke(estado);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro conferindo mídia: {ex.Message}");
        }
    }

    private async Task<JsonObject> LerEstadoAsync()
    {
        var estado = new JsonObject
        {
            ["aberto"] = false,
            ["tocando"] = false,
            ["musica"] = "",
            ["artista"] = "",
            ["capa"] = "",
            ["posicao"] = null,
            ["duracao"] = null,
            ["volume"] = _ultimoVolumePedido,
            ["fonte"] = "nenhuma",
        };

        // 1) Tenta a sessão de mídia do Windows (SMTC).
        try
        {
            var gerenciador = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var sessao = gerenciador.GetSessions()
                .FirstOrDefault(s => s.SourceAppUserModelId.Contains("spotify",
                    StringComparison.OrdinalIgnoreCase));
            if (sessao is not null)
            {
                var props = await sessao.TryGetMediaPropertiesAsync();
                var tocando = sessao.GetPlaybackInfo().PlaybackStatus ==
                              GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                estado["aberto"] = true;
                estado["tocando"] = tocando;
                estado["musica"] = props.Title ?? "";
                estado["artista"] = string.IsNullOrEmpty(props.Artist)
                    ? props.AlbumArtist ?? ""
                    : props.Artist;
                estado["capa"] = await LerCapaAsync(props.Thumbnail);
                var tempo = sessao.GetTimelineProperties();
                if (tempo is not null && tempo.EndTime.TotalSeconds > 0)
                {
                    estado["duracao"] = (int)Math.Round(tempo.EndTime.TotalSeconds);
                    var posicao = tempo.Position.TotalSeconds;
                    if (tocando)
                        posicao += (DateTimeOffset.Now - tempo.LastUpdatedTime).TotalSeconds;
                    estado["posicao"] = (int)Math.Round(
                        Math.Clamp(posicao, 0, tempo.EndTime.TotalSeconds));
                }
                estado["fonte"] = "smtc";
                return estado;
            }
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"SMTC falhou, usando título da janela: {ex.Message}");
        }

        // 2) Reserva: título da janela do Spotify ("Artista - Música").
        try
        {
            var processo = Process.GetProcessesByName("Spotify")
                .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.MainWindowTitle));
            if (processo is not null)
            {
                estado["aberto"] = true;
                estado["fonte"] = "titulo";
                var titulo = processo.MainWindowTitle.Trim();
                // Pausado, o título volta a ser só "Spotify"/"Spotify Premium".
                if (titulo is not ("Spotify" or "Spotify Premium" or "Spotify Free"))
                {
                    estado["tocando"] = true;
                    var corte = titulo.IndexOf(" - ", StringComparison.Ordinal);
                    if (corte > 0)
                    {
                        estado["artista"] = titulo[..corte].Trim();
                        estado["musica"] = titulo[(corte + 3)..].Trim();
                    }
                    else
                    {
                        estado["musica"] = titulo;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro lendo janela do Spotify: {ex.Message}");
        }

        return estado;
    }

    /// <summary>Lê a capa da faixa como data URI (base64), se houver e couber.</summary>
    private static async Task<string> LerCapaAsync(IRandomAccessStreamReference? referencia)
    {
        try
        {
            if (referencia is null) return "";
            using var fluxo = await referencia.OpenReadAsync();
            if (fluxo.Size == 0 || fluxo.Size > 600_000) return "";
            using var leitor = new DataReader(fluxo);
            await leitor.LoadAsync((uint)fluxo.Size);
            var bytes = new byte[fluxo.Size];
            leitor.ReadBytes(bytes);
            return "data:image/jpeg;base64," + Convert.ToBase64String(bytes);
        }
        catch
        {
            return "";
        }
    }

    public void Dispose() => _relogio.Dispose();
}
