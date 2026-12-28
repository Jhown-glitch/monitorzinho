using System.Runtime.InteropServices;

namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Aperta teclas pelo Windows (teclas de mídia e de volume).
/// É o mesmo truque que o monitorzinho antigo usava no PowerShell,
/// agora pela porta da frente do C#.
/// </summary>
internal static class Teclas
{
    // Códigos de tecla virtual do Windows.
    public const byte MediaProxima = 0xB0;
    public const byte MediaAnterior = 0xB1;
    public const byte MediaParar = 0xB2;
    public const byte MediaPlayPausa = 0xB3;
    public const byte VolumeMudo = 0xAD;
    public const byte VolumeMenos = 0xAE;
    public const byte VolumeMais = 0xAF;

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    /// <summary>Aperta e solta uma tecla uma vez.</summary>
    public static void Apertar(byte tecla)
    {
        const uint teclaEstendida = 0x0001;
        const uint soltar = 0x0002;
        keybd_event(tecla, 0, teclaEstendida, UIntPtr.Zero);
        Thread.Sleep(40);
        keybd_event(tecla, 0, teclaEstendida | soltar, UIntPtr.Zero);
    }

    /// <summary>
    /// Aperta uma tecla pelo scan code, segurando pelo tempo pedido.
    /// Jogo (ETS2, modo Gaming) lê o teclado pelo scan code/DirectInput
    /// e pode ignorar tecla virtual "pelada"; é o jeito que o
    /// monitorzinho antigo já usava nos botões do ETS2.
    /// </summary>
    public static void ApertarComScanCode(byte tecla, int segurarMs)
    {
        const uint soltar = 0x0002;
        var scan = (byte)MapVirtualKey(tecla, 0);
        keybd_event(tecla, scan, 0, UIntPtr.Zero);
        Thread.Sleep(segurarMs);
        keybd_event(tecla, scan, soltar, UIntPtr.Zero);
    }

    /// <summary>Aperta a mesma tecla várias vezes (volume, por exemplo).</summary>
    public static void ApertarVezes(byte tecla, int vezes)
    {
        for (var i = 0; i < vezes; i++)
        {
            Apertar(tecla);
            Thread.Sleep(30);
        }
    }
}
