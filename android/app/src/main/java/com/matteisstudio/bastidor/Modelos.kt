package com.matteisstudio.bastidor

/**
 * Modelos de dados do Bastidor (o que a tela mostra).
 * Os nomes seguem o protocolo: campos em português, sem acento.
 */

/** Um PC encontrado na rede (ou digitado na mão). */
data class PcEncontrado(
    val nome: String,
    val ip: String,
    val porta: Int = PORTA_PADRAO
) {
    companion object {
        /** Porta padrão do agente, definida no protocolo. */
        const val PORTA_PADRAO = 8766
    }
}

/** Um botão do Deck, vindo de `deck.estado`. */
data class AtalhoDeck(
    val id: String,
    val nome: String,
    val icone: String = "",
    val grupo: String = ""
)

/** Estado da mídia/Spotify, vindo de `midia.estado`. */
data class EstadoMidia(
    val aberto: Boolean = false,
    val tocando: Boolean = false,
    val musica: String = "",
    val artista: String = "",
    /** Capa do álbum: base64 (com ou sem prefixo data:) ou URL. */
    val capa: String = "",
    /** Posição e duração em segundos. */
    val posicao: Int = 0,
    val duracao: Int = 0,
    /** Volume de 0 a 100. */
    val volume: Int = 50
)

/** Situação do OBS, vinda do campo `estado` de `streamer.estado`. */
enum class SituacaoObs {
    /** OBS aberto e respondendo. */
    OK,
    /** OBS fechado (ou servidor WebSocket desligado nele). */
    FECHADO,
    /** Algo falhou; o detalhe vem em [EstadoStreamer.erro]. */
    ERRO
}

/** Uma fonte de áudio do OBS, vinda de `streamer.estado`. */
data class FonteAudioObs(
    val nome: String,
    /** Volume de 0 a 100. */
    val volume: Int = 100,
    val mudo: Boolean = false
)

/** Estado do OBS/Streamer, vindo de `streamer.estado`. */
data class EstadoStreamer(
    /** Verdadeiro quando o agente está falando com o OBS. */
    val conectado: Boolean = false,
    val situacao: SituacaoObs = SituacaoObs.FECHADO,
    /** Nome da cena atual, ou nulo se o agente não souber. */
    val cenaAtual: String? = null,
    val cenas: List<String> = emptyList(),
    val aoVivo: Boolean = false,
    val gravando: Boolean = false,
    val fontes: List<FonteAudioObs> = emptyList(),
    /** Mensagem de erro do agente, para mostrar na tela. */
    val erro: String? = null,
    /**
     * Falso até o primeiro `streamer.estado` chegar: separa "ainda não
     * sei" de "o OBS está fechado mesmo" na tela de ajuda.
     */
    val recebido: Boolean = false
)

/** Situação da conexão com o agente, para a tela mostrar. */
enum class EstadoConexao {
    DESCONECTADO,
    CONECTANDO,
    CONECTADO,
    /** Caiu e está tentando voltar sozinho. */
    RECONECTANDO
}
