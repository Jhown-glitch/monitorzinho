package com.matteisstudio.bastidor

import android.content.Context
import android.content.SharedPreferences

/**
 * O que o app guarda entre aberturas: último PC usado e o token de
 * pareamento. Trocar de PC ou revogar no agente limpa o token.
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
