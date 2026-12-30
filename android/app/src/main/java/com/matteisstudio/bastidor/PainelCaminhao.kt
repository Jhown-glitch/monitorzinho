package com.matteisstudio.bastidor

import android.graphics.Paint
import android.graphics.Typeface
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.scale
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.nativeCanvas
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.util.Locale
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.roundToInt
import kotlin.math.sin

/**
 * Painel do caminhão (ETS2) no estilo do mockup aprovado: conta-giros
 * e velocímetro grandes, centro com setas/marcha/plaquinha de limite
 * e três mostradores pequenos embaixo (combustível, temperatura e
 * pressão do ar). Tudo desenhado em Canvas, sem dependência nova e
 * só com a paleta Noite calma — a única cor fora da [Paleta] é o
 * fundo escuro dos mostradores, derivado do mockup.
 *
 * A telemetria chega em degraus (acelerando marca 5, depois 10,
 * depois 13...), então agulhas e números digitais são suavizados
 * com uma animação linear curta entre uma leitura e outra: o painel
 * desliza em vez de pular, sem atraso perceptível. Marcha e luzes
 * não animam: são mudança seca, como no caminhão de verdade.
 */

/** Fundo dos mostradores, um tom abaixo do cartão (do mockup). */
private val CorMostrador = Color(0xFF0C131B)

/** Faixa colorida da escala (econômica, amarela, vermelha...). */
private data class ZonaMostrador(val de: Float, val ate: Float, val cor: Color)

/** Traço maior da escala, com o número ao lado. */
private data class MarcaMostrador(
    val valor: Float,
    val rotulo: String,
    /** Cor do traço; nula usa o cinza-azulado de sempre. */
    val corTraco: Color? = null
)

/**
 * Proporções de um mostrador, em fração do raio, tiradas do mockup:
 * os grandes têm número menor em relação ao raio e os pequenos são
 * mais "gordinhos" para continuar legíveis no celular.
 */
private data class ProporcoesMostrador(
    val raioArco: Float,
    val larguraArco: Float,
    val raioTraco: Float,
    val tamanhoTracoMenor: Float,
    val tamanhoTracoMaior: Float,
    val grossuraTracoMenor: Float,
    val grossuraTracoMaior: Float,
    val raioNumero: Float,
    val tamanhoNumero: Float
)

private val ProporcoesGrande = ProporcoesMostrador(
    raioArco = 0.90f, larguraArco = 0.05f, raioTraco = 0.84f,
    tamanhoTracoMenor = 0.06f, tamanhoTracoMaior = 0.11f,
    grossuraTracoMenor = 0.016f, grossuraTracoMaior = 0.03f,
    raioNumero = 0.64f, tamanhoNumero = 0.17f
)

private val ProporcoesPequeno = ProporcoesMostrador(
    raioArco = 1.0f, larguraArco = 0.08f, raioTraco = 0.90f,
    tamanhoTracoMenor = 0f, tamanhoTracoMaior = 0.16f,
    grossuraTracoMenor = 0f, grossuraTracoMaior = 0.048f,
    raioNumero = 0.66f, tamanhoNumero = 0.22f
)

/**
 * Valor exibido deslizando até a leitura mais nova. Tween linear de
 * ~300 ms: cobre o intervalo típico entre retratos da telemetria e
 * some com o "pulo" de 5 para 10 para 13 km/h, sem parecer atraso.
 */
@Composable
private fun valorSuavizado(alvo: Float): Float {
    val valor by animateFloatAsState(
        targetValue = alvo,
        animationSpec = tween(durationMillis = 300, easing = LinearEasing),
        label = "telemetriaSuave"
    )
    return valor
}

