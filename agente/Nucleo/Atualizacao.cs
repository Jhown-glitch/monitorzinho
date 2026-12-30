using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Atualização automática do agente, do jeito combinado com o Davi:
/// confere a release mais nova do repositório oficial ao abrir e a cada
/// 6 horas (mais a verificação manual no menu). O comportamento ao
/// achar versão nova é escolha dele na janela do agente: avisar e
/// esperar o clique (padrão) ou atualizar sozinho. O arquivo baixado
/// só vale se o SHA-256 conferir com o SHA256SUMS.txt publicado na
/// mesma release, e antes de trocar o executável atual é guardado como
/// backup em %AppData%\Bastidor\backup, para voltar uma versão se a
/// nova der problema (botão na janela do agente).
/// </summary>
internal static class Atualizacao
{
    /// <summary>Repositório oficial: o único de onde aceitamos arquivo.</summary>
    private const string Repositorio = "Jhown-glitch/monitorzinho";

    private const string UrlUltimaRelease =
        $"https://api.github.com/repos/{Repositorio}/releases/latest";

    /// <summary>Os arquivos da release moram neste prefixo, e só nele.</summary>
    private const string PrefixoDosArquivos =
        $"https://github.com/{Repositorio}/releases/download/";

    /// <summary>Argumento da instância nova após a troca: esperar o mutex.</summary>
    public const string ArgumentoAposAtualizacao = "--apos-atualizacao";

    /// <summary>De quanto em quanto tempo conferir sozinho.</summary>
    public static readonly TimeSpan IntervaloDeConferencia = TimeSpan.FromHours(6);

    private static readonly HttpClient Http = CriarHttp();

    /// <summary>O que a release mais nova oferece, quando é mais nova que nós.</summary>
    internal sealed record Disponivel(
        Version Versao, string UrlDoExe, string UrlDasSomas);

