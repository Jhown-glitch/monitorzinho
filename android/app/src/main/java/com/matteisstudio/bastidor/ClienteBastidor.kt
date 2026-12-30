package com.matteisstudio.bastidor

import android.os.Build
import android.os.Handler
import android.os.Looper
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONArray
import org.json.JSONObject
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger
import kotlin.math.roundToInt

/**
 * Cliente WebSocket do Bastidor: fala o protocolo com o agente do PC.
 *
 * Endereço: ws://IP:8766/ws (o caminho /ws não estava fechado no
 * PROTOCOLO.md; fica definido aqui e documentado no README do app —
 * o agente deve usar o mesmo).
 *
 * Fluxo: conecta, manda `ola` (com token, se já pareado), recebe o `ola`
 * do agente e os retratos de estado (`midia.estado`, `deck.estado`,
 * `streamer.estado`, `gaming.estado`).
 * Comandos levam `id` e o agente confirma com `resposta`.
 * Se cair, reconecta sozinho com espera crescente (2s, 4s, 8s... até 30s).
 */
class ClienteBastidor {

    /** Avisos para a tela. Todos chamados na thread principal. */
    interface Ouvinte {
        fun conexaoMudou(estado: EstadoConexao, nomePc: String)
        fun midiaMudou(estado: EstadoMidia)
        fun deckMudou(atalhos: List<AtalhoDeck>)
        fun streamerMudou(estado: EstadoStreamer)
        fun gamingMudou(estado: EstadoGaming)
        /** Pareamento deu certo; a tela guarda o token e reconecta. */
        fun pareado(token: String)
        /** Erro para mostrar ao usuário, em português simples. */
        fun erro(mensagem: String)
        /** Token recusado/revogado: voltar para a tela de pareamento. */
        fun tokenRecusado()
    }

    var ouvinte: Ouvinte? = null

    /** Versão instalada, para o "ola"; a tela preenche ao abrir. */
    var versaoApp: String = "0.8.0"

    private val principal = Handler(Looper.getMainLooper())
    private val http = OkHttpClient.Builder()
        .connectTimeout(5, TimeUnit.SECONDS)
        // O agente manda ping a cada 15s; 45s de silêncio = caiu.
        .readTimeout(45, TimeUnit.SECONDS)
        .build()

    private var socket: WebSocket? = null
    private var pcAtual: PcEncontrado? = null
    private var tokenAtual: String = ""
    private var pinPendente: String? = null
    private var nomePcAgente: String = ""

    // Reconexão automática: só quando já pareado e sem desligar na mão.
    private var querConectado = false
    private var tentativa = 0
    private val proximoId = AtomicInteger(1)

    /** Conecta (ou reconecta) no PC. Com PIN, faz o pareamento. */
    fun conectar(pc: PcEncontrado, token: String, pin: String? = null) {
        if (!RedeLocal.ehEnderecoLocal(pc.ip)) {
            avisarErro("Esse endereço não é da rede de casa. Confira o IP do PC.")
            return
        }
        desconectar(interno = true)
        pcAtual = pc
        tokenAtual = token
        pinPendente = pin
        querConectado = true
        tentativa = 0
        abrirSocket()
    }

    /** Desliga de verdade (trocar de PC, esquecer pareamento). */
    fun desconectar() = desconectar(interno = false)

    private fun desconectar(interno: Boolean) {
        if (!interno) querConectado = false
        principal.removeCallbacksAndMessages(TOKEN_RECONEXAO)
        try {
            socket?.close(1000, "tchau")
        } catch (e: Exception) {
            // Socket já fechado.
        }
        socket = null
        if (!interno) avisarConexao(EstadoConexao.DESCONECTADO)
    }

    private fun abrirSocket() {
        val pc = pcAtual ?: return
        avisarConexao(
            if (tentativa == 0) EstadoConexao.CONECTANDO
            else EstadoConexao.RECONECTANDO
        )
        val pedido = Request.Builder()
            .url("ws://${pc.ip}:${pc.porta}/ws")
            .build()
        socket = http.newWebSocket(pedido, OuvinteSocket())
    }

