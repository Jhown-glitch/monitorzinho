namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Paleta "Noite calma": único lugar das cores do agente. Janelas da
/// bandeja, menu, ícone e a página de retorno do login do Spotify
/// (que mora na Mídia, por isso a paleta fica no Núcleo e não na
/// Bandeja) pegam as cores daqui — nenhum roxo ou hex solto no resto
/// do código.
///
/// Escura para não cegar à noite e sem brilho excessivo: fundo bem
/// escuro, superfícies um degrau acima e cores de estado em tons
/// suaves (pastel), que leem bem sobre o fundo sem gritar.
/// </summary>
internal static class Paleta
{
    /// <summary>Fundo das janelas.</summary>
    public static readonly Color Fundo = Color.FromArgb(0x10, 0x18, 0x20);

    /// <summary>Superfície/cartão: campos de texto, menu e ícone.</summary>
    public static readonly Color Superficie = Color.FromArgb(0x1C, 0x27, 0x33);

    /// <summary>Cor principal: destaque (o PIN), bordas e contornos.</summary>
    public static readonly Color Principal = Color.FromArgb(0x7F, 0xA8, 0xC9);

    /// <summary>Texto principal.</summary>
    public static readonly Color Texto = Color.FromArgb(0xE8, 0xEE, 0xF2);

    /// <summary>Texto secundário: detalhes e itens desativados.</summary>
    public static readonly Color TextoSecundario = Color.FromArgb(0xA7, 0xB6, 0xC2);

    /// <summary>Verde de "ligado/conectado".</summary>
    public static readonly Color Ligado = Color.FromArgb(0x8F, 0xC1, 0xA9);

    /// <summary>Vermelho suave de perigo (apagar, desconectar, revogar).</summary>
    public static readonly Color Perigo = Color.FromArgb(0xD2, 0x9A, 0x9A);

    /// <summary>Amarelo suave de aviso (vencido, não conectado).</summary>
    public static readonly Color Aviso = Color.FromArgb(0xD8, 0xC5, 0x8F);

    /// <summary>Azul suave de informação (validade, atualização nova).</summary>
    public static readonly Color Informacao = Color.FromArgb(0x93, 0xB8, 0xD4);

    /// <summary>Fundo do botão principal/ativo (Salvar, Liberar agora…).</summary>
    public static readonly Color BotaoAtivo = Color.FromArgb(0x3E, 0x6B, 0x8F);

    /// <summary>
    /// Fundo do botão secundário/inativo. Hoje é o mesmo tom da
    /// superfície; fica separado para poder divergir sem caçar usos.
    /// </summary>
    public static readonly Color BotaoInativo = Color.FromArgb(0x1C, 0x27, 0x33);

    /// <summary>
    /// A cor em "#RRGGBB", para a página HTML de retorno do Spotify
    /// usar a mesma paleta sem repetir hex fora daqui.
    /// </summary>
    public static string Hex(Color cor) => $"#{cor.R:X2}{cor.G:X2}{cor.B:X2}";
}
