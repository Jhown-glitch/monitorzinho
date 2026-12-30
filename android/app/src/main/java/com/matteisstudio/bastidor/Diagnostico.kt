package com.matteisstudio.bastidor

import androidx.compose.runtime.mutableStateListOf
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/**
 * Log de diagnóstico do aplicativo (v0.8.0): últimos eventos e erros
 * em memória, para ele ver na aba Ajustes e copiar/compartilhar
 * quando algo der errado — sem precisar caçar no escuro.
 *
 * Nada sensível entra aqui: quem registra nunca passa o token de
 * pareamento, e [registrar] ainda mascara qualquer sequência longa
 * que pareça token/chave, por segurança. O log não é gravado em
 * arquivo: fechar o app limpa, como um caderno de rascunho.
 */
object LogDiagnostico {

    /** Linhas atuais, da mais antiga para a mais nova (a tela observa). */
    val linhas = mutableStateListOf<String>()

    private const val MAXIMO = 300
    private val formatoHora = SimpleDateFormat("HH:mm:ss", Locale.US)

    /** Sequência longa sem espaços: cara de token, chave ou PIN colado. */
    private val caraDeSegredo = Regex("[A-Za-z0-9_\\-]{32,}")

    /** Registra um evento: "14:32:05 [conexão] Conectado em DESKTOP". */
    fun registrar(categoria: String, mensagem: String) {
        val linha = "${formatoHora.format(Date())} [$categoria] " +
            caraDeSegredo.replace(mensagem, "[oculto]")
        synchronized(linhas) {
            linhas.add(linha)
            while (linhas.size > MAXIMO) linhas.removeAt(0)
        }
    }

    /** O log inteiro em texto, com cabeçalho, para copiar/compartilhar. */
    fun texto(versaoApp: String): String {
        val copia = synchronized(linhas) { linhas.toList() }
        return buildString {
            appendLine("Bastidor — log de diagnóstico")
            appendLine("Versão do aplicativo: $versaoApp")
            appendLine("Sem token de pareamento nem senhas neste texto.")
            appendLine()
            if (copia.isEmpty()) appendLine("(nenhum evento ainda)")
            else copia.forEach { appendLine(it) }
        }
    }

    /** Esvazia o log (botão na aba Ajustes). */
    fun limpar() {
        synchronized(linhas) { linhas.clear() }
    }
}