    private fun agendarReconexao() {
        if (!querConectado || tokenAtual.isBlank()) {
            avisarConexao(EstadoConexao.DESCONECTADO)
            return
        }
        tentativa++
        val esperaSegundos = minOf(30, 1 shl minOf(tentativa, 5)) // 2,4,8,16,30,30...
        avisarConexao(EstadoConexao.RECONECTANDO)
        principal.postAtTime(
            { if (querConectado) abrirSocket() },
            TOKEN_RECONEXAO,
            android.os.SystemClock.uptimeMillis() + esperaSegundos * 1000L
        )
    }

    // ------------------------------------------------------------------
    // Comandos que a tela pode mandar
    // ------------------------------------------------------------------

    /** Comando de mídia: play, pausar, proxima, anterior. */
    fun comandoMidia(comando: String) {
        enviarComando("midia.comando", JSONObject().put("comando", comando))
    }

    /** Volume da mídia, de 0 a 100. */
    fun volumeMidia(volume: Int) {
        enviarComando(
            "midia.comando",
            JSONObject().put("comando", "volume").put("volume", volume.coerceIn(0, 100))
        )
    }

    /** Toca num botão do Deck. */
    fun acionarDeck(atalho: AtalhoDeck) {
        enviarComando(
            "deck.acionar",
            JSONObject().put("id", atalho.id).put("nome", atalho.nome)
        )
    }

    /**
     * Pede um retrato novo do OBS (`streamer.estado` sem dados nem id,
     * como fechado no contrato). O agente também manda sozinho quando
     * algo muda; isto é para o botão "verificar de novo" e para quando
     * a aba Streamer abre.
     */
    fun pedirEstadoStreamer(avisarSeFalhar: Boolean = false) {
        val mensagem = JSONObject().put("tipo", "streamer.estado")
        if (socket?.send(mensagem.toString()) != true && avisarSeFalhar) {
            avisarErro("Sem conexão com o PC agora. Tentando voltar…")
        }
    }

    /** Troca a cena atual do OBS. */
    fun trocarCenaStreamer(cena: String) {
        enviarComando("streamer.cena", JSONObject().put("cena", cena))
    }

    /**
     * Ajusta uma fonte do mixer do OBS. Só vai o que mudou: volume
     * (0 a 100), mudo, ou os dois.
     */
    fun audioStreamer(fonte: String, volume: Int? = null, mudo: Boolean? = null) {
        if (volume == null && mudo == null) return
        val dados = JSONObject().put("fonte", fonte)
        if (volume != null) dados.put("volume", volume.coerceIn(0, 100))
        if (mudo != null) dados.put("mudo", mudo)
        enviarComando("streamer.audio", dados)
    }

    /**
     * Live/gravação do OBS: `iniciar-live`, `parar-live`,
     * `iniciar-gravacao` ou `parar-gravacao`.
     */
    fun transmissaoStreamer(acao: String) {
        if (acao !in ACOES_TRANSMISSAO) return
        enviarComando("streamer.transmissao", JSONObject().put("acao", acao))
    }

    /**
     * Pede um retrato novo da telemetria do ETS2 (`gaming.estado` sem
     * dados nem id, como fechado no contrato). O agente também manda
     * sozinho enquanto o jogo roda; isto é para o botão "verificar de
     * novo" e para quando a aba Gaming abre.
     */
    fun pedirEstadoGaming(avisarSeFalhar: Boolean = false) {
        val mensagem = JSONObject().put("tipo", "gaming.estado")
        if (socket?.send(mensagem.toString()) != true && avisarSeFalhar) {
            avisarErro("Sem conexão com o PC agora. Tentando voltar…")
        }
    }

    /**
     * Aperta um botão do caminhão no ETS2 (`gaming.botao`): qualquer
     * id do kit completo em [BOTOES_GAMING]. Id fora do contrato é
     * ignorado aqui, sem ir para a rede.
     */
    fun botaoGaming(botao: String) {
        if (botao !in BOTOES_GAMING) return
        enviarComando("gaming.botao", JSONObject().put("botao", botao))
    }

