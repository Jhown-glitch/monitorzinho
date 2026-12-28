package com.matteisstudio.bastidor

import android.graphics.BitmapFactory
import android.util.Base64
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Apps
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Computer
import androidx.compose.material.icons.filled.FiberManualRecord
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.Pause
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.SkipNext
import androidx.compose.material.icons.filled.SkipPrevious
import androidx.compose.material.icons.filled.Stop
import androidx.compose.material.icons.filled.Videocam
import androidx.compose.material.icons.filled.VolumeOff
import androidx.compose.material.icons.filled.VolumeUp
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledIconButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Slider
import androidx.compose.material3.Tab
import androidx.compose.material3.TabRow
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.key
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** Cabeçalho comum das telas: nome do app e subtítulo. */
@Composable
fun Cabecalho(subtitulo: String) {
    Column(modifier = Modifier.padding(bottom = 20.dp)) {
        Text(
            text = "Bastidor",
            fontSize = 34.sp,
            fontWeight = FontWeight.Bold,
            color = MaterialTheme.colorScheme.primary
        )
        Text(
            text = subtitulo,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
    }
}

/** Tela 1: procurar o PC na rede (mDNS) ou digitar o IP na mão. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun TelaProcurarPc(
    pcs: List<PcEncontrado>,
    ipManual: String,
    aoMudarIpManual: (String) -> Unit,
    aoEscolher: (PcEncontrado) -> Unit,
    aoUsarIpManual: () -> Unit
) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(24.dp)
            .verticalScroll(rememberScrollState())
    ) {
        Cabecalho("Procurando o seu PC na rede de casa…")

        Row(verticalAlignment = Alignment.CenterVertically) {
            CircularProgressIndicator(modifier = Modifier.size(20.dp), strokeWidth = 2.dp)
            Spacer(Modifier.size(12.dp))
            Text(
                "Abra o Bastidor no PC e confira se os dois estão no mesmo Wi-Fi.",
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
        Spacer(Modifier.height(20.dp))

        if (pcs.isEmpty()) {
            Text(
                "Nenhum PC encontrado ainda. Ele aparece aqui sozinho quando o agente estiver aberto.",
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        } else {
            pcs.forEach { pc ->
                Card(
                    onClick = { aoEscolher(pc) },
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(bottom = 12.dp),
                    colors = CardDefaults.cardColors(
                        containerColor = MaterialTheme.colorScheme.surface
                    )
                ) {
                    Row(
                        modifier = Modifier.padding(18.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Icon(
                            Icons.Filled.Computer,
                            contentDescription = null,
                            tint = MaterialTheme.colorScheme.primary,
                            modifier = Modifier.size(32.dp)
                        )
                        Spacer(Modifier.size(16.dp))
                        Column {
                            Text(pc.nome, fontWeight = FontWeight.Bold, fontSize = 18.sp)
                            Text(
                                "${pc.ip}:${pc.porta}",
                                color = MaterialTheme.colorScheme.onSurfaceVariant
                            )
                        }
                    }
                }
            }
        }

        Spacer(Modifier.height(28.dp))
        Text("Não achou? Digite o IP do PC:", fontWeight = FontWeight.Bold)
        Spacer(Modifier.height(10.dp))
        OutlinedTextField(
            value = ipManual,
            onValueChange = aoMudarIpManual,
            label = { Text("IP do PC (ex.: 192.168.0.10)") },
            singleLine = true,
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri),
            modifier = Modifier.fillMaxWidth()
        )
        Spacer(Modifier.height(12.dp))
        Button(
            onClick = aoUsarIpManual,
            enabled = ipManual.isNotBlank(),
            modifier = Modifier.fillMaxWidth()
        ) {
            Icon(Icons.Filled.Search, contentDescription = null)
            Spacer(Modifier.size(8.dp))
            Text("Conectar neste IP")
        }
    }
}

/** Tela 2: parear com o PIN de 6 dígitos mostrado no PC. */
@Composable
fun TelaParear(
    pc: PcEncontrado,
    pin: String,
    aoMudarPin: (String) -> Unit,
    pareando: Boolean,
    aoParear: () -> Unit,
    aoVoltar: () -> Unit
) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(24.dp)
            .verticalScroll(rememberScrollState())
    ) {
        Cabecalho("Parear com ${pc.nome}")
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(
                Icons.Filled.Lock,
                contentDescription = null,
                tint = MaterialTheme.colorScheme.primary
            )
            Spacer(Modifier.size(10.dp))
            Text(
                "No PC, clique em \"Parear aparelho\" no Bastidor e digite aqui o PIN de 6 dígitos. Ele vale por poucos minutos e só uma vez.",
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
        Spacer(Modifier.height(24.dp))
        OutlinedTextField(
            value = pin,
            onValueChange = { novo ->
                aoMudarPin(novo.filter { it.isDigit() }.take(6))
            },
            label = { Text("PIN de 6 dígitos") },
            singleLine = true,
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
            modifier = Modifier.fillMaxWidth()
        )
        Spacer(Modifier.height(16.dp))
        Button(
            onClick = aoParear,
            enabled = pin.length == 6 && !pareando,
            modifier = Modifier.fillMaxWidth()
        ) {
            if (pareando) {
                CircularProgressIndicator(
                    modifier = Modifier.size(18.dp),
                    strokeWidth = 2.dp
                )
                Spacer(Modifier.size(10.dp))
                Text("Pareando…")
            } else {
                Text("Parear")
            }
        }
        Spacer(Modifier.height(8.dp))
        TextButton(onClick = aoVoltar, modifier = Modifier.fillMaxWidth()) {
            Text("Voltar e procurar outro PC")
        }
    }
}

