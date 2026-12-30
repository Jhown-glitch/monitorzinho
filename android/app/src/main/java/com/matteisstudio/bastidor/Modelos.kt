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
    val volume: Int = 50,
    /** De quem é a barra: "spotify" (barrinha interna) ou "windows". */
    val volumeOrigem: String = "windows",
    /** Conta do Spotify conectada no PC (para o volume interno). */
    val spotifyConectado: Boolean = false,
    /** Por que o volume do Spotify não está valendo, quando houver. */
    val spotifyErro: String? = null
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

/** Situação da telemetria do ETS2, vinda do campo `estado` de `gaming.estado`. */
enum class SituacaoGaming {
    /** Jogo aberto e telemetria chegando. */
    OK,
    /** ETS2 fechado (ou plugin de telemetria não instalado). */
    FECHADO,
    /** Algo falhou; o detalhe vem em [EstadoGaming.erro]. */
    ERRO
}

/**
 * Estado do modo Gaming/ETS2, vindo de `gaming.estado`.
 *
 * Os números vêm como Double porque a telemetria do jogo é fracionária
 * (velocidade, RPM, porcentagens); a tela arredonda para mostrar.
 */
data class EstadoGaming(
    /** Verdadeiro quando o agente está recebendo a telemetria do jogo. */
    val conectado: Boolean = false,
    val situacao: SituacaoGaming = SituacaoGaming.FECHADO,
    /** Jogo rodando (no caminhão, dirigindo), e não só aberto no menu. */
    val jogoRodando: Boolean = false,
    val pausado: Boolean = false,
    /** Velocidade em km/h (pode vir negativa de ré; a tela mostra o módulo). */
    val velocidadeKmh: Double = 0.0,
    /**
     * Marcha já pronta para mostrar: "R" (ré), "N" (neutro) ou o número.
     * O agente pode mandar número (-1/0/1...) ou texto; quem lê converte.
     */
    val marcha: String = "",
    val rpm: Double = 0.0,
    /** RPM máximo do caminhão, para a barra de giro do motor. */
    val rpmMax: Double = 0.0,
    /** Combustível e dano de 0 a 100. */
    val combustivelPct: Double = 0.0,
    val danoPct: Double = 0.0,
    /**
     * Limite de velocidade da via, em km/h. Nulo quando o agente não
     * sabe (fora de estrada, sem rota ou agente antigo sem o campo):
     * a plaquinha do painel mostra "—" em vez de inventar um número.
     */
    val limiteViaKmh: Int? = null,
    /** Temperatura da água do motor, em °C (mostrador 40–120). */
    val temperaturaAguaC: Double = 0.0,
    /** Pressão do ar dos freios, em bar (mostrador 0–12). */
    val pressaoArBar: Double = 0.0,
    /** Carga, destino e caminhão, quando o agente souber. */
    val carga: String? = null,
    val destino: String? = null,
    val caminhao: String? = null,
    val motor: Boolean = false,
    val freioEstacionamento: Boolean = false,
    val limpador: Boolean = false,
    val setaEsquerda: Boolean = false,
    val setaDireita: Boolean = false,
    /** Luzes: 0 apagadas, 1 lanterna, 2 farol baixo, 3 farol alto. */
    val luzes: Int = 0,
    /** Mensagem de erro do agente, para mostrar na tela. */
    val erro: String? = null,
    /**
     * Falso até o primeiro `gaming.estado` chegar: separa "ainda não
     * sei" de "o ETS2 está fechado mesmo" na tela de ajuda.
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
