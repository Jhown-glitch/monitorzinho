package com.matteisstudio.bastidor

import android.graphics.BitmapFactory
import android.util.Base64
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.horizontalScroll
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
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Apps
import androidx.compose.material.icons.filled.ArrowDownward
import androidx.compose.material.icons.filled.ArrowUpward
import androidx.compose.material.icons.filled.Bolt
import androidx.compose.material.icons.filled.Campaign
import androidx.compose.material.icons.filled.DarkMode
import androidx.compose.material.icons.filled.Height
import androidx.compose.material.icons.filled.LightMode
import androidx.compose.material.icons.filled.Link
import androidx.compose.material.icons.filled.Remove
import androidx.compose.material.icons.filled.Replay
import androidx.compose.material.icons.filled.Tune
import androidx.compose.material.icons.filled.Undo
import androidx.compose.material.icons.filled.ArrowBack
import androidx.compose.material.icons.filled.ArrowForward
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Edit
import androidx.compose.material.icons.filled.Computer
import androidx.compose.material.icons.filled.FiberManualRecord
import androidx.compose.material.icons.filled.FlashOn
import androidx.compose.material.icons.filled.Folder
import androidx.compose.material.icons.filled.Forum
import androidx.compose.material.icons.filled.KeyboardArrowLeft
import androidx.compose.material.icons.filled.KeyboardArrowRight
import androidx.compose.material.icons.filled.Language
import androidx.compose.material.icons.filled.Lightbulb
import androidx.compose.material.icons.filled.LocalParking
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.Navigation
import androidx.compose.material.icons.filled.Opacity
import androidx.compose.material.icons.filled.Pause
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material.icons.filled.SkipNext
import androidx.compose.material.icons.filled.SkipPrevious
import androidx.compose.material.icons.filled.Speed
import androidx.compose.material.icons.filled.SportsEsports
import androidx.compose.material.icons.filled.Stop
import androidx.compose.material.icons.filled.Videocam
import androidx.compose.material.icons.filled.Visibility
import androidx.compose.material.icons.filled.VisibilityOff
import androidx.compose.material.icons.filled.VolumeOff
import androidx.compose.material.icons.filled.VolumeUp
import androidx.compose.material.icons.filled.Warning
import androidx.compose.material.icons.filled.WbSunny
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
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.key
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.util.Locale
import kotlin.math.abs
import kotlin.math.roundToInt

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