/** Painel completo do caminhão, para a aba Gaming. */
@Composable
fun PainelCaminhao(gaming: EstadoGaming) {
    Card(
        colors = CardDefaults.cardColors(containerColor = Paleta.Superficie),
        shape = RoundedCornerShape(20.dp),
        modifier = Modifier
            .fillMaxWidth()
            .border(
                width = 1.dp,
                color = Paleta.BotaoAtivo.copy(alpha = 0.45f),
                shape = RoundedCornerShape(20.dp)
            )
    ) {
        BoxWithConstraints(modifier = Modifier.padding(12.dp)) {
            // Tudo no centro (marcha, plaquinha, luzes) escala com a
            // largura do painel: no celular fica compacto, no tablet
            // acompanha os relógios em vez de virar um miolo perdido.
            val fator = (maxWidth.value / 340f).coerceIn(0.82f, 1.85f)
            Column {
                Row(
                    horizontalArrangement = Arrangement.spacedBy((8f * fator).dp),
                    verticalAlignment = Alignment.Top
                ) {
                    // Pesos do mockup: relógios um pouco maiores que o centro.
                    ContaGiros(gaming, fator, Modifier.weight(1.12f))
                    CentroPainel(gaming, fator, Modifier.weight(0.8f))
                    Velocimetro(gaming, fator, Modifier.weight(1.12f))
                }
                Spacer(Modifier.height((6f * fator).dp))
                Row(horizontalArrangement = Arrangement.spacedBy((8f * fator).dp)) {
                    MostradorPequeno(
                        nome = "COMBUSTÍVEL",
                        valorAlvo = gaming.combustivelPct.toFloat(),
                        minimo = 0f, maximo = 100f,
                        zonas = listOf(
                            ZonaMostrador(0f, 15f, Paleta.Perigo),
                            ZonaMostrador(15f, 100f, Paleta.Principal.copy(alpha = 0.5f))
                        ),
                        marcas = listOf(
                            MarcaMostrador(0f, "E", Paleta.Perigo),
                            MarcaMostrador(50f, "½"),
                            MarcaMostrador(100f, "F")
                        ),
                        textoValor = { valor -> "${valor.roundToInt()}%" },
                        emAlerta = gaming.combustivelPct < 15.0,
                        fator = fator,
                        modifier = Modifier.weight(1f)
                    )
                    MostradorPequeno(
                        nome = "TEMPERATURA",
                        valorAlvo = gaming.temperaturaAguaC.toFloat(),
                        minimo = 40f, maximo = 120f,
                        zonas = listOf(
                            ZonaMostrador(70f, 95f, Paleta.Ligado.copy(alpha = 0.7f)),
                            ZonaMostrador(105f, 120f, Paleta.Perigo)
                        ),
                        marcas = listOf(
                            MarcaMostrador(40f, "40"),
                            MarcaMostrador(80f, "80"),
                            MarcaMostrador(120f, "120", Paleta.Perigo)
                        ),
                        textoValor = { valor -> "${valor.roundToInt()} °C" },
                        emAlerta = gaming.temperaturaAguaC > 105.0,
                        fator = fator,
                        modifier = Modifier.weight(1f)
                    )
                    MostradorPequeno(
                        nome = "PRESSÃO DO AR",
                        valorAlvo = gaming.pressaoArBar.toFloat(),
                        minimo = 0f, maximo = 12f,
                        zonas = listOf(
                            ZonaMostrador(0f, 6f, Paleta.Perigo),
                            ZonaMostrador(6f, 10f, Paleta.Ligado.copy(alpha = 0.7f))
                        ),
                        marcas = listOf(
                            MarcaMostrador(0f, "0", Paleta.Perigo),
                            MarcaMostrador(6f, "6"),
                            MarcaMostrador(12f, "12")
                        ),
                        // Uma casa e vírgula, como se lê no Brasil: 8,6 bar.
                        textoValor = { valor ->
                            String.format(Locale("pt", "BR"), "%.1f bar", valor)
                        },
                        emAlerta = gaming.pressaoArBar < 6.0,
                        fator = fator,
                        modifier = Modifier.weight(1f)
                    )
                }
            }
        }
    }
}

