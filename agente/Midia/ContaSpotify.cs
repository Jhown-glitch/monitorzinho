using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bastidor.Agente.Nucleo;

namespace Bastidor.Agente.Midia;

/// <summary>
/// Conta do Spotify para controlar a barrinha de volume DENTRO do
/// Spotify (o que importa nas lives), pela Web API oficial:
/// GET /me/player lê o volume do dispositivo ativo e
/// PUT /me/player/volume define o volume.
///
/// Conexão: OAuth Authorization Code + PKCE, sem client secret no
/// código. O client_id é do próprio usuário (ele cria um app no
/// Spotify Developer e cola o id na janela da bandeja) e fica em
/// %AppData%\Bastidor\spotify.json, fora do repositório. Os tokens
/// ficam no mesmo arquivo, cifrados com o DPAPI do Windows para o
/// usuário atual, e nunca vão para o log. O retorno do login chega
/// num endereço local (127.0.0.1) que só escuta durante a conexão.
///
/// Sem conta conectada, sem Premium ou sem dispositivo ativo, quem
/// chama volta ao volume do Windows: nada aqui derruba a aba Spotify.
/// </summary>
internal sealed class ContaSpotify : IDisposable
{
    /// <summary>Endereço de retorno do login; registrar igual no app do Spotify.</summary>
    public const string RedirectUri = "http://127.0.0.1:8767/callback";

    private const string Escopos =
        "user-read-playback-state user-modify-playback-state";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly SemaphoreSlim _cadeado = new(1, 1);

    private string? _clientId;
    private string? _refreshToken;
    private string? _accessToken;
    private DateTimeOffset _accessExpiraEm = DateTimeOffset.MinValue;

    /// <summary>Disparado quando conecta/desconecta (para o estado atualizar).</summary>
    public event Action? Mudou;

    public ContaSpotify() => Carregar();

    /// <summary>Client_id salvo (não é segredo; pode aparecer na janela).</summary>
    public string? ClientId => _clientId;

    /// <summary>Conta conectada (há autorização guardada).</summary>
    public bool Conectado => !string.IsNullOrEmpty(_refreshToken);

    // ------------------------------------------------------------------
    // Arquivo local (spotify.json, fora do repositório)
    // ------------------------------------------------------------------

    private void Carregar()
    {
        try
        {
            if (!File.Exists(Configuracao.ArquivoDoSpotify)) return;
            var json = JsonNode.Parse(
                File.ReadAllText(Configuracao.ArquivoDoSpotify)) as JsonObject;
            _clientId = Texto(json, "client_id");
            var cifrado = Texto(json, "refresh_token_cifrado");
            _refreshToken = cifrado is null ? null : Desproteger(cifrado);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog(
                $"spotify.json ilegível, tratando como não conectado: {ex.Message}");
            _clientId = null;
            _refreshToken = null;
        }
    }

    private bool Salvar()
    {
        try
        {
            var json = new JsonObject { ["client_id"] = _clientId ?? "" };
            if (!string.IsNullOrEmpty(_refreshToken))
                json["refresh_token_cifrado"] = Proteger(_refreshToken);
            File.WriteAllText(Configuracao.ArquivoDoSpotify,
                json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"não consegui gravar spotify.json: {ex.Message}");
            return false;
        }
    }

    /// <summary>Guarda o client_id informado na janela da bandeja.</summary>
    public bool DefinirClientId(string clientId)
    {
        _clientId = clientId.Trim();
        return Salvar();
    }

    /// <summary>Desconecta: apaga a autorização (o client_id fica).</summary>
    public void Desconectar()
    {
        _refreshToken = null;
        _accessToken = null;
        _accessExpiraEm = DateTimeOffset.MinValue;
        Salvar();
        Mudou?.Invoke();
    }

    private static string? Texto(JsonObject? json, string campo) =>
        json?[campo] is JsonValue valor && valor.TryGetValue<string>(out var texto)
            && !string.IsNullOrWhiteSpace(texto)
            ? texto
            : null;

