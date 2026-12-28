using Bastidor.Agente.Bandeja;

namespace Bastidor.Agente;

/// <summary>
/// Ponto de entrada do agente do Bastidor.
/// O programa não tem janela principal: ele mora na bandeja do Windows
/// (perto do relógio) e serve o aplicativo Android pela rede local.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Uma instância só: se já houver um Bastidor rodando, o segundo sai
        // em silêncio em vez de brigar pela porta 8766.
        using var mutex = new Mutex(true, "Bastidor.Agente.InstanciaUnica", out var souOPrimeiro);
        if (!souOPrimeiro) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new BandejaApp());
    }
}