/** Conta-giros 0–25 (×100 rpm), com faixa econômica e vermelha. */
@Composable
private fun ContaGiros(gaming: EstadoGaming, fator: Float, modifier: Modifier) {
    val rpmSuave = valorSuavizado(gaming.rpm.toFloat())
    Column(modifier = modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        Canvas(
            modifier = Modifier
                .fillMaxWidth()
                .aspectRatio(1f)
        ) {
            desenharMostradorGrande(
                minimo = 0f, maximo = 25f,
                // A escala é em centenas: 1.350 rpm aponta no 13,5.
                valor = rpmSuave / 100f,
                zonas = listOf(
                    ZonaMostrador(9f, 16f, Paleta.Ligado),
                    ZonaMostrador(19f, 21.5f, Paleta.Aviso),
                    ZonaMostrador(21.5f, 25f, Paleta.Perigo)
                ),
                marcas = listOf(0f, 5f, 10f, 15f, 20f, 25f).map { valor ->
                    MarcaMostrador(
                        valor = valor,
                        rotulo = valor.roundToInt().toString(),
                        corTraco = if (valor >= 20f) Paleta.Perigo else null
                    )
                },
                passoTracoMenor = 1f,
                rotulo = "RPM ×100",
                marcador = null
            )
        }
        Spacer(Modifier.height(2.dp))
        LeituraDigital(
            texto = "${formatarMilhar(rpmSuave)} rpm",
            cor = if (gaming.rpm >= 2150.0) Paleta.Perigo else Paleta.Texto,
            fator = fator
        )
    }
}

/** Velocímetro 0–140 km/h, com triângulo amarelo no limite da via. */
@Composable
private fun Velocimetro(gaming: EstadoGaming, fator: Float, modifier: Modifier) {
    // De ré a velocidade vem negativa; agulha e número mostram o
    // módulo, e a marcha "R" no centro avisa o sentido.
    val velocidadeSuave = valorSuavizado(abs(gaming.velocidadeKmh).toFloat())
    val limite = gaming.limiteViaKmh
    val acimaDoLimite = limite != null && abs(gaming.velocidadeKmh) > limite
    Column(modifier = modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        Canvas(
            modifier = Modifier
                .fillMaxWidth()
                .aspectRatio(1f)
        ) {
            desenharMostradorGrande(
                minimo = 0f, maximo = 140f,
                valor = velocidadeSuave,
                zonas = listOf(
                    ZonaMostrador(110f, 140f, Paleta.Perigo.copy(alpha = 0.55f))
                ),
                marcas = (0..140 step 20).map { valor ->
                    MarcaMostrador(valor.toFloat(), valor.toString())
                },
                passoTracoMenor = 10f,
                rotulo = "km/h",
                marcador = limite?.toFloat()
            )
        }
        Spacer(Modifier.height(2.dp))
        LeituraDigital(
            texto = "${velocidadeSuave.roundToInt()} km/h",
            cor = if (acimaDoLimite) Paleta.Perigo else Paleta.Texto,
            fator = fator
        )
    }
}

/** Número digital embaixo do relógio grande, em caixinha escura. */
@Composable
private fun LeituraDigital(texto: String, cor: Color, fator: Float) {
    Box(
        modifier = Modifier
            .background(CorMostrador, RoundedCornerShape(8.dp))
            .border(
                width = 1.dp,
                color = Paleta.BotaoAtivo.copy(alpha = 0.35f),
                shape = RoundedCornerShape(8.dp)
            )
            .padding(horizontal = 10.dp, vertical = 3.dp)
    ) {
        Text(
            text = texto,
            color = cor,
            fontSize = (13f * fator).sp,
            fontWeight = FontWeight.SemiBold,
            maxLines = 1
        )
    }
}

/**
 * Miolo do painel: setas/alerta piscando, marcha grande, plaquinha
 * de limite entre farol e freio de mão, e o status curto embaixo.
 */