    /**
     * Botão de segurar do caminhão (buzina, buzina a ar, sinal de
     * luz, freio do reboque): [apertado] true manda `acao: apertar`
     * e a tecla fica abaixada no PC enquanto o dedo estiver no
     * botão; false manda `acao: soltar`. Se a conexão cair no meio,
     * o agente solta sozinho ao perceber a desconexão — e também
     * solta se o jogo perder o foco ou após um teto de tempo.
     */
    fun botaoGamingSegurar(botao: String, apertado: Boolean) {
        if (botao !in BOTOES_GAMING_SEGURAR) return
        enviarComando(
            "gaming.botao",
            JSONObject()
                .put("botao", botao)
                .put("acao", if (apertado) "apertar" else "soltar")
        )
    }

    private fun enviarComando(tipo: String, dados: JSONObject) {
        val mensagem = JSONObject()
            .put("tipo", tipo)
            .put("dados", dados)
            .put("id", "c" + proximoId.getAndIncrement())
        if (socket?.send(mensagem.toString()) != true) {
            avisarErro("Sem conexão com o PC agora. Tentando voltar…")
        }
    }

    private fun enviar(mensagem: JSONObject) {
        socket?.send(mensagem.toString())
    }

    // ------------------------------------------------------------------
    // Recebimento
    // ------------------------------------------------------------------

    private inner class OuvinteSocket : WebSocketListener() {

        override fun onOpen(webSocket: WebSocket, response: Response) {
            // Apresentação, como manda o protocolo.
            val ola = JSONObject()
                .put("tipo", "ola")
                .put("de", "app")
                .put("protocolo", 1)
                .put("app", versaoApp)
                .put("aparelho", Build.MODEL ?: "Android")
            if (tokenAtual.isNotBlank()) ola.put("token", tokenAtual)
            enviar(ola)

            // Pareando: manda o PIN uma única vez e espera o token.
            pinPendente?.let { pin ->
                enviarComando(
                    "nucleo.parear",
                    JSONObject()
                        .put("pin", pin)
                        .put("aparelho", Build.MODEL ?: "Android")
                )
            }
        }

        override fun onMessage(webSocket: WebSocket, text: String) {
            val mensagem = try {
                JSONObject(text)
            } catch (e: Exception) {
                return // Mensagem ilegível é ignorada, nunca quebra a conexão.
            }
            principal.post { tratar(mensagem) }
        }

        override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
            LogDiagnostico.registrar(
                "conexão", "o PC fechou a conexão (código $code)"
            )
            principal.post { if (socket === webSocket) agendarReconexao() }
        }

