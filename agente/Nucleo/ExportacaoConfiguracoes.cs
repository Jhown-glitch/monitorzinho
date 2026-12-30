using System.Text.Json;
using System.Text.Json.Nodes;
using Bastidor.Agente.Deck;
using Bastidor.Agente.Midia;

namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Exportar/importar as configurações do agente num arquivo JSON único
/// e legível (v0.8.0), para guardar uma cópia ou levar para outro PC
/// depois de formatar.
///
/// O que vai no arquivo:
/// - aparelhos pareados, COM os tokens (é o que faz a cópia valer:
///   importar em outro PC mantém os aparelhos pareados, sem PIN de
///   novo). Por isso o arquivo é sensível: quem tiver ele entra no
///   agente como se fosse um aparelho pareado. A janela avisa isso
///   antes de exportar, e o próprio arquivo carrega o aviso.
/// - grade do Deck (atalhos completos, com alvo e argumentos);
/// - preferências da janela/atualização;
/// - Client ID do Spotify (não é segredo; aparece na janela dele).
///
/// O que fica de fora, de propósito:
/// - senha do OBS: é segredo que ele sabe e redigita em segundos na
///   janela "Senha do OBS…"; não precisa viajar num arquivo legível.
/// - autorização do Spotify: fica cifrada com DPAPI neste PC/usuário
///   e não abriria em outro lugar; importar pede conectar de novo.
///
/// Importar valida tudo antes de tocar em qualquer coisa e guarda uma
/// cópia dos arquivos atuais em
/// %AppData%\Bastidor\backup-configuracoes\&lt;data-hora&gt; antes de
/// aplicar, para poder voltar atrás na mão se importar o arquivo errado.
/// </summary>
internal static class ExportacaoConfiguracoes
{
    private const string Formato = "bastidor-agente";
    private const int VersaoFormato = 1;

    /// <summary>Resumo do que foi importado + onde ficou o backup.</summary>
    internal sealed record ResultadoImportacao(string Resumo, string PastaBackup);