@Composable
private fun CentroPainel(gaming: EstadoGaming, fator: Float, modifier: Modifier) {
    val limite = gaming.limiteViaKmh
    val acimaDoLimite = limite != null && abs(gaming.velocidadeKmh) > limite
    Column(
        modifier = modifier,
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy((6f * fator).dp)
    ) {
        FileiraSetas(gaming, fator)

        // Marcha em caixinha escura, bem grande (mudança seca, sem animação).
        val marcha = gaming.marcha.ifBlank { "—" }
        Box(
            modifier = Modifier
                .fillMaxWidth()
                .background(CorMostrador, RoundedCornerShape((12f * fator).dp))
                .border(
                    width = 1.dp,
                    color = Paleta.BotaoAtivo.copy(alpha = 0.35f),
                    shape = RoundedCornerShape((12f * fator).dp)
                )
                .padding(vertical = (4f * fator).dp),
            contentAlignment = Alignment.Center
        ) {
            Column(horizontalAlignment = Alignment.CenterHorizontally) {
                Text(
                    text = "MARCHA",
                    color = Paleta.TextoSecundario,
                    fontSize = (9f * fator).sp,
                    fontWeight = FontWeight.SemiBold,
                    letterSpacing = (2f * fator).sp,
                    maxLines = 1
                )
                Text(
                    text = marcha,
                    color = Paleta.Texto,
                    // Marcha comprida ("12", algum texto do agente)
                    // encolhe um pouco para não estourar o centro.
                    fontSize = ((if (marcha.length > 2) 28f else 36f) * fator).sp,
                    fontWeight = FontWeight.Bold,
                    maxLines = 1
                )
            }
        }

        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy((4f * fator).dp)
        ) {
            LuzFarol(gaming.luzes, fator)
            PlaquinhaLimite(gaming, acimaDoLimite, fator)
            LuzFreioMao(gaming.freioEstacionamento, fator)
        }

        // Status curto, com altura fixa para o painel não pular
        // quando o aviso aparece ou some.
        val (status, corStatus) = when {
            gaming.pausado -> "PAUSADO" to Paleta.Perigo
            acimaDoLimite -> "ACIMA DO LIMITE" to Paleta.Perigo
            gaming.motor -> "MOTOR LIGADO" to Paleta.Ligado
            else -> "" to Paleta.TextoSecundario
        }
        Box(
            modifier = Modifier
                .fillMaxWidth()
                .height((26f * fator).dp),
            contentAlignment = Alignment.TopCenter
        ) {
            Text(
                text = status,
                color = corStatus,
                fontSize = (10.5f * fator).sp,
                fontWeight = FontWeight.Bold,
                textAlign = TextAlign.Center,
                maxLines = 2
            )
        }
    }
}

/**
 * Seta esquerda, alerta e seta direita. Quando alguma está ativa,
 * pisca a cada ~500 ms; alerta é as duas setas juntas (e o
 * triângulo aceso). A transição só existe com seta ativa, e mora
 * nesta fileira para o resto do painel não redesenhar à toa.
 */
@Composable
private fun FileiraSetas(gaming: EstadoGaming, fator: Float) {
    val algumaAtiva = gaming.setaEsquerda || gaming.setaDireita
    val faseAcesa = if (algumaAtiva) {
        val transicao = rememberInfiniteTransition(label = "piscaSetas")
        val progresso by transicao.animateFloat(
            initialValue = 0f,
            targetValue = 1f,
            animationSpec = infiniteRepeatable(
                animation = tween(durationMillis = 1000, easing = LinearEasing),
                repeatMode = RepeatMode.Restart
            ),
            label = "faseSetas"
        )
        progresso < 0.5f
    } else {
        false
    }
    Row(
        horizontalArrangement = Arrangement.spacedBy((7f * fator).dp),
        verticalAlignment = Alignment.CenterVertically
    ) {
        LuzSeta(esquerda = true, acesa = faseAcesa && gaming.setaEsquerda, fator = fator)
        LuzAlerta(acesa = faseAcesa && gaming.setaEsquerda && gaming.setaDireita, fator = fator)
        LuzSeta(esquerda = false, acesa = faseAcesa && gaming.setaDireita, fator = fator)
    }
}

/** Setinha desenhada na mão (sem depender de ícone novo). */
@Composable
private fun LuzSeta(esquerda: Boolean, acesa: Boolean, fator: Float) {
    Canvas(modifier = Modifier.size((20f * fator).dp)) {
        val cor = if (acesa) Paleta.Ligado
        else Paleta.TextoSecundario.copy(alpha = 0.35f)
        // Pontos da seta do mockup (caixa 48×48); a da direita é o espelho.
        val pontos = listOf(
            8f to 24f, 26f to 10f, 26f to 18f, 40f to 18f,
            40f to 30f, 26f to 30f, 26f to 38f
        )
        val caminho = Path()
        pontos.forEachIndexed { indice, (x, y) ->
            val px = (if (esquerda) x else 48f - x) / 48f * size.width
            val py = y / 48f * size.height
            if (indice == 0) caminho.moveTo(px, py) else caminho.lineTo(px, py)
        }
        caminho.close()
        drawPath(caminho, cor)
    }
}