/** Tela 3: principal, com abas Deck, Spotify, Streamer e Gaming. */
@Composable
fun TelaPrincipal(
    nomePc: String,
    conexao: EstadoConexao,
    atalhos: List<AtalhoDeck>,
    midia: EstadoMidia,
    streamer: EstadoStreamer,
    gaming: EstadoGaming,
    /** Organização dos botões do Gaming guardada no aparelho. */
    ordemBotoesGaming: List<String>,
    botoesGamingOcultos: Set<String>,
    aoAcionarDeck: (AtalhoDeck) -> Unit,
    aoComandoMidia: (String) -> Unit,
    aoVolumeMidia: (Int) -> Unit,
    /** Pede o estado do OBS; o Boolean diz se avisa quando não há conexão. */
    aoPedirEstadoStreamer: (Boolean) -> Unit,
    aoTrocarCena: (String) -> Unit,
    /** Fonte, volume (ou nulo) e mudo (ou nulo): só vai o que mudou. */
    aoAudioStreamer: (String, Int?, Boolean?) -> Unit,
    aoTransmissaoStreamer: (String) -> Unit,
    /** Pede a telemetria do ETS2; o Boolean diz se avisa sem conexão. */
    aoPedirEstadoGaming: (Boolean) -> Unit,
    /** Aperta um botão do caminhão, pelo id do protocolo. */
    aoBotaoGaming: (String) -> Unit,
    /** Botão de segurar: id + dedo apertado (true) ou solto (false). */
    aoBotaoGamingSegurar: (String, Boolean) -> Unit,
    /** Guarda a nova ordem/ocultos dos botões do Gaming no aparelho. */
    aoSalvarOrganizacaoGaming: (List<String>, Set<String>) -> Unit,
    aoTrocarPc: () -> Unit,
    aoEsquecerPareamento: () -> Unit,
    aoVerificarAtualizacoes: () -> Unit,
    verificandoAtualizacao: Boolean
) {
    var aba by remember { mutableIntStateOf(0) }

    // Ao abrir a aba Streamer ou a Gaming, pede um retrato fresco (em
    // silêncio se estiver sem conexão; o agente também avisa sozinho
    // quando algo muda).
    LaunchedEffect(aba) {
        if (aba == 2) aoPedirEstadoStreamer(false)
        if (aba == 3) aoPedirEstadoGaming(false)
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
            Tab(
                selected = aba == 3,
                onClick = { aba = 3 },
                text = { Text("Gaming") },
                // Controle de jogo: o material-icons-extended não tem
                // volante; SportsEsports é o ícone seguro da aba.
                icon = { Icon(Icons.Filled.SportsEsports, contentDescription = null) }
            )
        }

        Box(modifier = Modifier.weight(1f)) {
            when (aba) {
                0 -> AbaDeck(atalhos, aoAcionarDeck)
                1 -> AbaSpotify(midia, aoComandoMidia, aoVolumeMidia)
                2 -> AbaStreamer(
                    streamer = streamer,
                    aoPedirEstado = { aoPedirEstadoStreamer(true) },
                    aoTrocarCena = aoTrocarCena,
                    aoAudio = aoAudioStreamer,
                    aoTransmissao = aoTransmissaoStreamer
                )
                else -> AbaGaming(
                    gaming = gaming,
                    ordemSalva = ordemBotoesGaming,
                    ocultosSalvos = botoesGamingOcultos,
                    aoPedirEstado = { aoPedirEstadoGaming(true) },
                    aoBotao = aoBotaoGaming,
                    aoBotaoSegurar = aoBotaoGamingSegurar,
                    aoSalvarOrganizacao = aoSalvarOrganizacaoGaming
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


/** Ícone do atalho do Deck pelo id/nome; null mantém o emoji do agente. */
private fun iconeDoAtalho(atalho: AtalhoDeck): androidx.compose.ui.graphics.vector.ImageVector? {
    val chave = (atalho.id + " " + atalho.nome).lowercase()
    return when {
        "spotify" in chave || "musica" in chave || "música" in chave -> Icons.Filled.MusicNote
        "obs" in chave || "live" in chave || "stream" in chave -> Icons.Filled.Videocam
        "chrome" in chave || "navegador" in chave || "web" in chave -> Icons.Filled.Language
        "explorador" in chave || "pasta" in chave || "arquivo" in chave -> Icons.Filled.Folder
        "volume" in chave || "som" in chave -> Icons.Filled.VolumeUp
        "play" in chave || "pausa" in chave -> Icons.Filled.PlayArrow
        "discord" in chave -> Icons.Filled.Forum
        "jogo" in chave || "steam" in chave -> Icons.Filled.SportsEsports
        "config" in chave -> Icons.Filled.Settings
        else -> null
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
                    containerColor = Paleta.BotaoInativo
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
                    // Ícone Material pelo atalho (nível da maquete aprovada);
                    // o emoji/texto do agente fica só como reserva.
                    val iconeDeck = iconeDoAtalho(atalho)
                    if (iconeDeck != null) {
                        Icon(
                            iconeDeck,
                            contentDescription = null,
                            tint = Paleta.Principal,
                            modifier = Modifier.size(34.dp)
                        )
                    } else {
                        Text(
                            text = atalho.icone.ifBlank { "▶" },
                            fontSize = 30.sp,
                            textAlign = TextAlign.Center
                        )
                    }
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
    // Último envio durante o arrasto: manda no máximo a cada 250 ms
    // (o agente ainda junta os pedidos; a API tem limite de taxa).
    var ultimoEnvio by remember { mutableLongStateOf(0L) }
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
                    val agora = System.currentTimeMillis()
                    if (agora - ultimoEnvio >= 250) {
                        ultimoEnvio = agora
                        aoVolume(it.toInt())
                    }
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

        // De quem é a barra: a barrinha dentro do Spotify (conta
        // conectada no PC) ou o volume do Windows (reserva).
        Spacer(Modifier.height(8.dp))
        Text(
            text = if (midia.volumeOrigem == "spotify")
                "Volume do Spotify"
            else
                "Volume do Windows",
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            fontSize = 13.sp,
            textAlign = TextAlign.Center
        )
        val ajuda = when {
            !midia.spotifyConectado ->
                "Para controlar a barrinha dentro do Spotify, conecta " +
                    "sua conta no PC: ícone do Bastidor na bandeja → " +
                    "\"Spotify (volume)…\". Exige conta Premium."
            midia.spotifyErro != null -> midia.spotifyErro
            else -> null
        }
        if (ajuda != null) {
            Spacer(Modifier.height(6.dp))
            Text(
                text = ajuda,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                fontSize = 13.sp,
                textAlign = TextAlign.Center
            )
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
                if (streamer.aoVivo) SeloEstado("AO VIVO", Paleta.Ligado)
                if (streamer.gravando) SeloEstado("GRAVANDO", Paleta.Perigo)
            }
        }

        // --------------------------------------------------------------
        // Cenas: toque troca; a atual fica destacada em azul-noite.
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
                                    Paleta.BotaoAtivo
                                else Paleta.BotaoInativo,
                                contentColor = Paleta.Texto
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

/**
 * Um botão do caminhão: id do protocolo, rótulo, ícone e seção da
 * grade. [segurar] marca os que ficam apertados enquanto o dedo
 * estiver no botão (buzinas, sinal de luz, freio do reboque); o
 * resto é toque.
 */
private data class BotaoGamingInfo(
    val id: String,
    val rotulo: String,
    val icone: ImageVector,
    val secao: String,
    val segurar: Boolean = false
)

/** Seções da grade do Gaming, na ordem em que aparecem na aba. */
private val SECOES_GAMING = listOf(
    "Chave e motor",
    "Luzes e setas",
    "Freios",
    "Suspensão e eixos",
    "Cruzeiro",
    "Cabine"
)

/**
 * O kit completo de botões do ETS2 aprovado pelo Davi (perfil
 * "Jhown"), agrupado por seção. Os ids são os do contrato
 * `gaming.botao` — os antigos (farol, piscaEsquerdo,
 * pilotoAutomatico, motor...) foram mantidos para a organização
 * guardada no aparelho continuar valendo; botão novo entra no fim
 * da ordem salva, dentro da seção dele (ver reconciliarOrdemGaming).
 */
private val BOTOES_GAMING_PADRAO = listOf(
    // Chave e motor: elétrica, motor e o giro de chave completo
    // (sequência que o agente faz: elétrica, espera, motor).
    BotaoGamingInfo("eletrica", "Elétrica", Icons.Filled.Bolt, "Chave e motor"),
    BotaoGamingInfo("motor", "Motor", Icons.Filled.PowerSettingsNew, "Chave e motor"),
    BotaoGamingInfo("giroChave", "Giro de chave", Icons.Filled.PlayArrow, "Chave e motor"),
    // Luzes e setas
    BotaoGamingInfo("piscaEsquerdo", "Seta esquerda", Icons.Filled.ArrowBack, "Luzes e setas"),
    BotaoGamingInfo("piscaDireito", "Seta direita", Icons.Filled.ArrowForward, "Luzes e setas"),
    BotaoGamingInfo("alerta", "Pisca-alerta", Icons.Filled.Warning, "Luzes e setas"),
    BotaoGamingInfo("farol", "Farol", Icons.Filled.Lightbulb, "Luzes e setas"),
    BotaoGamingInfo("luzAlta", "Luz alta", Icons.Filled.WbSunny, "Luzes e setas"),
    BotaoGamingInfo("luzDesligada", "Luz desligada", Icons.Filled.DarkMode, "Luzes e setas"),
    BotaoGamingInfo("luzPosicao", "Luz de posição", Icons.Filled.LightMode, "Luzes e setas"),
    BotaoGamingInfo("luzFarolDireto", "Farol direto", Icons.Filled.Lightbulb, "Luzes e setas"),
    BotaoGamingInfo("luzCabine", "Luz da cabine", Icons.Filled.Lightbulb, "Luzes e setas"),
    BotaoGamingInfo("giroflex", "Giroflex", Icons.Filled.Warning, "Luzes e setas"),
    BotaoGamingInfo("sinalLuz", "Sinal de luz", Icons.Filled.FlashOn, "Luzes e setas", segurar = true),
    // Freios
    BotaoGamingInfo("freioMotor", "Freio motor", Icons.Filled.Speed, "Freios"),
    BotaoGamingInfo("freioMotorMais", "Freio motor +", Icons.Filled.Add, "Freios"),
    BotaoGamingInfo("freioMotorMenos", "Freio motor −", Icons.Filled.Remove, "Freios"),
    BotaoGamingInfo("retarderMais", "Retarder +", Icons.Filled.Add, "Freios"),
    BotaoGamingInfo("retarderMenos", "Retarder −", Icons.Filled.Remove, "Freios"),
    BotaoGamingInfo("retarderAutomatico", "Retarder automático", Icons.Filled.Speed, "Freios"),
    BotaoGamingInfo("freioReboque", "Freio do reboque", Icons.Filled.Speed, "Freios", segurar = true),
    BotaoGamingInfo("freioEstacionamento", "Freio de mão", Icons.Filled.LocalParking, "Freios"),
    // Suspensão e eixos
    BotaoGamingInfo("eixoElevavel", "Eixo elevável", Icons.Filled.Height, "Suspensão e eixos"),
    BotaoGamingInfo("eixoReboque", "Eixo do reboque", Icons.Filled.Height, "Suspensão e eixos"),
    BotaoGamingInfo("diferencial", "Diferencial", Icons.Filled.Tune, "Suspensão e eixos"),
    BotaoGamingInfo("modoPotencia", "Modo potência", Icons.Filled.Bolt, "Suspensão e eixos"),
    BotaoGamingInfo("suspDianteiraSobe", "Susp. dianteira ↑", Icons.Filled.ArrowUpward, "Suspensão e eixos"),
    BotaoGamingInfo("suspDianteiraDesce", "Susp. dianteira ↓", Icons.Filled.ArrowDownward, "Suspensão e eixos"),
    BotaoGamingInfo("suspTraseiraSobe", "Susp. traseira ↑", Icons.Filled.ArrowUpward, "Suspensão e eixos"),
    BotaoGamingInfo("suspTraseiraDesce", "Susp. traseira ↓", Icons.Filled.ArrowDownward, "Suspensão e eixos"),
    BotaoGamingInfo("suspensaoReset", "Suspensão reset", Icons.Filled.Replay, "Suspensão e eixos"),
    BotaoGamingInfo("suspReboqueSobe", "Susp. reboque ↑", Icons.Filled.ArrowUpward, "Suspensão e eixos"),
    BotaoGamingInfo("suspReboqueDesce", "Susp. reboque ↓", Icons.Filled.ArrowDownward, "Suspensão e eixos"),
    BotaoGamingInfo("deslizarEixoFrente", "Deslizar eixo →", Icons.Filled.ArrowForward, "Suspensão e eixos"),
    BotaoGamingInfo("deslizarEixoTras", "Deslizar eixo ←", Icons.Filled.ArrowBack, "Suspensão e eixos"),
    // Cruzeiro (pilotoAutomatico é o id antigo do cruzeiro)
    BotaoGamingInfo("pilotoAutomatico", "Cruzeiro", Icons.Filled.Navigation, "Cruzeiro"),
    BotaoGamingInfo("cruzeiroMais", "Cruzeiro +", Icons.Filled.Add, "Cruzeiro"),
    BotaoGamingInfo("cruzeiroMenos", "Cruzeiro −", Icons.Filled.Remove, "Cruzeiro"),
    BotaoGamingInfo("cruzeiroRetoma", "Cruzeiro retoma", Icons.Filled.Replay, "Cruzeiro"),
    BotaoGamingInfo("cruzeiroAdaptativo", "Cruzeiro adaptativo", Icons.Filled.Navigation, "Cruzeiro"),
    BotaoGamingInfo("assistenteFaixa", "Assistente de faixa", Icons.Filled.Navigation, "Cruzeiro"),
    // Cabine
    BotaoGamingInfo("buzina", "Buzina", Icons.Filled.VolumeUp, "Cabine", segurar = true),
    BotaoGamingInfo("buzinaAr", "Buzina a ar", Icons.Filled.Campaign, "Cabine", segurar = true),
    BotaoGamingInfo("engatar", "Engatar", Icons.Filled.Link, "Cabine"),
    BotaoGamingInfo("limpador", "Limpador", Icons.Filled.Opacity, "Cabine"),
    BotaoGamingInfo("limpadorAtras", "Limpador atrás", Icons.Filled.Undo, "Cabine"),
    BotaoGamingInfo("janelaEsquerdaAbre", "Janela esq. abre", Icons.Filled.ArrowUpward, "Cabine"),
    BotaoGamingInfo("janelaEsquerdaFecha", "Janela esq. fecha", Icons.Filled.ArrowDownward, "Cabine"),
    BotaoGamingInfo("janelaDireitaAbre", "Janela dir. abre", Icons.Filled.ArrowUpward, "Cabine"),
    BotaoGamingInfo("janelaDireitaFecha", "Janela dir. fecha", Icons.Filled.ArrowDownward, "Cabine"),
    BotaoGamingInfo("persianaEsquerdaSobe", "Persiana esq. ↑", Icons.Filled.ArrowUpward, "Cabine"),
    BotaoGamingInfo("persianaEsquerdaDesce", "Persiana esq. ↓", Icons.Filled.ArrowDownward, "Cabine"),
    BotaoGamingInfo("persianaDireitaSobe", "Persiana dir. ↑", Icons.Filled.ArrowUpward, "Cabine"),
    BotaoGamingInfo("persianaDireitaDesce", "Persiana dir. ↓", Icons.Filled.ArrowDownward, "Cabine"),
    BotaoGamingInfo("portas", "Portas", Icons.Filled.Lock, "Cabine")
)

/**
 * Junta a ordem guardada com o kit atual: o que ele ordenou vem
 * primeiro (ids desconhecidos ou repetidos caem fora) e botão novo
 * entra no fim, na seção dele, em vez de sumir da grade. É assim
 * que a organização antiga (kit de 11 botões) migra para o kit
 * completo sem quebrar: os 11 mantêm a ordem/ocultos dele e os
 * novos aparecem nas seções.
 */
private fun reconciliarOrdemGaming(ordemSalva: List<String>): List<BotaoGamingInfo> {
    val porId = BOTOES_GAMING_PADRAO.associateBy { it.id }
    val ordenados = ordemSalva.mapNotNull { porId[it] }.distinctBy { it.id }
    return ordenados + BOTOES_GAMING_PADRAO.filter { botao ->
        ordenados.none { it.id == botao.id }
    }
}

/** O botão está "ligado" na telemetria? (destaque azul-noite na grade) */
private fun botaoGamingAtivo(id: String, gaming: EstadoGaming): Boolean =
    when (id) {
        "motor", "giroChave" -> gaming.motor
        "farol", "luzFarolDireto" -> gaming.luzes >= 2
        "luzAlta" -> gaming.luzes >= 3
        "luzDesligada" -> gaming.luzes == 0
        "luzPosicao" -> gaming.luzes == 1
        "piscaEsquerdo" -> gaming.setaEsquerda
        "piscaDireito" -> gaming.setaDireita
        "alerta" -> gaming.setaEsquerda && gaming.setaDireita
        "freioEstacionamento" -> gaming.freioEstacionamento
        "limpador" -> gaming.limpador
        // O resto (elétrica, buzinas, freios auxiliares, suspensão,
        // cruzeiro, janelas...) não tem estado na telemetria que o
        // agente expõe: é só toque, sem destaque.
        else -> false
    }

/**
 * Aba Gaming: telemetria do ETS2 e grade de botões do caminhão,
 * de `gaming.estado` / `gaming.botao`.
 *
 * Sem telemetria, mostra a ajuda para instalar o plugin no jogo.
 * Com telemetria, mostra velocidade/marcha/RPM/combustível/dano,
 * selos do que está ligado e a grade. Buzina, buzina a ar, sinal
 * de luz e freio do reboque são de segurar: ficam apertados
 * enquanto o dedo estiver no botão. Organizar a grade é pelo
 * botão "Editar" (segurar não edita mais, para não brigar com os
 * botões de segurar): setas movem o botão na grade e o olho
 * oculta/exibe; ordem e ocultos ficam guardados neste aparelho.
 * Arrastar em grade sem dependência nova é frágil, por isso a
 * edição é por setas, que é o viável e confiável.
 */
@Composable
private fun AbaGaming(
    gaming: EstadoGaming,
    ordemSalva: List<String>,
    ocultosSalvos: Set<String>,
    aoPedirEstado: () -> Unit,
    aoBotao: (String) -> Unit,
    aoBotaoSegurar: (String, Boolean) -> Unit,
    aoSalvarOrganizacao: (List<String>, Set<String>) -> Unit
) {
    // Organização local da grade, nascida do que está guardado no
    // aparelho; toda mudança salva na hora (ver Preferencias).
    var editando by remember { mutableStateOf(false) }
    var ordem by remember { mutableStateOf(reconciliarOrdemGaming(ordemSalva)) }
    var ocultos by remember {
        mutableStateOf(
            ocultosSalvos.intersect(BOTOES_GAMING_PADRAO.map { it.id }.toSet())
        )
    }
    val vibracao = LocalHapticFeedback.current
    // Botões de segurar com o dedo em cima agora (destaque na grade).
    var segurando by remember { mutableStateOf<Set<String>>(emptySet()) }
    // Tela de tablet (a partir de ~600dp de largura) ganha os selos
    // espaçados de sempre; no celular eles são uma fileira discreta
    // de altura fixa, que nunca empurra o layout ao acender/apagar.
    val telaGrande = LocalConfiguration.current.screenWidthDp >= 600

    // Saiu da aba/app com o dedo num botão de segurar: solta tudo.
    // (Se a conexão cair, o agente também solta sozinho.)
    val segurandoAtual by rememberUpdatedState(segurando)
    val aoBotaoSegurarAtual by rememberUpdatedState(aoBotaoSegurar)
    DisposableEffect(Unit) {
        onDispose {
            segurandoAtual.forEach { aoBotaoSegurarAtual(it, false) }
        }
    }

    fun salvar(novaOrdem: List<BotaoGamingInfo>, novosOcultos: Set<String>) {
        ordem = novaOrdem
        ocultos = novosOcultos
        aoSalvarOrganizacao(novaOrdem.map { it.id }, novosOcultos)
    }

    // Move o botão uma casa para antes (-1) ou depois (+1) dentro
    // da seção dele (a grade é agrupada; botão não troca de seção
    // ao reordenar). Ocultos contam, para a posição não pular ao
    // exibir de novo.
    fun mover(indice: Int, direcao: Int) {
        if (indice !in ordem.indices) return
        val secao = ordem[indice].secao
        val destino = if (direcao < 0)
            (indice - 1 downTo 0).firstOrNull { ordem[it].secao == secao }
        else
            (indice + 1..ordem.lastIndex).firstOrNull { ordem[it].secao == secao }
        if (destino == null) return
        val novaOrdem = ordem.toMutableList()
        val botao = novaOrdem.removeAt(indice)
        novaOrdem.add(destino, botao)
        salvar(novaOrdem, ocultos)
    }

    // Tem vizinho na mesma seção para onde mover? (liga/desliga a seta)
    fun podeMover(indice: Int, direcao: Int): Boolean {
        if (indice !in ordem.indices) return false
        val secao = ordem[indice].secao
        return if (direcao < 0)
            (indice - 1 downTo 0).any { ordem[it].secao == secao }
        else
            (indice + 1..ordem.lastIndex).any { ordem[it].secao == secao }
    }

    fun alternarOculto(id: String) {
        salvar(ordem, if (id in ocultos) ocultos - id else ocultos + id)
    }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(20.dp)
            .verticalScroll(rememberScrollState())
    ) {
        // Situação da telemetria + botão de verificar de novo.
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(
                Icons.Filled.FiberManualRecord,
                contentDescription = null,
                tint = when {
                    gaming.situacao == SituacaoGaming.OK ->
                        MaterialTheme.colorScheme.secondary
                    gaming.situacao == SituacaoGaming.ERRO ->
                        MaterialTheme.colorScheme.error
                    else -> MaterialTheme.colorScheme.onSurfaceVariant
                },
                modifier = Modifier.size(14.dp)
            )
            Spacer(Modifier.size(10.dp))
            Text(
                text = when {
                    gaming.situacao == SituacaoGaming.OK && gaming.jogoRodando ->
                        "ETS2 conectado"
                    gaming.situacao == SituacaoGaming.OK ->
                        "ETS2 aberto — aguardando o caminhão"
                    !gaming.recebido -> "Aguardando a telemetria do ETS2…"
                    gaming.situacao == SituacaoGaming.ERRO ->
                        "Erro ao ler a telemetria do ETS2"
                    else -> "ETS2 fechado ou sem telemetria"
                },
                fontWeight = FontWeight.Bold,
                fontSize = 18.sp,
                modifier = Modifier.weight(1f)
            )
            IconButton(onClick = aoPedirEstado) {
                Icon(
                    Icons.Filled.Refresh,
                    contentDescription = "Verificar o ETS2 de novo"
                )
            }
        }

        if (gaming.situacao != SituacaoGaming.OK) {
            AjudaGaming(gaming = gaming, aoPedirEstado = aoPedirEstado)
            return@Column
        }

        // Conectado, mas o agente mandou um aviso junto: mostra sem travar.
        gaming.erro?.let { erro ->
            Spacer(Modifier.height(8.dp))
            Text(erro, color = MaterialTheme.colorScheme.error)
        }

        // Selos do que está ligado agora (pausado, motor, freio de
        // mão, setas/alerta e nível das luzes), só quando ativos.
        val selos = mutableListOf<Pair<String, Color>>()
        if (gaming.pausado) selos += "PAUSADO" to Paleta.Perigo
        if (gaming.motor) selos += "MOTOR LIGADO" to Paleta.Ligado
        if (gaming.freioEstacionamento) {
            selos += "FREIO DE MÃO" to Paleta.Perigo
        }
        when {
            gaming.setaEsquerda && gaming.setaDireita ->
                selos += "PISCA-ALERTA" to Paleta.Aviso
            gaming.setaEsquerda -> selos += "SETA ESQUERDA" to Paleta.Aviso
            gaming.setaDireita -> selos += "SETA DIREITA" to Paleta.Aviso
        }
        when (gaming.luzes) {
            1 -> selos += "LANTERNA" to Paleta.Informacao
            2 -> selos += "FAROL BAIXO" to Paleta.Informacao
            3 -> selos += "FAROL ALTO" to Paleta.Informacao
        }
        if (telaGrande) {
            // Tablet: selos espaçados, como sempre foi.
            if (selos.isNotEmpty()) {
                Spacer(Modifier.height(14.dp))
                selos.chunked(2).forEach { linha ->
                    Row(
                        horizontalArrangement = Arrangement.spacedBy(10.dp),
                        modifier = Modifier.padding(bottom = 10.dp)
                    ) {
                        linha.forEach { (texto, cor) -> SeloEstado(texto, cor) }
                    }
                }
            }
        } else {
            // Celular: fileira discreta de altura FIXA, sempre
            // presente — selo acendendo (seta!) ou apagando nunca
            // move o resto da tela. Se não couber, rola de lado.
            Spacer(Modifier.height(10.dp))
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(30.dp),
                contentAlignment = Alignment.CenterStart
            ) {
                Row(
                    horizontalArrangement = Arrangement.spacedBy(6.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    modifier = Modifier.horizontalScroll(rememberScrollState())
                ) {
                    selos.forEach { (texto, cor) ->
                        SeloEstado(texto, cor, compacto = true)
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // Telemetria em destaque: velocidade, marcha, RPM, tanque, dano.
        // --------------------------------------------------------------
        Spacer(Modifier.height(8.dp))
        Card(
            colors = CardDefaults.cardColors(
                containerColor = MaterialTheme.colorScheme.surface
            ),
            modifier = Modifier.fillMaxWidth()
        ) {
            Column(modifier = Modifier.padding(18.dp)) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text(
                            // De ré a velocidade vem negativa; o painel
                            // mostra o módulo, e a marcha "R" avisa.
                            text = "${abs(gaming.velocidadeKmh).roundToInt()}",
                            fontSize = 64.sp,
                            fontWeight = FontWeight.Bold,
                            color = MaterialTheme.colorScheme.primary
                        )
                        Text(
                            "km/h",
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                    Column(horizontalAlignment = Alignment.End) {
                        Text(
                            text = gaming.marcha.ifBlank { "—" },
                            fontSize = 44.sp,
                            fontWeight = FontWeight.Bold
                        )
                        Text(
                            "marcha",
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }

                Spacer(Modifier.height(16.dp))
                Row(modifier = Modifier.fillMaxWidth()) {
                    Text(
                        "RPM",
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        modifier = Modifier.weight(1f)
                    )
                    Text(
                        if (gaming.rpmMax > 0)
                            "${formatarRpm(gaming.rpm)} / ${formatarRpm(gaming.rpmMax)}"
                        else formatarRpm(gaming.rpm)
                    )
                }
                Spacer(Modifier.height(6.dp))
                val fracaoRpm = if (gaming.rpmMax > 0)
                    (gaming.rpm / gaming.rpmMax).toFloat().coerceIn(0f, 1f)
                else 0f
                LinearProgressIndicator(
                    progress = { fracaoRpm },
                    // Perto do limite, a barra avisa em vermelho.
                    color = if (fracaoRpm >= 0.85f)
                        MaterialTheme.colorScheme.error
                    else MaterialTheme.colorScheme.primary,
                    modifier = Modifier
                        .fillMaxWidth()
                        .height(10.dp)
                        .clip(RoundedCornerShape(50))
                )

                Spacer(Modifier.height(16.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(18.dp)) {
                    Column(modifier = Modifier.weight(1f)) {
                        Row(modifier = Modifier.fillMaxWidth()) {
                            Text(
                                "Combustível",
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                modifier = Modifier.weight(1f)
                            )
                            Text("${gaming.combustivelPct.roundToInt()}%")
                        }
                        Spacer(Modifier.height(6.dp))
                        LinearProgressIndicator(
                            progress = {
                                (gaming.combustivelPct / 100.0)
                                    .toFloat().coerceIn(0f, 1f)
                            },
                            color = MaterialTheme.colorScheme.secondary,
                            modifier = Modifier
                                .fillMaxWidth()
                                .height(8.dp)
                                .clip(RoundedCornerShape(50))
                        )
                    }
                    Column(modifier = Modifier.weight(1f)) {
                        Row(modifier = Modifier.fillMaxWidth()) {
                            Text(
                                "Dano",
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                modifier = Modifier.weight(1f)
                            )
                            Text("${gaming.danoPct.roundToInt()}%")
                        }
                        Spacer(Modifier.height(6.dp))
                        LinearProgressIndicator(
                            progress = {
                                (gaming.danoPct / 100.0)
                                    .toFloat().coerceIn(0f, 1f)
                            },
                            color = MaterialTheme.colorScheme.error,
                            modifier = Modifier
                                .fillMaxWidth()
                                .height(8.dp)
                                .clip(RoundedCornerShape(50))
                        )
                    }
                }

                // Caminhão, carga e destino, quando o agente souber.
                val linhasInfo = listOfNotNull(
                    gaming.caminhao?.let { "Caminhão" to it },
                    gaming.carga?.let { "Carga" to it },
                    gaming.destino?.let { "Destino" to it }
                )
                if (linhasInfo.isNotEmpty()) {
                    Spacer(Modifier.height(16.dp))
                    linhasInfo.forEach { (rotulo, valor) ->
                        Row(modifier = Modifier.padding(bottom = 4.dp)) {
                            Text(
                                "$rotulo: ",
                                fontWeight = FontWeight.Bold,
                                color = MaterialTheme.colorScheme.onSurfaceVariant
                            )
                            Text(
                                valor,
                                maxLines = 2,
                                overflow = TextOverflow.Ellipsis,
                                modifier = Modifier.weight(1f)
                            )
                        }
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // Grade de botões do caminhão, organizável neste aparelho.
        // --------------------------------------------------------------
        Spacer(Modifier.height(24.dp))
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(
                "Botões do caminhão",
                fontWeight = FontWeight.Bold,
                fontSize = 18.sp,
                modifier = Modifier.weight(1f)
            )
            if (editando) {
                Button(onClick = { editando = false }) {
                    Icon(Icons.Filled.Check, contentDescription = null)
                    Spacer(Modifier.size(8.dp))
                    Text("Concluir")
                }
            } else {
                // Botão de editar visível: segurar não edita mais,
                // porque segurar agora é buzina/freio do reboque.
                OutlinedButton(onClick = { editando = true }) {
                    Icon(Icons.Filled.Edit, contentDescription = null)
                    Spacer(Modifier.size(8.dp))
                    Text("Editar")
                }
            }
        }
        Text(
            text = if (editando)
                "Setas movem o botão na grade; o olho oculta ou exibe. " +
                    "Fica guardado neste aparelho."
            else
                "Toque para apertar no jogo. Buzina, sinal de luz e freio " +
                    "do reboque ficam apertados enquanto você segurar. " +
                    "Para organizar a grade, toque em Editar.",
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            fontSize = 13.sp
        )
        Spacer(Modifier.height(12.dp))

        // Fora da edição, oculto não aparece; na edição, aparece
        // esmaecido, para poder exibir de novo.
        val visiveis = if (editando) ordem
        else ordem.filter { it.id !in ocultos }
        if (visiveis.isEmpty()) {
            Text(
                "Todos os botões estão ocultos. Toque em Editar para exibir os que você usa.",
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        } else {
            // Grade de três colunas, agrupada por seção, dentro da
            // rolagem da aba. Seção sem botão visível não aparece.
            SECOES_GAMING.forEach { secao ->
                val daSecao = visiveis.filter { it.secao == secao }
                if (daSecao.isEmpty()) return@forEach
                Text(
                    text = secao,
                    fontWeight = FontWeight.Bold,
                    fontSize = 15.sp,
                    color = MaterialTheme.colorScheme.primary,
                    modifier = Modifier.padding(top = 10.dp, bottom = 10.dp)
                )
                daSecao.chunked(3).forEach { linha ->
                Row(
                    horizontalArrangement = Arrangement.spacedBy(12.dp),
                    modifier = Modifier.padding(bottom = 12.dp)
                ) {
                    linha.forEach { botao ->
                        val indice = ordem.indexOfFirst { it.id == botao.id }
                        val ativo = botaoGamingAtivo(botao.id, gaming) ||
                            botao.id in segurando
                        val oculto = botao.id in ocultos
                        Card(
                            colors = CardDefaults.cardColors(
                                containerColor = if (ativo && !editando)
                                    Paleta.BotaoAtivo
                                else Paleta.BotaoInativo,
                                contentColor = Paleta.Texto
                            ),
                            modifier = Modifier
                                .weight(1f)
                                // Na edição o cartão cresce para caber
                                // as setas e o olho embaixo do rótulo.
                                .aspectRatio(if (editando) 0.8f else 1.05f)
                                .alpha(if (editando && oculto) 0.35f else 1f)
                                .then(
                                    if (botao.segurar && !editando) {
                                        // Botão de segurar: abaixa ao
                                        // encostar o dedo e solta ao
                                        // tirar (ou ao cancelar o
                                        // gesto) — sem editar-ao-segurar
                                        // para brigar com isso.
                                        Modifier.pointerInput(botao.id) {
                                            detectTapGestures(
                                                onPress = {
                                                    vibracao.performHapticFeedback(
                                                        HapticFeedbackType.LongPress
                                                    )
                                                    segurando = segurando + botao.id
                                                    aoBotaoSegurar(botao.id, true)
                                                    try {
                                                        tryAwaitRelease()
                                                    } finally {
                                                        segurando =
                                                            segurando - botao.id
                                                        aoBotaoSegurar(botao.id, false)
                                                    }
                                                }
                                            )
                                        }
                                    } else {
                                        Modifier.clickable {
                                            // Editando, tocar não aperta
                                            // o botão no jogo.
                                            if (!editando) aoBotao(botao.id)
                                        }
                                    }
                                )
                        ) {
                            Column(
                                modifier = Modifier
                                    .fillMaxSize()
                                    .padding(10.dp),
                                verticalArrangement = Arrangement.Center,
                                horizontalAlignment = Alignment.CenterHorizontally
                            ) {
                                Icon(
                                    botao.icone,
                                    contentDescription = null,
                                    modifier = Modifier.size(30.dp)
                                )
                                Spacer(Modifier.height(6.dp))
                                Text(
                                    text = botao.rotulo,
                                    fontWeight = FontWeight.Bold,
                                    fontSize = 14.sp,
                                    textAlign = TextAlign.Center,
                                    maxLines = 2,
                                    overflow = TextOverflow.Ellipsis
                                )
                                if (editando) {
                                    Spacer(Modifier.height(6.dp))
                                    Row(
                                        verticalAlignment = Alignment.CenterVertically
                                    ) {
                                        IconButton(
                                            onClick = { mover(indice, -1) },
                                            enabled = podeMover(indice, -1),
                                            modifier = Modifier.size(38.dp)
                                        ) {
                                            Icon(
                                                Icons.Filled.KeyboardArrowLeft,
                                                contentDescription =
                                                    "Mover ${botao.rotulo} para antes",
                                                modifier = Modifier.size(22.dp)
                                            )
                                        }
                                        IconButton(
                                            onClick = { alternarOculto(botao.id) },
                                            modifier = Modifier.size(38.dp)
                                        ) {
                                            Icon(
                                                if (oculto)
                                                    Icons.Filled.VisibilityOff
                                                else Icons.Filled.Visibility,
                                                contentDescription = if (oculto)
                                                    "Exibir ${botao.rotulo}"
                                                else "Ocultar ${botao.rotulo}",
                                                modifier = Modifier.size(22.dp)
                                            )
                                        }
                                        IconButton(
                                            onClick = { mover(indice, 1) },
                                            enabled = podeMover(indice, 1),
                                            modifier = Modifier.size(38.dp)
                                        ) {
                                            Icon(
                                                Icons.Filled.KeyboardArrowRight,
                                                contentDescription =
                                                    "Mover ${botao.rotulo} para depois",
                                                modifier = Modifier.size(22.dp)
                                            )
                                        }
                                    }
                                }
                            }
                        }
                    }
                    // Linha incompleta: completa o espaço para alinhar.
                    repeat(3 - linha.size) { Spacer(Modifier.weight(1f)) }
                }
                }
            }
        }
    }
}

/** Ajuda curta quando a telemetria do ETS2 não está chegando. */
@Composable
private fun AjudaGaming(gaming: EstadoGaming, aoPedirEstado: () -> Unit) {
    // Mensagem que veio do agente (plugin incompatível etc.).
    val erro = gaming.erro
        ?: if (gaming.situacao == SituacaoGaming.ERRO)
            "O PC não conseguiu ler a telemetria do ETS2."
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
        "Para o Bastidor mostrar a telemetria e comandar o caminhão, o ETS2 precisa do plugin de telemetria:",
        color = MaterialTheme.colorScheme.onSurfaceVariant
    )
    Spacer(Modifier.height(14.dp))

    val passos = listOf(
        "Abra o Euro Truck Simulator 2 no PC.",
        "Instale o plugin de telemetria do Bastidor na pasta do jogo, em bin/win_x64/plugins (se a pasta plugins não existir, crie).",
        "Ao abrir o jogo, aceite o aviso do SDK de telemetria que aparece na tela.",
        "Entre no caminhão para dirigir: a telemetria e os botões aparecem aqui sozinhos."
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

/** RPM com separador de milhar: 1450 vira "1.450". */
private fun formatarRpm(rpm: Double): String =
    String.format(Locale("pt", "BR"), "%,d", rpm.roundToInt())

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

/**
 * Selo colorido de estado (AO VIVO, GRAVANDO, selos do Gaming).
 * [compacto] é a versão discreta da fileira do celular.
 */
@Composable
private fun SeloEstado(texto: String, corFundo: Color, compacto: Boolean = false) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        modifier = Modifier
            .clip(RoundedCornerShape(50))
            .background(corFundo)
            .padding(
                horizontal = if (compacto) 8.dp else 12.dp,
                vertical = if (compacto) 3.dp else 6.dp
            )
    ) {
        Icon(
            Icons.Filled.FiberManualRecord,
            contentDescription = null,
            tint = Paleta.Fundo,
            modifier = Modifier.size(if (compacto) 8.dp else 10.dp)
        )
        Spacer(Modifier.size(if (compacto) 4.dp else 6.dp))
        Text(
            text = texto,
            color = Paleta.Fundo,
            fontWeight = FontWeight.Bold,
            fontSize = if (compacto) 11.sp else 13.sp,
            maxLines = 1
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
