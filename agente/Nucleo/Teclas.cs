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

    /// <summary>
    /// Aperta uma combinação pelo scan code: segura o Alt (se pedido),
    /// aperta a tecla pelo tempo pedido e solta tudo na ordem inversa.
    /// É o jeito dos botões do kit completo do ETS2 (Alt+tecla, para
    /// não brigar com as teclas que o jogo já usa). Setas do teclado
    /// são teclas "estendidas": sem a bandeira própria, o jogo pode
    /// confundir com o teclado numérico.
    /// </summary>
    public static void ApertarCombinacaoComScanCode(
        bool comAlt, byte tecla, int segurarMs, bool estendida = false)
    {
        const byte alt = 0x12; // VK_MENU
        const uint teclaEstendida = 0x0001;
        const uint soltar = 0x0002;
        var scanAlt = (byte)MapVirtualKey(alt, 0);
        var scanTecla = (byte)MapVirtualKey(tecla, 0);
        var bandeiraTecla = estendida ? teclaEstendida : 0u;
        try
        {
            if (comAlt)
            {
                keybd_event(alt, scanAlt, 0, UIntPtr.Zero);
                Thread.Sleep(30);
            }
            keybd_event(tecla, scanTecla, bandeiraTecla, UIntPtr.Zero);
            Thread.Sleep(segurarMs);
        }
        finally
        {
            // Solta sempre, mesmo se algo falhar no meio: Alt preso
            // no Windows atrapalharia o Davi fora do jogo.
            keybd_event(tecla, scanTecla, bandeiraTecla | soltar, UIntPtr.Zero);
            if (comAlt)
                keybd_event(alt, scanAlt, soltar, UIntPtr.Zero);
        }
    }

    /// <summary>
    /// Abaixa uma combinação (Alt opcional + tecla) e NÃO solta: é o
    /// botão de segurar do Gaming (buzina, freio do reboque...), que
    /// fica apertado enquanto o dedo estiver no celular. Quem chama
    /// é responsável por soltar com SoltarCombinacaoComScanCode —
    /// o ModuloEts2 garante a soltura (soltar no app, desconexão,
    /// perda de foco do jogo ou teto de tempo).
    /// </summary>
    public static void PressionarCombinacaoComScanCode(
        bool comAlt, byte tecla, bool estendida = false)
    {
        const byte alt = 0x12; // VK_MENU
        const uint teclaEstendida = 0x0001;
        if (comAlt)
        {
            keybd_event(alt, (byte)MapVirtualKey(alt, 0), 0, UIntPtr.Zero);
            Thread.Sleep(30);
        }
        keybd_event(tecla, (byte)MapVirtualKey(tecla, 0),
            estendida ? teclaEstendida : 0u, UIntPtr.Zero);
    }

    /// <summary>
    /// Solta uma combinação abaixada por
    /// PressionarCombinacaoComScanCode, na ordem inversa (tecla,
    /// depois Alt). Soltar tecla que já está solta é inofensivo.
    /// </summary>
    public static void SoltarCombinacaoComScanCode(
        bool comAlt, byte tecla, bool estendida = false)
    {
        const byte alt = 0x12; // VK_MENU
        const uint teclaEstendida = 0x0001;
        const uint soltar = 0x0002;
        keybd_event(tecla, (byte)MapVirtualKey(tecla, 0),
            (estendida ? teclaEstendida : 0u) | soltar, UIntPtr.Zero);
        if (comAlt)
            keybd_event(alt, (byte)MapVirtualKey(alt, 0), soltar, UIntPtr.Zero);
    }

    /// <summary>
    /// Solta só o Alt, sem mexer na tecla segurada junto dele. Serve
    /// para um toque comum não virar Alt+tecla enquanto o freio do
    /// reboque (Alt+T) está segurado.
    /// </summary>
    public static void SoltarAlt()
    {
        const byte alt = 0x12; // VK_MENU
        const uint soltar = 0x0002;
        keybd_event(alt, (byte)MapVirtualKey(alt, 0), soltar, UIntPtr.Zero);
    }

    /// <summary>Reaperta só o Alt (par do SoltarAlt).</summary>
    public static void PressionarAlt()
    {
        const byte alt = 0x12; // VK_MENU
        keybd_event(alt, (byte)MapVirtualKey(alt, 0), 0, UIntPtr.Zero);
        Thread.Sleep(30);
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
