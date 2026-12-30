using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bastidor.Agente.Deck;
using Bastidor.Agente.Gaming;
using Bastidor.Agente.Midia;
using Bastidor.Agente.Streamer;

namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Servidor local do agente: HTTP simples para saúde + WebSocket para a
/// conversa com o app, na porta 8766, seguindo protocolo/PROTOCOLO.md.
/// Fluxo de uma conexão:
///   1. App conecta e manda "ola" (com token, se já pareou).
///   2. Agente responde "ola" dizendo se está pareado.
///   3. Sem token, só aceita "nucleo.parear" com o PIN da bandeja;
///      certo o PIN, devolve o token na "resposta".
///   4. Pareado, recebe o retrato inicial (nucleo/midia/deck/streamer/gaming)
///      e depois só as mudanças. Comandos levam "id" e ganham "resposta".
///   5. "ping" a cada 15s; silêncio de 45s derruba a conexão.
/// </summary>
internal sealed class ServidorWebSocket : IDisposable
{
    private readonly Pareamento _pareamento;
    private readonly ModuloMidia _midia;
    private readonly ModuloDeck _deck;
    private readonly ModuloObs _streamer;
    private readonly ModuloEts2 _gaming;
    // Último estado do streamer/gaming já anunciado no "nucleo.estado",
    // para só retransmitir o núcleo quando ele muda (ok/fechado/erro)
    // — e não a cada mexidinha de volume do OBS ou de velocidade.
    private string _ultimoEstadoStreamer;
    private string _ultimoEstadoGaming;
    private HttpListener _ouvinte = new();
    private readonly List<Cliente> _clientes = new();
    private readonly object _cadeadoClientes = new();
    private CancellationTokenSource? _cancelar;

    /// <summary>true se conseguiu escutar na rede toda; false se caiu para só este PC.</summary>
    public bool EscutandoNaRede { get; private set; }

    public ServidorWebSocket(Pareamento pareamento, ModuloMidia midia,
        ModuloDeck deck, ModuloObs streamer, ModuloEts2 gaming)
    {
        _pareamento = pareamento;
        _midia = midia;
        _deck = deck;
        _streamer = streamer;
        _gaming = gaming;
        _ultimoEstadoStreamer = _streamer.EstadoModulo;
        _ultimoEstadoGaming = _gaming.EstadoModulo;
        _midia.EstadoMudou += estado =>
            Transmitir(new JsonObject { ["tipo"] = "midia.estado", ["dados"] = estado });
        _streamer.EstadoMudou += estado =>
        {
            Transmitir(new JsonObject
            {
                ["tipo"] = "streamer.estado",
                ["dados"] = estado,
            });
            var estadoModulo = estado["estado"]?.GetValue<string>() ?? "";
            if (estadoModulo != _ultimoEstadoStreamer)
            {
                _ultimoEstadoStreamer = estadoModulo;
                Transmitir(MensagemNucleo());
            }
        };
        _gaming.EstadoMudou += estado =>
        {
            Transmitir(new JsonObject
            {
                ["tipo"] = "gaming.estado",
                ["dados"] = estado,
            });
            var estadoModulo = estado["estado"]?.GetValue<string>() ?? "";
            if (estadoModulo != _ultimoEstadoGaming)
            {
                _ultimoEstadoGaming = estadoModulo;
                Transmitir(MensagemNucleo());
            }
        };
        _pareamento.AparelhoRevogado += token =>
        {
            lock (_cadeadoClientes)
            {
                foreach (var cliente in _clientes.Where(c => c.Token == token).ToList())
                    cliente.Desconectar("Aparelho revogado no PC.");
            }
        };
    }

    public void Iniciar()
    {
        // Escutar em todos os endereços (+) pode exigir permissão no
        // Windows (reserva de URL). Se não der, cai para só este PC e
        // registra — a bandeja oferece a liberação (LiberacaoDeRede) e,
        // depois dela, TentarPromoverParaRede troca o ouvinte sem
        // precisar fechar e abrir o agente.
        if (TentarEscutarNaRede(out var ouvinteNaRede))
        {
            _ouvinte = ouvinteNaRede;
            EscutandoNaRede = true;
        }
        else
        {
            _ouvinte = new HttpListener();
            _ouvinte.Prefixes.Add($"http://127.0.0.1:{Configuracao.Porta}/");
            _ouvinte.Start();
            EscutandoNaRede = false;
        }
        ComecarAceitar();
        Configuracao.RegistrarLog(
            $"servidor no ar na porta {Configuracao.Porta} (rede: {EscutandoNaRede})");
    }