    // DPAPI do Windows (CryptProtectData) via P/Invoke, sem pacotes:
    // o token cifrado só abre na conta deste usuário, neste PC.
    private static string Proteger(string texto)
    {
        var dados = Encoding.UTF8.GetBytes(texto);
        var entrada = new DataBlob(dados);
        try
        {
            if (!CryptProtectData(ref entrada, "Bastidor Spotify", IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, 0, out var saida))
                throw new InvalidOperationException("DPAPI recusou cifrar.");
            try
            {
                var bytes = new byte[saida.Tamanho];
                Marshal.Copy(saida.Dados, bytes, 0, bytes.Length);
                return Convert.ToBase64String(bytes);
            }
            finally { LocalFree(saida.Dados); }
        }
        finally { entrada.Liberar(); }
    }

    private static string? Desproteger(string base64)
    {
        var entrada = new DataBlob(Convert.FromBase64String(base64));
        try
        {
            if (!CryptUnprotectData(ref entrada, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, 0, out var saida))
                return null;
            try
            {
                var bytes = new byte[saida.Tamanho];
                Marshal.Copy(saida.Dados, bytes, 0, bytes.Length);
                return Encoding.UTF8.GetString(bytes);
            }
            finally { LocalFree(saida.Dados); }
        }
        finally { entrada.Liberar(); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Tamanho;
        public IntPtr Dados;

        public DataBlob(byte[] bytes)
        {
            Tamanho = bytes.Length;
            Dados = Marshal.AllocHGlobal(Math.Max(1, bytes.Length));
            Marshal.Copy(bytes, 0, Dados, bytes.Length);
        }

        public void Liberar()
        {
            if (Dados != IntPtr.Zero) Marshal.FreeHGlobal(Dados);
            Dados = IntPtr.Zero;
        }
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob entrada, string descricao, IntPtr entropia,
        IntPtr reservado, IntPtr prompt, int flags, out DataBlob saida);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(
        ref DataBlob entrada, IntPtr descricao, IntPtr entropia,
        IntPtr reservado, IntPtr prompt, int flags, out DataBlob saida);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memoria);

    // ------------------------------------------------------------------
    // Login (Authorization Code + PKCE, retorno em 127.0.0.1)
    // ------------------------------------------------------------------

    /// <summary>
    /// Abre o navegador na página de autorização do Spotify e espera o
    /// retorno local. Devolve null se conectou, ou o erro em português.
    /// </summary>
    public async Task<string?> ConectarAsync(CancellationToken cancelar)
    {
        if (string.IsNullOrWhiteSpace(_clientId))
            return "Cola primeiro o Client ID do seu app do Spotify.";

        var verificador = Base64Url(RandomNumberGenerator.GetBytes(48));
        var desafio = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
        var estado = Base64Url(RandomNumberGenerator.GetBytes(16));

        using var ouvinte = new HttpListener();
        ouvinte.Prefixes.Add("http://127.0.0.1:8767/");
        try
        {
            ouvinte.Start();
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"Spotify: retorno local não abriu: {ex.Message}");
            return "Não consegui abrir o endereço local de retorno do login.";
        }

