package com.matteisstudio.bastidor

import android.content.Context
import android.content.SharedPreferences

/**
 * O que o app guarda entre aberturas: último PC usado, o token de
 * pareamento e a organização dos botões do modo Gaming (que é do
 * aparelho, não do PC). Trocar de PC ou revogar no agente limpa o token.
 */
class Preferencias(contexto: Context) {

    private val prefs: SharedPreferences =
        contexto.getSharedPreferences("bastidor", Context.MODE_PRIVATE)

    var ipPc: String
        get() = prefs.getString("ip_pc", "") ?: ""
        set(valor) = prefs.edit().putString("ip_pc", valor).apply()

    var portaPc: Int
        get() = prefs.getInt("porta_pc", PcEncontrado.PORTA_PADRAO)
        set(valor) = prefs.edit().putInt("porta_pc", valor).apply()

    var nomePc: String
        get() = prefs.getString("nome_pc", "") ?: ""
        set(valor) = prefs.edit().putString("nome_pc", valor).apply()

    var token: String
        get() = prefs.getString("token", "") ?: ""
        set(valor) = prefs.edit().putString("token", valor).apply()

    /**
     * Ordem dos botões do Gaming, pelos ids do protocolo
     * (ex.: "farol,buzina,motor"). Vazia = ordem padrão da tela.
     * Guardada como texto simples, sem depender de conjunto ordenado.
     */
    var ordemBotoesGaming: List<String>
        get() = lerListaDeIds("gaming_ordem")
        set(valor) = gravarListaDeIds("gaming_ordem", valor)

    /** Botões do Gaming que ele ocultou (ids do protocolo). */
    var botoesGamingOcultos: Set<String>
        get() = lerListaDeIds("gaming_ocultos").toSet()
        set(valor) = gravarListaDeIds("gaming_ocultos", valor.toList())

    private fun lerListaDeIds(chave: String): List<String> =
        (prefs.getString(chave, "") ?: "")
            .split(",")
            .map { it.trim() }
            .filter { it.isNotBlank() }

    private fun gravarListaDeIds(chave: String, ids: List<String>) {
        prefs.edit().putString(chave, ids.joinToString(",")).apply()
    }

    /** Esquece o pareamento (token revogado ou troca de PC). */
    fun limparToken() {
        prefs.edit().remove("token").apply()
    }

    /** O PC salvo, se houver, para reconectar direto ao abrir o app. */
    fun pcSalvo(): PcEncontrado? {
        val ip = ipPc
        if (ip.isBlank() || token.isBlank()) return null
        return PcEncontrado(nomePc.ifBlank { "PC" }, ip, portaPc)
    }
}