/** Triângulo do pisca-alerta, aceso junto com as duas setas. */
@Composable
private fun LuzAlerta(acesa: Boolean, fator: Float) {
    Canvas(modifier = Modifier.size((20f * fator).dp)) {
        val cor = if (acesa) Paleta.Aviso
        else Paleta.TextoSecundario.copy(alpha = 0.35f)
        val caminho = Path().apply {
            moveTo(size.width * 0.5f, size.height * 0.14f)
            lineTo(size.width * 0.90f, size.height * 0.84f)
            lineTo(size.width * 0.10f, size.height * 0.84f)
            close()
        }
        drawPath(
            path = caminho,
            color = cor,
            style = Stroke(width = size.width * 0.09f, join = StrokeJoin.Round)
        )
        desenharTextoCentrado(
            texto = "!",
            centroTexto = Offset(size.width * 0.5f, size.height * 0.64f),
            tamanhoPx = size.height * 0.42f,
            cor = cor
        )
    }
}

/**
 * Plaquinha branca de limite da via, borda vermelha. Sem limite
 * conhecido mostra "—"; acima do limite, pulsa para chamar o olho.
 */
@Composable
private fun PlaquinhaLimite(gaming: EstadoGaming, acimaDoLimite: Boolean, fator: Float) {
    val escalaPulso = if (acimaDoLimite) {
        val transicao = rememberInfiniteTransition(label = "pulsoLimite")
        val escala by transicao.animateFloat(
            initialValue = 1f,
            targetValue = 1.12f,
            animationSpec = infiniteRepeatable(
                animation = tween(durationMillis = 450, easing = LinearEasing),
                repeatMode = RepeatMode.Reverse
            ),
            label = "escalaLimite"
        )
        escala
    } else {
        1f
    }
    Box(
        modifier = Modifier
            .size((38f * fator).dp)
            .scale(escalaPulso)
            .background(Paleta.Texto, CircleShape)
            .border(
                width = (4f * fator).dp,
                color = if (acimaDoLimite) Paleta.Perigo
                else Paleta.Perigo.copy(alpha = 0.75f),
                shape = CircleShape
            ),
        contentAlignment = Alignment.Center
    ) {
        Column(horizontalAlignment = Alignment.CenterHorizontally) {
            Text(
                text = gaming.limiteViaKmh?.toString() ?: "—",
                color = Paleta.Fundo,
                fontSize = (15f * fator).sp,
                lineHeight = (15f * fator).sp,
                fontWeight = FontWeight.Bold,
                maxLines = 1
            )
            Text(
                text = "km/h",
                color = Paleta.Fundo.copy(alpha = 0.65f),
                fontSize = (6.5f * fator).sp,
                lineHeight = (7f * fator).sp,
                fontWeight = FontWeight.Bold,
                maxLines = 1
            )
        }
    }
}

/**
 * Luz do farol: apagada em 0, fraquinha na lanterna (1), acesa no
 * baixo (2, raios inclinados para baixo) e em destaque no alto (3,
 * raios retos e halo atrás).
 */
@Composable
private fun LuzFarol(luzes: Int, fator: Float) {
    Canvas(modifier = Modifier.size((19f * fator).dp)) {
        val cor = when {
            luzes >= 2 -> Paleta.Informacao
            luzes == 1 -> Paleta.Informacao.copy(alpha = 0.45f)
            else -> Paleta.TextoSecundario.copy(alpha = 0.35f)
        }
        if (luzes >= 3) {
            drawCircle(
                color = Paleta.Informacao.copy(alpha = 0.18f),
                radius = size.minDimension * 0.48f,
                center = center
            )
        }
        // Meia-lua do farol: parte curva para a esquerda, reta à direita.
        drawArc(
            color = cor,
            startAngle = 90f,
            sweepAngle = 180f,
            useCenter = true,
            topLeft = Offset(size.width * 0.02f, size.height * 0.18f),
            size = Size(size.width * 0.56f, size.height * 0.64f)
        )
        // Raios: no baixo apontam para baixo; no alto, retos e mais longos.
        val inclinacao = if (luzes >= 3) 0f else size.height * 0.10f
        val fimX = size.width * (if (luzes >= 3) 0.96f else 0.88f)
        listOf(0.27f, 0.42f, 0.58f, 0.73f).forEach { fracaoY ->
            val y = size.height * fracaoY
            drawLine(
                color = cor,
                start = Offset(size.width * 0.42f, y),
                end = Offset(fimX, y + inclinacao),
                strokeWidth = size.width * 0.08f,
                cap = StrokeCap.Round
            )
        }
    }
}

