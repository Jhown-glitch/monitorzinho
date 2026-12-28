package com.matteisstudio.bastidor

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.core.content.FileProvider
import okhttp3.OkHttpClient
import okhttp3.Request
import org.json.JSONObject
import java.io.File
import java.security.MessageDigest
import java.util.concurrent.TimeUnit

/**
 * Atualização automática do aplicativo, do jeito combinado com o Davi:
 * confere a release mais nova do repositório oficial ao abrir e a cada
 * 6 horas (mais o botão manual), mostra um aviso discreto e só baixa
 * depois do toque dele — nunca escondido. O APK baixado só abre no
 * instalador do sistema se o SHA-256 conferir com o SHA256SUMS.txt da
 * mesma release, e a instalação em si sempre pede a confirmação dele
 * na tela do Android.
 *
 * Todas as funções de rede são bloqueantes: chamar fora da thread
 * principal (a MainActivity usa Thread + runOnUiThread).
 */
object Atualizacao {

    /** Repositório oficial: o único de onde aceitamos arquivo. */
    private const val REPOSITORIO = "Jhown-glitch/monitorzinho"

    private const val URL_ULTIMA_RELEASE =
        "https://api.github.com/repos/$REPOSITORIO/releases/latest"

    /** Os arquivos da release moram neste prefixo, e só nele. */
    private const val PREFIXO_DOS_ARQUIVOS =
        "https://github.com/$REPOSITORIO/releases/download/"

    /** De quanto em quanto tempo conferir sozinho (6 horas). */
    const val INTERVALO_MS = 6L * 60 * 60 * 1000

    private val http = OkHttpClient.Builder()
        .connectTimeout(15, TimeUnit.SECONDS)
        .readTimeout(5, TimeUnit.MINUTES)
        .build()

    /** O que a release mais nova oferece, quando é mais nova que nós. */
    data class Disponivel(
        val versao: String,
        val urlDoApk: String,
        val urlDasSomas: String
    )

    /** Versão instalada deste aplicativo (versionName do build). */
    fun versaoAtual(contexto: Context): String = try {
        @Suppress("DEPRECATION")
        contexto.packageManager
            .getPackageInfo(contexto.packageName, 0).versionName ?: "0.0.0"
    } catch (e: Exception) {
        "0.0.0"
    }

    /**
     * Pergunta ao GitHub qual é a release mais nova. Devolve a
     * atualização quando ela é mais nova que a instalada, e nulo quando
     * já estamos na mais recente (ou ainda não há release). Falha de
     * rede vira exceção com mensagem em português simples.
     */
    fun verificar(contexto: Context): Disponivel? {
        val pedido = Request.Builder()
            .url(URL_ULTIMA_RELEASE)
            .header("User-Agent", "Bastidor-Android/${versaoAtual(contexto)}")
            .header("Accept", "application/vnd.github+json")
            .build()

        val texto = try {
            http.newCall(pedido).execute().use { resposta ->
                // 404 = nenhuma release publicada ainda: estamos em dia.
                if (resposta.code == 404) return null
                if (!resposta.isSuccessful) {
                    throw IllegalStateException(
                        "O GitHub não respondeu direito ao conferir " +
                            "atualizações. Tenta de novo daqui a pouco."
                    )
                }
                resposta.body?.string()
                    ?: throw IllegalStateException(
                        "A resposta do GitHub veio vazia ao conferir " +
                            "atualizações. Tenta de novo daqui a pouco."
                    )
            }
        } catch (e: IllegalStateException) {
            throw e
        } catch (e: Exception) {
            throw IllegalStateException(
                "Não consegui falar com o GitHub para conferir " +
                    "atualizações. Confere a internet e tenta de novo."
            )
        }

        return interpretarRelease(contexto, texto)
    }

    /** Lê o JSON da release e decide se ela é atualização para nós. */
    private fun interpretarRelease(contexto: Context, texto: String): Disponivel? {
        val raiz = try {
            JSONObject(texto)
        } catch (e: Exception) {
            throw IllegalStateException(
                "A resposta do GitHub veio estranha ao conferir " +
                    "atualizações. Tenta de novo daqui a pouco."
            )
        }

        val tag = raiz.optString("tag_name")
        val versaoNova = tag.removePrefix("v").removePrefix("V")
        if (!ehVersaoValida(versaoNova)) return null
        if (compararVersoes(versaoNova, versaoAtual(contexto)) <= 0) return null

        var urlDoApk: String? = null
        var urlDasSomas: String? = null
        val arquivos = raiz.optJSONArray("assets") ?: return null
        for (i in 0 until arquivos.length()) {
            val arquivo = arquivos.optJSONObject(i) ?: continue
            val nome = arquivo.optString("name")
            val url = arquivo.optString("browser_download_url")
            // Arquivo fora do repositório oficial não entra.
            if (!url.startsWith(PREFIXO_DOS_ARQUIVOS)) continue
            when (nome) {
                "bastidor.apk" -> urlDoApk = url
                "SHA256SUMS.txt" -> urlDasSomas = url
            }
        }
        val apk = urlDoApk ?: return null
        val somas = urlDasSomas ?: return null
        return Disponivel(versaoNova, apk, somas)
    }