    /// <summary>
    /// Tenta passar a escutar na rede toda (depois da liberação).
    /// Devolve true se conseguiu — aí o ouvinte só-local é aposentado
    /// e o novo assume, sem reiniciar o agente.
    /// </summary>
    public bool TentarPromoverParaRede()
    {
        if (EscutandoNaRede) return true;

        // Aposenta o ouvinte só-local antes: o prefixo de rede toda (+)
        // inclui o 127.0.0.1, e os dois juntos brigam pelo mesmo lugar.
        var ouvinteAntigo = _ouvinte;
        _cancelar?.Cancel();
        try { ouvinteAntigo.Close(); } catch { /* já aposentado */ }

        if (TentarEscutarNaRede(out var ouvinteNaRede))
        {
            _ouvinte = ouvinteNaRede;
            EscutandoNaRede = true;
            ComecarAceitar();
            Configuracao.RegistrarLog(
                $"servidor agora escuta na rede (porta {Configuracao.Porta})");
            return true;
        }

        // Não deu ainda: volta a escutar só neste PC e tenta de novo depois.
        _ouvinte = new HttpListener();
        _ouvinte.Prefixes.Add($"http://127.0.0.1:{Configuracao.Porta}/");
        _ouvinte.Start();
        ComecarAceitar();
        return false;
    }

    /// <summary>Cria um ouvinte escutando em todos os endereços, se o Windows deixar.</summary>
    private static bool TentarEscutarNaRede(out HttpListener ouvinte)
    {
        ouvinte = new HttpListener();
        try
        {
            ouvinte.Prefixes.Add($"http://+:{Configuracao.Porta}/");
            ouvinte.Start();
            return true;
        }
        catch (HttpListenerException ex)
        {
            Configuracao.RegistrarLog(
                $"sem permissão para escutar na rede ({ex.Message}); usando só 127.0.0.1");
            // Um HttpListener que falhou ao iniciar fica inutilizável
            // (descartado); quem chama usa outro ouvinte.
            try { ouvinte.Close(); } catch { /* já descartado */ }
            return false;
        }
    }

    private void ComecarAceitar()
    {
        _cancelar = new CancellationTokenSource();
        _ = AceitarAsync(_ouvinte, _cancelar.Token);
    }

    private async Task AceitarAsync(HttpListener ouvinte, CancellationToken cancelar)
    {
        while (!cancelar.IsCancellationRequested)
        {
            HttpListenerContext contexto;
            try
            {
                contexto = await ouvinte.GetContextAsync();
            }
            catch (Exception) when (cancelar.IsCancellationRequested)
            {
                // Ouvinte aposentado na promoção para a rede, ou encerrando.
                break;
            }
            catch (Exception ex)
            {
                Configuracao.RegistrarLog($"erro aceitando conexão: {ex.Message}");
                continue;
            }

            if (contexto.Request.IsWebSocketRequest)
            {
                _ = AtenderClienteAsync(contexto);
            }
            else
            {
                // GET comum: resposta de saúde, útil para testar no navegador.
                var corpo = Encoding.UTF8.GetBytes(new JsonObject
                {
                    ["servico"] = "bastidor",
                    ["versao"] = Configuracao.VersaoAgente,
                    ["protocolo"] = Configuracao.VersaoProtocolo,
                    ["pc"] = Configuracao.NomeDoPc,
                }.ToJsonString());
                contexto.Response.ContentType = "application/json; charset=utf-8";
                contexto.Response.ContentLength64 = corpo.Length;
                await contexto.Response.OutputStream.WriteAsync(corpo, cancelar);
                contexto.Response.Close();
            }
        }
    }