    private static HttpClient CriarHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        // A API do GitHub exige User-Agent; o nosso diz quem somos.
        http.DefaultRequestHeaders.UserAgent.ParseAdd(
            $"Bastidor-Agente/{Configuracao.VersaoAgente}");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return http;
    }

    /// <summary>
    /// Pergunta ao GitHub qual é a release mais nova. Devolve a
    /// atualização quando ela é mais nova que a versão rodando, e nulo
    /// quando já estamos na mais recente (ou ainda não há release).
    /// Falha de rede vira exceção com mensagem em português simples.
    /// </summary>
    public static async Task<Disponivel?> VerificarAsync()
    {
        HttpResponseMessage resposta;
        try
        {
            resposta = await Http.GetAsync(UrlUltimaRelease);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"atualização: sem rede para conferir ({ex.Message})");
            throw new InvalidOperationException(
                "Não consegui falar com o GitHub para conferir atualizações. " +
                "Confere a internet e tenta de novo.");
        }

        using (resposta)
        {
            // 404 = nenhuma release publicada ainda: estamos em dia.
            if (resposta.StatusCode == System.Net.HttpStatusCode.NotFound)
                return null;
            if (!resposta.IsSuccessStatusCode)
            {
                Configuracao.RegistrarLog(
                    $"atualização: GitHub respondeu {(int)resposta.StatusCode}");
                throw new InvalidOperationException(
                    "O GitHub não respondeu direito ao conferir atualizações. " +
                    "Tenta de novo daqui a pouco.");
            }

            var texto = await resposta.Content.ReadAsStringAsync();
            return InterpretarRelease(texto);
        }
    }

    /// <summary>Lê o JSON da release e decide se ela é atualização para nós.</summary>
    private static Disponivel? InterpretarRelease(string texto)
    {
        try
        {
            using var documento = JsonDocument.Parse(texto);
            var raiz = documento.RootElement;

            var tag = raiz.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var versaoNova))
            {
                Configuracao.RegistrarLog($"atualização: tag estranha '{tag}', ignorando");
                return null;
            }

            var versaoAtual = Version.Parse(Configuracao.VersaoAgente);
            if (versaoNova <= versaoAtual)
                return null;

            string? urlDoExe = null;
            string? urlDasSomas = null;
            foreach (var arquivo in raiz.GetProperty("assets").EnumerateArray())
            {
                var nome = arquivo.GetProperty("name").GetString();
                var url = arquivo.GetProperty("browser_download_url").GetString();
                if (url is null || !url.StartsWith(PrefixoDosArquivos, StringComparison.Ordinal))
                    continue; // arquivo fora do repositório oficial não entra
                if (nome == "Bastidor.exe") urlDoExe = url;
                else if (nome == "SHA256SUMS.txt") urlDasSomas = url;
            }

            if (urlDoExe is null || urlDasSomas is null)
            {
                Configuracao.RegistrarLog(
                    $"atualização: release {versaoNova} sem Bastidor.exe/SHA256SUMS.txt");
                return null;
            }

            return new Disponivel(versaoNova, urlDoExe, urlDasSomas);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException
                                       or InvalidOperationException)
        {
            Configuracao.RegistrarLog($"atualização: resposta do GitHub ilegível ({ex.Message})");
            throw new InvalidOperationException(
                "A resposta do GitHub veio estranha ao conferir atualizações. " +
                "Tenta de novo daqui a pouco.");
        }
    }

    /// <summary>
    /// Baixa a versão nova para uma pasta temporária, confere o SHA-256
    /// e troca o executável atual pelo novo, relançando o agente.
    /// Quem chama deve encerrar esta instância logo depois do sucesso.
    /// Qualquer falha deixa o executável atual intacto (rollback).
    /// </summary>
    public static async Task BaixarEAplicarAsync(Disponivel atualizacao)
    {
        var pastaTemporaria = Path.Combine(
            Path.GetTempPath(), $"Bastidor-atualizacao-{atualizacao.Versao}");
        Directory.CreateDirectory(pastaTemporaria);
        var exeBaixado = Path.Combine(pastaTemporaria, "Bastidor.exe.novo");

        Configuracao.RegistrarLog(
            $"atualização: baixando a versão {atualizacao.Versao}…");
        await BaixarArquivoAsync(atualizacao.UrlDoExe, exeBaixado);
        var somas = await BaixarTextoAsync(atualizacao.UrlDasSomas);

        var somaEsperada = SomaDoArquivo(somas, "Bastidor.exe");
        var somaBaixada = await CalcularSha256Async(exeBaixado);
        if (somaEsperada is null ||
            !string.Equals(somaEsperada, somaBaixada, StringComparison.OrdinalIgnoreCase))
        {
            Configuracao.RegistrarLog(
                "atualização: SHA-256 não conferiu; arquivo descartado");
            try { File.Delete(exeBaixado); } catch { /* temporário, o Windows limpa */ }
            throw new InvalidOperationException(
                "O arquivo baixado não conferiu com a soma de verificação " +
                "da release, então foi descartado e nada mudou. " +
                "Tenta atualizar de novo.");
        }

        // Backup antes da troca: se a versão nova der problema, o botão
        // "Restaurar versão anterior" da janela volta esta daqui.
        GuardarBackupDaVersaoAtual();

        TrocarExecutavel(exeBaixado);
        Configuracao.RegistrarLog(
            $"atualização: versão {atualizacao.Versao} no lugar; relançando");
    }

    /// <summary>O backup guardado: qual versão é e quando foi guardado.</summary>
    internal sealed record BackupGuardado(string Versao, DateTime GuardadoEm);

    private static string ArquivoDoBackup =>
        Path.Combine(Configuracao.PastaDeBackup, "Bastidor-anterior.exe");

    private static string ArquivoDeInfoDoBackup =>
        Path.Combine(Configuracao.PastaDeBackup, "backup.json");

    /// <summary>
    /// Copia o executável atual para %AppData%\Bastidor\backup antes de
    /// atualizar. Guarda um backup só (o executável é grande): o novo
    /// substitui o anterior. Se não conseguir guardar, a atualização
    /// para aqui — trocar sem rede de segurança não é o combinado.
    /// </summary>
    private static void GuardarBackupDaVersaoAtual()
    {
        var exeAtual = Environment.ProcessPath
            ?? throw new InvalidOperationException(
                "Não consegui descobrir onde o Bastidor está instalado " +
                "para guardar o backup. Nada mudou.");
        try
        {
            Directory.CreateDirectory(Configuracao.PastaDeBackup);
            // Copiar o próprio exe rodando é permitido pelo Windows;
            // grava primeiro num nome temporário e só então promove,
            // para uma cópia interrompida não virar backup quebrado.
            var temporario = ArquivoDoBackup + ".tmp";
            File.Copy(exeAtual, temporario, overwrite: true);
            File.Move(temporario, ArquivoDoBackup, overwrite: true);
            var info = new BackupGuardado(
                Configuracao.VersaoAgente, DateTime.Now);
            File.WriteAllText(ArquivoDeInfoDoBackup,
                JsonSerializer.Serialize(info,
                    new JsonSerializerOptions { WriteIndented = true }));
            Configuracao.RegistrarLog(
                $"atualização: backup da versão {info.Versao} guardado");
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"atualização: backup falhou ({ex})");
            throw new InvalidOperationException(
                "Não consegui guardar o backup da versão atual, então " +
                "não atualizei nada. Confere o espaço livre em disco; " +
                "detalhes no log: " + Configuracao.ArquivoDeLog);
        }
    }

    /// <summary>
    /// O backup disponível para restaurar, ou nulo se nunca houve uma
    /// atualização com backup (ou se o arquivo sumiu).
    /// </summary>
    public static BackupGuardado? InfoDoBackup()
    {
        try
        {
            if (!File.Exists(ArquivoDoBackup) ||
                !File.Exists(ArquivoDeInfoDoBackup))
                return null;
            return JsonSerializer.Deserialize<BackupGuardado>(
                File.ReadAllText(ArquivoDeInfoDoBackup));
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"backup ilegível: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Volta o executável do backup para o lugar do atual e relança.
    /// Quem chama deve encerrar esta instância logo depois do sucesso,
    /// igual na atualização. O backup continua guardado depois de
    /// restaurar (restaurar de novo é inofensivo).
    /// </summary>
    public static void RestaurarBackup()
    {
        var info = InfoDoBackup()
            ?? throw new InvalidOperationException(
                "Não há backup de versão anterior guardado neste PC.");
        Configuracao.RegistrarLog(
            $"restaurando o backup da versão {info.Versao}…");
        // A mesma troca da atualização, só muda de onde vem o arquivo.
        TrocarExecutavel(ArquivoDoBackup);
        Configuracao.RegistrarLog(
            $"backup da versão {info.Versao} no lugar; relançando");
    }

    /// <summary>
    /// A troca em si: o exe atual vira ".anterior" (reserva para voltar
    /// atrás), o novo entra no lugar e é lançado. Se algo falhar no
    /// meio, o anterior volta para o lugar e é relançado.
    /// </summary>
    private static void TrocarExecutavel(string exeBaixado)
    {
        var exeAtual = Environment.ProcessPath
            ?? throw new InvalidOperationException(
                "Não consegui descobrir onde o Bastidor está instalado " +
                "para atualizar. Baixa a versão nova pelo GitHub.");
        var exeAnterior = exeAtual + ".anterior";
        var pasta = Path.GetDirectoryName(exeAtual)!;
        var exeNovoNoLugar = Path.Combine(pasta, "Bastidor.exe.novo");

        try
        {
            // Primeiro traz o novo para a mesma pasta: renomear dentro da
            // mesma pasta é instantâneo e não deixa meio arquivo.
            File.Copy(exeBaixado, exeNovoNoLugar, overwrite: true);

            if (File.Exists(exeAnterior)) File.Delete(exeAnterior);
            File.Move(exeAtual, exeAnterior);
            try
            {
                File.Move(exeNovoNoLugar, exeAtual);
            }
            catch
            {
                // Volta o anterior para o lugar antes de desistir.
                File.Move(exeAnterior, exeAtual);
                throw;
            }

            // Lança a versão nova; ela espera o mutex desta instância
            // liberar (ver Program.cs) em vez de sair em silêncio.
            Process.Start(new ProcessStartInfo
            {
                FileName = exeAtual,
                Arguments = ArgumentoAposAtualizacao,
                WorkingDirectory = pasta,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"atualização: troca falhou ({ex})");
            try { if (File.Exists(exeNovoNoLugar)) File.Delete(exeNovoNoLugar); }
            catch { /* sobra inofensiva, a próxima tentativa sobrescreve */ }
            throw new InvalidOperationException(
                "Não consegui trocar o programa, e a versão atual " +
                "continua no lugar. Detalhes no log: " +
                Configuracao.ArquivoDeLog);
        }
    }

    /// <summary>
    /// Apaga a reserva ".anterior" de uma atualização que já provou que
    /// abre: chamado na subida do agente, depois de tudo no ar. Não é o
    /// backup de %AppData%\Bastidor\backup — esse fica, para o botão de
    /// restaurar da janela continuar valendo depois da troca.
    /// </summary>
    public static void LimparReservaAnterior()
    {
        try
        {
            var exeAtual = Environment.ProcessPath;
            if (exeAtual is null) return;
            var exeAnterior = exeAtual + ".anterior";
            if (File.Exists(exeAnterior)) File.Delete(exeAnterior);
        }
        catch
        {
            // Reserva esquecida não atrapalha nada.
        }
    }

    private static async Task BaixarArquivoAsync(string url, string destino)
    {
        try
        {
            using var resposta = await Http.GetAsync(
                url, HttpCompletionOption.ResponseHeadersRead);
            resposta.EnsureSuccessStatusCode();
            await using var origem = await resposta.Content.ReadAsStreamAsync();
            await using var arquivo = File.Create(destino);
            await origem.CopyToAsync(arquivo);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"atualização: download falhou ({ex.Message})");
            throw new InvalidOperationException(
                "O download da versão nova falhou no meio. Nada mudou; " +
                "confere a internet e tenta de novo.");
        }
    }

    private static async Task<string> BaixarTextoAsync(string url)
    {
        try
        {
            return await Http.GetStringAsync(url);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"atualização: somas não baixaram ({ex.Message})");
            throw new InvalidOperationException(
                "Não consegui baixar as somas de verificação da release. " +
                "Nada mudou; tenta de novo daqui a pouco.");
        }
    }

    /// <summary>Acha a linha "hash  nome" do arquivo no SHA256SUMS.txt.</summary>
    private static string? SomaDoArquivo(string somas, string nomeDoArquivo)
    {
        foreach (var linha in somas.Split('\n'))
        {
            var partes = linha.Trim().Split(
                new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length == 2 &&
                partes[1].TrimStart('*') == nomeDoArquivo)
                return partes[0];
        }
        return null;
    }

    private static async Task<string> CalcularSha256Async(string caminho)
    {
        await using var arquivo = File.OpenRead(caminho);
        var hash = await SHA256.HashDataAsync(arquivo);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
