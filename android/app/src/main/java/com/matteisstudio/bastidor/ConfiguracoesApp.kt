package com.matteisstudio.bastidor

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/**
 * Exportar/importar as configurações do aplicativo (v0.8.0), num
 * arquivo JSON único e legível escolhido por ele (documentos do
 * Android): organização dos botões do Gaming e o PC conhecido
 * (nome, IP e porta).
 *
 * O token de pareamento fica de fora, de propósito: ele é a chave
 * deste aparelho no PC, e arquivo exportado é arquivo que viaja.
 * Importar em outro aparelho pede parear de novo com PIN — e se o
 * arquivo trouxer outro PC, o token atual é esquecido pelo mesmo
 * motivo (ele só vale no PC onde foi emitido).
 *
 * Importar valida tudo antes de aplicar e guarda uma cópia do
 * estado atual dentro do app (arquivo interno) antes de trocar.
 */
object ConfiguracoesApp {

    private const val FORMATO = "bastidor-android"
    private const val VERSAO_FORMATO = 1
    private const val ARQUIVO_BACKUP = "backup-configuracoes-antes-importar.json"

    /** Id de botão do Gaming: letras, números, hífen e sublinhado. */
    private val idValido = Regex("[A-Za-z0-9_\\-]{1,60}")

    /** O que a importação aplicou, para a tela mostrar e sincronizar. */
    data class Importado(
        val ordemBotoesGaming: List<String>,
        val botoesGamingOcultos: Set<String>,
        /** PC do arquivo, ou nulo se o arquivo não trazia PC. */
        val pc: PcEncontrado?,
        /** Verdadeiro se o PC mudou e o token foi esquecido. */
        val tokenEsquecido: Boolean
    )

    /** Monta o JSON de exportação a partir das preferências atuais. */
    fun exportar(prefs: Preferencias, versaoApp: String): String {
        val json = JSONObject()
            .put("formato", FORMATO)
            .put("versaoFormato", VERSAO_FORMATO)
            .put(
                "exportadoEm",
                SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.US).format(Date())
            )
            .put("versaoApp", versaoApp)
            .put(
                "avisos", JSONArray().put(
                    "O token de pareamento não vai neste arquivo: " +
                        "importar em outro aparelho pede parear de novo " +
                        "com o PIN do PC."
                )
            )
            .put(
                "gaming", JSONObject()
                    .put("ordem", JSONArray(prefs.ordemBotoesGaming))
                    .put("ocultos", JSONArray(prefs.botoesGamingOcultos.toList()))
            )
        if (prefs.ipPc.isNotBlank()) {
            json.put(
                "pc", JSONObject()
                    .put("nome", prefs.nomePc)
                    .put("ip", prefs.ipPc)
                    .put("porta", prefs.portaPc)
            )
        }
        return json.toString(2)
    }

    /**
     * Valida e aplica o conteúdo de um arquivo exportado.
     * Lança IllegalStateException com mensagem pronta para mostrar
     * se o arquivo não servir — nesse caso nada é alterado.
     */
    fun importar(
        contexto: Context,
        prefs: Preferencias,
        versaoApp: String,
        conteudo: String
    ): Importado {
        val json = try {
            JSONObject(conteudo)
        } catch (e: Exception) {
            throw IllegalStateException(
                "Não consegui ler esse arquivo. Confere se é o arquivo " +
                    "de configurações exportado pelo Bastidor."
            )
        }
        if (json.optString("formato") != FORMATO) {
            throw IllegalStateException(
                "Esse arquivo não é uma exportação do aplicativo do " +
                    "Bastidor (pode ser a do agente do PC)."
            )
        }
        if (json.optInt("versaoFormato", 0) != VERSAO_FORMATO) {
            throw IllegalStateException(
                "Esse arquivo foi exportado por uma versão diferente do " +
                    "Bastidor e este aplicativo não sabe importar ele."
            )
        }

        val gaming = json.optJSONObject("gaming")
        val ordem = lerIds(gaming?.optJSONArray("ordem"))
        val ocultos = lerIds(gaming?.optJSONArray("ocultos")).toSet()
        val pc = lerPc(json.optJSONObject("pc"))
        if (gaming == null && pc == null) {
            throw IllegalStateException(
                "O arquivo não traz nenhuma configuração para importar."
            )
        }

        // Cópia do estado atual antes de trocar qualquer coisa.
        try {
            File(contexto.filesDir, ARQUIVO_BACKUP)
                .writeText(exportar(prefs, versaoApp))
        } catch (e: Exception) {
            LogDiagnostico.registrar(
                "configurações",
                "não consegui guardar a cópia de segurança: ${e.message}"
            )
        }

        if (gaming != null) {
            prefs.ordemBotoesGaming = ordem
            prefs.botoesGamingOcultos = ocultos
        }
        var tokenEsquecido = false
        if (pc != null) {
            if (pc.ip != prefs.ipPc && prefs.token.isNotBlank()) {
                // Token só vale no PC que emitiu; PC novo, PIN novo.
                prefs.limparToken()
                tokenEsquecido = true
            }
            prefs.nomePc = pc.nome
            prefs.ipPc = pc.ip
            prefs.portaPc = pc.porta
        }

        LogDiagnostico.registrar(
            "configurações",
            "importadas: ${ordem.size} botão(ões) na ordem, " +
                "${ocultos.size} oculto(s)" +
                (if (pc != null) ", PC ${pc.nome} (${pc.ip})" else "") +
                (if (tokenEsquecido) "; token esquecido, parear de novo" else "")
        )
        return Importado(
            ordemBotoesGaming = prefs.ordemBotoesGaming,
            botoesGamingOcultos = prefs.botoesGamingOcultos,
            pc = pc,
            tokenEsquecido = tokenEsquecido
        )
    }

    /** Lista de ids validada: só ids com cara de id, sem repetir. */
    private fun lerIds(lista: JSONArray?): List<String> {
        if (lista == null) return emptyList()
        if (lista.length() > 200) {
            throw IllegalStateException(
                "O arquivo traz botões demais; não parece uma " +
                    "exportação do Bastidor."
            )
        }
        val ids = mutableListOf<String>()
        for (i in 0 until lista.length()) {
            val id = lista.optString(i).trim()
            if (idValido.matches(id) && id !in ids) ids.add(id)
        }
        return ids
    }

    /** PC do arquivo, validado como endereço da rede de casa. */
    private fun lerPc(objeto: JSONObject?): PcEncontrado? {
        if (objeto == null) return null
        val ip = objeto.optString("ip").trim()
        val porta = objeto.optInt("porta", PcEncontrado.PORTA_PADRAO)
        if (!RedeLocal.ehEnderecoLocal(ip) || porta !in 1..65535) {
            throw IllegalStateException(
                "O PC guardado no arquivo não parece ser da rede de " +
                    "casa. Importação cancelada, nada foi alterado."
            )
        }
        val nome = objeto.optString("nome").trim().take(80)
            .ifBlank { "PC ($ip)" }
        return PcEncontrado(nome, ip, porta)
    }
}