    /// <summary>
    /// Grava o arquivo de configurações em <paramref name="destino"/>.
    /// Devolve um resumo em português; lança InvalidOperationException
    /// com mensagem pronta para mostrar se não conseguir gravar.
    /// </summary>
    public static string Exportar(
        string destino, Pareamento pareamento, ModuloDeck deck,
        PreferenciasAgente preferencias, ContaSpotify spotify)
    {
        var aparelhos = new JsonArray();
        foreach (var aparelho in pareamento.Aparelhos)
        {
            aparelhos.Add(new JsonObject
            {
                ["nome"] = aparelho.Nome,
                ["token"] = aparelho.Token,
                ["pareadoEm"] = aparelho.PareadoEm.ToString("yyyy-MM-dd HH:mm:ss"),
            });
        }

        var atalhos = new JsonArray();
        foreach (var atalho in deck.Atalhos)
        {
            atalhos.Add(new JsonObject
            {
                ["id"] = atalho.Id,
                ["nome"] = atalho.Nome,
                ["icone"] = atalho.Icone,
                ["grupo"] = atalho.Grupo,
                ["tipo"] = atalho.Tipo,
                ["alvo"] = atalho.Alvo,
                ["argumentos"] = atalho.Argumentos,
            });
        }

        var json = new JsonObject
        {
            ["formato"] = Formato,
            ["versaoFormato"] = VersaoFormato,
            ["exportadoEm"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            ["versaoAgente"] = Configuracao.VersaoAgente,
            ["pc"] = Configuracao.NomeDoPc,
            ["avisos"] = new JsonArray
            {
                "Este arquivo contém os tokens dos aparelhos pareados: " +
                "guarde como uma senha e não compartilhe.",
                "A senha do OBS e a autorização do Spotify não vão " +
                "neste arquivo; depois de importar, informe a senha " +
                "do OBS e conecte o Spotify de novo, se usar.",
            },
            ["aparelhos"] = aparelhos,
            ["deck"] = atalhos,
            ["preferencias"] = new JsonObject
            {
                ["abrirJanelaAoIniciar"] = preferencias.AbrirJanelaAoIniciar,
                ["fecharMinimizaParaBandeja"] =
                    preferencias.FecharMinimizaParaBandeja,
                ["atualizacao"] =
                    preferencias.Atualizacao ==
                        ComportamentoAtualizacao.AtualizarSozinho
                        ? "sozinho"
                        : "avisar",
            },
            ["spotify"] = new JsonObject
            {
                ["clientId"] = spotify.ClientId ?? "",
            },
        };

        try
        {
            File.WriteAllText(destino, json.ToJsonString(
                new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"exportar configurações falhou: {ex.Message}");
            throw new InvalidOperationException(
                "Não consegui gravar o arquivo de configurações nesse lugar. " +
                "Escolhe outra pasta e tenta de novo.");
        }

        Configuracao.RegistrarLog(
            $"configurações exportadas ({aparelhos.Count} aparelho(s), " +
            $"{atalhos.Count} atalho(s) do Deck)");
        return $"{aparelhos.Count} aparelho(s) pareado(s) e " +
               $"{atalhos.Count} atalho(s) do Deck";
    }

    /// <summary>
    /// Lê, valida e aplica um arquivo exportado. Seções ausentes não
    /// mexem no que já existe. Antes de aplicar, copia os arquivos
    /// atuais para a pasta de backup. Lança InvalidOperationException
    /// com mensagem pronta para mostrar se o arquivo não servir —
    /// nesse caso nada é alterado.
    /// </summary>
    public static ResultadoImportacao Importar(
        string origem, Pareamento pareamento, ModuloDeck deck,
        PreferenciasAgente preferencias, ContaSpotify spotify)
    {
        JsonObject json;
        try
        {
            json = JsonNode.Parse(File.ReadAllText(origem)) as JsonObject
                   ?? throw new InvalidOperationException(
                       "Esse arquivo não é uma exportação do Bastidor.");
        }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"importar: arquivo ilegível: {ex.Message}");
            throw new InvalidOperationException(
                "Não consegui ler esse arquivo. Confere se é o arquivo " +
                "de configurações exportado pelo Bastidor.");
        }

        if (Texto(json, "formato", 40) != Formato)
            throw new InvalidOperationException(
                "Esse arquivo não é uma exportação do agente do Bastidor " +
                "(pode ser a do aplicativo do celular).");
        var versaoFormato = json["versaoFormato"] is JsonValue valorVersao
                            && valorVersao.TryGetValue<int>(out var versao)
            ? versao
            : 0;
        if (versaoFormato != VersaoFormato)
            throw new InvalidOperationException(
                "Esse arquivo foi exportado por uma versão diferente do " +
                "Bastidor e este agente não sabe importar ele.");

        // Valida tudo primeiro; só depois backup + aplicar.
        var aparelhos = LerAparelhos(json);
        var atalhos = LerDeck(json);
        var prefsImportadas = LerPreferencias(json);
        var clientIdSpotify = LerClientIdSpotify(json);
        if (aparelhos is null && atalhos is null &&
            prefsImportadas is null && clientIdSpotify is null)
            throw new InvalidOperationException(
                "O arquivo não traz nenhuma configuração para importar.");

        var pastaBackup = FazerBackupDosArquivosAtuais();
        var partes = new List<string>();

        if (aparelhos is not null)
        {
            pareamento.SubstituirAparelhos(aparelhos);
            partes.Add($"{aparelhos.Count} aparelho(s) pareado(s)");
        }
        if (atalhos is not null)
        {
            deck.SubstituirAtalhos(atalhos);
            partes.Add($"{atalhos.Count} atalho(s) do Deck");
        }
        if (prefsImportadas is not null)
        {
            preferencias.AbrirJanelaAoIniciar =
                prefsImportadas.Value.AbrirJanelaAoIniciar;
            preferencias.FecharMinimizaParaBandeja =
                prefsImportadas.Value.FecharMinimizaParaBandeja;
            preferencias.Atualizacao = prefsImportadas.Value.Atualizacao;
            preferencias.Salvar();
            partes.Add("preferências da janela e da atualização");
        }
        if (clientIdSpotify is not null &&
            !string.Equals(clientIdSpotify, spotify.ClientId,
                StringComparison.Ordinal))
        {
            // Client ID diferente: a autorização guardada era do app
            // antigo; desconecta para ele conectar de novo já no novo.
            spotify.Desconectar();
            spotify.DefinirClientId(clientIdSpotify);
            partes.Add("Client ID do Spotify (conecte a conta de novo)");
        }

        Configuracao.RegistrarLog(
            $"configurações importadas: {string.Join(", ", partes)}; " +
            $"backup em {pastaBackup}");
        return new ResultadoImportacao(
            string.Join(", ", partes), pastaBackup);
    }

    // ------------------------------------------------------------------
    // Leitura validada de cada seção (null = seção ausente)
    // ------------------------------------------------------------------

