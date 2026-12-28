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
import androidx.compose.material.icons.filled.Computer
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.Pause
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.SkipNext
import androidx.compose.material.icons.filled.SkipPrevious
import androidx.compose.material.icons.filled.VolumeUp
import androidx.compose.material3.Button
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
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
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

/** Tela 3: principal, com abas Deck e Spotify. */
@Composable
fun TelaPrincipal(
    nomePc: String,
    conexao: EstadoConexao,
    atalhos: List<AtalhoDeck>,
    midia: EstadoMidia,
    aoAcionarDeck: (AtalhoDeck) -> Unit,
    aoComandoMidia: (String) -> Unit,
    aoVolumeMidia: (Int) -> Unit,
    aoTrocarPc: () -> Unit,
    aoEsquecerPareamento: () -> Unit
) {
    var aba by remember { mutableIntStateOf(0) }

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
        }

        Box(modifier = Modifier.weight(1f)) {
            if (aba == 0) {
                AbaDeck(atalhos, aoAcionarDeck)
            } else {
                AbaSpotify(midia, aoComandoMidia, aoVolumeMidia)
            }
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
