package com.matteisstudio.bastidor

import android.content.Context
import android.net.nsd.NsdManager
import android.net.nsd.NsdServiceInfo
import android.net.wifi.WifiManager
import android.os.Handler
import android.os.Looper

/**
 * Descoberta do PC na rede via mDNS (serviço `_bastidor._tcp`),
 * como manda o protocolo. Se a descoberta falhar, a tela oferece
 * digitar o IP na mão — caminho garantido.
 */
class DescobertaPc(contexto: Context) {

    /** Chamado na thread principal sempre que a lista muda. */
    var aoAtualizar: ((List<PcEncontrado>) -> Unit)? = null

    private val nsd = contexto.getSystemService(Context.NSD_SERVICE) as NsdManager
    private val wifi = contexto.applicationContext
        .getSystemService(Context.WIFI_SERVICE) as WifiManager
    private val principal = Handler(Looper.getMainLooper())

    private var travaMulticast: WifiManager.MulticastLock? = null
    private var escutando = false

    // PCs já resolvidos, por nome do serviço, para não duplicar na tela.
    private val encontrados = linkedMapOf<String, PcEncontrado>()

    // O Android antigo só resolve um serviço por vez; fila simples resolve.
    private val filaResolucao = ArrayDeque<NsdServiceInfo>()
    private var resolvendo = false

    private val ouvinteDescoberta = object : NsdManager.DiscoveryListener {
        override fun onDiscoveryStarted(tipo: String) { escutando = true }
        override fun onDiscoveryStopped(tipo: String) { escutando = false }
        override fun onStartDiscoveryFailed(tipo: String, erro: Int) { escutando = false }
        override fun onStopDiscoveryFailed(tipo: String, erro: Int) { escutando = false }

        override fun onServiceFound(servico: NsdServiceInfo) {
            if (servico.serviceType.contains("bastidor")) {
                principal.post {
                    filaResolucao.addLast(servico)
                    resolverProximo()
                }
            }
        }

        override fun onServiceLost(servico: NsdServiceInfo) {
            principal.post {
                if (encontrados.remove(servico.serviceName) != null) avisar()
            }
        }
    }

    fun comecar() {
        if (escutando) return
        try {
            // Sem a trava de multicast, muitos aparelhos ignoram o mDNS.
            travaMulticast = wifi.createMulticastLock("bastidor-mdns").apply {
                setReferenceCounted(false)
                acquire()
            }
            nsd.discoverServices(
                "_bastidor._tcp",
                NsdManager.PROTOCOL_DNS_SD,
                ouvinteDescoberta
            )
        } catch (e: Exception) {
            escutando = false
        }
    }

    fun parar() {
        if (escutando) {
            try {
                nsd.stopServiceDiscovery(ouvinteDescoberta)
            } catch (e: Exception) {
                // Já tinha parado; segue a vida.
            }
        }
        escutando = false
        try {
            travaMulticast?.release()
        } catch (e: Exception) {
            // Trava já liberada.
        }
        travaMulticast = null
    }

    private fun resolverProximo() {
        if (resolvendo) return
        val servico = filaResolucao.removeFirstOrNull() ?: return
        resolvendo = true
        try {
            nsd.resolveService(servico, object : NsdManager.ResolveListener {
                override fun onResolveFailed(info: NsdServiceInfo, erro: Int) {
                    principal.post {
                        resolvendo = false
                        resolverProximo()
                    }
                }

                override fun onServiceResolved(info: NsdServiceInfo) {
                    principal.post {
                        resolvendo = false
                        val ip = info.host?.hostAddress
                        if (!ip.isNullOrBlank()) {
                            encontrados[info.serviceName] = PcEncontrado(
                                nome = info.serviceName,
                                ip = ip,
                                porta = if (info.port > 0) info.port
                                else PcEncontrado.PORTA_PADRAO
                            )
                            avisar()
                        }
                        resolverProximo()
                    }
                }
            })
        } catch (e: Exception) {
            resolvendo = false
            resolverProximo()
        }
    }

    private fun avisar() {
        aoAtualizar?.invoke(encontrados.values.toList())
    }
}
