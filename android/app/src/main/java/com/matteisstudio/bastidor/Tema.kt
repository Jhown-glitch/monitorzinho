package com.matteisstudio.bastidor

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

/**
 * Visual do Bastidor: escuro com roxo, identidade do Davi desde a
 * primeira tela. Um tema só (escuro), porque é um painel de bastidor.
 */
private val CoresBastidor = darkColorScheme(
    primary = Color(0xFF9D7BFF),          // roxo principal
    onPrimary = Color(0xFF1B0F38),
    primaryContainer = Color(0xFF2A1B4D), // roxo profundo dos cartões
    onPrimaryContainer = Color(0xFFE6DBFF),
    secondary = Color(0xFFC4A6FF),
    onSecondary = Color(0xFF241243),
    background = Color(0xFF0D0A14),       // fundo quase preto arroxeado
    onBackground = Color(0xFFF2EEFC),
    surface = Color(0xFF171126),
    onSurface = Color(0xFFF2EEFC),
    surfaceVariant = Color(0xFF221840),
    onSurfaceVariant = Color(0xFFB9A8D9),
    outline = Color(0xFF3A2A5E),
    error = Color(0xFFFF8A9B),
    onError = Color(0xFF3A0A14)
)

@Composable
fun TemaBastidor(conteudo: @Composable () -> Unit) {
    MaterialTheme(colorScheme = CoresBastidor, content = conteudo)
}