    private static List<AparelhoPareado>? LerAparelhos(JsonObject json)
    {
        if (json["aparelhos"] is not JsonArray lista) return null;
        if (lista.Count > 50)
            throw new InvalidOperationException(
                "O arquivo traz aparelhos demais; não parece uma " +
                "exportação do Bastidor.");

        var aparelhos = new List<AparelhoPareado>();
        foreach (var item in lista)
        {
            if (item is not JsonObject objeto) continue;
            var nome = Texto(objeto, "nome", 80);
            var token = Texto(objeto, "token", 200);
            // Token curto demais não é token do Bastidor (são 32 bytes
            // aleatórios); linha assim é descartada, não importada.
            if (string.IsNullOrWhiteSpace(nome) || token is null ||
                token.Length < 20)
                continue;
            if (aparelhos.Any(a => string.Equals(
                    a.Nome, nome, StringComparison.OrdinalIgnoreCase)))
                continue;
            var pareadoEm = DateTime.TryParse(
                    Texto(objeto, "pareadoEm", 30), out var quando)
                ? quando
                : DateTime.Now;
            aparelhos.Add(new AparelhoPareado
            {
                Nome = nome,
                Token = token,
                PareadoEm = pareadoEm,
            });
        }
        return aparelhos;
    }

    private static List<Atalho>? LerDeck(JsonObject json)
    {
        if (json["deck"] is not JsonArray lista) return null;
        if (lista.Count > 200)
            throw new InvalidOperationException(
                "O arquivo traz atalhos demais; não parece uma " +
                "exportação do Bastidor.");

        var atalhos = new List<Atalho>();
        foreach (var item in lista)
        {
            if (item is not JsonObject objeto) continue;
            var id = Texto(objeto, "id", 60);
            var nome = Texto(objeto, "nome", 80);
            var tipo = Texto(objeto, "tipo", 20);
            var alvo = Texto(objeto, "alvo", 1000);
            if (string.IsNullOrWhiteSpace(id) ||
                string.IsNullOrWhiteSpace(nome) ||
                string.IsNullOrWhiteSpace(alvo) ||
                tipo is not ("programa" or "uri" or "tecla"))
                continue;
            if (atalhos.Any(a => a.Id == id)) continue;
            atalhos.Add(new Atalho
            {
                Id = id,
                Nome = nome,
                Icone = Texto(objeto, "icone", 40) ?? "",
                Grupo = Texto(objeto, "grupo", 60) ?? "",
                Tipo = tipo,
                Alvo = alvo,
                Argumentos = Texto(objeto, "argumentos", 1000) ?? "",
            });
        }
        // Deck vazio importado apagaria a grade sem ganho nenhum.
        return atalhos.Count > 0 ? atalhos : null;
    }

    private static (bool AbrirJanelaAoIniciar, bool FecharMinimizaParaBandeja,
        ComportamentoAtualizacao Atualizacao)? LerPreferencias(JsonObject json)
    {
        if (json["preferencias"] is not JsonObject objeto) return null;
        return (
            Bool(objeto, "abrirJanelaAoIniciar", false),
            Bool(objeto, "fecharMinimizaParaBandeja", true),
            Texto(objeto, "atualizacao", 20) == "sozinho"
                ? ComportamentoAtualizacao.AtualizarSozinho
                : ComportamentoAtualizacao.AvisarEEsperarClique);
    }

    private static string? LerClientIdSpotify(JsonObject json)
    {
        if (json["spotify"] is not JsonObject objeto) return null;
        var clientId = Texto(objeto, "clientId", 100)?.Trim();
        return string.IsNullOrWhiteSpace(clientId) ? null : clientId;
    }

    /// <summary>
    /// Copia os arquivos de configuração atuais para
    /// backup-configuracoes\&lt;data-hora&gt;, antes de importar por cima.
    /// Inclui obs.json/spotify.json na cópia local (não viajam na
    /// exportação, mas o backup local é para voltar atrás neste PC).
    /// </summary>
    private static string FazerBackupDosArquivosAtuais()
    {
        var pasta = Path.Combine(Configuracao.PastaDeDados,
            "backup-configuracoes",
            DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
        Directory.CreateDirectory(pasta);
        foreach (var arquivo in new[]
                 {
                     Configuracao.ArquivoDeAparelhos,
                     Configuracao.ArquivoDoDeck,
                     Configuracao.ArquivoDePreferencias,
                     Configuracao.ArquivoDoObs,
                     Configuracao.ArquivoDoSpotify,
                 })
        {
            if (File.Exists(arquivo))
                File.Copy(arquivo, Path.Combine(pasta, Path.GetFileName(arquivo)),
                    overwrite: true);
        }
        return pasta;
    }

    private static string? Texto(JsonObject json, string chave, int maximo) =>
        json[chave] is JsonValue valor &&
        valor.TryGetValue<string>(out var texto) &&
        texto.Length <= maximo
            ? texto
            : null;

    private static bool Bool(JsonObject json, string chave, bool padrao) =>
        json[chave] is JsonValue valor && valor.TryGetValue<bool>(out var lido)
            ? lido
            : padrao;
}
