using System.Diagnostics;
using System.Runtime.InteropServices;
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
/// - Comandos apertam as teclas de mídia do Windows.
/// - Volume: com a conta do Spotify conectada (ContaSpotify), a barra
///   do app é a barrinha DENTRO do Spotify, pela Web API oficial — o
///   que importa nas lives. Sem conta, sem Premium ou sem dispositivo
///   ativo, volta ao volume mestre real do Windows (Core Audio), e o
///   estado diz a origem ("spotify" ou "windows") para a tela mostrar.
/// - Se a Core Audio falhar, o volume do Windows volta ao jeito
///   antigo: teclas de volume em passos de ~2, guardando o último
///   valor pedido.
/// Um erro aqui nunca derruba o agente: o estado vira "fechado"/"erro".
/// </summary>
internal sealed class ModuloMidia : IDisposable
{
    private readonly System.Threading.Timer _relogio;
    private readonly VolumeMestre _volumeMestre = new();

    /// <summary>Conta do Spotify (volume interno); a bandeja conecta/desconecta.</summary>
    public ContaSpotify Spotify { get; } = new();

    // Leitura do volume do Spotify, conferida a cada ~6 s (a API tem
    // limite de taxa; o estado local já cobre o resto). Entre leituras,
    // vale o último valor conhecido/definido.
    private int? _volumeSpotify;
    private string? _erroSpotify;
    private DateTimeOffset _ultimaLeituraSpotify = DateTimeOffset.MinValue;
    private bool _lendoSpotify;

    // Coalescência do slider: arrastar gera muitos pedidos; só o último
    // valor vai para a API, no máximo um envio a cada 300 ms.
    private readonly object _cadeadoVolume = new();
    private int? _volumeSpotifyPendente;
    private bool _enviandoVolumeSpotify;
    private string _ultimaAssinatura = "";
    // Só é usado se a Core Audio falhar (reserva por teclas).
    private int _ultimoVolumePedido = 50;

    /// <summary>Disparado quando o estado muda (dados prontos para o protocolo).</summary>
    public event Action<JsonObject>? EstadoMudou;

