using Bastidor.Agente.Bandeja;
using Bastidor.Agente.Nucleo;

namespace Bastidor.Agente;

/// <summary>
/// Ponto de entrada do agente do Bastidor.
/// O programa não tem janela principal: ele mora na bandeja do Windows
/// (perto do relógio) e serve o aplicativo Android pela rede local.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Cópia elevada da liberação de rede (ver LiberacaoDeRede): roda
        // só os comandos de liberação e encerra. Vem antes do mutex
        // porque a instância normal, que pediu a liberação, está rodando.
        if (args.Length > 0 && args[0] == LiberacaoDeRede.Argumento)
            return LiberacaoDeRede.ExecutarElevado(args.Length > 1 ? args[1] : null);

        // Uma instância só: se já houver um Bastidor rodando, o segundo sai
        // em silêncio em vez de brigar pela porta 8766.
        using var mutex = new Mutex(true, "Bastidor.Agente.InstanciaUnica", out var souOPrimeiro);
        if (!souOPrimeiro)
        {
            // Exceção: a instância nova lançada pela atualização automática
            // espera a antiga encerrar e liberar o mutex, em vez de sair.
            var aposAtualizacao = args.Contains(Atualizacao.ArgumentoAposAtualizacao);
            if (!aposAtualizacao || !mutex.WaitOne(TimeSpan.FromSeconds(30)))
                return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new BandejaApp());
        return 0;
    }
}
