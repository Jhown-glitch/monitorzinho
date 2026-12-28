using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Liberação da rede na primeira execução, sem passos manuais.
///
/// Escutar em http://+:8766/ exige uma reserva de URL no Windows e a
/// porta precisa de regra de entrada no firewall (rede Particular).
/// As duas coisas pedem administrador, então o fluxo é:
///   1. A instância normal mostra a janela explicando e só eleva se o
///      usuário clicar em "Liberar agora" (nunca sem clique explícito).
///   2. Ela relança a si mesma elevada (UAC) com --liberar-rede; essa
///      cópia roda só os dois comandos netsh, registra no log e encerra.
///   3. A instância normal percebe o sucesso tentando escutar na rede
///      de novo (ver ServidorWebSocket.TentarPromoverParaRede), sem o
///      usuário precisar fechar e abrir nada.
/// </summary>
internal static class LiberacaoDeRede
{
    /// <summary>Argumento interno da cópia elevada; não é para o usuário digitar.</summary>
    public const string Argumento = "--liberar-rede";

    public enum ResultadoDoPedido
    {
        /// <summary>Cópia elevada lançada; acompanhar o processo devolvido.</summary>
        Lancado,
        /// <summary>Usuário recusou o UAC (ou fechou a janela dele).</summary>
        Recusado,
        /// <summary>Não deu nem para lançar a cópia elevada.</summary>
        Falhou,
    }

    /// <summary>
    /// Relança o próprio executável elevado, só para liberar a rede.
    /// O nome do usuário atual vai junto porque a reserva de URL é para
    /// ele — a cópia elevada pode estar rodando como outra conta admin.
    /// </summary>
    public static (ResultadoDoPedido Resultado, Process? Processo) Solicitar()
    {
        var executavel = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executavel))
        {
            Configuracao.RegistrarLog("liberação de rede: caminho do executável desconhecido");
            return (ResultadoDoPedido.Falhou, null);
        }

        var usuario = WindowsIdentity.GetCurrent().Name;
        try
        {
            var processo = Process.Start(new ProcessStartInfo
            {
                FileName = executavel,
                Arguments = $"{Argumento} \"{usuario}\"",
                UseShellExecute = true,
                Verb = "runas", // dispara o UAC; recusar gera Win32Exception 1223
            });
            Configuracao.RegistrarLog(
                $"liberação de rede solicitada para o usuário {usuario}");
            return (ResultadoDoPedido.Lancado, processo);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Configuracao.RegistrarLog("liberação de rede recusada no UAC");
            return (ResultadoDoPedido.Recusado, null);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"liberação de rede não lançou: {ex.Message}");
            return (ResultadoDoPedido.Falhou, null);
        }
    }

    /// <summary>
    /// O que a cópia elevada faz: reserva de URL + regra de firewall,
    /// registra tudo no log e encerra. Não abre janela nem bandeja.
    /// Devolve 0 se as duas liberações deram certo.
    /// </summary>
    public static int ExecutarElevado(string? usuario)
    {
        // Sem usuário válido não inventa: reserva para quem está rodando.
        if (string.IsNullOrWhiteSpace(usuario) || usuario.Any(c => c is '"' or '\n' or '\r'))
            usuario = WindowsIdentity.GetCurrent().Name;

        var url = $"http://+:{Configuracao.Porta}/";
        var ok = true;

        // Apaga uma reserva anterior (se houver) para o add não falhar
        // com "já existe"; o resultado do delete não importa.
        RodarNetsh("http", "delete", "urlacl", $"url={url}");
        ok &= RodarNetsh("http", "add", "urlacl", $"url={url}", $"user={usuario}") == 0;

        // Mesma ideia no firewall: regra antiga sai, regra certa entra —
        // só rede Particular, só a porta do agente.
        RodarNetsh("advfirewall", "firewall", "delete", "rule", "name=Bastidor");
        ok &= RodarNetsh(
            "advfirewall", "firewall", "add", "rule",
            "name=Bastidor", "dir=in", "action=allow", "protocol=TCP",
            $"localport={Configuracao.Porta}", "profile=private") == 0;

        Configuracao.RegistrarLog(ok
            ? "liberação de rede concluída (reserva de URL + firewall Particular)"
            : "liberação de rede terminou com erro; ver linhas acima");
        return ok ? 0 : 1;
    }

    /// <summary>Roda um netsh escondido, espera terminar e registra o resultado.</summary>
    private static int RodarNetsh(params string[] argumentos)
    {
        try
        {
            var inicio = new ProcessStartInfo
            {
                FileName = "netsh.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var argumento in argumentos)
                inicio.ArgumentList.Add(argumento);

            using var processo = Process.Start(inicio);
            if (processo is null) return -1;
            var saida = processo.StandardOutput.ReadToEnd();
            var erro = processo.StandardError.ReadToEnd();
            processo.WaitForExit();

            var resumo = (saida + erro).Trim().Replace("\r\n", " | ").Replace('\n', ' ');
            if (resumo.Length > 300) resumo = resumo[..300] + "…";
            Configuracao.RegistrarLog(
                $"netsh {string.Join(' ', argumentos)} -> código {processo.ExitCode}" +
                (resumo.Length > 0 ? $": {resumo}" : ""));
            return processo.ExitCode;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog(
                $"netsh {string.Join(' ', argumentos)} falhou: {ex.Message}");
            return -1;
        }
    }
}
