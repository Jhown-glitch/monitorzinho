using System.Security.Cryptography;
using System.Text.Json;

namespace Bastidor.Agente.Nucleo;

/// <summary>Um aparelho que já pareou: nome dado pelo app + token dele.</summary>
internal sealed class AparelhoPareado
{
    public string Nome { get; set; } = "";
    public string Token { get; set; } = "";
    public DateTime PareadoEm { get; set; }
}

/// <summary>
/// Pareamento por PIN e guarda dos tokens.
/// - O PIN tem 6 dígitos, vale 5 minutos e um uso só.
/// - PIN errado gera espera crescente (anti-força-bruta simples).
/// - Cada aparelho recebe um token longo e aleatório, salvo em
///   %AppData%\Bastidor\aparelhos.json (fora do repositório).
/// - Revogar apaga o token; o servidor derruba quem estiver usando ele.
/// </summary>
internal sealed class Pareamento
{
    private readonly object _cadeado = new();
    private readonly List<AparelhoPareado> _aparelhos = new();

    private string? _pinAtual;
    private DateTime _pinExpiraEm;
    private int _tentativasErradas;
    private DateTime _proximaTentativaLiberada = DateTime.MinValue;

    /// <summary>Disparado quando um aparelho é revogado (token revogado).</summary>
    public event Action<string>? AparelhoRevogado;

    public Pareamento()
    {
        Carregar();
    }

    /// <summary>Lista atual de aparelhos pareados (cópia, para o menu da bandeja).</summary>
    public IReadOnlyList<AparelhoPareado> Aparelhos
    {
        get { lock (_cadeado) return _aparelhos.ToList(); }
    }

    /// <summary>
    /// Gera um PIN novo e devolve ele junto do instante em que expira.
    /// Gerar outro PIN invalida o anterior.
    /// </summary>
    public (string Pin, DateTime ExpiraEm) GerarPin()
    {
        lock (_cadeado)
        {
            _pinAtual = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            _pinExpiraEm = DateTime.Now.AddMinutes(5);
            _tentativasErradas = 0;
            _proximaTentativaLiberada = DateTime.MinValue;
            return (_pinAtual, _pinExpiraEm);
        }
    }

    /// <summary>
    /// Tenta trocar o PIN por um token. Devolve o token se der certo;
    /// se der errado, devolve null e a mensagem de erro em português simples.
    /// </summary>
    public string? TentarParear(string pinInformado, string nomeDoAparelho, out string erro)
    {
        lock (_cadeado)
        {
            erro = "";
            var agora = DateTime.Now;

            if (agora < _proximaTentativaLiberada)
            {
                erro = "Muitas tentativas. Espera um pouquinho e tenta de novo.";
                return null;
            }
            if (_pinAtual is null || agora > _pinExpiraEm)
            {
                erro = "PIN vencido. Gera um novo no PC, pelo ícone da bandeja.";
                return null;
            }
            if (!string.Equals(pinInformado.Trim(), _pinAtual, StringComparison.Ordinal))
            {
                _tentativasErradas++;
                // Espera crescente: 2s, 4s, 8s... até o teto de 60s.
                var espera = Math.Min(60, Math.Pow(2, _tentativasErradas));
                _proximaTentativaLiberada = agora.AddSeconds(espera);
                erro = "PIN não confere.";
                return null;
            }

            // PIN certo: queima o PIN (uso único) e emite o token do aparelho.
            _pinAtual = null;
            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');

            // Mesmo aparelho pareando de novo substitui o token antigo.
            _aparelhos.RemoveAll(a =>
                string.Equals(a.Nome, nomeDoAparelho, StringComparison.OrdinalIgnoreCase));
            _aparelhos.Add(new AparelhoPareado
            {
                Nome = string.IsNullOrWhiteSpace(nomeDoAparelho) ? "Aparelho sem nome" : nomeDoAparelho,
                Token = token,
                PareadoEm = agora,
            });
            Salvar();
            Configuracao.RegistrarLog($"aparelho pareado: {nomeDoAparelho}");
            return token;
        }
    }

    /// <summary>O token apresentado pertence a algum aparelho pareado?</summary>
    public bool TokenValido(string? token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        lock (_cadeado)
            return _aparelhos.Any(a => string.Equals(a.Token, token, StringComparison.Ordinal));
    }

    /// <summary>
    /// Substitui a lista inteira de aparelhos (importação de
    /// configurações, v0.8.0). Quem estava pareado e não está na lista
    /// nova é revogado na hora, inclusive se estiver conectado.
    /// </summary>
    public void SubstituirAparelhos(List<AparelhoPareado> novos)
    {
        List<string> revogados;
        lock (_cadeado)
        {
            revogados = _aparelhos
                .Where(atual => novos.All(novo => novo.Token != atual.Token))
                .Select(atual => atual.Token)
                .ToList();
            _aparelhos.Clear();
            _aparelhos.AddRange(novos);
            Salvar();
        }
        foreach (var token in revogados)
            AparelhoRevogado?.Invoke(token);
    }

    /// <summary>Revoga um aparelho pelo token; quem estiver conectado com ele cai.</summary>
    public void Revogar(string token)
    {
        lock (_cadeado)
        {
            var removidos = _aparelhos.RemoveAll(a => a.Token == token);
            if (removidos == 0) return;
            Salvar();
        }
        Configuracao.RegistrarLog("aparelho revogado pelo menu da bandeja");
        AparelhoRevogado?.Invoke(token);
    }

    private void Carregar()
    {
        try
        {
            if (!File.Exists(Configuracao.ArquivoDeAparelhos)) return;
            var json = File.ReadAllText(Configuracao.ArquivoDeAparelhos);
            var lista = JsonSerializer.Deserialize<List<AparelhoPareado>>(json);
            if (lista is not null) _aparelhos.AddRange(lista);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"não consegui ler aparelhos.json: {ex.Message}");
        }
    }

    private void Salvar()
    {
        try
        {
            var json = JsonSerializer.Serialize(_aparelhos,
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Configuracao.ArquivoDeAparelhos, json);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"não consegui salvar aparelhos.json: {ex.Message}");
        }
    }
}
