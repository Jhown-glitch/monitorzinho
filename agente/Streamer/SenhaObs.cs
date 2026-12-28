using System.Text.Json;
using System.Text.Json.Nodes;
using Bastidor.Agente.Nucleo;

namespace Bastidor.Agente.Streamer;

/// <summary>
/// Senha do servidor WebSocket do OBS, guardada em arquivo local
/// (%AppData%\Bastidor\obs.json, ex.: {"senha":"..."}), fora do
/// repositório — igual aos tokens de pareamento. Quem edita é a janela
/// "Senha do OBS…" da bandeja; o módulo lê de novo a cada tentativa de
/// conexão, então salvar/limpar + forçar reconexão já vale na hora.
/// A senha nunca vai para o log.
/// </summary>
internal static class SenhaObs
{
    /// <summary>Senha salva, ou null se não houver (arquivo ausente/vazio).</summary>
    public static string? Ler()
    {
        try
        {
            if (!File.Exists(Configuracao.ArquivoDoObs)) return null;
            var json = JsonNode.Parse(File.ReadAllText(Configuracao.ArquivoDoObs))
                as JsonObject;
            var senha = json?["senha"] is JsonValue valor
                        && valor.TryGetValue<string>(out var texto)
                ? texto
                : null;
            return string.IsNullOrEmpty(senha) ? null : senha;
        }
        catch (Exception ex)
        {
            // Arquivo ilegível não pode derrubar o módulo: tenta sem senha
            // e o estado "erro" do OBS avisa para conferir na bandeja.
            Configuracao.RegistrarLog($"obs.json ilegível, tentando sem senha: {ex.Message}");
            return null;
        }
    }

    /// <summary>Grava a senha no arquivo local. False se não conseguiu gravar.</summary>
    public static bool Salvar(string senha)
    {
        try
        {
            var json = new JsonObject { ["senha"] = senha };
            File.WriteAllText(Configuracao.ArquivoDoObs,
                json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"não consegui gravar a senha do OBS: {ex.Message}");
            return false;
        }
    }

    /// <summary>Apaga a senha salva (volta a tentar conectar sem senha).</summary>
    public static bool Limpar()
    {
        try
        {
            if (File.Exists(Configuracao.ArquivoDoObs))
                File.Delete(Configuracao.ArquivoDoObs);
            return true;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"não consegui apagar a senha do OBS: {ex.Message}");
            return false;
        }
    }
}
