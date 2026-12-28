using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bastidor.Agente.Nucleo;

namespace Bastidor.Agente.Streamer;

/// <summary>
/// Módulo Streamer: conversa com o OBS Studio pelo obs-websocket v5
/// (ws://127.0.0.1:4455, o servidor WebSocket que já vem no OBS),
/// usando só o ClientWebSocket do .NET, sem pacotes novos.
///
/// O que ele faz:
/// - Conecta sozinho e reconecta a cada ~5s enquanto o agente viver.
///   OBS fechado vira estado "fechado" (listas vazias); senha recusada
///   vira estado "erro" pedindo para conferir a senha na bandeja, com
///   tentativas mais espaçadas para não martelar o OBS.
/// - Ao conectar, lê cenas, live/gravação e as fontes de áudio
///   (só entram as que respondem volume+mudo) e depois acompanha os
///   eventos do OBS, avisando o app com "streamer.estado" — com uma
///   coalescência simples para rajada de volume não virar enxurrada.
///   Como o OBS pode aceitar o WebSocket antes de terminar de carregar
///   cenas/fontes ao reabrir, a carga é repetida com espaçamento se o
///   mixer vier vazio, há conferência periódica leve enquanto
///   conectado e o pedido "streamer.estado" do app recarrega do OBS
///   antes de responder (nunca só repete um retrato velho/vazio).
/// - Comandos do app: trocar de cena, volume/mudo de fonte e
///   iniciar/parar live e gravação. Erro volta em português simples.
///
/// Um erro aqui nunca derruba os outros módulos: tudo é contido no
/// laço de conexão e registrado no log (sem a senha, nunca).
/// </summary>
internal sealed class ModuloObs : IDisposable
{
    /// <summary>Endereço padrão do obs-websocket (só neste PC).</summary>
    private static readonly Uri EnderecoObs = new("ws://127.0.0.1:4455");

    /// <summary>Espera entre tentativas com o OBS fechado.</summary>
    private static readonly TimeSpan EsperaNormal = TimeSpan.FromSeconds(5);

    /// <summary>Espera maior quando deu erro (ex.: senha recusada).</summary>
    private static readonly TimeSpan EsperaErro = TimeSpan.FromSeconds(15);

    /// <summary>Tempo de silêncio antes de avisar o app (coalescência).</summary>
    private static readonly TimeSpan SilencioDoAviso = TimeSpan.FromMilliseconds(150);

    /// <summary>Mesmo com mudança contínua, avisa pelo menos neste ritmo.</summary>
    private static readonly TimeSpan AvisoMaximo = TimeSpan.FromMilliseconds(800);

