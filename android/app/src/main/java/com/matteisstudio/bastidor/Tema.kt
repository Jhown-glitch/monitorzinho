package com.matteisstudio.bastidor

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp

/**
 * Paleta oficial por enquanto: "Noite calma" (aprovada pelo Davi em
 * 2026-12-30). Escura para não cegar no escuro, sem brilho excessivo;
 * cada cor de significado tem um trabalho e nenhuma grita.
 */
object Paleta {
    val Fundo = Color(0xFF101820)
    val Superficie = Color(0xFF1C2733)       // cartão / botão inativo
    val Principal = Color(0xFF7FA8C9)        // azul suave da identidade
    val Texto = Color(0xFFE8EEF2)
    val TextoSecundario = Color(0xFFA7B6C2)
    val Ligado = Color(0xFF8FC1A9)           // verde: ligado / ao vivo
    val Perigo = Color(0xFFD29A9A)           // vermelho: perigo / parar
    val Aviso = Color(0xFFD8C58F)            // amarelo: aviso
    val Informacao = Color(0xFF93B8D4)       // azul: informação
    val BotaoAtivo = Color(0xFF3E6B8F)       // ativo cheio, sem neon
    val BotaoInativo = Color(0xFF1C2733)     // inativo discreto
}

/** Cantos consistentes em todas as telas. */
private val FormasBastidor = Shapes(
    extraSmall = RoundedCornerShape(8.dp),
    small = RoundedCornerShape(12.dp),
    medium = RoundedCornerShape(16.dp),
    large = RoundedCornerShape(20.dp),
    extraLarge = RoundedCornerShape(24.dp)
)

private val CoresBastidor = darkColorScheme(
    primary = Paleta.Principal,
    onPrimary = Paleta.Fundo,
    primaryContainer = Paleta.BotaoAtivo,
    onPrimaryContainer = Paleta.Texto,
    secondary = Paleta.Informacao,
    onSecondary = Paleta.Fundo,
    secondaryContainer = Paleta.Superficie,
    onSecondaryContainer = Paleta.Texto,
    tertiary = Paleta.Ligado,
    onTertiary = Paleta.Fundo,
    background = Paleta.Fundo,
    onBackground = Paleta.Texto,
    surface = Paleta.Superficie,
    onSurface = Paleta.Texto,
    surfaceVariant = Paleta.Superficie,
    onSurfaceVariant = Paleta.TextoSecundario,
    outline = Paleta.TextoSecundario,
    outlineVariant = Paleta.BotaoAtivo,
    error = Paleta.Perigo,
    onError = Paleta.Fundo,
    errorContainer = Paleta.Superficie,
    onErrorContainer = Paleta.Perigo
)

@Composable
fun TemaBastidor(conteudo: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = CoresBastidor,
        shapes = FormasBastidor,
        content = conteudo
    )
}