/** Luz do freio de mão: círculo com "P", vermelho quando acionado. */
@Composable
private fun LuzFreioMao(acionado: Boolean, fator: Float) {
    Canvas(modifier = Modifier.size((19f * fator).dp)) {
        val cor = if (acionado) Paleta.Perigo
        else Paleta.TextoSecundario.copy(alpha = 0.35f)
        // Arcos laterais, como no símbolo de verdade.
        drawArc(
            color = cor,
            startAngle = 145f,
            sweepAngle = 70f,
            useCenter = false,
            topLeft = Offset(size.width * 0.04f, size.height * 0.04f),
            size = Size(size.width * 0.92f, size.height * 0.92f),
            style = Stroke(width = size.width * 0.07f, cap = StrokeCap.Round)
        )
        drawArc(
            color = cor,
            startAngle = -35f,
            sweepAngle = 70f,
            useCenter = false,
            topLeft = Offset(size.width * 0.04f, size.height * 0.04f),
            size = Size(size.width * 0.92f, size.height * 0.92f),
            style = Stroke(width = size.width * 0.07f, cap = StrokeCap.Round)
        )
        drawCircle(
            color = cor,
            radius = size.minDimension * 0.34f,
            center = center,
            style = Stroke(width = size.width * 0.075f)
        )
        desenharTextoCentrado(
            texto = "P",
            centroTexto = center,
            tamanhoPx = size.height * 0.42f,
            cor = cor
        )
    }
}

/** Mostrador pequeno de baixo, com nome e leitura digital. */
@Composable
private fun MostradorPequeno(
    nome: String,
    valorAlvo: Float,
    minimo: Float,
    maximo: Float,
    zonas: List<ZonaMostrador>,
    marcas: List<MarcaMostrador>,
    textoValor: (Float) -> String,
    emAlerta: Boolean,
    fator: Float,
    modifier: Modifier
) {
    val valorSuave = valorSuavizado(valorAlvo)
    Column(modifier = modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        Canvas(
            modifier = Modifier
                .fillMaxWidth()
                .aspectRatio(1.18f)
        ) {
            // Centro um pouco abaixo do meio, como no mockup: a
            // escala abre para cima e sobra respiro embaixo.
            val centro = Offset(size.width / 2f, size.height * 0.58f)
            val raio = minOf(size.width / 2f, size.height * 0.58f) * 0.97f
            desenharEscala(
                centro = centro,
                raio = raio,
                minimo = minimo,
                maximo = maximo,
                valor = valorSuave,
                zonas = zonas,
                marcas = marcas,
                passoTracoMenor = 0f,
                proporcoes = ProporcoesPequeno,
                corAgulha = Paleta.Informacao,
                rotulo = null,
                marcador = null
            )
        }
        Text(
            text = nome,
            color = Paleta.TextoSecundario,
            fontSize = (8.5f * fator).sp,
            fontWeight = FontWeight.SemiBold,
            letterSpacing = (0.5f * fator).sp,
            maxLines = 1
        )
        Text(
            text = textoValor(valorSuave),
            color = if (emAlerta) Paleta.Perigo else Paleta.Texto,
            fontSize = (14f * fator).sp,
            fontWeight = FontWeight.Bold,
            maxLines = 1
        )
    }
}

/** Relógio grande: círculo escuro com borda e a escala dentro. */
private fun DrawScope.desenharMostradorGrande(
    minimo: Float,
    maximo: Float,
    valor: Float,
    zonas: List<ZonaMostrador>,
    marcas: List<MarcaMostrador>,
    passoTracoMenor: Float,
    rotulo: String,
    marcador: Float?
) {
    val centro = Offset(size.width / 2f, size.height / 2f)
    val raio = size.minDimension / 2f * 0.98f
    drawCircle(color = CorMostrador, radius = raio, center = centro)
    drawCircle(
        color = Paleta.BotaoAtivo.copy(alpha = 0.55f),
        radius = raio,
        center = centro,
        style = Stroke(width = raio * 0.022f)
    )
    desenharEscala(
        centro = centro,
        raio = raio,
        minimo = minimo,
        maximo = maximo,
        valor = valor,
        zonas = zonas,
        marcas = marcas,
        passoTracoMenor = passoTracoMenor,
        proporcoes = ProporcoesGrande,
        corAgulha = Paleta.Perigo,
        rotulo = rotulo,
        marcador = marcador
    )
}