/** Tela 3: principal, com abas Deck, Spotify e Streamer. */
@Composable
fun TelaPrincipal(
    nomePc: String,
    conexao: EstadoConexao,
    atalhos: List<AtalhoDeck>,
    midia: EstadoMidia,
    streamer: EstadoStreamer,
    aoAcionarDeck: (AtalhoDeck) -> Unit,
    aoComandoMidia: (String) -> Unit,
    aoVolumeMidia: (Int) -> Unit,
    /** Pede o estado do OBS; o Boolean diz se avisa quando não há conexão. */
    aoPedirEstadoStreamer: (Boolean) -> Unit,
    aoTrocarCena: (String) -> Unit,
    /** Fonte, volume (ou nulo) e mudo (ou nulo): só vai o que mudou. */
    aoAudioStreamer: (String, Int?, Boolean?) -> Unit,
    aoTransmissaoStreamer: (String) -> Unit,
    aoTrocarPc: () -> Unit,
    aoEsquecerPareamento: () -> Unit,
    aoVerificarAtualizacoes: () -> Unit,
    verificandoAtualizacao: Boolean
) {
    var aba by remember { mutableIntStateOf(0) }

    // Ao abrir a aba Streamer, pede um retrato fresco do OBS (em
    // silêncio se estiver sem conexão; o agente também avisa sozinho
    // quando algo muda).
    LaunchedEffect(aba) {
        if (aba == 2) aoPedirEstadoStreamer(false)
    }

    Column(modifier = Modifier.fillMaxSize()) {
        // Barra do topo: qual PC, situação da conexão e saídas.
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 20.dp, vertical = 14.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    "Bastidor",
                    fontWeight = FontWeight.Bold,
                    fontSize = 22.sp,
                    color = MaterialTheme.colorScheme.primary
                )
                Text(
                    when (conexao) {
                        EstadoConexao.CONECTADO -> "Conectado em $nomePc"
                        EstadoConexao.CONECTANDO -> "Conectando em $nomePc…"
                        EstadoConexao.RECONECTANDO -> "Procurando o PC… tentando voltar"
                        EstadoConexao.DESCONECTADO -> "Desconectado"
                    },
                    color = if (conexao == EstadoConexao.CONECTADO)
                        MaterialTheme.colorScheme.secondary
                    else MaterialTheme.colorScheme.error
                )
            }
            TextButton(onClick = aoTrocarPc) { Text("Trocar PC") }
        }

        TabRow(selectedTabIndex = aba) {
            Tab(
                selected = aba == 0,
                onClick = { aba = 0 },
                text = { Text("Deck") },
                icon = { Icon(Icons.Filled.Apps, contentDescription = null) }
            )
            Tab(
                selected = aba == 1,
                onClick = { aba = 1 },
                text = { Text("Spotify") },
                icon = { Icon(Icons.Filled.MusicNote, contentDescription = null) }
            )
            Tab(
                selected = aba == 2,
                onClick = { aba = 2 },
                text = { Text("Streamer") },
                icon = { Icon(Icons.Filled.Videocam, contentDescription = null) }
            )
        }

        Box(modifier = Modifier.weight(1f)) {
            when (aba) {
                0 -> AbaDeck(atalhos, aoAcionarDeck)
                1 -> AbaSpotify(midia, aoComandoMidia, aoVolumeMidia)
                else -> AbaStreamer(
                    streamer = streamer,
                    aoPedirEstado = { aoPedirEstadoStreamer(true) },
                    aoTrocarCena = aoTrocarCena,
                    aoAudio = aoAudioStreamer,
                    aoTransmissao = aoTransmissaoStreamer
                )
            }
        }

        TextButton(
            onClick = aoVerificarAtualizacoes,
            enabled = !verificandoAtualizacao,
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 20.dp)
        ) {
            Text(
                if (verificandoAtualizacao) "Verificando atualizações…"
                else "Verificar atualizações"
            )
        }

        OutlinedButton(
            onClick = aoEsquecerPareamento,
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 20.dp, vertical = 10.dp)
        ) {
            Text("Esquecer pareamento deste aparelho")
        }
    }
}