        override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
            // Tipo do erro ajuda a diagnosticar; endereço e token, não.
            LogDiagnostico.registrar(
                "conexão",
                "falha de conexão: ${t.javaClass.simpleName}" +
                    (t.message?.let { " — $it" } ?: "")
            )
            principal.post {
                if (socket !== webSocket) return@post
                if (pinPendente != null) {
                    // Falhou pareando: não fica tentando sozinho com PIN velho.
                    pinPendente = null
                    querConectado = false
                    avisarConexao(EstadoConexao.DESCONECTADO)
                    avisarErro("Não consegui falar com o PC. Confira se o Bastidor está aberto nele e se estão no mesmo Wi-Fi.")
                } else {
                    agendarReconexao()
                }
            }
        }
    }

    private fun tratar(mensagem: JSONObject) {
        when (mensagem.optString("tipo")) {
            "ola" -> {
                val protocoloAgente = mensagem.optInt("protocolo", 1)
                if (protocoloAgente != 1) {
                    avisarErro("O agente do PC fala outra versão do protocolo. Atualize o agente ou o app.")
                    desconectar()
                    return
                }
                nomePcAgente = mensagem.optString("pc", pcAtual?.nome ?: "PC")
                tentativa = 0
                avisarConexao(EstadoConexao.CONECTADO)
            }
            "ping" -> enviar(JSONObject().put("tipo", "pong"))
            "midia.estado" -> ouvinte?.midiaMudou(lerMidia(mensagem.optJSONObject("dados")))
            "deck.estado" -> ouvinte?.deckMudou(lerDeck(mensagem.optJSONObject("dados")))
            "streamer.estado" -> ouvinte?.streamerMudou(lerStreamer(mensagem.optJSONObject("dados")))
            "gaming.estado" -> ouvinte?.gamingMudou(lerGaming(mensagem.optJSONObject("dados")))
            "resposta" -> tratarResposta(mensagem)
            "nucleo.erro" -> {
                val erro = mensagem.optString("erro", "")
                if (erro.isNotBlank()) {
                    LogDiagnostico.registrar("agente", erro)
                }
                if (erro.contains("token", ignoreCase = true)) {
                    tokenRecusado()
                } else if (erro.isNotBlank()) {
                    avisarErro(erro)
                }
            }
            // Tipo desconhecido: ignora, como manda o protocolo.
        }
    }

    private fun tratarResposta(mensagem: JSONObject) {
        val ok = mensagem.optBoolean("ok", false)
        // O token do pareamento pode vir na raiz ou dentro de "dados".
        val token = mensagem.optString("token").ifBlank {
            mensagem.optJSONObject("dados")?.optString("token") ?: ""
        }
        if (pinPendente != null && ok && token.isNotBlank()) {
            pinPendente = null
            ouvinte?.pareado(token)
            return
        }
        if (!ok) {
            val erro = mensagem.optString("erro", "O PC recusou o comando.")
            when {
                pinPendente != null -> {
                    pinPendente = null
                    querConectado = false
                    avisarConexao(EstadoConexao.DESCONECTADO)
                    avisarErro(erro.ifBlank { "PIN recusado. Confira os 6 dígitos no PC." })
                }
                erro.contains("token", ignoreCase = true) -> tokenRecusado()
                else -> avisarErro(erro)
            }
        }
    }

    private fun tokenRecusado() {
        querConectado = false
        tokenAtual = ""
        desconectar(interno = true)
        avisarConexao(EstadoConexao.DESCONECTADO)
        ouvinte?.tokenRecusado()
    }

    private fun lerMidia(dados: JSONObject?): EstadoMidia {
        if (dados == null) return EstadoMidia()
        return EstadoMidia(
            aberto = dados.optBoolean("aberto", false),
            tocando = dados.optBoolean("tocando", false),
            musica = dados.optString("musica", ""),
            artista = dados.optString("artista", ""),
            capa = dados.optString("capa", ""),
            posicao = dados.optInt("posicao", 0),
            duracao = dados.optInt("duracao", 0),
            volume = dados.optInt("volume", 50).coerceIn(0, 100),
            volumeOrigem = dados.optString("volumeOrigem", "windows"),
            spotifyConectado = dados.optBoolean("spotifyConectado", false),
            spotifyErro = dados.optString("spotifyErro", "").ifBlank { null }
        )
    }

    private fun lerDeck(dados: JSONObject?): List<AtalhoDeck> {
        // Aceita { "itens": [...] } ou { "atalhos": [...] }.
        val lista: JSONArray = dados?.optJSONArray("itens")
            ?: dados?.optJSONArray("atalhos")
            ?: return emptyList()
        val atalhos = mutableListOf<AtalhoDeck>()
        for (i in 0 until lista.length()) {
            val item = lista.optJSONObject(i) ?: continue
            val nome = item.optString("nome", "")
            if (nome.isBlank()) continue
            atalhos += AtalhoDeck(
                id = item.optString("id", nome),
                nome = nome,
                icone = item.optString("icone", ""),
                grupo = item.optString("grupo", "")
            )
        }
        return atalhos
    }

    /**
     * Lê `streamer.estado` de forma tolerante, como o resto do app:
     * campo ausente ou estranho vira o padrão, nunca quebra a tela.
     */
    private fun lerStreamer(dados: JSONObject?): EstadoStreamer {
        if (dados == null) return EstadoStreamer(recebido = true)
        val conectado = dados.optBoolean("conectado", false)
        // Quem manda na tela é o "conectado"; o "estado" só separa
        // "OBS fechado" de "deu erro" quando não está conectado.
        val situacao = when {
            conectado -> SituacaoObs.OK
            dados.optString("estado", "").equals("erro", ignoreCase = true) ->
                SituacaoObs.ERRO
            else -> SituacaoObs.FECHADO
        }

        val cenas = mutableListOf<String>()
        val listaCenas = dados.optJSONArray("cenas")
        if (listaCenas != null) {
            for (i in 0 until listaCenas.length()) {
                val cena = listaCenas.optString(i, "").trim()
                if (cena.isNotBlank() && cena !in cenas) cenas += cena
            }
        }

        val fontes = mutableListOf<FonteAudioObs>()
        val listaFontes = dados.optJSONArray("fontes")
        if (listaFontes != null) {
            for (i in 0 until listaFontes.length()) {
                val fonte = listaFontes.optJSONObject(i) ?: continue
                val nome = fonte.optString("nome", "")
                if (nome.isBlank()) continue
                fontes += FonteAudioObs(
                    nome = nome,
                    volume = fonte.optInt("volume", 100).coerceIn(0, 100),
                    mudo = fonte.optBoolean("mudo", false)
                )
            }
        }

        return EstadoStreamer(
            conectado = conectado,
            situacao = situacao,
            cenaAtual = textoOuNulo(dados, "cenaAtual"),
            cenas = cenas,
            aoVivo = dados.optBoolean("aoVivo", false),
            gravando = dados.optBoolean("gravando", false),
            fontes = fontes,
            erro = textoOuNulo(dados, "erro"),
            recebido = true
        )
    }

    /**
     * Lê `gaming.estado` de forma tolerante, como o resto do app:
     * campo ausente ou estranho vira o padrão, nunca quebra a tela.
     * Números aceitam inteiro ou fracionário (a telemetria é Double).
     */
    private fun lerGaming(dados: JSONObject?): EstadoGaming {
        if (dados == null) return EstadoGaming(recebido = true)
        val conectado = dados.optBoolean("conectado", false)
        // O "estado" do contrato manda; o "conectado" cobre um agente
        // que mande só um dos dois. Sem nenhum dos dois, é "fechado".
        val situacao = when {
            dados.optString("estado", "").equals("erro", ignoreCase = true) ->
                SituacaoGaming.ERRO
            conectado ||
                dados.optString("estado", "").equals("ok", ignoreCase = true) ->
                SituacaoGaming.OK
            else -> SituacaoGaming.FECHADO
        }

        return EstadoGaming(
            conectado = conectado,
            situacao = situacao,
            jogoRodando = dados.optBoolean("jogoRodando", false),
            pausado = dados.optBoolean("pausado", false),
            velocidadeKmh = numeroOuZero(dados, "velocidadeKmh"),
            marcha = lerMarcha(dados),
            rpm = numeroOuZero(dados, "rpm").coerceAtLeast(0.0),
            rpmMax = numeroOuZero(dados, "rpmMax").coerceAtLeast(0.0),
            combustivelPct = numeroOuZero(dados, "combustivelPct").coerceIn(0.0, 100.0),
            danoPct = numeroOuZero(dados, "danoPct").coerceIn(0.0, 100.0),
            limiteViaKmh = lerLimiteVia(dados),
            // Faixas generosas só para um valor estranho não virar
            // agulha girando para fora do mostrador.
            temperaturaAguaC = numeroOuZero(dados, "temperaturaAguaC")
                .coerceIn(-50.0, 200.0),
            pressaoArBar = numeroOuZero(dados, "pressaoArBar").coerceAtLeast(0.0),
            carga = textoOuNulo(dados, "carga"),
            destino = textoOuNulo(dados, "destino"),
            caminhao = textoOuNulo(dados, "caminhao"),
            motor = dados.optBoolean("motor", false),
            freioEstacionamento = dados.optBoolean("freioEstacionamento", false),
            limpador = dados.optBoolean("limpador", false),
            setaEsquerda = dados.optBoolean("setaEsquerda", false),
            setaDireita = dados.optBoolean("setaDireita", false),
            luzes = dados.optInt("luzes", 0).coerceIn(0, 3),
            erro = textoOuNulo(dados, "erro"),
            recebido = true
        )
    }

    /**
     * Limite da via em km/h. Ausente, nulo ou zero/negativo quer dizer
     * "o agente não sabe" e vira nulo (a plaquinha mostra "—"), nunca
     * um limite inventado. Aceita inteiro ou fracionário, como o resto.
     */
    private fun lerLimiteVia(dados: JSONObject): Int? {
        if (dados.isNull("limiteViaKmh")) return null
        val valor = numeroOuZero(dados, "limiteViaKmh")
        return if (valor <= 0.0) null else valor.roundToInt()
    }

    /** Número que pode vir inteiro, fracionário ou nem vir: vira Double. */
    private fun numeroOuZero(dados: JSONObject, campo: String): Double {
        val valor = dados.optDouble(campo, 0.0)
        return if (valor.isNaN() || valor.isInfinite()) 0.0 else valor
    }

    /**
     * Marcha pronta para mostrar. O contrato não fecha o tipo, então
     * aceita os dois: número (-1 ré, 0 neutro, 1..n) ou texto ("R",
     * "N", "12"...). Ausente vira vazio e a tela mostra "—".
     */
    private fun lerMarcha(dados: JSONObject): String {
        if (dados.isNull("marcha")) return ""
        val bruto = dados.opt("marcha") ?: return ""
        return when (bruto) {
            is Number -> when (val numero = bruto.toInt()) {
                -1 -> "R"
                0 -> "N"
                else -> numero.toString()
            }
            else -> bruto.toString().trim()
        }
    }

    /** Texto que pode vir nulo no JSON: nulo/ausente/vazio viram nulo. */
    private fun textoOuNulo(dados: JSONObject, campo: String): String? {
        if (dados.isNull(campo)) return null
        return dados.optString(campo, "").trim().ifBlank { null }
    }

    private fun avisarConexao(estado: EstadoConexao) {
        principal.post {
            ouvinte?.conexaoMudou(estado, nomePcAgente.ifBlank { pcAtual?.nome ?: "" })
        }
    }

    private fun avisarErro(mensagem: String) {
        principal.post { ouvinte?.erro(mensagem) }
    }

    private companion object {
        const val TOKEN_RECONEXAO = "reconexao"

        /** Ações aceitas em `streamer.transmissao`. */
        val ACOES_TRANSMISSAO = setOf(
            "iniciar-live", "parar-live", "iniciar-gravacao", "parar-gravacao"
        )

        /**
         * Botões aceitos em `gaming.botao`: o kit completo aprovado
         * pelo Davi (perfil "Jhown"), incluindo `giroChave`, a
         * sequência elétrica → espera → motor que o agente faz.
         */
        val BOTOES_GAMING = setOf(
            "eletrica", "motor", "giroChave", "piscaEsquerdo",
            "piscaDireito", "alerta", "farol", "luzAlta",
            "luzDesligada", "luzPosicao", "luzFarolDireto", "luzCabine",
            "giroflex", "sinalLuz", "freioMotor", "freioMotorMais",
            "freioMotorMenos", "retarderMais", "retarderMenos", "retarderAutomatico",
            "freioReboque", "freioEstacionamento", "eixoElevavel", "eixoReboque",
            "diferencial", "modoPotencia", "suspDianteiraSobe", "suspDianteiraDesce",
            "suspTraseiraSobe", "suspTraseiraDesce", "suspensaoReset", "suspReboqueSobe",
            "suspReboqueDesce", "deslizarEixoFrente", "deslizarEixoTras", "pilotoAutomatico",
            "cruzeiroMais", "cruzeiroMenos", "cruzeiroRetoma", "cruzeiroAdaptativo",
            "assistenteFaixa", "buzina", "buzinaAr", "engatar",
            "limpador", "limpadorAtras", "janelaEsquerdaAbre", "janelaEsquerdaFecha",
            "janelaDireitaAbre", "janelaDireitaFecha", "persianaEsquerdaSobe", "persianaEsquerdaDesce",
            "persianaDireitaSobe", "persianaDireitaDesce", "portas"
        )

        /** Botões de segurar de `gaming.botao` (ação apertar/soltar). */
        val BOTOES_GAMING_SEGURAR = setOf(
            "buzina", "buzinaAr", "sinalLuz", "freioReboque",
            "suspDianteiraSobe", "suspDianteiraDesce",
            "suspTraseiraSobe", "suspTraseiraDesce",
            "suspReboqueSobe", "suspReboqueDesce",
            "janelaEsquerdaAbre", "janelaEsquerdaFecha",
            "janelaDireitaAbre", "janelaDireitaFecha",
            "persianaEsquerdaSobe", "persianaEsquerdaDesce",
            "persianaDireitaSobe", "persianaDireitaDesce",
            "deslizarEixoFrente", "deslizarEixoTras"
        )
    }
}
