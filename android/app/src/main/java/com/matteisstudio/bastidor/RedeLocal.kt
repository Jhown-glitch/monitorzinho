package com.matteisstudio.bastidor

import java.net.InetAddress

/**
 * Trava de rede local: o Bastidor só conversa com endereços de casa
 * (privados ou link-local). Mesmo que alguém digite um IP da internet,
 * o app recusa antes de abrir qualquer conexão.
 */
object RedeLocal {

    /** Verdadeiro se o endereço é de rede local (casa). */
    fun ehEnderecoLocal(endereco: String): Boolean {
        val texto = endereco.trim()
        if (texto.equals("localhost", ignoreCase = true)) return true
        if (texto.endsWith(".local", ignoreCase = true)) return true

        // IPv4 digitado: confere as faixas privadas sem resolver DNS.
        val partes = texto.split(".")
        if (partes.size == 4 && partes.all { it.toIntOrNull() in 0..255 }) {
            val a = partes[0].toInt()
            val b = partes[1].toInt()
            return when {
                a == 10 -> true                       // 10.0.0.0/8
                a == 172 && b in 16..31 -> true       // 172.16.0.0/12
                a == 192 && b == 168 -> true          // 192.168.0.0/16
                a == 169 && b == 254 -> true          // link-local
                a == 127 -> true                      // o próprio aparelho
                else -> false
            }
        }

        // Outros formatos (ex.: IPv6): deixa a biblioteca do Android julgar.
        return try {
            val ip = InetAddress.getByName(texto)
            ip.isSiteLocalAddress || ip.isLinkLocalAddress || ip.isLoopbackAddress
        } catch (e: Exception) {
            false
        }
    }
}
