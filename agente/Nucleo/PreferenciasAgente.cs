using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bastidor.Agente.Nucleo;

/// <summary>Como a atualização automática se comporta ao achar versão nova.</summary>
internal enum ComportamentoAtualizacao
{
    /// <summary>Avisa na bandeja e espera o clique (padrão desde a v0.4.0).</summary>
    AvisarEEsperarClique,

    /// <summary>Baixa, troca e reinicia sozinho, só avisando pelo balão.</summary>
    AtualizarSozinho,
}

/// <summary>
/// Preferências do agente, editadas na janela principal e guardadas em
/// %AppData%\Bastidor\preferencias.json (fora do repositório, como os
/// tokens e a senha do OBS). Arquivo ausente ou ilegível = padrões:
/// janela abre na primeira inicialização, X minimiza para a bandeja e
/// atualização avisa e espera o clique.
/// </summary>
internal sealed class PreferenciasAgente
{
    /// <summary>Abrir a janela principal toda vez que o agente iniciar.</summary>
    public bool AbrirJanelaAoIniciar { get; set; }

    /// <summary>
    /// A janela principal já foi mostrada alguma vez. Na primeira
    /// inicialização ela abre na tela mesmo com
    /// <see cref="AbrirJanelaAoIniciar"/> desligado, para quem acabou
    /// de executar o programa ver o agente existir.
    /// </summary>
    public bool JanelaJaMostrada { get; set; }

    /// <summary>
    /// true: o X da janela principal minimiza para a bandeja (padrão).
    /// false: o X encerra o Bastidor de verdade.
    /// </summary>
    public bool FecharMinimizaParaBandeja { get; set; } = true;

    /// <summary>Avisar e esperar clique (padrão) ou atualizar sozinho.</summary>
    public ComportamentoAtualizacao Atualizacao { get; set; } =
        ComportamentoAtualizacao.AvisarEEsperarClique;

    /// <summary>Lê as preferências salvas; qualquer problema devolve os padrões.</summary>
    public static PreferenciasAgente Carregar()
    {
        try
        {
            if (!File.Exists(Configuracao.ArquivoDePreferencias))
                return new PreferenciasAgente();
            var json = JsonNode.Parse(
                File.ReadAllText(Configuracao.ArquivoDePreferencias)) as JsonObject;
            if (json is null) return new PreferenciasAgente();

            var preferencias = new PreferenciasAgente
            {
                AbrirJanelaAoIniciar = LerBool(json, "abrirJanelaAoIniciar", false),
                JanelaJaMostrada = LerBool(json, "janelaJaMostrada", false),
                FecharMinimizaParaBandeja =
                    LerBool(json, "fecharMinimizaParaBandeja", true),
            };
            if (json["atualizacao"] is JsonValue valor &&
                valor.TryGetValue<string>(out var texto) &&
                texto == "sozinho")
                preferencias.Atualizacao = ComportamentoAtualizacao.AtualizarSozinho;
            return preferencias;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog(
                $"preferencias.json ilegível, usando padrões: {ex.Message}");
            return new PreferenciasAgente();
        }
    }

    /// <summary>Grava as preferências. False se não conseguiu gravar.</summary>
    public bool Salvar()
    {
        try
        {
            var json = new JsonObject
            {
                ["abrirJanelaAoIniciar"] = AbrirJanelaAoIniciar,
                ["janelaJaMostrada"] = JanelaJaMostrada,
                ["fecharMinimizaParaBandeja"] = FecharMinimizaParaBandeja,
                ["atualizacao"] =
                    Atualizacao == ComportamentoAtualizacao.AtualizarSozinho
                        ? "sozinho"
                        : "avisar",
            };
            File.WriteAllText(Configuracao.ArquivoDePreferencias,
                json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog(
                $"não consegui gravar preferencias.json: {ex.Message}");
            return false;
        }
    }

    private static bool LerBool(JsonObject json, string chave, bool padrao) =>
        json[chave] is JsonValue valor && valor.TryGetValue<bool>(out var lido)
            ? lido
            : padrao;
}