    public ModuloMidia()
    {
        // Confere a cada 2 segundos; só avisa o app quando algo muda.
        _relogio = new System.Threading.Timer(
            _ => _ = ConferirAsync(), null, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        Spotify.Mudou += () =>
        {
            _volumeSpotify = null;
            _erroSpotify = null;
            _ultimaLeituraSpotify = DateTimeOffset.MinValue;
            _ultimaAssinatura = "";
            _ = ConferirAsync();
        };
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
        // Conta conectada e volume do Spotify conhecido: a barra é a
        // do Spotify. O envio é coalescido (ver EnviarVolumeSpotify).
        if (Spotify.Conectado && _volumeSpotify is int atualSpotify)
        {
            int alvoSpotify;
            if (dados?["volume"] is JsonValue v && v.TryGetValue<int>(out var abs))
                alvoSpotify = Math.Clamp(abs, 0, 100);
            else if (dados?["delta"] is JsonValue d && d.TryGetValue<int>(out var del))
                alvoSpotify = Math.Clamp(atualSpotify + del, 0, 100);
            else
                return;
            _volumeSpotify = alvoSpotify;
            lock (_cadeadoVolume) _volumeSpotifyPendente = alvoSpotify;
            _ = EnviarVolumeSpotifyAsync();
            return;
        }

        // Reserva: volume do Windows. Ponto de partida é o real; sem
        // Core Audio, o último valor pedido pelas teclas.
        var atual = _volumeMestre.TentarLer() ?? _ultimoVolumePedido;

        // Aceita valor absoluto (0-100) ou delta (+10/-10) a partir do real.
        int alvo;
        if (dados?["volume"] is JsonValue valor && valor.TryGetValue<int>(out var absoluto))
            alvo = Math.Clamp(absoluto, 0, 100);
        else if (dados?["delta"] is JsonValue deltaValor && deltaValor.TryGetValue<int>(out var delta))
            alvo = Math.Clamp(atual + delta, 0, 100);
        else
            return;

        // Caminho certo: define o volume mestre real, no valor exato.
        if (_volumeMestre.TentarDefinir(alvo))
        {
            _ultimoVolumePedido = alvo;
            return;
        }

        // Reserva: cada toque na tecla de volume mexe ~2 pontos.
        var diferenca = alvo - atual;
        var toques = (int)Math.Round(Math.Abs(diferenca) / 2.0);
        if (toques > 0)
            Teclas.ApertarVezes(diferenca > 0 ? Teclas.VolumeMais : Teclas.VolumeMenos, toques);
        _ultimoVolumePedido = alvo;
    }

    /// <summary>
    /// Envia o volume pendente do Spotify, um envio por vez e com uma
    /// folga entre eles: arrastar o slider não vira uma enxurrada de
    /// pedidos (a API tem limite de taxa). Erro vira _erroSpotify e
    /// aparece no estado, em português simples.
    /// </summary>
    private async Task EnviarVolumeSpotifyAsync()
    {
        lock (_cadeadoVolume)
        {
            if (_enviandoVolumeSpotify) return;
            _enviandoVolumeSpotify = true;
        }
        try
        {
            while (true)
            {
                int alvo;
                lock (_cadeadoVolume)
                {
                    if (_volumeSpotifyPendente is not int pendente) return;
                    alvo = pendente;
                    _volumeSpotifyPendente = null;
                }
                var erro = await Spotify.DefinirVolumeAsync(
                    alvo, CancellationToken.None);
                _erroSpotify = erro;
                if (erro is not null)
                {
                    // A API não aceitou: relê o valor real para a barra
                    // não ficar mostrando um número que não vale.
                    _ultimaLeituraSpotify = DateTimeOffset.MinValue;
                    _ = ConferirAsync();
                    return;
                }
                await Task.Delay(300);
            }
        }
        finally
        {
            lock (_cadeadoVolume) _enviandoVolumeSpotify = false;
        }
    }

    /// <summary>
    /// Relê o volume do Spotify no máximo a cada ~6 s (e nunca duas
    /// leituras ao mesmo tempo). Sem conta conectada, não chama a API.
    /// </summary>
    private async Task AtualizarVolumeSpotifyAsync()
    {
        if (!Spotify.Conectado || _lendoSpotify) return;
        if (DateTimeOffset.Now - _ultimaLeituraSpotify < TimeSpan.FromSeconds(6))
            return;
        _lendoSpotify = true;
        _ultimaLeituraSpotify = DateTimeOffset.Now;
        try
        {
            var leitura = await Spotify.LerVolumeAsync(CancellationToken.None);
            _volumeSpotify = leitura.Volume;
            _erroSpotify = leitura.Erro;
        }
        finally { _lendoSpotify = false; }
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
                estado["artista"], estado["duracao"], estado["volume"],
                estado["volumeOrigem"], estado["spotifyConectado"],
                estado["spotifyErro"]);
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
        await AtualizarVolumeSpotifyAsync();

        // Volume real do Windows; sem Core Audio, o último valor pedido.
        // Quando o real é lido, ele também vira a base da reserva por
        // teclas, para os dois caminhos nunca dessincronizarem.
        var volumeReal = _volumeMestre.TentarLer();
        if (volumeReal is int real) _ultimoVolumePedido = real;

        var estado = new JsonObject
        {
            ["aberto"] = false,
            ["tocando"] = false,
            ["musica"] = "",
            ["artista"] = "",
            ["capa"] = "",
            ["posicao"] = null,
            ["duracao"] = null,
            // Com a conta conectada e o volume do Spotify lido, a barra
            // é a do Spotify; senão, a do Windows (reserva).
            ["volume"] = _volumeSpotify ?? volumeReal ?? _ultimoVolumePedido,
            ["volumeOrigem"] = _volumeSpotify is not null ? "spotify" : "windows",
            ["spotifyConectado"] = Spotify.Conectado,
            ["spotifyErro"] = _erroSpotify,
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

    public void Dispose()
    {
        _relogio.Dispose();
        _volumeMestre.Dispose();
        Spotify.Dispose();
    }
}

/// <summary>
/// Volume mestre real do Windows pela Core Audio (interop COM manual,
/// sem pacotes): IMMDeviceEnumerator -> aparelho de saída padrão ->
/// IAudioEndpointVolume. Qualquer falha devolve null/false e quem chama
/// cai para as teclas de volume; nada aqui derruba o módulo.
/// O aparelho é guardado e reutilizado; se uma chamada falhar (ex.: a
/// saída de som trocou), ele é solto e a próxima tentativa pega o novo.
/// </summary>
internal sealed class VolumeMestre : IDisposable
{
    private readonly object _cadeado = new();
    private IAudioEndpointVolume? _volume;

    /// <summary>Volume atual de 0 a 100, ou null se a Core Audio falhar.</summary>
    public int? TentarLer()
    {
        lock (_cadeado)
        {
            try
            {
                var volume = ObterVolume();
                if (volume is null) return null;
                Marshal.ThrowExceptionForHR(volume.GetMasterVolumeLevelScalar(out var nivel));
                return (int)Math.Round(Math.Clamp(nivel, 0f, 1f) * 100);
            }
            catch (Exception ex)
            {
                Configuracao.RegistrarLog($"Core Audio: não consegui ler o volume: {ex.Message}");
                Soltar();
                return null;
            }
        }
    }

    /// <summary>Define o volume de 0 a 100. False se a Core Audio falhar.</summary>
    public bool TentarDefinir(int alvo)
    {
        lock (_cadeado)
        {
            try
            {
                var volume = ObterVolume();
                if (volume is null) return false;
                var nivel = Math.Clamp(alvo, 0, 100) / 100f;
                Marshal.ThrowExceptionForHR(
                    volume.SetMasterVolumeLevelScalar(nivel, Guid.Empty));
                return true;
            }
            catch (Exception ex)
            {
                Configuracao.RegistrarLog($"Core Audio: não consegui definir o volume: {ex.Message}");
                Soltar();
                return false;
            }
        }
    }

    private IAudioEndpointVolume? ObterVolume()
    {
        if (_volume is not null) return _volume;

        var enumerador = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        try
        {
            // eRender (0) = saída de som; eMultimedia (1) = aparelho padrão
            // para música/vídeo, o mesmo que as teclas de volume mexem.
            Marshal.ThrowExceptionForHR(
                enumerador.GetDefaultAudioEndpoint(0, 1, out var aparelho));
            try
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(
                    aparelho.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var objeto));
                _volume = (IAudioEndpointVolume)objeto;
                return _volume;
            }
            finally
            {
                Marshal.ReleaseComObject(aparelho);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerador);
        }
    }

    private void Soltar()
    {
        if (_volume is null) return;
        try { Marshal.ReleaseComObject(_volume); } catch { /* já solto */ }
        _volume = null;
    }

    public void Dispose()
    {
        lock (_cadeado) Soltar();
    }

    // --- Interop COM da Core Audio (só o que o volume precisa) ---

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int fluxo, uint estado, out IntPtr aparelhos);
        [PreserveSig]
        int GetDefaultAudioEndpoint(int fluxo, int papel, out IMMDevice aparelho);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, uint contexto, IntPtr parametros,
            [MarshalAs(UnmanagedType.IUnknown)] out object objeto);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        // A ordem é a da tabela de métodos do Windows; os que não usamos
        // ficam declarados só para os seguintes caírem no lugar certo.
        [PreserveSig] int RegisterControlChangeNotify(IntPtr retorno);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr retorno);
        [PreserveSig] int GetChannelCount(out uint canais);
        [PreserveSig] int SetMasterVolumeLevel(float nivelDb, Guid contexto);
        [PreserveSig] int SetMasterVolumeLevelScalar(float nivel, Guid contexto);
        [PreserveSig] int GetMasterVolumeLevel(out float nivelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float nivel);
    }
}
