package com.matteisstudio.bastidor

import android.os.Bundle
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

/** As três telas do MVP, na ordem da jornada. */
private enum class Tela { PROCURAR, PAREAR, PRINCIPAL }

/**
 * Atividade única do Bastidor.
 *
 * Jornada: procurar o PC na rede -> parear com PIN (uma vez) -> tela
 * principal com Deck, Spotify e Streamer. Se já houver pareamento salvo, abre
 * direto na principal e reconecta sozinho.
 */
class MainActivity : ComponentActivity(), ClienteBastidor.Ouvinte {

    private lateinit var prefs: Preferencias
    private val cliente = ClienteBastidor()
    private lateinit var descoberta: DescobertaPc

    // Estado da tela (Compose observa e redesenha sozinho).
    private var tela by mutableStateOf(Tela.PROCURAR)
    private var pcsEncontrados by mutableStateOf<List<PcEncontrado>>(emptyList())
    private var pcEscolhido by mutableStateOf<PcEncontrado?>(null)
    private var ipManual by mutableStateOf("")
    private var pin by mutableStateOf("")
    private var pareando by mutableStateOf(false)
    private var conexao by mutableStateOf(EstadoConexao.DESCONECTADO)
    private var nomePc by mutableStateOf("")
    private var atalhos by mutableStateOf<List<AtalhoDeck>>(emptyList())
    private var midia by mutableStateOf(EstadoMidia())
    private var streamer by mutableStateOf(EstadoStreamer())
    private var mensagemErro by mutableStateOf<String?>(null)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        // Painel de bastidor: tela sempre ligada enquanto o app está aberto.
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        prefs = Preferencias(this)
        cliente.ouvinte = this
        descoberta = DescobertaPc(this).apply {
            aoAtualizar = { lista -> pcsEncontrados = lista }
        }

        // Já pareado antes? Abre direto na principal e reconecta.
        val salvo = prefs.pcSalvo()
        if (salvo != null) {
            pcEscolhido = salvo
            nomePc = salvo.nome
            tela = Tela.PRINCIPAL
            cliente.conectar(salvo, prefs.token)
        }