    private async Task AtenderClienteAsync(HttpListenerContext contexto)
    {
        Cliente? cliente = null;
        try
        {
            var aceito = await contexto.AcceptWebSocketAsync(subProtocol: null);
            cliente = new Cliente(aceito.WebSocket);
            lock (_cadeadoClientes) _clientes.Add(cliente);
            Configuracao.RegistrarLog(
                $"app conectou de {contexto.Request.RemoteEndPoint}");
            await ConversarAsync(cliente);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"conexão encerrada com erro: {ex.Message}");
        }
        finally
        {
            if (cliente is not null)
            {
                lock (_cadeadoClientes) _clientes.Remove(cliente);
                // App que desconectou (fechou, Wi-Fi caiu, revogado)
                // solta qualquer botão do Gaming que estava segurando:
                // dedo que sumiu nunca deixa tecla presa no PC.
                _gaming.SoltarSeguradosDaConexao(cliente.Id);
                cliente.Dispose();
            }
        }
    }

    private async Task ConversarAsync(Cliente cliente)
    {
        using var cancelar = new CancellationTokenSource();
        var vigia = VigiarSilencioAsync(cliente, cancelar.Token);
        try
        {
            while (cliente.Aberto)
            {
                var texto = await cliente.ReceberTextoAsync(cancelar.Token);
                if (texto is null) break;
                cliente.UltimoSinal = DateTime.Now;

                JsonObject? mensagem;
                try
                {
                    mensagem = JsonNode.Parse(texto) as JsonObject;
                }
                catch (JsonException)
                {
                    continue; // mensagem ilegível é ignorada, nunca derruba
                }
                if (mensagem is null) continue;

                await TratarMensagemAsync(cliente, mensagem);
            }
        }
        finally
        {
            cancelar.Cancel();
            try { await vigia; } catch { /* vigia só observa */ }
        }
    }

    /// <summary>Manda "ping" a cada 15s e derruba quem ficar 45s em silêncio.</summary>
    private async Task VigiarSilencioAsync(Cliente cliente, CancellationToken cancelar)
    {
        while (!cancelar.IsCancellationRequested && cliente.Aberto)
        {
            await Task.Delay(TimeSpan.FromSeconds(15), cancelar)
                .ContinueWith(_ => { }, TaskScheduler.Default);
            if (cancelar.IsCancellationRequested || !cliente.Aberto) break;
            if (DateTime.Now - cliente.UltimoSinal > TimeSpan.FromSeconds(45))
            {
                cliente.Desconectar("Silêncio longo demais.");
                break;
            }
            await cliente.EnviarAsync(new JsonObject { ["tipo"] = "ping" });
        }
    }

    private async Task TratarMensagemAsync(Cliente cliente, JsonObject mensagem)
    {
        var tipo = mensagem["tipo"]?.GetValue<string>() ?? "";
        var id = mensagem["id"]?.ToString();
        var dados = mensagem["dados"] as JsonObject;

        switch (tipo)
        {
            case "pong":
                return;

            case "ola":
                await TratarOlaAsync(cliente, mensagem);
                return;

            case "nucleo.parear":
            {
                var pin = dados?["pin"]?.GetValue<string>() ?? "";
                var aparelho = dados?["aparelho"]?.GetValue<string>()
                               ?? cliente.NomeAparelho;
                var token = _pareamento.TentarParear(pin, aparelho, out var erro);
                if (token is null)
                {
                    await ResponderAsync(cliente, id, ok: false, erro: erro);
                }
                else
                {
                    cliente.Token = token;
                    cliente.NomeAparelho = aparelho;
                    await ResponderAsync(cliente, id, ok: true,
                        extras: new JsonObject { ["token"] = token });
                    await EnviarRetratoInicialAsync(cliente);
                }
                return;
            }
        }

        // Daqui para baixo, só aparelho pareado comanda.
        if (!_pareamento.TokenValido(cliente.Token))
        {
            await ResponderAsync(cliente, id, ok: false,
                erro: "Aparelho não pareado. Pareia pelo PIN mostrado no PC.");
            return;
        }

        switch (tipo)
        {
            case "midia.comando":
            {
                var comando = dados?["comando"]?.GetValue<string>() ?? "";
                var erro = _midia.ExecutarComando(comando, dados);
                await ResponderAsync(cliente, id, ok: erro is null, erro: erro);
                break;
            }
            case "deck.acionar":
            {
                var atalho = dados?["id"]?.GetValue<string>() ?? "";
                var erro = _deck.Acionar(atalho);
                await ResponderAsync(cliente, id, ok: erro is null, erro: erro);
                break;
            }
            case "streamer.cena":
            {
                var erro = await _streamer.TrocarCenaAsync(dados);
                await ResponderAsync(cliente, id, ok: erro is null, erro: erro);
                break;
            }
            case "streamer.audio":
            {
                var erro = await _streamer.AjustarAudioAsync(dados);
                await ResponderAsync(cliente, id, ok: erro is null, erro: erro);
                break;
            }
            case "streamer.transmissao":
            {
                var erro = await _streamer.TransmissaoAsync(dados);
                await ResponderAsync(cliente, id, ok: erro is null, erro: erro);
                break;
            }
            case "gaming.botao":
            {
                // O id da conexão diz quem segura um botão de
                // segurar (buzina etc.), para a desconexão soltar.
                var erro = _gaming.AcionarBotao(dados, cliente.Id);
                await ResponderAsync(cliente, id, ok: erro is null, erro: erro);
                break;
            }
            case "nucleo.estado":
                await cliente.EnviarAsync(MensagemNucleo());
                break;
            case "midia.estado":
                await cliente.EnviarAsync(new JsonObject
                {
                    ["tipo"] = "midia.estado",
                    ["dados"] = await _midia.EstadoAtualAsync(),
                });
                break;
            case "deck.estado":
                await cliente.EnviarAsync(new JsonObject
                {
                    ["tipo"] = "deck.estado",
                    ["dados"] = _deck.Estado(),
                });
                break;
            case "streamer.estado":
                // Pedido do app (abrir aba/app, verificar): recarrega
                // do OBS antes de responder, nunca só repete o retrato
                // guardado, que podia trazer o mixer vazio.
                await cliente.EnviarAsync(new JsonObject
                {
                    ["tipo"] = "streamer.estado",
                    ["dados"] = await _streamer.EstadoAtualRecarregandoAsync(),
                });
                break;
            case "gaming.estado":
                // Pedido do app: EstadoAtual lê a telemetria na hora,
                // nunca só repete o retrato guardado.
                await cliente.EnviarAsync(new JsonObject
                {
                    ["tipo"] = "gaming.estado",
                    ["dados"] = _gaming.EstadoAtual(),
                });
                break;
            default:
                // Mensagem desconhecida é ignorada (protocolo, seção 1).
                Configuracao.RegistrarLog($"mensagem desconhecida ignorada: {tipo}");
                break;
        }
    }

    private async Task TratarOlaAsync(Cliente cliente, JsonObject mensagem)
    {
        var protocoloApp = mensagem["protocolo"] is JsonValue pv && pv.TryGetValue<int>(out var pvInt) ? pvInt : 0;
        cliente.NomeAparelho = mensagem["aparelho"]?.GetValue<string>() ?? "Aparelho";
        var token = mensagem["token"]?.GetValue<string>();
        cliente.Token = _pareamento.TokenValido(token) ? token : null;

        await cliente.EnviarAsync(new JsonObject
        {
            ["tipo"] = "ola",
            ["de"] = "agente",
            ["protocolo"] = Configuracao.VersaoProtocolo,
            ["agente"] = Configuracao.VersaoAgente,
            ["pc"] = Configuracao.NomeDoPc,
            ["pareado"] = cliente.Token is not null,
            ["modulos"] = new JsonArray { "nucleo", "midia", "deck", "streamer", "gaming" },
        });

        if (protocoloApp != Configuracao.VersaoProtocolo)
        {
            cliente.Desconectar("Versões de protocolo diferentes. Atualiza o agente ou o app.");
            return;
        }
        if (cliente.Token is not null)
            await EnviarRetratoInicialAsync(cliente);
    }

    /// <summary>Logo após parear/conectar: nucleo + midia + deck + streamer + gaming.</summary>
    private async Task EnviarRetratoInicialAsync(Cliente cliente)
    {
        await cliente.EnviarAsync(MensagemNucleo());
        await cliente.EnviarAsync(new JsonObject
        {
            ["tipo"] = "midia.estado",
            ["dados"] = await _midia.EstadoAtualAsync(),
        });
        await cliente.EnviarAsync(new JsonObject
        {
            ["tipo"] = "deck.estado",
            ["dados"] = _deck.Estado(),
        });
        await cliente.EnviarAsync(new JsonObject
        {
            ["tipo"] = "streamer.estado",
            // Retrato inicial também recarrega (com coalescência no
            // módulo): app reaberto nunca recebe mixer velho/vazio.
            ["dados"] = await _streamer.EstadoAtualRecarregandoAsync(),
        });
        await cliente.EnviarAsync(new JsonObject
        {
            ["tipo"] = "gaming.estado",
            // Retrato inicial também lê a telemetria na hora.
            ["dados"] = _gaming.EstadoAtual(),
        });
    }

    private JsonObject MensagemNucleo() => new()
    {
        ["tipo"] = "nucleo.estado",
        ["dados"] = new JsonObject
        {
            ["pc"] = Configuracao.NomeDoPc,
            ["versao"] = Configuracao.VersaoAgente,
            ["modulos"] = new JsonObject
            {
                ["midia"] = "ok",
                ["deck"] = "ok",
                // Conforme a conexão com o OBS: ok/fechado/erro.
                ["streamer"] = _streamer.EstadoModulo,
                // Conforme a telemetria do ETS2: ok/fechado/erro.
                ["gaming"] = _gaming.EstadoModulo,
            },
        },
    };

    private static Task ResponderAsync(Cliente cliente, string? id, bool ok,
        string? erro = null, JsonObject? extras = null)
    {
        var resposta = new JsonObject
        {
            ["tipo"] = "resposta",
            ["id"] = id,
            ["ok"] = ok,
        };
        if (erro is not null) resposta["erro"] = erro;
        if (extras is not null)
            foreach (var (chave, valor) in extras)
                resposta[chave] = valor?.DeepClone();
        return cliente.EnviarAsync(resposta);
    }

    /// <summary>Manda uma mensagem para todos os aparelhos pareados conectados.</summary>
    private void Transmitir(JsonObject mensagem)
    {
        List<Cliente> destinos;
        lock (_cadeadoClientes)
            destinos = _clientes.Where(c => c.Token is not null).ToList();
        foreach (var cliente in destinos)
            _ = cliente.EnviarAsync(mensagem);
    }

    /// <summary>
    /// Avisa os aparelhos conectados que a grade do Deck mudou
    /// (importação de configurações): sem isto, o app só veria a grade
    /// nova ao reconectar.
    /// </summary>
    public void AvisarDeckMudou() => Transmitir(new JsonObject
    {
        ["tipo"] = "deck.estado",
        ["dados"] = _deck.Estado(),
    });

    public void Dispose()
    {
        _cancelar?.Cancel();
        lock (_cadeadoClientes)
        {
            foreach (var cliente in _clientes) cliente.Dispose();
            _clientes.Clear();
        }
        _ouvinte.Close();
    }

    /// <summary>Uma conexão de app: socket, identidade e envio serializado.</summary>
    private sealed class Cliente : IDisposable
    {
        private readonly WebSocket _socket;
        private readonly SemaphoreSlim _cadeadoEnvio = new(1, 1);

        /// <summary>Identidade desta conexão (quem segura botão do Gaming).</summary>
        public Guid Id { get; } = Guid.NewGuid();

        public string? Token { get; set; }
        public string NomeAparelho { get; set; } = "Aparelho";
        public DateTime UltimoSinal { get; set; } = DateTime.Now;
        public bool Aberto => _socket.State == WebSocketState.Open;

        public Cliente(WebSocket socket) => _socket = socket;

        public async Task EnviarAsync(JsonObject mensagem)
        {
            if (!Aberto) return;
            var bytes = Encoding.UTF8.GetBytes(mensagem.ToJsonString());
            await _cadeadoEnvio.WaitAsync();
            try
            {
                if (Aberto)
                    await _socket.SendAsync(bytes, WebSocketMessageType.Text,
                        endOfMessage: true, CancellationToken.None);
            }
            catch (Exception ex)
            {
                Configuracao.RegistrarLog($"erro enviando ao app: {ex.Message}");
            }
            finally
            {
                _cadeadoEnvio.Release();
            }
        }

        /// <summary>Recebe uma mensagem de texto completa; null se a conexão acabou.</summary>
        public async Task<string?> ReceberTextoAsync(CancellationToken cancelar)
        {
            var buffer = new byte[16 * 1024];
            using var memoria = new MemoryStream();
            while (true)
            {
                WebSocketReceiveResult resultado;
                try
                {
                    resultado = await _socket.ReceiveAsync(buffer, cancelar);
                }
                catch (Exception)
                {
                    return null;
                }
                if (resultado.MessageType == WebSocketMessageType.Close)
                    return null;
                memoria.Write(buffer, 0, resultado.Count);
                if (resultado.EndOfMessage)
                    return Encoding.UTF8.GetString(memoria.ToArray());
            }
        }

        public void Desconectar(string motivo)
        {
            try
            {
                if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    _ = _socket.CloseAsync(WebSocketCloseStatus.NormalClosure,
                        motivo, CancellationToken.None);
            }
            catch
            {
                // Já caiu; nada a fazer.
            }
        }

        public void Dispose()
        {
            Desconectar("Agente encerrando.");
            _socket.Dispose();
            _cadeadoEnvio.Dispose();
        }
    }
}