/**
 * Escala de um mostrador: arco de fundo, zonas coloridas, traços,
 * números, triângulo do limite (quando houver), agulha e miolo.
 * O ângulo vai de -120° (mínimo) a +120° (máximo), 0° para cima,
 * igual ao mockup.
 */
private fun DrawScope.desenharEscala(
    centro: Offset,
    raio: Float,
    minimo: Float,
    maximo: Float,
    valor: Float,
    zonas: List<ZonaMostrador>,
    marcas: List<MarcaMostrador>,
    passoTracoMenor: Float,
    proporcoes: ProporcoesMostrador,
    corAgulha: Color,
    rotulo: String?,
    marcador: Float?
) {
    val raioArco = raio * proporcoes.raioArco
    val larguraArco = raio * proporcoes.larguraArco
    // No drawArc o ângulo nasce às 3h e gira no sentido horário;
    // o nosso nasce no topo, daí o -90° de conversão.
    fun desenharArco(deGraus: Float, ateGraus: Float, cor: Color) {
        drawArc(
            color = cor,
            startAngle = -90f + deGraus,
            sweepAngle = ateGraus - deGraus,
            useCenter = false,
            topLeft = Offset(centro.x - raioArco, centro.y - raioArco),
            size = Size(raioArco * 2f, raioArco * 2f),
            style = Stroke(width = larguraArco, cap = StrokeCap.Round)
        )
    }
    desenharArco(-120f, 120f, Paleta.TextoSecundario.copy(alpha = 0.20f))
    zonas.forEach { zona ->
        desenharArco(
            anguloDoValor(zona.de, minimo, maximo),
            anguloDoValor(zona.ate, minimo, maximo),
            zona.cor
        )
    }

    // Traços menores entre os maiores.
    if (passoTracoMenor > 0f) {
        var traco = minimo
        while (traco <= maximo + 0.001f) {
            desenharTraco(
                centro, raio, anguloDoValor(traco, minimo, maximo),
                proporcoes.raioTraco, proporcoes.tamanhoTracoMenor,
                proporcoes.grossuraTracoMenor,
                Paleta.TextoSecundario.copy(alpha = 0.55f)
            )
            traco += passoTracoMenor
        }
    }

    // Traços maiores e números.
    marcas.forEach { marca ->
        val angulo = anguloDoValor(marca.valor, minimo, maximo)
        desenharTraco(
            centro, raio, angulo,
            proporcoes.raioTraco, proporcoes.tamanhoTracoMaior,
            proporcoes.grossuraTracoMaior,
            marca.corTraco ?: Paleta.TextoSecundario
        )
        desenharTextoCentrado(
            texto = marca.rotulo,
            centroTexto = pontoPolar(centro, raio * proporcoes.raioNumero, angulo),
            tamanhoPx = raio * proporcoes.tamanhoNumero,
            cor = Paleta.Texto
        )
    }

    // Triângulo amarelo marcando o limite da via no velocímetro.
    if (marcador != null && marcador in minimo..maximo) {
        val angulo = anguloDoValor(marcador, minimo, maximo)
        val direcao = direcaoDoAngulo(angulo)
        val perpendicular = Offset(-direcao.y, direcao.x)
        val ponta = centro + direcao * (raio * 0.97f)
        val baseCentro = centro + direcao * (raio * 0.845f)
        val caminho = Path().apply {
            moveTo(ponta.x, ponta.y)
            val base1 = baseCentro + perpendicular * (raio * 0.055f)
            val base2 = baseCentro - perpendicular * (raio * 0.055f)
            lineTo(base1.x, base1.y)
            lineTo(base2.x, base2.y)
            close()
        }
        drawPath(caminho, Paleta.Aviso)
    }

    // Rótulo da unidade, abaixo do miolo ("RPM ×100", "km/h").
    if (rotulo != null) {
        desenharTextoCentrado(
            texto = rotulo,
            centroTexto = Offset(centro.x, centro.y + raio * 0.40f),
            tamanhoPx = raio * 0.105f,
            cor = Paleta.TextoSecundario
        )
    }

    // Agulha: triângulo comprido com um rabinho atrás do miolo.
    val anguloAgulha = anguloDoValor(valor, minimo, maximo)
    val direcao = direcaoDoAngulo(anguloAgulha)
    val perpendicular = Offset(-direcao.y, direcao.x)
    val ponta = centro + direcao * (raio * 0.70f)
    val baseCentro = centro - direcao * (raio * 0.10f)
    val agulha = Path().apply {
        moveTo(ponta.x, ponta.y)
        val base1 = baseCentro + perpendicular * (raio * 0.036f)
        val base2 = baseCentro - perpendicular * (raio * 0.036f)
        lineTo(base1.x, base1.y)
        lineTo(base2.x, base2.y)
        close()
    }
    drawPath(agulha, corAgulha)

    // Miolo da agulha.
    drawCircle(color = Paleta.Superficie, radius = raio * 0.10f, center = centro)
    drawCircle(
        color = Paleta.TextoSecundario.copy(alpha = 0.6f),
        radius = raio * 0.10f,
        center = centro,
        style = Stroke(width = raio * 0.02f)
    )
    drawCircle(color = Paleta.Principal, radius = raio * 0.032f, center = centro)
}

