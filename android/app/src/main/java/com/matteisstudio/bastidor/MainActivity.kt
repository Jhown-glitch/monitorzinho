package com.matteisstudio.bastidor

import android.net.Uri
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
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
 * principal com Deck, Spotify, Streamer e Gaming. Se já houver pareamento
 * salvo, abre direto na principal e reconecta sozinho.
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
    private var gaming by mutableStateOf(EstadoGaming())
    // Organização dos botões do Gaming: mora neste aparelho e é
    // carregada das preferências ao abrir (ver onCreate).
    private var ordemBotoesGaming by mutableStateOf<List<String>>(emptyList())
    private var botoesGamingOcultos by mutableStateOf<Set<String>>(emptySet())
    private var mensagemErro by mutableStateOf<String?>(null)

    // Atualização automática: aviso discreto, sem bloquear o uso.
    private var atualizacaoDisponivel by
        mutableStateOf<Atualizacao.Disponivel?>(null)
    private var avisoDeAtualizacaoDispensado by mutableStateOf(false)
    private var baixandoAtualizacao by mutableStateOf(false)
    private var verificandoAtualizacao by mutableStateOf(false)
    private val relogioDeAtualizacao = Handler(Looper.getMainLooper())
    private val conferirDeNovo = object : Runnable {
        override fun run() {
            conferirAtualizacao(manual = false)
            relogioDeAtualizacao.postDelayed(this, Atualizacao.INTERVALO_MS)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        // Painel de bastidor: tela sempre ligada enquanto o app está aberto.
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        prefs = Preferencias(this)
        ordemBotoesGaming = prefs.ordemBotoesGaming
        botoesGamingOcultos = prefs.botoesGamingOcultos
        cliente.ouvinte = this
        cliente.versaoApp = Atualizacao.versaoAtual(this)
        LogDiagnostico.registrar(
            "app", "aberto (versão ${cliente.versaoApp})"
        )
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
            // Exportar/importar configurações pelos documentos do
            // Android: ele escolhe onde o arquivo mora (v0.8.0).
            val exportarArquivo = rememberLauncherForActivityResult(
                ActivityResultContracts.CreateDocument("application/json")
            ) { destino -> if (destino != null) exportarConfiguracoes(destino) }
            val importarArquivo = rememberLauncherForActivityResult(
                ActivityResultContracts.OpenDocument()
            ) { origem -> if (origem != null) importarConfiguracoes(origem) }

            TemaBastidor {
                Surface(
                    modifier = Modifier.fillMaxSize(),
                    color = MaterialTheme.colorScheme.background
                ) {
                    Column(modifier = Modifier.fillMaxSize().statusBarsPadding()) {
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

                        // Aviso discreto de atualização: fica até ele
                        // atualizar ou dispensar, sem bloquear o uso.
                        val disponivel = atualizacaoDisponivel
                        if (disponivel != null && !avisoDeAtualizacaoDispensado) {
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .background(MaterialTheme.colorScheme.primaryContainer)
                                    .padding(horizontal = 16.dp, vertical = 8.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text(
                                    text = if (baixandoAtualizacao)
                                        "Baixando a versão ${disponivel.versao}…"
                                    else
                                        "Atualização disponível: ${disponivel.versao}",
                                    color = MaterialTheme.colorScheme.onPrimaryContainer,
                                    modifier = Modifier.weight(1f)
                                )
                                TextButton(
                                    onClick = { baixarAtualizacao(disponivel) },
                                    enabled = !baixandoAtualizacao
                                ) {
                                    Text("Atualizar")
                                }
                                TextButton(
                                    onClick = {
                                        avisoDeAtualizacaoDispensado = true
                                    },
                                    enabled = !baixandoAtualizacao
                                ) {
                                    Text("Depois")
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
                                gaming = gaming,
                                ordemBotoesGaming = ordemBotoesGaming,
                                botoesGamingOcultos = botoesGamingOcultos,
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
                                aoPedirEstadoGaming = { avisarSeFalhar ->
                                    cliente.pedirEstadoGaming(avisarSeFalhar)
                                },
                                aoBotaoGaming = { cliente.botaoGaming(it) },
                                aoBotaoGamingSegurar = { botao, apertado ->
                                    cliente.botaoGamingSegurar(botao, apertado)
                                },
                                aoSalvarOrganizacaoGaming = { ordem, ocultos ->
                                    // Guarda no aparelho e mantém a tela
                                    // em sincronia com o que foi salvo.
                                    ordemBotoesGaming = ordem
                                    botoesGamingOcultos = ocultos
                                    prefs.ordemBotoesGaming = ordem
                                    prefs.botoesGamingOcultos = ocultos
                                },
                                aoTrocarPc = { voltarParaProcurar() },
                                aoEsquecerPareamento = { esquecerPareamento() },
                                aoVerificarAtualizacoes = {
                                    conferirAtualizacao(manual = true)
                                },
                                verificandoAtualizacao = verificandoAtualizacao,
                                aoExportarConfiguracoes = {
                                    exportarArquivo.launch(
                                        "bastidor-configuracoes.json"
                                    )
                                },
                                aoImportarConfiguracoes = {
                                    importarArquivo.launch(
                                        arrayOf("application/json", "*/*")
                                    )
                                },
                                versaoApp = cliente.versaoApp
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
        // Confere atualização ao abrir e agenda as próximas a cada 6h.
        relogioDeAtualizacao.removeCallbacks(conferirDeNovo)
        relogioDeAtualizacao.post(conferirDeNovo)
    }

    override fun onStop() {
        descoberta.parar()
        relogioDeAtualizacao.removeCallbacks(conferirDeNovo)
        super.onStop()
    }

    override fun onDestroy() {
        cliente.desconectar()
        descoberta.parar()
        super.onDestroy()
    }

    // ------------------------------------------------------------------
    // Atualização automática (avisa e espera o toque; ver Atualizacao)
    // ------------------------------------------------------------------

    /**
     * Uma conferência fora da thread principal. Automática que falha
     * fica em silêncio; a manual responde, porque ele pediu.
     */
    private fun conferirAtualizacao(manual: Boolean) {
        if (verificandoAtualizacao || baixandoAtualizacao) return
        verificandoAtualizacao = true
        Thread {
            try {
                val disponivel = Atualizacao.verificar(this)
                runOnUiThread {
                    verificandoAtualizacao = false
                    if (disponivel != null) {
                        if (atualizacaoDisponivel?.versao != disponivel.versao) {
                            avisoDeAtualizacaoDispensado = false
                        }
                        atualizacaoDisponivel = disponivel
                    } else if (manual) {
                        mensagemErro =
                            "Você já está na versão mais recente " +
                                "(${Atualizacao.versaoAtual(this)})."
                    }
                }
            } catch (e: IllegalStateException) {
                runOnUiThread {
                    verificandoAtualizacao = false
                    if (manual) mensagemErro = e.message
                }
            }
        }.start()
    }

    /** O toque dele: baixa, confere a soma e abre o instalador. */
    private fun baixarAtualizacao(disponivel: Atualizacao.Disponivel) {
        if (baixandoAtualizacao) return
        baixandoAtualizacao = true
        mensagemErro = null
        Thread {
            try {
                val apk = Atualizacao.baixar(this, disponivel)
                runOnUiThread {
                    baixandoAtualizacao = false
                    val abriu = try {
                        Atualizacao.abrirInstalador(this, apk)
                    } catch (e: Exception) {
                        mensagemErro =
                            "Não consegui abrir o instalador do Android. " +
                                "Tenta de novo pelo botão Atualizar."
                        true
                    }
                    if (!abriu) {
                        mensagemErro =
                            "O Android precisa da sua autorização para o " +
                                "Bastidor instalar atualizações: autoriza " +
                                "na tela que abriu e toca em Atualizar de novo."
                    }
                }
            } catch (e: IllegalStateException) {
                runOnUiThread {
                    baixandoAtualizacao = false
                    mensagemErro = e.message
                }
            }
        }.start()
    }

    // ------------------------------------------------------------------
    // Exportar/importar configurações (aba Ajustes, v0.8.0)
    // ------------------------------------------------------------------

    /** Grava o arquivo escolhido por ele; o token fica de fora. */
    private fun exportarConfiguracoes(destino: Uri) {
        Thread {
            try {
                val conteudo = ConfiguracoesApp.exportar(
                    prefs, cliente.versaoApp
                )
                contentResolver.openOutputStream(destino)?.use { saida ->
                    saida.write(conteudo.toByteArray(Charsets.UTF_8))
                } ?: throw IllegalStateException("sem acesso ao arquivo")
                LogDiagnostico.registrar(
                    "configurações", "exportadas para arquivo escolhido"
                )
                runOnUiThread {
                    mensagemErro =
                        "Configurações exportadas. O token de pareamento " +
                            "ficou de fora do arquivo."
                }
            } catch (e: Exception) {
                LogDiagnostico.registrar(
                    "configurações", "exportar falhou: ${e.message}"
                )
                runOnUiThread {
                    mensagemErro =
                        "Não consegui gravar o arquivo de configurações " +
                            "nesse lugar. Escolhe outra pasta e tenta de novo."
                }
            }
        }.start()
    }

    /**
     * Lê e aplica o arquivo escolhido. Organização do Gaming entra
     * na hora; se o arquivo trouxer outro PC, o token é esquecido e
     * ele volta para procurar/parear.
     */
    private fun importarConfiguracoes(origem: Uri) {
        Thread {
            try {
                val conteudo = contentResolver.openInputStream(origem)
                    ?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }
                    ?: throw IllegalStateException(
                        "Não consegui abrir esse arquivo."
                    )
                val importado = ConfiguracoesApp.importar(
                    this, prefs, cliente.versaoApp, conteudo
                )
                runOnUiThread {
                    ordemBotoesGaming = importado.ordemBotoesGaming
                    botoesGamingOcultos = importado.botoesGamingOcultos
                    if (importado.tokenEsquecido) {
                        mensagemErro =
                            "Configurações importadas. O arquivo era de " +
                                "outro PC, então pareie de novo com o PIN."
                        voltarParaProcurar()
                    } else {
                        mensagemErro =
                            "Configurações importadas: organização do " +
                                "Gaming aplicada."
                    }
                }
            } catch (e: IllegalStateException) {
                LogDiagnostico.registrar(
                    "configurações", "importar recusado: ${e.message}"
                )
                runOnUiThread { mensagemErro = e.message }
            } catch (e: Exception) {
                LogDiagnostico.registrar(
                    "configurações", "importar falhou: ${e.message}"
                )
                runOnUiThread {
                    mensagemErro =
                        "Não consegui importar esse arquivo. Nada foi alterado."
                }
            }
        }.start()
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
        gaming = EstadoGaming()
        // A organização dos botões do Gaming fica: é do aparelho,
        // não do pareamento.
        voltarParaProcurar()
    }

    // ------------------------------------------------------------------
    // Avisos do cliente WebSocket (já chegam na thread principal)
    // ------------------------------------------------------------------

    override fun conexaoMudou(estado: EstadoConexao, nomePc: String) {
        if (estado != conexao) {
            LogDiagnostico.registrar(
                "conexão",
                when (estado) {
                    EstadoConexao.CONECTADO ->
                        "conectado em ${nomePc.ifBlank { this.nomePc }}"
                    EstadoConexao.CONECTANDO -> "conectando…"
                    EstadoConexao.RECONECTANDO -> "conexão caiu, tentando voltar"
                    EstadoConexao.DESCONECTADO -> "desconectado"
                }
            )
        }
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

    override fun gamingMudou(estado: EstadoGaming) {
        gaming = estado
    }

    override fun pareado(token: String) {
        val pc = pcEscolhido ?: return
        // Sem o token no log, só o fato e o PC.
        LogDiagnostico.registrar("pareamento", "pareado com ${pc.nome}")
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
        LogDiagnostico.registrar("erro", mensagem)
        mensagemErro = mensagem
    }

    override fun tokenRecusado() {
        LogDiagnostico.registrar(
            "pareamento", "o PC recusou o token; parear de novo"
        )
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