    /**
     * Baixa o APK para o cache do app e confere o SHA-256. Devolve o
     * arquivo pronto para o instalador; soma que não confere descarta
     * o arquivo e vira erro em português.
     */
    fun baixar(contexto: Context, disponivel: Disponivel): File {
        val pasta = File(contexto.cacheDir, "atualizacoes").apply { mkdirs() }
        val destino = File(pasta, "bastidor-${disponivel.versao}.apk")

        baixarArquivo(disponivel.urlDoApk, destino)
        val somas = baixarTexto(disponivel.urlDasSomas)

        val esperada = somaDoArquivo(somas, "bastidor.apk")
        val baixada = calcularSha256(destino)
        if (esperada == null || !esperada.equals(baixada, ignoreCase = true)) {
            destino.delete()
            throw IllegalStateException(
                "O arquivo baixado não conferiu com a soma de " +
                    "verificação da release, então foi descartado e " +
                    "nada mudou. Tenta atualizar de novo."
            )
        }
        return destino
    }

    /**
     * Abre o instalador do sistema com o APK conferido. Se o Android
     * ainda não autorizou este app a instalar, abre a tela de
     * autorização e devolve false para a interface orientar o Davi —
     * depois de autorizar, tocar em atualizar de novo conclui.
     */
    fun abrirInstalador(contexto: Context, apk: File): Boolean {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O &&
            !contexto.packageManager.canRequestPackageInstalls()
        ) {
            val autorizar = Intent(
                Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                Uri.parse("package:${contexto.packageName}")
            ).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            contexto.startActivity(autorizar)
            return false
        }

        val uri = FileProvider.getUriForFile(
            contexto, "${contexto.packageName}.fileprovider", apk
        )
        val instalar = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(uri, "application/vnd.android.package-archive")
            addFlags(
                Intent.FLAG_GRANT_READ_URI_PERMISSION or
                    Intent.FLAG_ACTIVITY_NEW_TASK
            )
        }
        contexto.startActivity(instalar)
        return true
    }

    // ------------------------------------------------------------------
    // Baixo nível: download, somas e comparação de versões
    // ------------------------------------------------------------------

    private fun baixarArquivo(url: String, destino: File) {
        val pedido = Request.Builder().url(url)
            .header("User-Agent", "Bastidor-Android")
            .build()
        try {
            http.newCall(pedido).execute().use { resposta ->
                if (!resposta.isSuccessful) throw IllegalStateException("http")
                val corpo = resposta.body ?: throw IllegalStateException("vazio")
                destino.outputStream().use { saida ->
                    corpo.byteStream().copyTo(saida)
                }
            }
        } catch (e: Exception) {
            destino.delete()
            throw IllegalStateException(
                "O download da versão nova falhou no meio. Nada mudou; " +
                    "confere a internet e tenta de novo."
            )
        }
    }

    private fun baixarTexto(url: String): String {
        val pedido = Request.Builder().url(url)
            .header("User-Agent", "Bastidor-Android")
            .build()
        try {
            http.newCall(pedido).execute().use { resposta ->
                if (!resposta.isSuccessful) throw IllegalStateException("http")
                return resposta.body?.string()
                    ?: throw IllegalStateException("vazio")
            }
        } catch (e: Exception) {
            throw IllegalStateException(
                "Não consegui baixar as somas de verificação da " +
                    "release. Nada mudou; tenta de novo daqui a pouco."
            )
        }
    }

    /** Acha a linha "hash  nome" do arquivo no SHA256SUMS.txt. */
    private fun somaDoArquivo(somas: String, nomeDoArquivo: String): String? {
        for (linha in somas.lineSequence()) {
            val partes = linha.trim().split(Regex("\\s+"))
            if (partes.size == 2 &&
                partes[1].removePrefix("*") == nomeDoArquivo
            ) {
                return partes[0]
            }
        }
        return null
    }

    private fun calcularSha256(arquivo: File): String {
        val resumo = MessageDigest.getInstance("SHA-256")
        arquivo.inputStream().use { entrada ->
            val bloco = ByteArray(64 * 1024)
            while (true) {
                val lidos = entrada.read(bloco)
                if (lidos <= 0) break
                resumo.update(bloco, 0, lidos)
            }
        }
        return resumo.digest().joinToString("") { "%02x".format(it) }
    }

    private fun ehVersaoValida(versao: String): Boolean =
        versao.matches(Regex("""\d+\.\d+\.\d+"""))

    /** Compara X.Y.Z número a número: positivo se a primeira é maior. */
    private fun compararVersoes(primeira: String, segunda: String): Int {
        val a = primeira.split(".").map { it.toIntOrNull() ?: 0 }
        val b = segunda.split(".").map { it.toIntOrNull() ?: 0 }
        for (i in 0 until maxOf(a.size, b.size)) {
            val diferenca = (a.getOrElse(i) { 0 }) - (b.getOrElse(i) { 0 })
            if (diferenca != 0) return diferenca
        }
        return 0
    }
}