/** Aba Deck: grade de botões vinda de `deck.estado`. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun AbaDeck(atalhos: List<AtalhoDeck>, aoAcionar: (AtalhoDeck) -> Unit) {
    if (atalhos.isEmpty()) {
        Box(modifier = Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
            Text(
                "Nenhum atalho configurado ainda.\nA grade aparece aqui quando o PC mandar o deck.estado.",
                textAlign = TextAlign.Center,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                modifier = Modifier.padding(24.dp)
            )
        }
        return
    }
    LazyVerticalGrid(
        columns = GridCells.Adaptive(minSize = 140.dp),
        contentPadding = PaddingValues(16.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
        modifier = Modifier.fillMaxSize()
    ) {
        items(atalhos, key = { it.id }) { atalho ->
            Card(
                onClick = { aoAcionar(atalho) },
                colors = CardDefaults.cardColors(
                    containerColor = MaterialTheme.colorScheme.primaryContainer
                ),
                modifier = Modifier.aspectRatio(1.15f)
            ) {
                Column(
                    modifier = Modifier
                        .fillMaxSize()
                        .padding(14.dp),
                    verticalArrangement = Arrangement.Center,
                    horizontalAlignment = Alignment.CenterHorizontally
                ) {
                    // Ícone pode vir como emoji/texto curto do agente.
                    Text(
                        text = atalho.icone.ifBlank { "▶" },
                        fontSize = 30.sp,
                        textAlign = TextAlign.Center
                    )
                    Spacer(Modifier.height(8.dp))
                    Text(
                        text = atalho.nome,
                        fontWeight = FontWeight.Bold,
                        textAlign = TextAlign.Center,
                        maxLines = 2,
                        overflow = TextOverflow.Ellipsis
                    )
                    if (atalho.grupo.isNotBlank()) {
                        Text(
                            text = atalho.grupo,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            fontSize = 12.sp
                        )
                    }
                }
            }
        }
    }
}

/** Aba Spotify: capa, faixa, controles e volume, de `midia.estado`. */
@Composable
private fun AbaSpotify(
    midia: EstadoMidia,
    aoComando: (String) -> Unit,
    aoVolume: (Int) -> Unit
) {
    // Volume local enquanto arrasta; sincroniza com o PC quando solta.
    var volumeLocal by remember { mutableFloatStateOf(midia.volume.toFloat()) }
    var arrastando by remember { mutableStateOf(false) }
    LaunchedEffect(midia.volume) {
        if (!arrastando) volumeLocal = midia.volume.toFloat()
    }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(24.dp)
            .verticalScroll(rememberScrollState()),
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        // Capa do álbum (base64 vindo do agente) ou espaço reservado.
        val capaBitmap = remember(midia.capa) { decodificarCapa(midia.capa) }
        Box(
            modifier = Modifier
                .size(240.dp)
                .clip(RoundedCornerShape(20.dp))
                .background(MaterialTheme.colorScheme.surfaceVariant),
            contentAlignment = Alignment.Center
        ) {
            if (capaBitmap != null) {
                Image(
                    bitmap = capaBitmap.asImageBitmap(),
                    contentDescription = "Capa do álbum",
                    contentScale = ContentScale.Crop,
                    modifier = Modifier.fillMaxSize()
                )
            } else {
                Icon(
                    Icons.Filled.MusicNote,
                    contentDescription = null,
                    tint = MaterialTheme.colorScheme.primary,
                    modifier = Modifier.size(84.dp)
                )
            }
        }

        Spacer(Modifier.height(20.dp))
        Text(
            text = when {
                !midia.aberto -> "Spotify fechado no PC"
                midia.musica.isBlank() -> "Nada tocando agora"
                else -> midia.musica
            },
            fontSize = 24.sp,
            fontWeight = FontWeight.Bold,
            textAlign = TextAlign.Center,
            maxLines = 2,
            overflow = TextOverflow.Ellipsis
        )
        if (midia.artista.isNotBlank()) {
            Text(
                text = midia.artista,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                textAlign = TextAlign.Center,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
        }

        Spacer(Modifier.height(16.dp))
        if (midia.duracao > 0) {
            LinearProgressIndicator(
                progress = {
                    (midia.posicao.toFloat() / midia.duracao.toFloat()).coerceIn(0f, 1f)
                },
                modifier = Modifier.fillMaxWidth()
            )
            Spacer(Modifier.height(6.dp))
            Row(modifier = Modifier.fillMaxWidth()) {
                Text(formatarTempo(midia.posicao), modifier = Modifier.weight(1f))
                Text(formatarTempo(midia.duracao))
            }
        }

        Spacer(Modifier.height(18.dp))
        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(18.dp)
        ) {
            IconButton(onClick = { aoComando("anterior") }, modifier = Modifier.size(56.dp)) {
                Icon(
                    Icons.Filled.SkipPrevious,
                    contentDescription = "Anterior",
                    modifier = Modifier.size(36.dp)
                )
            }
            FilledIconButton(
                onClick = { aoComando(if (midia.tocando) "pausar" else "play") },
                modifier = Modifier.size(76.dp)
            ) {
                Icon(
                    if (midia.tocando) Icons.Filled.Pause else Icons.Filled.PlayArrow,
                    contentDescription = if (midia.tocando) "Pausar" else "Tocar",
                    modifier = Modifier.size(42.dp)
                )
            }
            IconButton(onClick = { aoComando("proxima") }, modifier = Modifier.size(56.dp)) {
                Icon(
                    Icons.Filled.SkipNext,
                    contentDescription = "Próxima",
                    modifier = Modifier.size(36.dp)
                )
            }
        }

        Spacer(Modifier.height(22.dp))
        Row(
            verticalAlignment = Alignment.CenterVertically,
            modifier = Modifier.fillMaxWidth()
        ) {
            Icon(Icons.Filled.VolumeUp, contentDescription = null)
            Slider(
                value = volumeLocal,
                onValueChange = {
                    arrastando = true
                    volumeLocal = it
                },
                onValueChangeFinished = {
                    arrastando = false
                    aoVolume(volumeLocal.toInt())
                },
                valueRange = 0f..100f,
                modifier = Modifier.weight(1f)
            )
            Text("${volumeLocal.toInt()}")
        }
    }
}