    /// <summary>Conferência leve periódica enquanto o OBS está conectado.</summary>
    private static readonly TimeSpan ConferenciaPeriodica = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Espaçamentos para repetir a carga quando o mixer vem vazio logo
    /// após (re)conectar: o OBS reaberto pode responder ao WebSocket
    /// antes de as fontes existirem de verdade.
    /// </summary>
    private static readonly TimeSpan[] EsperasRecargaMixer =
    {
        TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8),
        TimeSpan.FromSeconds(12),
    };

    /// <summary>Uma fonte de áudio do OBS, como o app enxerga.</summary>
    private sealed class Fonte
    {
        public string Nome { get; set; } = "";
        public int Volume { get; set; }
        public bool Mudo { get; set; }
    }

    /// <summary>Erro falando com o OBS, já com mensagem em português simples.</summary>
    private sealed class ErroObsException(string mensagem) : Exception(mensagem);

    private readonly object _cadeado = new();
    private readonly CancellationTokenSource _cancelar = new();
    private readonly SemaphoreSlim _cadeadoEnvioObs = new(1, 1);
    /// <summary>Um pedido esperando resposta, casado pelo requestId.</summary>
    private sealed class Pendente
    {
        public required TaskCompletionSource<JsonObject?> Espera { get; init; }
        /// <summary>False na sondagem de fontes: recusa ali é esperada.</summary>
        public required bool RegistrarRecusa { get; init; }
    }

    private readonly Dictionary<string, Pendente> _pendentes = new();
    private readonly object _cadeadoPendentes = new();
    private int _proximoId;

    // Estado atual (tudo sob _cadeado). Começa "fechado": a primeira
    // tentativa de conexão acontece já na abertura do agente.
    private bool _conectado;
    private string _estado = "fechado"; // "ok" | "fechado" | "erro"
    private string? _erro;
    private string? _cenaAtual;
    private readonly List<string> _cenas = new();
    private bool _aoVivo;
    private bool _gravando;
    private readonly List<Fonte> _fontes = new();

    // Conexão vigente (null com o OBS fechado) e o ciclo atual do laço,
    // que a bandeja cancela para forçar reconexão com senha nova.
    private ClientWebSocket? _socket;
    private CancellationToken _tokenConexao;
    private CancellationTokenSource? _cicloAtual;

    // Recarga completa do estado: uma de cada vez (semáforo), com
    // coalescência de pedidos simultâneos do app e geração da conexão
    // para resultado de uma conexão antiga nunca sobrescrever a nova.
    private readonly SemaphoreSlim _cadeadoRecarga = new(1, 1);
    private Task? _recargaEmAndamento;
    private readonly object _cadeadoRecargaEmAndamento = new();
    private DateTime _ultimaRecarga = DateTime.MinValue;
    private int _geracaoConexao;
    private int _recargasVaziasSeguidas;

    // Coalescência do aviso ao app + última assinatura enviada, para
    // não transmitir o mesmo estado duas vezes (ex.: reconexão rápida
    // ou tentativa repetida com o OBS fechado).
    private int _geracaoAviso;
    private int _geracaoAvisada;
    private DateTime? _avisoDesde;
    private string _ultimaAssinatura = "";
    private readonly object _cadeadoAviso = new();

    /// <summary>Disparado quando o estado muda (dados prontos para o protocolo).</summary>
    public event Action<JsonObject>? EstadoMudou;

    /// <summary>Estado do módulo para o "nucleo.estado": ok/fechado/erro.</summary>
    public string EstadoModulo
    {
        get { lock (_cadeado) return _estado; }
    }

    public ModuloObs()
    {
        // O laço de conexão roda a vida toda do agente, atrás da bandeja.
        _ = LacoDeConexaoAsync();
    }

    /// <summary>Retrato atual do estado, para o protocolo ("streamer.estado").</summary>
    public JsonObject EstadoAtual()
    {
        lock (_cadeado)
        {
            var cenas = new JsonArray();
            foreach (var cena in _cenas) cenas.Add(cena);
            var fontes = new JsonArray();
            foreach (var fonte in _fontes)
            {
                fontes.Add(new JsonObject
                {
                    ["nome"] = fonte.Nome,
                    ["volume"] = fonte.Volume,
                    ["mudo"] = fonte.Mudo,
                });
            }
            return new JsonObject
            {
                ["conectado"] = _conectado,
                ["estado"] = _estado,
                ["cenaAtual"] = TextoOuNulo(_cenaAtual),
                ["cenas"] = cenas,
                ["aoVivo"] = _aoVivo,
                ["gravando"] = _gravando,
                ["fontes"] = fontes,
                ["erro"] = TextoOuNulo(_erro),
            };
        }
    }

    /// <summary>
    /// Estado para responder ao pedido "streamer.estado" do app (abrir
    /// o app/aba, botão verificar): recarrega tudo do OBS antes de
    /// devolver o retrato, em vez de repetir o que estava guardado —
    /// que podia ser um mixer vazio de uma reconexão apressada.
    /// Pedidos simultâneos dividem a mesma recarga e pedidos colados
    /// (menos de 1s da última) reaproveitam o retrato fresquinho.
    /// OBS desconectado: devolve o estado atual, sem esperar.
    /// </summary>
    public async Task<JsonObject> EstadoAtualRecarregandoAsync()
    {
        Task recarga;
        lock (_cadeadoRecargaEmAndamento)
        {
            if (_recargaEmAndamento is { IsCompleted: false } emAndamento)
            {
                recarga = emAndamento;
            }
            else if (DateTime.Now - _ultimaRecarga < TimeSpan.FromSeconds(1)
                     || !_conectado)
            {
                return EstadoAtual();
            }
            else
            {
                recarga = RecarregarComCoalescenciaAsync();
                _recargaEmAndamento = recarga;
            }
        }
        try { await recarga; }
        catch { /* recarga já registrou; responde com o melhor retrato */ }
        return EstadoAtual();
    }

    private async Task RecarregarComCoalescenciaAsync()
    {
        await RecarregarEstadoAsync(TokenAtual(), "pedido do app");
        lock (_cadeadoRecargaEmAndamento) _ultimaRecarga = DateTime.Now;
    }

    /// <summary>
    /// Derruba a conexão/tentativa atual e reconecta já, relendo a
    /// senha do arquivo. A bandeja chama ao salvar/limpar a senha.
    /// </summary>
    public void ForcarReconexao()
    {
        lock (_cadeado)
        {
            try { _cicloAtual?.Cancel(); }
            catch (ObjectDisposedException) { /* ciclo já aposentado */ }
        }
    }

    // ------------------------------------------------------------------
    // Comandos do app (devolvem null se deu certo, ou o erro em português)
    // ------------------------------------------------------------------

    /// <summary>"streamer.cena" com dados {"cena": nome}.</summary>
    public async Task<string?> TrocarCenaAsync(JsonObject? dados)
    {
        var cena = Texto(dados, "cena");
        if (string.IsNullOrWhiteSpace(cena))
            return "Não veio o nome da cena.";
        try
        {
            var resposta = await PedirAsync("SetCurrentProgramScene",
                new JsonObject { ["sceneName"] = cena }, TokenAtual());
            if (resposta is null)
                return $"O OBS não trocou para a cena \"{cena}\". " +
                       "Confere se ela ainda existe.";
            lock (_cadeado) _cenaAtual = cena;
            AvisarMudanca();
            return null;
        }
        catch (Exception ex)
        {
            return TraduzirErroDeComando(ex, "trocar de cena");
        }
    }

    /// <summary>
    /// "streamer.audio" com dados {"fonte": nome, "volume": 0-100?,
    /// "mudo": bool?} — pelo menos um dos dois ajustes.
    /// </summary>
    public async Task<string?> AjustarAudioAsync(JsonObject? dados)
    {
        var fonte = Texto(dados, "fonte");
        if (string.IsNullOrWhiteSpace(fonte))
            return "Não veio o nome da fonte de áudio.";
        var volume = Inteiro(dados, "volume");
        var mudo = Booleano(dados, "mudo");
        if (volume is null && mudo is null)
            return "Manda o volume, o mudo, ou os dois.";

        try
        {
            if (volume is int alvo)
            {
                alvo = Math.Clamp(alvo, 0, 100);
                var resposta = await PedirAsync("SetInputVolume",
                    new JsonObject
                    {
                        ["inputName"] = fonte,
                        ["inputVolumeMul"] = alvo / 100.0,
                    }, TokenAtual());
                if (resposta is null)
                    return $"O OBS não ajustou o volume de \"{fonte}\". " +
                           "Confere se a fonte ainda existe.";
                lock (_cadeado)
                {
                    var item = _fontes.FirstOrDefault(f => f.Nome == fonte);
                    if (item is not null) item.Volume = alvo;
                }
            }
            if (mudo is bool mutar)
            {
                var resposta = await PedirAsync("SetInputMute",
                    new JsonObject
                    {
                        ["inputName"] = fonte,
                        ["inputMuted"] = mutar,
                    }, TokenAtual());
                if (resposta is null)
                    return $"O OBS não mudou o mudo de \"{fonte}\". " +
                           "Confere se a fonte ainda existe.";
                lock (_cadeado)
                {
                    var item = _fontes.FirstOrDefault(f => f.Nome == fonte);
                    if (item is not null) item.Mudo = mutar;
                }
            }
            AvisarMudanca();
            return null;
        }
        catch (Exception ex)
        {
            return TraduzirErroDeComando(ex, "ajustar o áudio");
        }
    }

    /// <summary>
    /// "streamer.transmissao" com dados {"acao": "iniciar-live" |
    /// "parar-live" | "iniciar-gravacao" | "parar-gravacao"}.
    /// </summary>
    public async Task<string?> TransmissaoAsync(JsonObject? dados)
    {
        var acao = Texto(dados, "acao") ?? "";
        var (pedido, recusa) = acao switch
        {
            "iniciar-live" => ("StartStream",
                "O OBS não iniciou a live. Confere se já não está ao vivo " +
                "e se a chave de transmissão está configurada no OBS."),
            "parar-live" => ("StopStream",
                "O OBS não parou a live. Confere se ela está ao vivo."),
            "iniciar-gravacao" => ("StartRecord",
                "O OBS não iniciou a gravação. Confere se já não está gravando."),
            "parar-gravacao" => ("StopRecord",
                "O OBS não parou a gravação. Confere se ela está gravando."),
            _ => ("", ""),
        };
        if (pedido == "")
            return "Ação desconhecida. Usa iniciar-live, parar-live, " +
                   "iniciar-gravacao ou parar-gravacao.";

        try
        {
            var resposta = await PedirAsync(pedido, null, TokenAtual());
            if (resposta is null) return recusa;
            // Atualiza já; o evento do OBS confirma (ou corrige) em seguida.
            lock (_cadeado)
            {
                switch (acao)
                {
                    case "iniciar-live": _aoVivo = true; break;
                    case "parar-live": _aoVivo = false; break;
                    case "iniciar-gravacao": _gravando = true; break;
                    case "parar-gravacao": _gravando = false; break;
                }
            }
            AvisarMudanca();
            return null;
        }
        catch (Exception ex)
        {
            return TraduzirErroDeComando(ex, "mexer na transmissão");
        }
    }

    /// <summary>Token da conexão vigente, para o comando abortar se ela cair.</summary>
    private CancellationToken TokenAtual()
    {
        lock (_cadeado) return _tokenConexao;
    }

    /// <summary>Mensagem de comando quando o OBS não está alcançável.</summary>
    private string MensagemSemObs()
    {
        lock (_cadeado)
        {
            // Com erro de senha, a explicação já pronta é a mais útil.
            if (_estado == "erro" && _erro is not null) return _erro;
        }
        return "O OBS está fechado. Abre o OBS e tenta de novo.";
    }

    private string TraduzirErroDeComando(Exception ex, string oQue)
    {
        switch (ex)
        {
            case ErroObsException erroObs:
                return erroObs.Message;
            case OperationCanceledException:
                return "A conexão com o OBS foi refeita agora; tenta de novo.";
            default:
                Configuracao.RegistrarLog($"erro ao {oQue} no OBS: {ex}");
                return "Algo deu errado falando com o OBS. Tenta de novo.";
        }
    }

    // ------------------------------------------------------------------
    // Laço de conexão: tenta, serve enquanto o OBS viver, espera, repete
    // ------------------------------------------------------------------

    private async Task LacoDeConexaoAsync()
    {
        while (!_cancelar.IsCancellationRequested)
        {
            CancellationTokenSource ciclo;
            lock (_cadeado)
            {
                ciclo = CancellationTokenSource
                    .CreateLinkedTokenSource(_cancelar.Token);
                _cicloAtual = ciclo;
            }

            TimeSpan espera;
            try
            {
                espera = await TentarConectarEServirAsync(ciclo.Token);
            }
            catch (OperationCanceledException)
                when (_cancelar.IsCancellationRequested)
            {
                // Agente encerrando.
                lock (_cadeado)
                {
                    if (_cicloAtual == ciclo) _cicloAtual = null;
                }
                ciclo.Dispose();
                break;
            }
            catch (Exception ex)
            {
                // Rede de segurança: o módulo nunca derruba o agente.
                Configuracao.RegistrarLog($"erro inesperado no módulo OBS: {ex}");
                DefinirDesconectado("erro",
                    "Algo deu errado falando com o OBS. Detalhes no log do Bastidor.");
                espera = EsperaErro;
            }

            try
            {
                if (espera > TimeSpan.Zero)
                    await Task.Delay(espera, ciclo.Token);
            }
            catch (OperationCanceledException)
            {
                // Forçaram reconexão (senha nova) ou o agente está saindo:
                // nos dois casos, o próximo giro do laço decide.
            }
            lock (_cadeado)
            {
                if (_cicloAtual == ciclo) _cicloAtual = null;
            }
            ciclo.Dispose();
        }
    }

    /// <summary>
    /// Uma tentativa completa: conectar, apresentar-se (Hello/Identify),
    /// carregar o estado inicial e acompanhar os eventos até cair.
    /// Devolve quanto esperar antes da próxima tentativa.
    /// </summary>
    private async Task<TimeSpan> TentarConectarEServirAsync(CancellationToken ct)
    {
        var socket = new ClientWebSocket();
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        var autenticacaoTentada = false;
        try
        {
            // Conectar + apresentação com prazo: OBS travado não pode
            // segurar o laço para sempre.
            using (var limite = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                limite.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.ConnectAsync(EnderecoObs, limite.Token);

                // Hello (op 0): o OBS se apresenta e, se tiver senha,
                // manda o desafio de autenticação.
                var hello = await ReceberMensagemAsync(socket, limite.Token);
                if (hello is null)
                    throw new ErroObsException("O OBS fechou a conexão ao conectar.");
                var dadosHello = hello["d"] as JsonObject;
                if (Inteiro(hello, "op") != 0 || dadosHello is null)
                    return ErroDeProtocolo("resposta inesperada ao conectar");

                string? autenticacao = null;
                if (dadosHello["authentication"] is JsonObject desafio)
                {
                    var senha = SenhaObs.Ler();
                    if (senha is null)
                    {
                        DefinirDesconectado("erro",
                            "O OBS pediu senha e nenhuma está salva no Bastidor. " +
                            "Informa a senha pelo ícone da bandeja, em \"Senha do OBS…\".");
                        return EsperaErro;
                    }
                    var challenge = Texto(desafio, "challenge");
                    var salt = Texto(desafio, "salt");
                    if (challenge is null || salt is null)
                        return ErroDeProtocolo("desafio de senha incompleto");
                    // obs-websocket v5: secret = Base64(SHA256(senha+salt));
                    // authentication = Base64(SHA256(secret+challenge)).
                    var secret = Convert.ToBase64String(SHA256.HashData(
                        Encoding.UTF8.GetBytes(senha + salt)));
                    autenticacao = Convert.ToBase64String(SHA256.HashData(
                        Encoding.UTF8.GetBytes(secret + challenge)));
                    autenticacaoTentada = true;
                }

                // Identify (op 1): rpcVersion 1 e só os eventos que
                // usamos — Scenes (4) | Inputs (8) | Outputs (64) = 76.
                var identificar = new JsonObject
                {
                    ["rpcVersion"] = 1,
                    ["eventSubscriptions"] = 76,
                };
                if (autenticacao is not null)
                    identificar["authentication"] = autenticacao;
                await EnviarObsAsync(socket,
                    new JsonObject { ["op"] = 1, ["d"] = identificar },
                    limite.Token);

                // Identified (op 2) confirma; fechar aqui, tendo tentado
                // senha, é senha recusada (código 4008 do obs-websocket).
                var identificado = await ReceberMensagemAsync(socket, limite.Token);
                if (identificado is null)
                {
                    if (autenticacaoTentada
                        || (int?)socket.CloseStatus == 4008)
                    {
                        DefinirDesconectado("erro",
                            "O OBS recusou a senha salva no Bastidor. Confere a " +
                            "senha no OBS e corrige pelo ícone da bandeja, " +
                            "em \"Senha do OBS…\".");
                        return EsperaErro;
                    }
                    throw new ErroObsException("O OBS fechou a conexão ao conectar.");
                }
                if (Inteiro(identificado, "op") != 2)
                    return ErroDeProtocolo("resposta inesperada na apresentação");
            }

            // Conectado de verdade: publica o socket para os comandos,
            // liga a recepção de eventos/respostas e carrega o retrato.
            lock (_cadeado)
            {
                _socket = socket;
                _tokenConexao = ct;
                _conectado = true;
                _estado = "ok";
                _erro = null;
                _cenaAtual = null;
                _cenas.Clear();
                _aoVivo = false;
                _gravando = false;
                _fontes.Clear();
                _geracaoConexao++;
                _recargasVaziasSeguidas = 0;
            }
            Configuracao.RegistrarLog("OBS conectado (modo Streamer no ar)");
            AvisarMudanca();

            var recepcao = ReceberEventosAsync(socket, ct);
            _ = recepcao.ContinueWith(t => { _ = t.Exception; },
                TaskContinuationOptions.OnlyOnFaulted);

            // Carga inicial + repetições se o mixer vier vazio +
            // conferência periódica, em paralelo à recepção: se o OBS
            // fechar no meio, a recepção encerra e cancela a manutenção
            // (antes a carga segurava o laço e o vazio ficava para sempre).
            using var manutencaoCts =
                CancellationTokenSource.CreateLinkedTokenSource(ct);
            var manutencao = ManterEstadoAsync(manutencaoCts.Token);
            _ = manutencao.ContinueWith(t => { _ = t.Exception; },
                TaskContinuationOptions.OnlyOnFaulted);
            try
            {
                // Fica aqui até o OBS fechar, a conexão cair ou forçarem
                // reconexão/encerramento (cancelamento).
                await recepcao;
            }
            finally
            {
                manutencaoCts.Cancel();
            }
            DefinirDesconectado("fechado", null);
            return EsperaNormal;
        }
        catch (OperationCanceledException) when (_cancelar.IsCancellationRequested)
        {
            throw; // agente encerrando; o laço encerra
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Forçaram reconexão (senha salva/limpa na bandeja):
            // reconecta já, sem espera.
            DefinirDesconectado("fechado", null);
            return TimeSpan.Zero;
        }
        catch (OperationCanceledException)
        {
            // Prazo de conectar/apresentar estourou: trata como fechado.
            DefinirDesconectado("fechado", null);
            return EsperaNormal;
        }
        catch (ErroObsException ex)
        {
            Configuracao.RegistrarLog($"conexão com o OBS caiu: {ex.Message}");
            DefinirDesconectado("fechado", null);
            return EsperaNormal;
        }
        catch (WebSocketException)
        {
            // Caso comum: OBS fechado (conexão recusada) ou caiu no meio.
            // Sem log a cada tentativa — DefinirDesconectado só registra
            // quando o estado muda.
            DefinirDesconectado("fechado", null);
            return EsperaNormal;
        }
        finally
        {
            lock (_cadeado)
            {
                if (_socket == socket) _socket = null;
            }
            FalharPendentes();
            try { socket.Abort(); } catch { /* já caiu */ }
            socket.Dispose();
        }
    }

    /// <summary>Estado "erro" para resposta fora do protocolo esperado.</summary>
    private TimeSpan ErroDeProtocolo(string detalhe)
    {
        Configuracao.RegistrarLog($"OBS respondeu fora do esperado: {detalhe}");
        DefinirDesconectado("erro",
            "O OBS respondeu de um jeito inesperado. Confere se ele está " +
            "atualizado e se o servidor WebSocket dele está ligado.");
        return EsperaErro;
    }

    /// <summary>
    /// Marca desconectado (fechado/erro), limpa as listas e avisa o app.
    /// Só registra no log quando algo muda, para a tentativa a cada 5s
    /// com o OBS fechado não encher o arquivo.
    /// </summary>
    private void DefinirDesconectado(string estado, string? erro)
    {
        bool mudou;
        lock (_cadeado)
        {
            mudou = _conectado || _estado != estado || _erro != erro;
            _conectado = false;
            _estado = estado;
            _erro = erro;
            _cenaAtual = null;
            _cenas.Clear();
            _aoVivo = false;
            _gravando = false;
            _fontes.Clear();
            _geracaoConexao++;
            _recargasVaziasSeguidas = 0;
        }
        if (mudou)
        {
            Configuracao.RegistrarLog(erro is null
                ? "OBS desconectado (fechado)"
                : $"OBS em erro: {erro}");
        }
        AvisarMudanca();
    }

    /// <summary>
    /// Manutenção do estado enquanto conectado: carga inicial completa,
    /// repetições espaçadas enquanto o mixer vier vazio (OBS reaberto
    /// ainda carregando as fontes) e depois conferência periódica leve
    /// para o retrato nunca ficar velho sem evento que o corrija.
    /// </summary>
    private async Task ManterEstadoAsync(CancellationToken ct)
    {
        try
        {
            var mixerPovoado = await RecarregarEstadoAsync(ct, "conexão");
            foreach (var espera in EsperasRecargaMixer)
            {
                if (mixerPovoado) break;
                await Task.Delay(espera, ct);
                mixerPovoado = await RecarregarEstadoAsync(ct,
                    "mixer vazio após conectar");
            }
            if (!mixerPovoado)
            {
                // Pode ser um OBS sem fonte de áudio mesmo: aceita o
                // vazio, mas a conferência periódica abaixo povoa
                // sozinha se uma fonte aparecer depois.
                Configuracao.RegistrarLog(
                    "mixer do OBS seguiu vazio após as repetições; " +
                    "conferência periódica continua tentando");
            }
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(ConferenciaPeriodica, ct);
                await RecarregarEstadoAsync(ct, "conferência periódica");
            }
        }
        catch (OperationCanceledException)
        {
            // Conexão caiu/forçada ou agente encerrando: o laço decide.
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog(
                $"erro mantendo estado do OBS: {ex.Message}");
        }
    }

    /// <summary>
    /// Recarga completa do OBS: cenas, live, gravação e fontes de
    /// áudio. Uma de cada vez (pedidos simultâneos esperam a mesma
    /// fila); resultado de conexão antiga é descartado pela geração.
    /// Devolve true se o mixer ficou povoado. Recusa pontual não apaga
    /// um retrato bom: lista vazia/falha só substitui fontes existentes
    /// depois de se repetir em recargas seguidas (aí é remoção real).
    /// </summary>
    private async Task<bool> RecarregarEstadoAsync(CancellationToken ct,
        string motivo)
    {
        await _cadeadoRecarga.WaitAsync(ct);
        try
        {
            int geracao;
            lock (_cadeado)
            {
                if (!_conectado) return _fontes.Count > 0;
                geracao = _geracaoConexao;
            }
            bool MesmaConexao()
            {
                lock (_cadeado)
                    return _conectado && _geracaoConexao == geracao;
            }

            var cenas = await PedirAsync("GetSceneList", null, ct);
            if (cenas is not null && MesmaConexao())
            {
                var nomes = NomesDeCenas(cenas["scenes"] as JsonArray);
                // Lista de cenas vazia transitória não apaga a boa.
                if (nomes.Count > 0)
                {
                    lock (_cadeado)
                    {
                        _cenas.Clear();
                        _cenas.AddRange(nomes);
                        _cenaAtual = Texto(cenas, "currentProgramSceneName")
                                     ?? _cenaAtual;
                    }
                }
            }

            var live = await PedirAsync("GetStreamStatus", null, ct);
            if (live is not null && MesmaConexao())
            {
                lock (_cadeado)
                    _aoVivo = Booleano(live, "outputActive") ?? _aoVivo;
            }

            var gravacao = await PedirAsync("GetRecordStatus", null, ct);
            if (gravacao is not null && MesmaConexao())
            {
                lock (_cadeado)
                    _gravando = Booleano(gravacao, "outputActive") ?? _gravando;
            }

            var entradas = await PedirAsync("GetInputList", null, ct);
            var fontes = new List<Fonte>();
            if (entradas?["inputs"] is JsonArray lista)
            {
                foreach (var item in lista)
                {
                    ct.ThrowIfCancellationRequested();
                    var nome = Texto(item as JsonObject, "inputName");
                    if (nome is null) continue;
                    // Só entra quem responde volume+mudo: é assim que as
                    // fontes de áudio se separam de imagem, texto etc.
                    var fonte = await SondarFonteAsync(nome, ct);
                    if (fonte is not null) fontes.Add(fonte);
                }
            }

            if (!MesmaConexao()) return false;
            bool povoado;
            lock (_cadeado)
            {
                if (fontes.Count > 0)
                {
                    _fontes.Clear();
                    _fontes.AddRange(fontes);
                    _recargasVaziasSeguidas = 0;
                    povoado = true;
                }
                else if (_fontes.Count == 0)
                {
                    povoado = false;
                }
                else if (++_recargasVaziasSeguidas >= 3)
                {
                    // Vazio repetido em recargas seguidas: as fontes
                    // foram removidas de verdade; aceita o vazio.
                    _fontes.Clear();
                    _recargasVaziasSeguidas = 0;
                    povoado = false;
                }
                else
                {
                    // Vazio transitório (OBS ainda carregando): mantém
                    // o mixer bom e deixa a próxima recarga confirmar.
                    povoado = true;
                }
            }
            if (!povoado)
            {
                Configuracao.RegistrarLog(
                    $"recarga do OBS ({motivo}) sem fontes de áudio");
            }
            AvisarMudanca();
            return povoado;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ErroObsException ex)
        {
            // Conexão caiu no meio da recarga: o laço de conexão trata
            // o estado; aqui só não deixa o mixer vazio passar calado.
            Configuracao.RegistrarLog(
                $"recarga do OBS ({motivo}) interrompida: {ex.Message}");
            lock (_cadeado) return _fontes.Count > 0;
        }
        finally
        {
            _cadeadoRecarga.Release();
        }
    }

    /// <summary>
    /// Pergunta volume e mudo de uma entrada. Null se o OBS recusar
    /// (entrada sem áudio) — recusa esperada, sem log.
    /// </summary>
    private async Task<Fonte?> SondarFonteAsync(string nome, CancellationToken ct)
    {
        var dados = new JsonObject { ["inputName"] = nome };
        var volume = await PedirAsync("GetInputVolume", dados, ct,
            registrarRecusa: false);
        if (volume is null) return null;
        var mudo = await PedirAsync("GetInputMute",
            new JsonObject { ["inputName"] = nome }, ct,
            registrarRecusa: false);
        if (mudo is null) return null;
        return new Fonte
        {
            Nome = nome,
            Volume = ConverterVolume(Numero(volume, "inputVolumeMul")),
            Mudo = Booleano(mudo, "inputMuted") ?? false,
        };
    }

    /// <summary>Entrada nova no OBS: sonda e, se for de áudio, entra na lista.</summary>
    private async Task SondarEAdicionarAsync(string nome)
    {
        try
        {
            var fonte = await SondarFonteAsync(nome, TokenAtual());
            if (fonte is null) return;
            lock (_cadeado)
            {
                _fontes.RemoveAll(f => f.Nome == nome);
                _fontes.Add(fonte);
            }
            AvisarMudanca();
        }
        catch (Exception ex) when (ex is ErroObsException
                                   or OperationCanceledException)
        {
            // Conexão caiu no meio da sonda; o laço já cuida do estado.
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro sondando fonte nova '{nome}': {ex.Message}");
        }
    }

    // ------------------------------------------------------------------
    // Recepção: eventos (op 5) e respostas (op 7) do OBS
    // ------------------------------------------------------------------

    private async Task ReceberEventosAsync(ClientWebSocket socket,
        CancellationToken ct)
    {
        while (true)
        {
            var mensagem = await ReceberMensagemAsync(socket, ct);
            if (mensagem is null) return; // OBS fechou a conexão
            var dados = mensagem["d"] as JsonObject;
            if (dados is null) continue;
            switch (Inteiro(mensagem, "op"))
            {
                case 5:
                    TratarEvento(dados);
                    break;
                case 7:
                    CompletarPendente(dados);
                    break;
                // Outro op é ignorado: nunca quebra a conexão.
            }
        }
    }

    private void TratarEvento(JsonObject dados)
    {
        try
        {
            var tipo = Texto(dados, "eventType") ?? "";
            var evento = dados["eventData"] as JsonObject;
            switch (tipo)
            {
                case "CurrentProgramSceneChanged":
                    lock (_cadeado) _cenaAtual = Texto(evento, "sceneName");
                    AvisarMudanca();
                    break;

                case "SceneListChanged":
                {
                    var nomes = NomesDeCenas(evento?["scenes"] as JsonArray);
                    lock (_cadeado)
                    {
                        _cenas.Clear();
                        _cenas.AddRange(nomes);
                    }
                    AvisarMudanca();
                    break;
                }

                case "StreamStateChanged":
                    lock (_cadeado)
                        _aoVivo = Booleano(evento, "outputActive") ?? _aoVivo;
                    AvisarMudanca();
                    break;

                case "RecordStateChanged":
                    lock (_cadeado)
                        _gravando = Booleano(evento, "outputActive") ?? _gravando;
                    AvisarMudanca();
                    break;

                case "InputVolumeChanged":
                {
                    var nome = Texto(evento, "inputName");
                    lock (_cadeado)
                    {
                        var fonte = _fontes.FirstOrDefault(f => f.Nome == nome);
                        if (fonte is not null)
                            fonte.Volume = ConverterVolume(
                                Numero(evento, "inputVolumeMul"));
                    }
                    AvisarMudanca();
                    break;
                }

                case "InputMuteStateChanged":
                {
                    var nome = Texto(evento, "inputName");
                    lock (_cadeado)
                    {
                        var fonte = _fontes.FirstOrDefault(f => f.Nome == nome);
                        if (fonte is not null)
                            fonte.Mudo = Booleano(evento, "inputMuted") ?? fonte.Mudo;
                    }
                    AvisarMudanca();
                    break;
                }

                case "InputCreated":
                {
                    var nome = Texto(evento, "inputName");
                    if (nome is not null) _ = SondarEAdicionarAsync(nome);
                    break;
                }

                case "InputRemoved":
                {
                    var nome = Texto(evento, "inputName");
                    bool removeu;
                    lock (_cadeado)
                        removeu = _fontes.RemoveAll(f => f.Nome == nome) > 0;
                    if (removeu) AvisarMudanca();
                    break;
                }

                case "InputNameChanged":
                {
                    var antigo = Texto(evento, "oldInputName");
                    var novo = Texto(evento, "inputName");
                    if (antigo is null || novo is null) break;
                    lock (_cadeado)
                    {
                        var fonte = _fontes.FirstOrDefault(f => f.Nome == antigo);
                        if (fonte is not null) fonte.Nome = novo;
                    }
                    AvisarMudanca();
                    break;
                }

                // Evento que não usamos é ignorado.
            }
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro tratando evento do OBS: {ex.Message}");
        }
    }

    /// <summary>
    /// Nomes das cenas na ordem da tela do OBS. O obs-websocket devolve
    /// a lista de cabeça para baixo (última cena primeiro), então vira.
    /// </summary>
    private static List<string> NomesDeCenas(JsonArray? cenas)
    {
        var nomes = new List<string>();
        if (cenas is not null)
        {
            foreach (var item in cenas)
            {
                var nome = Texto(item as JsonObject, "sceneName");
                if (nome is not null) nomes.Add(nome);
            }
            nomes.Reverse();
        }
        return nomes;
    }

    // ------------------------------------------------------------------
    // Pedidos ao OBS (op 6) casados com as respostas (op 7) pelo id
    // ------------------------------------------------------------------

    /// <summary>
    /// Manda um pedido e espera a resposta casada pelo requestId.
    /// Devolve os dados da resposta, ou null se o OBS recusar.
    /// Lança ErroObsException se estiver desconectado, cair no meio
    /// ou demorar demais.
    /// </summary>
    private async Task<JsonObject?> PedirAsync(string tipo, JsonObject? dados,
        CancellationToken ct, bool registrarRecusa = true)
    {
        ClientWebSocket? socket;
        lock (_cadeado) socket = _socket;
        if (socket is null || socket.State != WebSocketState.Open)
            throw new ErroObsException(MensagemSemObs());

        var id = $"b{Interlocked.Increment(ref _proximoId)}";
        var espera = new TaskCompletionSource<JsonObject?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_cadeadoPendentes)
        {
            _pendentes[id] = new Pendente
            {
                Espera = espera,
                RegistrarRecusa = registrarRecusa,
            };
        }
        try
        {
            var pedido = new JsonObject
            {
                ["op"] = 6,
                ["d"] = new JsonObject
                {
                    ["requestType"] = tipo,
                    ["requestId"] = id,
                    ["requestData"] = dados ?? new JsonObject(),
                },
            };
            try
            {
                await EnviarObsAsync(socket, pedido, ct);
            }
            catch (Exception ex) when (ex is WebSocketException
                                       or ObjectDisposedException)
            {
                throw new ErroObsException("A conexão com o OBS caiu. Tenta de novo.");
            }

            var concluida = await Task.WhenAny(espera.Task,
                Task.Delay(TimeSpan.FromSeconds(5), ct));
            if (concluida != espera.Task)
            {
                ct.ThrowIfCancellationRequested();
                throw new ErroObsException(
                    "O OBS demorou para responder. Tenta de novo.");
            }
            // Null = OBS recusou; o detalhe técnico já foi para o log
            // em CompletarPendente (quando registrarRecusa pede).
            return await espera.Task;
        }
        finally
        {
            lock (_cadeadoPendentes) _pendentes.Remove(id);
        }
    }

    /// <summary>Casa uma resposta (op 7) com quem está esperando por ela.</summary>
    private void CompletarPendente(JsonObject dados)
    {
        var id = Texto(dados, "requestId");
        if (id is null) return;
        Pendente? pendente;
        lock (_cadeadoPendentes)
        {
            if (!_pendentes.TryGetValue(id, out pendente)) return;
            _pendentes.Remove(id);
        }
        var situacao = dados["requestStatus"] as JsonObject;
        var deuCerto = Booleano(situacao, "result") ?? false;
        if (!deuCerto)
        {
            // Código/comentário do OBS são técnicos (em inglês): vão só
            // para o log; para o app, quem chamou traduz em português.
            if (pendente.RegistrarRecusa)
            {
                Configuracao.RegistrarLog(
                    $"OBS recusou {Texto(dados, "requestType")}: " +
                    $"código {Inteiro(situacao, "code")} {Texto(situacao, "comment")}");
            }
            pendente.Espera.TrySetResult(null);
            return;
        }
        pendente.Espera.TrySetResult(
            dados["responseData"] as JsonObject ?? new JsonObject());
    }

    /// <summary>Conexão caiu: ninguém fica esperando resposta para sempre.</summary>
    private void FalharPendentes()
    {
        List<Pendente> esperando;
        lock (_cadeadoPendentes)
        {
            esperando = _pendentes.Values.ToList();
            _pendentes.Clear();
        }
        foreach (var pendente in esperando)
            pendente.Espera.TrySetException(new ErroObsException(
                "A conexão com o OBS caiu. Tenta de novo."));
    }

    // ------------------------------------------------------------------
    // Transporte e aviso ao app
    // ------------------------------------------------------------------

    /// <summary>Envio serializado ao OBS (comandos podem vir juntos).</summary>
    private async Task EnviarObsAsync(ClientWebSocket socket, JsonObject mensagem,
        CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(mensagem.ToJsonString());
        await _cadeadoEnvioObs.WaitAsync(ct);
        try
        {
            await socket.SendAsync(bytes, WebSocketMessageType.Text,
                endOfMessage: true, ct);
        }
        finally
        {
            _cadeadoEnvioObs.Release();
        }
    }

    /// <summary>
    /// Recebe uma mensagem completa do OBS; null se ele fechou.
    /// Mensagem ilegível vira objeto vazio (quem chama ignora/recusa).
    /// </summary>
    private static async Task<JsonObject?> ReceberMensagemAsync(
        ClientWebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        using var memoria = new MemoryStream();
        while (true)
        {
            var resultado = await socket.ReceiveAsync(buffer, ct);
            if (resultado.MessageType == WebSocketMessageType.Close)
                return null;
            memoria.Write(buffer, 0, resultado.Count);
            if (!resultado.EndOfMessage) continue;
            try
            {
                return JsonNode.Parse(
                    Encoding.UTF8.GetString(memoria.ToArray())) as JsonObject
                    ?? new JsonObject();
            }
            catch (JsonException ex)
            {
                Configuracao.RegistrarLog(
                    $"mensagem ilegível do OBS ignorada: {ex.Message}");
                return new JsonObject();
            }
        }
    }

    /// <summary>
    /// Avisa o app que o estado mudou, juntando rajadas: espera um
    /// instante de silêncio (arrastar volume no OBS gera dezenas de
    /// eventos) e nunca repete o mesmo retrato duas vezes.
    /// </summary>
    private void AvisarMudanca()
    {
        int geracao;
        lock (_cadeado)
        {
            geracao = ++_geracaoAviso;
            _avisoDesde ??= DateTime.Now;
        }
        _ = EnviarAvisoAsync(geracao);
    }

    private async Task EnviarAvisoAsync(int geracao)
    {
        try
        {
            await Task.Delay(SilencioDoAviso);
            lock (_cadeado)
            {
                if (_avisoDesde is null) return; // outra geração já avisou
                var quieto = geracao == _geracaoAviso;
                var demorou = DateTime.Now - _avisoDesde.Value > AvisoMaximo;
                if (!quieto && !demorou) return; // a geração nova avisa
                _avisoDesde = null;
            }
            // Serializado: duas gerações nunca avisam fora de ordem.
            lock (_cadeadoAviso)
            {
                if (geracao < _geracaoAvisada) return;
                _geracaoAvisada = geracao;
                var estado = EstadoAtual();
                var assinatura = estado.ToJsonString();
                lock (_cadeado)
                {
                    if (assinatura == _ultimaAssinatura) return;
                    _ultimaAssinatura = assinatura;
                }
                EstadoMudou?.Invoke(estado);
            }
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro avisando estado do OBS: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------
    // Leitura de campos JSON sem tropeçar em tipo inesperado
    // ------------------------------------------------------------------

    private static JsonNode? TextoOuNulo(string? texto) =>
        texto is null ? null : JsonValue.Create(texto);

    private static string? Texto(JsonObject? objeto, string chave) =>
        objeto?[chave] is JsonValue valor
        && valor.TryGetValue<string>(out var texto)
            ? texto
            : null;

    private static bool? Booleano(JsonObject? objeto, string chave) =>
        objeto?[chave] is JsonValue valor
        && valor.TryGetValue<bool>(out var booleano)
            ? booleano
            : null;

    private static int? Inteiro(JsonObject? objeto, string chave)
    {
        if (objeto?[chave] is not JsonValue valor) return null;
        if (valor.TryGetValue<int>(out var inteiro)) return inteiro;
        // Aceita 50.0 vindo do app, não só 50.
        if (valor.TryGetValue<double>(out var numero))
            return (int)Math.Round(numero);
        return null;
    }

    private static double? Numero(JsonObject? objeto, string chave) =>
        objeto?[chave] is JsonValue valor
        && valor.TryGetValue<double>(out var numero)
            ? numero
            : null;

    /// <summary>inputVolumeMul do OBS (1.0 = 100%) para 0-100 do app.</summary>
    private static int ConverterVolume(double? mul) =>
        mul is null
            ? 0
            : (int)Math.Round(Math.Clamp(mul.Value, 0.0, 1.0) * 100);

    public void Dispose()
    {
        // Cancela o laço e a conexão vigente; o encerramento do agente
        // não espera o OBS responder.
        _cancelar.Cancel();
        ForcarReconexao();
    }
}