/** Um traço da escala, da borda para dentro. */
private fun DrawScope.desenharTraco(
    centro: Offset,
    raio: Float,
    anguloGraus: Float,
    fracaoRaio: Float,
    fracaoTamanho: Float,
    fracaoGrossura: Float,
    cor: Color
) {
    if (fracaoTamanho <= 0f) return
    drawLine(
        color = cor,
        start = pontoPolar(centro, raio * fracaoRaio, anguloGraus),
        end = pontoPolar(centro, raio * (fracaoRaio - fracaoTamanho), anguloGraus),
        strokeWidth = raio * fracaoGrossura,
        cap = StrokeCap.Round
    )
}

/**
 * Texto centrado num ponto do Canvas. Usa o desenho nativo do
 * Android (Paint) em vez do medidor de texto do Compose: é o
 * caminho mais simples e robusto para número de mostrador, e o
 * tamanho acompanha o raio em qualquer tela.
 */
private fun DrawScope.desenharTextoCentrado(
    texto: String,
    centroTexto: Offset,
    tamanhoPx: Float,
    cor: Color
) {
    val tinta = Paint().apply {
        isAntiAlias = true
        color = cor.toArgb()
        textSize = tamanhoPx
        textAlign = Paint.Align.CENTER
        typeface = Typeface.DEFAULT_BOLD
    }
    // O drawText nativo posiciona pela linha de base; descer um
    // terço do tamanho centra o texto no ponto pedido.
    drawContext.canvas.nativeCanvas.drawText(
        texto,
        centroTexto.x,
        centroTexto.y + tamanhoPx * 0.35f,
        tinta
    )
}

/** Ângulo da agulha: -120° no mínimo, +120° no máximo, 0° para cima. */
private fun anguloDoValor(valor: Float, minimo: Float, maximo: Float): Float {
    val fracao = ((valor - minimo) / (maximo - minimo)).coerceIn(0f, 1f)
    return -120f + fracao * 240f
}

/** Vetor unitário apontando para o ângulo (0° = para cima). */
private fun direcaoDoAngulo(anguloGraus: Float): Offset {
    val radianos = anguloGraus * PI / 180.0
    return Offset(sin(radianos).toFloat(), -cos(radianos).toFloat())
}

/** Ponto a uma distância do centro, no ângulo dado. */
private fun pontoPolar(centro: Offset, raio: Float, anguloGraus: Float): Offset =
    centro + direcaoDoAngulo(anguloGraus) * raio

/** Número com separador de milhar: 1350 vira "1.350". */
private fun formatarMilhar(valor: Float): String =
    String.format(Locale("pt", "BR"), "%,d", valor.roundToInt())