/**
 * Aba Streamer: controle do OBS, de `streamer.estado`.
 *
 * Sem OBS, mostra a ajuda para ligar o servidor WebSocket dele.
 * Com OBS, mostra cenas, live/gravação e o mixer de fontes.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun AbaStreamer(
    streamer: EstadoStreamer,
    aoPedirEstado: () -> Unit,
    aoTrocarCena: (String) -> Unit,
    aoAudio: (String, Int?, Boolean?) -> Unit,
    aoTransmissao: (String) -> Unit
) {
    // Parar live/gravação pede confirmação antes; iniciar, não.
    var acaoParaConfirmar by remember { mutableStateOf<String?>(null) }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(20.dp)
            .verticalScroll(rememberScrollState())
    ) {
        // Situação da conexão com o OBS + botão de verificar de novo.
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(
                Icons.Filled.FiberManualRecord,
                contentDescription = null,
                tint = when {
                    streamer.conectado -> MaterialTheme.colorScheme.secondary
                    streamer.situacao == SituacaoObs.ERRO -> MaterialTheme.colorScheme.error
                    else -> MaterialTheme.colorScheme.onSurfaceVariant
                },
                modifier = Modifier.size(14.dp)
            )
            Spacer(Modifier.size(10.dp))
            Text(
                text = when {
                    streamer.conectado -> "OBS conectado"
                    !streamer.recebido -> "Aguardando o estado do OBS…"
                    streamer.situacao == SituacaoObs.ERRO -> "Erro ao falar com o OBS"
                    else -> "OBS fechado"
                },
                fontWeight = FontWeight.Bold,
                fontSize = 18.sp,
                modifier = Modifier.weight(1f)
            )
            IconButton(onClick = aoPedirEstado) {
                Icon(
                    Icons.Filled.Refresh,
                    contentDescription = "Verificar o OBS de novo"
                )
            }
        }

        if (!streamer.conectado) {
            AjudaObs(streamer = streamer, aoPedirEstado = aoPedirEstado)
            return@Column
        }

        // Conectado, mas o agente mandou um aviso junto: mostra sem travar.
        streamer.erro?.let { erro ->
            Spacer(Modifier.height(8.dp))
            Text(erro, color = MaterialTheme.colorScheme.error)
        }

        // Selos AO VIVO / GRAVANDO, só quando ativos.
        if (streamer.aoVivo || streamer.gravando) {
            Spacer(Modifier.height(14.dp))
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                if (streamer.aoVivo) SeloEstado("AO VIVO", Color(0xFFC62828))
                if (streamer.gravando) SeloEstado("GRAVANDO", Color(0xFFAD4E00))
            }
        }

        // --------------------------------------------------------------
        // Cenas: toque troca; a atual fica destacada em roxo.
        // --------------------------------------------------------------
        Spacer(Modifier.height(22.dp))
        Text("Cenas", fontWeight = FontWeight.Bold, fontSize = 18.sp)
        Spacer(Modifier.height(12.dp))
        if (streamer.cenas.isEmpty()) {
            Text(
                "Nenhuma cena veio do OBS ainda.",
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        } else {
            // Grade de duas colunas dentro da rolagem da aba.
            streamer.cenas.chunked(2).forEach { linha ->
                Row(
                    horizontalArrangement = Arrangement.spacedBy(12.dp),
                    modifier = Modifier.padding(bottom = 12.dp)
                ) {
                    linha.forEach { cena ->
                        val atual = cena == streamer.cenaAtual
                        Card(
                            onClick = { if (!atual) aoTrocarCena(cena) },
                            colors = CardDefaults.cardColors(
                                containerColor = if (atual)
                                    MaterialTheme.colorScheme.primary
                                else MaterialTheme.colorScheme.surfaceVariant,
                                contentColor = if (atual)
                                    MaterialTheme.colorScheme.onPrimary
                                else MaterialTheme.colorScheme.onSurface
                            ),
                            modifier = Modifier
                                .weight(1f)
                                .height(72.dp)
                        ) {
                            Column(
                                modifier = Modifier
                                    .fillMaxSize()
                                    .padding(12.dp),
                                verticalArrangement = Arrangement.Center,
                                horizontalAlignment = Alignment.CenterHorizontally
                            ) {
                                Text(
                                    text = cena,
                                    fontWeight = FontWeight.Bold,
                                    textAlign = TextAlign.Center,
                                    maxLines = 2,
                                    overflow = TextOverflow.Ellipsis
                                )
                                if (atual) {
                                    Row(verticalAlignment = Alignment.CenterVertically) {
                                        Icon(
                                            Icons.Filled.Check,
                                            contentDescription = null,
                                            modifier = Modifier.size(14.dp)
                                        )
                                        Spacer(Modifier.size(4.dp))
                                        Text("Atual", fontSize = 12.sp)
                                    }
                                }
                            }
                        }
                    }
                    // Linha ímpar: completa o espaço para alinhar a grade.
                    if (linha.size == 1) Spacer(Modifier.weight(1f))
                }
            }
        }

        // --------------------------------------------------------------
        // Live e gravação.
        // --------------------------------------------------------------
        Spacer(Modifier.height(10.dp))
        Text("Transmissão", fontWeight = FontWeight.Bold, fontSize = 18.sp)
        Spacer(Modifier.height(12.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            if (streamer.aoVivo) {
                Button(
                    onClick = { acaoParaConfirmar = "parar-live" },
                    colors = ButtonDefaults.buttonColors(
                        containerColor = MaterialTheme.colorScheme.error,
                        contentColor = MaterialTheme.colorScheme.onError
                    ),
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Filled.Stop, contentDescription = null)
                    Spacer(Modifier.size(8.dp))
                    Text("Parar live")
                }
            } else {
                Button(
                    onClick = { aoTransmissao("iniciar-live") },
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Filled.PlayArrow, contentDescription = null)
                    Spacer(Modifier.size(8.dp))
                    Text("Iniciar live")
                }
            }
            if (streamer.gravando) {
                Button(
                    onClick = { acaoParaConfirmar = "parar-gravacao" },
                    colors = ButtonDefaults.buttonColors(
                        containerColor = MaterialTheme.colorScheme.error,
                        contentColor = MaterialTheme.colorScheme.onError
                    ),
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Filled.Stop, contentDescription = null)
                    Spacer(Modifier.size(8.dp))
                    Text("Parar gravação")
                }
            } else {
                OutlinedButton(
                    onClick = { aoTransmissao("iniciar-gravacao") },
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Filled.FiberManualRecord, contentDescription = null)
                    Spacer(Modifier.size(8.dp))
                    Text("Gravar")
                }
            }
        }

        // --------------------------------------------------------------
        // Mixer simples: volume e mudo por fonte.
        // --------------------------------------------------------------
        Spacer(Modifier.height(24.dp))
        Text("Mixer", fontWeight = FontWeight.Bold, fontSize = 18.sp)
        Spacer(Modifier.height(12.dp))
        if (streamer.fontes.isEmpty()) {
            Text(
                "Nenhuma fonte de áudio veio do OBS ainda.",
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        } else {
            streamer.fontes.forEach { fonte ->
                key(fonte.nome) {
                    LinhaFonteAudio(fonte = fonte, aoAudio = aoAudio)
                }
            }
        }
    }

    // Confirmação só para parar: toque sem querer no meio da live, não.
    acaoParaConfirmar?.let { acao ->
        val ehLive = acao == "parar-live"
        AlertDialog(
            onDismissRequest = { acaoParaConfirmar = null },
            title = { Text(if (ehLive) "Parar a live?" else "Parar a gravação?") },
            text = {
                Text(
                    if (ehLive) "A transmissão no OBS vai ser encerrada."
                    else "A gravação no OBS vai ser encerrada e salva."
                )
            },
            confirmButton = {
                Button(
                    onClick = {
                        acaoParaConfirmar = null
                        aoTransmissao(acao)
                    },
                    colors = ButtonDefaults.buttonColors(
                        containerColor = MaterialTheme.colorScheme.error,
                        contentColor = MaterialTheme.colorScheme.onError
                    )
                ) {
                    Text("Parar")
                }
            },
            dismissButton = {
                TextButton(onClick = { acaoParaConfirmar = null }) {
                    Text(if (ehLive) "Continuar ao vivo" else "Continuar gravando")
                }
            }
        )
    }
}

/** Ajuda curta quando o OBS não está conectado. */
@Composable
private fun AjudaObs(streamer: EstadoStreamer, aoPedirEstado: () -> Unit) {
    // Mensagem que veio do agente (senha errada, porta ocupada etc.).
    val erro = streamer.erro
        ?: if (streamer.situacao == SituacaoObs.ERRO)
            "O PC não conseguiu falar com o OBS."
        else null
    if (erro != null) {
        Spacer(Modifier.height(14.dp))
        Card(
            colors = CardDefaults.cardColors(
                containerColor = MaterialTheme.colorScheme.errorContainer,
                contentColor = MaterialTheme.colorScheme.onErrorContainer
            ),
            modifier = Modifier.fillMaxWidth()
        ) {
            Text(erro, modifier = Modifier.padding(16.dp))
        }
    }

    Spacer(Modifier.height(18.dp))
    Text(
        "Para o Bastidor comandar o OBS, o servidor WebSocket dele precisa estar ligado:",
        color = MaterialTheme.colorScheme.onSurfaceVariant
    )
    Spacer(Modifier.height(14.dp))

    val passos = listOf(
        "Abra o OBS no PC.",
        "No OBS, vá em Ferramentas > Configurações do servidor WebSocket.",
        "Ative o servidor (porta 4455) e clique em OK.",
        "Se o OBS tiver senha, defina a mesma senha no menu do Bastidor na bandeja do PC, em \"Senha do OBS…\"."
    )
    passos.forEachIndexed { indice, passo ->
        Row(
            modifier = Modifier.padding(bottom = 12.dp),
            verticalAlignment = Alignment.Top
        ) {
            Text(
                text = "${indice + 1}.",
                fontWeight = FontWeight.Bold,
                color = MaterialTheme.colorScheme.primary
            )
            Spacer(Modifier.size(10.dp))
            Text(passo, modifier = Modifier.weight(1f))
        }
    }

    Spacer(Modifier.height(10.dp))
    Button(onClick = aoPedirEstado, modifier = Modifier.fillMaxWidth()) {
        Icon(Icons.Filled.Refresh, contentDescription = null)
        Spacer(Modifier.size(8.dp))
        Text("Verificar de novo")
    }
}

