using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bastidor.Agente.Nucleo;

namespace Bastidor.Agente.Deck;

/// <summary>Um botão da grade do deck.</summary>
internal sealed class Atalho
{
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Icone { get; set; } = "";
    public string Grupo { get; set; } = "";
    /// <summary>"programa" (abre executável/URI) ou "tecla" (tecla de mídia/volume).</summary>
    public string Tipo { get; set; } = "programa";
    /// <summary>Caminho do programa, URI (ex.: spotify:) ou nome da tecla.</summary>
    public string Alvo { get; set; } = "";
    public string Argumentos { get; set; } = "";
}

/// <summary>
/// Módulo do deck: grade de atalhos configurável em arquivo local
/// (%AppData%\Bastidor\deck.json). Na primeira vez, cria a grade padrão
/// com programas comuns e teclas de mídia. O app só recebe nome, ícone e
/// grupo de cada botão; o alvo fica no PC.
/// </summary>
internal sealed class ModuloDeck
{
    private readonly List<Atalho> _atalhos = new();

    public ModuloDeck()
    {
        CarregarOuCriarPadrao();
    }

    /// <summary>Cópia da grade atual, para exportar as configurações.</summary>
    public IReadOnlyList<Atalho> Atalhos => _atalhos.ToList();

    /// <summary>
    /// Substitui a grade inteira (importação de configurações, v0.8.0)
    /// e grava no deck.json, igual à grade criada na primeira vez.
    /// </summary>
    public void SubstituirAtalhos(List<Atalho> novos)
    {
        _atalhos.Clear();
        _atalhos.AddRange(novos);
        try
        {
            File.WriteAllText(Configuracao.ArquivoDoDeck,
                JsonSerializer.Serialize(_atalhos,
                    new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog(
                $"não consegui gravar deck.json importado: {ex.Message}");
        }
    }

    /// <summary>Estado para o protocolo: a grade que o app desenha.</summary>
    public JsonObject Estado()
    {
        var lista = new JsonArray();
        foreach (var atalho in _atalhos)
        {
            lista.Add(new JsonObject
            {
                ["id"] = atalho.Id,
                ["nome"] = atalho.Nome,
                ["icone"] = atalho.Icone,
                ["grupo"] = atalho.Grupo,
            });
        }
        return new JsonObject { ["atalhos"] = lista };
    }

    /// <summary>
    /// Executa o atalho tocado. Devolve null se deu certo,
    /// ou a mensagem de erro em português simples.
    /// </summary>
    public string? Acionar(string id)
    {
        var atalho = _atalhos.FirstOrDefault(a => a.Id == id);
        if (atalho is null) return "Esse atalho não existe mais no PC.";

        try
        {
            if (atalho.Tipo == "tecla")
            {
                var tecla = atalho.Alvo switch
                {
                    "play-pausa" => Teclas.MediaPlayPausa,
                    "proxima" => Teclas.MediaProxima,
                    "anterior" => Teclas.MediaAnterior,
                    "volume-mais" => Teclas.VolumeMais,
                    "volume-menos" => Teclas.VolumeMenos,
                    "mudo" => Teclas.VolumeMudo,
                    _ => (byte)0,
                };
                if (tecla == 0) return $"Tecla desconhecida no atalho: {atalho.Alvo}";
                Teclas.Apertar(tecla);
                return null;
            }

            // Programa ou URI: deixa o Windows resolver (UseShellExecute).
            // A pasta de trabalho é a do próprio programa: alguns, como o
            // OBS, procuram seus arquivos (ex.: locale/US.ini) a partir
            // dela e quebram se forem abertos de outra pasta.
            var pastaDoPrograma = File.Exists(atalho.Alvo)
                ? Path.GetDirectoryName(atalho.Alvo)
                : null;
            Process.Start(new ProcessStartInfo
            {
                FileName = atalho.Alvo,
                Arguments = atalho.Argumentos,
                UseShellExecute = true,
                WorkingDirectory = pastaDoPrograma ?? "",
            });
            return null;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro acionando atalho '{id}': {ex.Message}");
            return $"Não consegui abrir {atalho.Nome} no PC.";
        }
    }

    private void CarregarOuCriarPadrao()
    {
        try
        {
            if (File.Exists(Configuracao.ArquivoDoDeck))
            {
                var json = File.ReadAllText(Configuracao.ArquivoDoDeck);
                var lista = JsonSerializer.Deserialize<List<Atalho>>(json);
                if (lista is { Count: > 0 })
                {
                    foreach (var atalho in lista)
                    {
                        if (atalho.Id == "spotify" &&
                            atalho.Alvo.EndsWith("Spotify.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            atalho.Tipo = "uri";
                            atalho.Alvo = "spotify:";
                        }
                    }
                    _atalhos.AddRange(lista);
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"deck.json ilegível, usando grade padrão: {ex.Message}");
        }

        _atalhos.AddRange(GradePadrao());
        try
        {
            File.WriteAllText(Configuracao.ArquivoDoDeck,
                JsonSerializer.Serialize(_atalhos, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"não consegui gravar deck.json: {ex.Message}");
        }
    }

    /// <summary>Grade inicial: programas comuns + teclas de mídia.</summary>
    private static IEnumerable<Atalho> GradePadrao()
    {
        var arquivos = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return new[]
        {
            new Atalho { Id = "spotify", Nome = "Spotify", Icone = "spotify", Grupo = "Programas",
                // URI registrada pelo Spotify (vale para a versão da loja e a
                // do site); o caminho fixo do .exe varia conforme a instalação.
                Tipo = "uri", Alvo = "spotify:" },
            new Atalho { Id = "obs", Nome = "OBS Studio", Icone = "obs", Grupo = "Programas",
                Tipo = "programa", Alvo = Path.Combine(arquivos, "obs-studio", "bin", "64bit", "obs64.exe") },
            new Atalho { Id = "chrome", Nome = "Chrome", Icone = "chrome", Grupo = "Programas",
                Tipo = "programa", Alvo = Path.Combine(arquivos, "Google", "Chrome", "Application", "chrome.exe") },
            new Atalho { Id = "explorador", Nome = "Explorador", Icone = "pasta", Grupo = "Programas",
                Tipo = "programa", Alvo = "explorer.exe" },
            new Atalho { Id = "play-pausa", Nome = "Play/Pausa", Icone = "play", Grupo = "Mídia",
                Tipo = "tecla", Alvo = "play-pausa" },
            new Atalho { Id = "anterior", Nome = "Anterior", Icone = "anterior", Grupo = "Mídia",
                Tipo = "tecla", Alvo = "anterior" },
            new Atalho { Id = "proxima", Nome = "Próxima", Icone = "proxima", Grupo = "Mídia",
                Tipo = "tecla", Alvo = "proxima" },
            new Atalho { Id = "volume-menos", Nome = "Volume −", Icone = "volume-menos", Grupo = "Mídia",
                Tipo = "tecla", Alvo = "volume-menos" },
            new Atalho { Id = "volume-mais", Nome = "Volume +", Icone = "volume-mais", Grupo = "Mídia",
                Tipo = "tecla", Alvo = "volume-mais" },
            new Atalho { Id = "mudo", Nome = "Mudo", Icone = "mudo", Grupo = "Mídia",
                Tipo = "tecla", Alvo = "mudo" },
        };
    }
}