        var url = "https://accounts.spotify.com/authorize" +
            $"?client_id={Uri.EscapeDataString(_clientId)}" +
            "&response_type=code" +
            $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}" +
            $"&scope={Uri.EscapeDataString(Escopos)}" +
            "&code_challenge_method=S256" +
            $"&code_challenge={desafio}" +
            $"&state={estado}";
        Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });

        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelar);
            limite.CancelAfter(TimeSpan.FromMinutes(5));
            var contexto = await ouvinte.GetContextAsync().WaitAsync(limite.Token);
            var consulta = contexto.Request.QueryString;
            var codigo = consulta["code"];
            var erro = consulta["error"];

            // Página de retorno na paleta "Noite calma" (Nucleo/Paleta.cs):
            // nada de aba branca cegando no meio do login à noite.
            var conectou = codigo is not null && consulta["state"] == estado;
            var pagina = conectou
                ? "<h1>Spotify conectado ao Bastidor</h1><p>Pode fechar esta aba.</p>"
                : "<h1>Não conectou</h1><p>Fecha esta aba e tenta de novo pelo Bastidor.</p>";
            var estilo =
                $"body{{background:{Paleta.Hex(Paleta.Fundo)};" +
                $"color:{Paleta.Hex(Paleta.Texto)};" +
                "font-family:'Segoe UI',sans-serif;text-align:center;" +
                "margin-top:18vh}" +
                $"h1{{color:{Paleta.Hex(conectou ? Paleta.Ligado : Paleta.Aviso)}}}";
            var bytes = Encoding.UTF8.GetBytes(
                "<!doctype html><meta charset=utf-8><title>Bastidor</title>" +
                $"<style>{estilo}</style>{pagina}");
            contexto.Response.ContentType = "text/html; charset=utf-8";
            contexto.Response.ContentLength64 = bytes.Length;
            await contexto.Response.OutputStream.WriteAsync(bytes, limite.Token);
            contexto.Response.Close();

            if (erro is not null)
                return "O Spotify recusou a autorização. Tenta de novo e aceita na página dele.";
            if (codigo is null || consulta["state"] != estado)
                return "O retorno do login veio incompleto. Tenta conectar de novo.";

            return await TrocarCodigoAsync(codigo, verificador, limite.Token);
        }
        catch (OperationCanceledException)
        {
            return "O login demorou demais e foi cancelado. Tenta de novo.";
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"Spotify: falha no login: {ex.Message}");
            return "Não consegui concluir a conexão com o Spotify.";
        }
        finally
        {
            try { ouvinte.Stop(); } catch { /* já parado */ }
        }
    }

    private async Task<string?> TrocarCodigoAsync(
        string codigo, string verificador, CancellationToken cancelar)
    {
        var formulario = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = codigo,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = _clientId!,
            ["code_verifier"] = verificador,
        };
        return await PedirTokenAsync(formulario, cancelar);
    }

    /// <summary>POST em accounts.spotify.com/api/token (login e renovação).</summary>
    private async Task<string?> PedirTokenAsync(
        Dictionary<string, string> formulario, CancellationToken cancelar)
    {
        try
        {
            using var resposta = await _http.PostAsync(
                "https://accounts.spotify.com/api/token",
                new FormUrlEncodedContent(formulario), cancelar);
            var texto = await resposta.Content.ReadAsStringAsync(cancelar);
            if (!resposta.IsSuccessStatusCode)
            {
                Configuracao.RegistrarLog(
                    $"Spotify: token recusado ({(int)resposta.StatusCode}).");
                return "O Spotify recusou a conexão. Confere o Client ID e o " +
                       "endereço de retorno cadastrado no seu app.";
            }
            var json = JsonNode.Parse(texto) as JsonObject;
            _accessToken = Texto(json, "access_token");
            var segundos = json?["expires_in"] is JsonValue valor
                           && valor.TryGetValue<int>(out var n) ? n : 3600;
            _accessExpiraEm = DateTimeOffset.Now.AddSeconds(Math.Max(60, segundos - 60));
            // A renovação pode trazer um refresh novo; o antigo segue
            // valendo quando não vem.
            var refreshNovo = Texto(json, "refresh_token");
            if (refreshNovo is not null) _refreshToken = refreshNovo;
            if (_accessToken is null || _refreshToken is null)
                return "O Spotify não devolveu a autorização completa.";
            Salvar();
            Mudou?.Invoke();
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Configuracao.RegistrarLog($"Spotify: erro pedindo token: {ex.Message}");
            return "Sem resposta do Spotify. Confere a internet e tenta de novo.";
        }
    }

    /// <summary>Access token válido, renovando sozinho quando vence.</summary>
    private async Task<string?> AccessTokenAsync(CancellationToken cancelar)
    {
        if (!Conectado) return null;
        if (_accessToken is not null && DateTimeOffset.Now < _accessExpiraEm)
            return _accessToken;
        await _cadeado.WaitAsync(cancelar);
        try
        {
            if (_accessToken is not null && DateTimeOffset.Now < _accessExpiraEm)
                return _accessToken;
            var erro = await PedirTokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = _refreshToken!,
                ["client_id"] = _clientId ?? "",
            }, cancelar);
            if (erro is not null)
            {
                // Autorização revogada/expirada: volta a "não conectado"
                // para a tela pedir a conexão de novo, sem erro eterno.
                Configuracao.RegistrarLog("Spotify: autorização não renovou; desconectando.");
                _refreshToken = null;
                _accessToken = null;
                Salvar();
                Mudou?.Invoke();
                return null;
            }
            return _accessToken;
        }
        finally { _cadeado.Release(); }
    }

    // ------------------------------------------------------------------
    // Player (volume do dispositivo ativo)
    // ------------------------------------------------------------------

    /// <summary>Leitura do player: volume e situação, sem lançar exceção.</summary>
    public sealed record Leitura(int? Volume, string? Erro);

    /// <summary>
    /// Volume atual da barrinha do Spotify (dispositivo ativo).
    /// Volume null + Erro explica por que não deu (sem dispositivo,
    /// sem Premium, limite de taxa...), em português simples.
    /// </summary>
    public async Task<Leitura> LerVolumeAsync(CancellationToken cancelar)
    {
        var (status, corpo) = await ChamarPlayerAsync(
            HttpMethod.Get, "https://api.spotify.com/v1/me/player", cancelar);
        if (status == 204)
            return new Leitura(null,
                "Nenhum dispositivo do Spotify ativo. Abre o Spotify e toca algo.");
        if (status != 200 || corpo is null)
            return new Leitura(null, MensagemDeErro(status));
        try
        {
            var aparelho = (JsonNode.Parse(corpo) as JsonObject)?["device"] as JsonObject;
            if (aparelho is null)
                return new Leitura(null,
                    "Nenhum dispositivo do Spotify ativo. Abre o Spotify e toca algo.");
            if (aparelho["supports_volume"] is JsonValue suporta
                && suporta.TryGetValue<bool>(out var ok) && !ok)
                return new Leitura(null,
                    "O dispositivo ativo do Spotify não aceita mudar o volume pela API.");
            var volume = aparelho["volume_percent"] is JsonValue valor
                         && valor.TryGetValue<int>(out var n) ? n : (int?)null;
            return volume is null
                ? new Leitura(null, "O Spotify não informou o volume do dispositivo.")
                : new Leitura(Math.Clamp(volume.Value, 0, 100), null);
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"Spotify: resposta do player ilegível: {ex.Message}");
            return new Leitura(null, "Resposta inesperada do Spotify.");
        }
    }

    /// <summary>Define o volume da barrinha do Spotify. Null = deu certo.</summary>
    public async Task<string?> DefinirVolumeAsync(int volume, CancellationToken cancelar)
    {
        var alvo = Math.Clamp(volume, 0, 100);
        var (status, _) = await ChamarPlayerAsync(HttpMethod.Put,
            $"https://api.spotify.com/v1/me/player/volume?volume_percent={alvo}",
            cancelar);
        return status is 200 or 204 ? null : MensagemDeErro(status);
    }

    /// <summary>
    /// Chamada autenticada à API do player, com uma renovação e nova
    /// tentativa se o token tiver vencido no meio do caminho (401).
    /// </summary>
    private async Task<(int Status, string? Corpo)> ChamarPlayerAsync(
        HttpMethod metodo, string url, CancellationToken cancelar)
    {
        for (var tentativa = 0; tentativa < 2; tentativa++)
        {
            var token = await AccessTokenAsync(cancelar);
            if (token is null) return (401, null);
            try
            {
                using var pedido = new HttpRequestMessage(metodo, url);
                pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var resposta = await _http.SendAsync(pedido, cancelar);
                var corpo = resposta.StatusCode == HttpStatusCode.NoContent
                    ? null
                    : await resposta.Content.ReadAsStringAsync(cancelar);
                if (resposta.StatusCode == HttpStatusCode.Unauthorized && tentativa == 0)
                {
                    _accessToken = null;
                    _accessExpiraEm = DateTimeOffset.MinValue;
                    continue;
                }
                if ((int)resposta.StatusCode == 429)
                    Configuracao.RegistrarLog("Spotify: limite de taxa (429); esperando.");
                return ((int)resposta.StatusCode, corpo);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Configuracao.RegistrarLog($"Spotify: chamada ao player falhou: {ex.Message}");
                return (0, null);
            }
        }
        return (401, null);
    }

    private static string MensagemDeErro(int status) => status switch
    {
        0 => "Sem resposta do Spotify. Confere a internet.",
        401 => "A conexão com o Spotify venceu. Conecta de novo no PC " +
               "(ícone do Bastidor → Spotify (volume)…).",
        403 => "O Spotify recusou: controlar o player pela API exige conta Premium.",
        404 => "Nenhum dispositivo do Spotify ativo. Abre o Spotify e toca algo.",
        429 => "Muitos pedidos ao Spotify em pouco tempo. Espera um pouco.",
        _ => "O Spotify respondeu com erro. Tenta de novo em instantes.",
    };

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public void Dispose()
    {
        _http.Dispose();
        _cadeado.Dispose();
    }
}