/** Selo colorido de estado (AO VIVO, GRAVANDO). */
@Composable
private fun SeloEstado(texto: String, corFundo: Color) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        modifier = Modifier
            .clip(RoundedCornerShape(50))
            .background(corFundo)
            .padding(horizontal = 12.dp, vertical = 6.dp)
    ) {
        Icon(
            Icons.Filled.FiberManualRecord,
            contentDescription = null,
            tint = Color.White,
            modifier = Modifier.size(10.dp)
        )
        Spacer(Modifier.size(6.dp))
        Text(
            text = texto,
            color = Color.White,
            fontWeight = FontWeight.Bold,
            fontSize = 13.sp
        )
    }
}

/**
 * Uma fonte do mixer: nome, slider de volume e botão de mudo.
 * Igual ao volume do Spotify: durante o arrasto vale o valor local
 * (o estado que chega do PC não briga com o dedo); ao soltar, envia.
 */
@Composable
private fun LinhaFonteAudio(
    fonte: FonteAudioObs,
    aoAudio: (String, Int?, Boolean?) -> Unit
) {
    var volumeLocal by remember(fonte.nome) {
        mutableFloatStateOf(fonte.volume.toFloat())
    }
    var arrastando by remember(fonte.nome) { mutableStateOf(false) }
    LaunchedEffect(fonte.volume) {
        if (!arrastando) volumeLocal = fonte.volume.toFloat()
    }

    Card(
        colors = CardDefaults.cardColors(
            containerColor = MaterialTheme.colorScheme.surface
        ),
        modifier = Modifier
            .fillMaxWidth()
            .padding(bottom = 12.dp)
    ) {
        Column(modifier = Modifier.padding(horizontal = 16.dp, vertical = 12.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(
                    text = fonte.nome,
                    fontWeight = FontWeight.Bold,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.weight(1f)
                )
                if (fonte.mudo) {
                    Text(
                        "Mudo",
                        color = MaterialTheme.colorScheme.error,
                        fontSize = 13.sp
                    )
                    Spacer(Modifier.size(8.dp))
                }
                Text("${volumeLocal.toInt()}")
            }
            Row(verticalAlignment = Alignment.CenterVertically) {
                if (fonte.mudo) {
                    FilledIconButton(
                        onClick = { aoAudio(fonte.nome, null, false) }
                    ) {
                        Icon(
                            Icons.Filled.VolumeOff,
                            contentDescription = "Ativar o som de ${fonte.nome}"
                        )
                    }
                } else {
                    IconButton(
                        onClick = { aoAudio(fonte.nome, null, true) }
                    ) {
                        Icon(
                            Icons.Filled.VolumeUp,
                            contentDescription = "Silenciar ${fonte.nome}"
                        )
                    }
                }
                Slider(
                    value = volumeLocal,
                    onValueChange = {
                        arrastando = true
                        volumeLocal = it
                    },
                    onValueChangeFinished = {
                        arrastando = false
                        aoAudio(fonte.nome, volumeLocal.toInt(), null)
                    },
                    valueRange = 0f..100f,
                    modifier = Modifier.weight(1f)
                )
            }
        }
    }
}

/** Decodifica a capa em base64 (com ou sem prefixo data:). */
private fun decodificarCapa(capa: String): android.graphics.Bitmap? {
    if (capa.isBlank() || capa.startsWith("http")) return null
    return try {
        val puro = capa.substringAfter("base64,", capa)
        val bytes = Base64.decode(puro, Base64.DEFAULT)
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size)
    } catch (e: Exception) {
        null
    }
}

/** Segundos para m:ss. */
private fun formatarTempo(segundos: Int): String {
    val s = segundos.coerceAtLeast(0)
    return "%d:%02d".format(s / 60, s % 60)
}