        setContent {
            TemaBastidor {
                Surface(
                    modifier = Modifier.fillMaxSize(),
                    color = MaterialTheme.colorScheme.background
                ) {
                    Column(modifier = Modifier.fillMaxSize()) {
                        // Faixa de erro, quando algo precisa da atenção dele.
                        mensagemErro?.let { mensagem ->
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .background(MaterialTheme.colorScheme.errorContainer)
                                    .padding(horizontal = 16.dp, vertical = 8.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text(
                                    text = mensagem,
                                    color = MaterialTheme.colorScheme.onErrorContainer,
                                    modifier = Modifier.weight(1f)
                                )
                                TextButton(onClick = { mensagemErro = null }) {
                                    Text("Entendi")
                                }
                            }
                        }

                        when (tela) {
                            Tela.PROCURAR -> TelaProcurarPc(
                                pcs = pcsEncontrados,
                                ipManual = ipManual,
                                aoMudarIpManual = { ipManual = it },
                                aoEscolher = { escolherPc(it) },
                                aoUsarIpManual = { usarIpManual() }
                            )
                            Tela.PAREAR -> {
                                val pc = pcEscolhido
                                if (pc != null) {
                                    TelaParear(
                                        pc = pc,
                                        pin = pin,
                                        aoMudarPin = { pin = it },
                                        pareando = pareando,
                                        aoParear = {
                                            pareando = true
                                            mensagemErro = null
                                            cliente.conectar(pc, token = "", pin = pin)
                                        },
                                        aoVoltar = { voltarParaProcurar() }
                                    )
                                }
                            }
                            Tela.PRINCIPAL -> TelaPrincipal(
                                nomePc = nomePc.ifBlank { pcEscolhido?.nome ?: "PC" },
                                conexao = conexao,
                                atalhos = atalhos,
                                midia = midia,
                                streamer = streamer,
                                aoAcionarDeck = { cliente.acionarDeck(it) },
                                aoComandoMidia = { cliente.comandoMidia(it) },
                                aoVolumeMidia = { cliente.volumeMidia(it) },
                                aoPedirEstadoStreamer = { avisarSeFalhar ->
                                    cliente.pedirEstadoStreamer(avisarSeFalhar)
                                },
                                aoTrocarCena = { cliente.trocarCenaStreamer(it) },
                                aoAudioStreamer = { fonte, volume, mudo ->
                                    cliente.audioStreamer(fonte, volume, mudo)
                                },
                                aoTransmissaoStreamer = { cliente.transmissaoStreamer(it) },
                                aoTrocarPc = { voltarParaProcurar() },
                                aoEsquecerPareamento = { esquecerPareamento() }
                            )
                        }
                    }
                }
            }
        }
    }

    override fun onStart() {
        super.onStart()
        if (tela == Tela.PROCURAR) descoberta.comecar()
    }

    override fun onStop() {
        descoberta.parar()
        super.onStop()
    }

    override fun onDestroy() {
        cliente.desconectar()
        descoberta.parar()
        super.onDestroy()
    }

    // ------------------------------------------------------------------
    // Jornada entre telas
    // ------------------------------------------------------------------

    private fun escolherPc(pc: PcEncontrado) {
        pcEscolhido = pc
        nomePc = pc.nome
        mensagemErro = null
        descoberta.parar()
        // Mesmo PC de antes e token guardado: entra direto, sem PIN.
        if (prefs.token.isNotBlank() && prefs.ipPc == pc.ip) {
            tela = Tela.PRINCIPAL
            cliente.conectar(pc, prefs.token)
        } else {
            pin = ""
            tela = Tela.PAREAR
        }
    }

    private fun usarIpManual() {
        val texto = ipManual.trim()
        // Aceita "192.168.0.10" ou "192.168.0.10:8766".
        val ip = texto.substringBefore(":")
        val porta = texto.substringAfter(":", "").toIntOrNull()
            ?: PcEncontrado.PORTA_PADRAO
        if (!RedeLocal.ehEnderecoLocal(ip)) {
            mensagemErro = "Esse IP não parece ser da rede de casa. Confira o endereço do PC no Wi-Fi."
            return
        }
        escolherPc(PcEncontrado(nome = "PC ($ip)", ip = ip, porta = porta))
    }

    private fun voltarParaProcurar() {
        cliente.desconectar()
        pareando = false
        pin = ""
        tela = Tela.PROCURAR
        descoberta.comecar()
    }

    private fun esquecerPareamento() {
        prefs.limparToken()
        atalhos = emptyList()
        midia = EstadoMidia()
        streamer = EstadoStreamer()
        voltarParaProcurar()
    }

    // ------------------------------------------------------------------
    // Avisos do cliente WebSocket (já chegam na thread principal)
    // ------------------------------------------------------------------

    override fun conexaoMudou(estado: EstadoConexao, nomePc: String) {
        conexao = estado
        if (nomePc.isNotBlank()) this.nomePc = nomePc
        if (estado == EstadoConexao.DESCONECTADO) pareando = false
    }

    override fun midiaMudou(estado: EstadoMidia) {
        midia = estado
    }

    override fun deckMudou(atalhos: List<AtalhoDeck>) {
        this.atalhos = atalhos
    }

    override fun streamerMudou(estado: EstadoStreamer) {
        streamer = estado
    }

    override fun pareado(token: String) {
        val pc = pcEscolhido ?: return
        // Guarda PC + token e reconecta já como aparelho confiável.
        prefs.ipPc = pc.ip
        prefs.portaPc = pc.porta
        prefs.nomePc = pc.nome
        prefs.token = token
        pareando = false
        pin = ""
        tela = Tela.PRINCIPAL
        cliente.conectar(pc, token)
    }

    override fun erro(mensagem: String) {
        pareando = false
        mensagemErro = mensagem
    }

    override fun tokenRecusado() {
        prefs.limparToken()
        mensagemErro = "O PC não reconhece mais este aparelho. Pareie de novo com um PIN novo."
        if (pcEscolhido != null) {
            pin = ""
            tela = Tela.PAREAR
        } else {
            tela = Tela.PROCURAR
            descoberta.comecar()
        }
    }
}
