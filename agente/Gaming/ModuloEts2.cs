using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Bastidor.Agente.Nucleo;

namespace Bastidor.Agente.Gaming;

/// <summary>
/// Módulo Gaming: telemetria e botões do Euro Truck Simulator 2.
///
/// Telemetria: lê a memória compartilhada que o plugin
/// RenCloud/scs-sdk-plugin (revisão 12) publica enquanto o jogo roda —
/// memory-mapped file "Local\SCSTelemetry" (com "SCSTelemetry" de
/// reserva), aberto só para leitura, 6144 bytes por leitura. Os
/// deslocamentos (offsets) são os mesmos já provados pelo monitorzinho
/// antigo do Uéslei (servidor.ps1, função Ler-TelemetriaEts), do layout
/// scsTelemetryMap_t do header oficial do plugin:
///
///   byte 0      sdkActive (0 = SDK inativo, falta aceitar o aviso)
///   byte 4      pausado
///   UInt32 40   revisão do plugin (esperada: 12)
///   float 704   capacidade do tanque (litros)
///   float 740   rpm máximo
///   Int32 508   marcha (negativa = ré, 0 = neutro)
///   float 948   velocidade (m/s; × 3,6 = km/h)
///   float 952   rpm
///   float 992   pressão do ar dos freios (psi; ÷ 14,5038 = bar)
///   float 1000  combustível (litros)
///   float 1024  temperatura da água do motor (°C)
///   float 1036..1052  danos 0..1 (motor, câmbio, cabine, chassi,
///                     rodas — vale o maior deles)
///   float 1068  limite da via (m/s; × 3,6 = km/h; ≤ 0 = o jogo
///               não informou limite)
///   byte 1566   freio de estacionamento
///   byte 1576   motor ligado
///   byte 1577   limpador
///   byte 1580   seta esquerda      byte 1581  seta direita
///   byte 1582   lanterna           byte 1583  farol baixo
///   byte 1584   farol alto
///   texto 2364  marca (64 bytes UTF-8)   texto 2492  modelo
///   texto 2620  carga                    texto 2748  destino
///   byte 6080   reboque conectado
///
/// Situações anunciadas ao app ("gaming.estado"):
/// - "ok": telemetria ativa e revisão certa;
/// - "fechado": jogo fechado (sem memória compartilhada e sem o
///   processo eurotrucks2) — ou memória parada com o jogo fechado;
/// - "erro": jogo aberto, mas sem telemetria (plugin não instalado/
///   não carregou), SDK inativo (falta aceitar o aviso de recursos
///   avançados ao abrir o jogo) ou revisão incompatível. A mensagem
///   em "erro" orienta em português simples o que fazer.
///
/// A leitura se repete sozinha (100 ms com o jogo rodando, para o
/// painel no celular ser fluido e os valores não pularem; mais
/// espaçada com ele fechado/em erro, para não martelar) e o app só é
/// avisado quando algo muda de forma relevante: velocidade arredondada
/// para km/h inteiro, rpm para a dezena, e uma coalescência igual à
/// do módulo do OBS junta rajadas. Pedir "gaming.estado" força uma
/// leitura fresca na hora, nunca repete retrato velho.
///
/// Botões ("gaming.botao"): o kit completo aprovado pelo Davi sobre
/// o perfil "Jhown" dele. Cada botão aperta a tecla combinada pelo
/// scan code (MapVirtualKey + keybd_event, segurando ~150 ms; Alt =
/// combinação com Alt, para os controles que no perfil dele não
/// tinham tecla e ganharam uma no controls.sii), e só se o ETS2
/// estiver em foco no PC — fora de foco, nada é apertado e o erro
/// volta em português. A tabela completa id → tecla está no
/// dicionário Botoes abaixo e no protocolo (Parte 4).
/// Quatro botões são de segurar (buzina, buzina a ar, sinal de luz
/// e freio do reboque): com dados {"acao": "apertar"} a tecla fica
/// abaixada enquanto o dedo estiver no celular, e {"acao":
/// "soltar"} solta. Nunca fica tecla presa: o agente solta também
/// se o app desconectar, se o jogo perder o foco ou após um teto
/// de tempo segurando (ver VerificarSegurados).
/// Exceção: "giroChave" não é tecla única — simula o giro de chave
/// que o Davi fazia na mão: aperta a elétrica (Q), espera ~800 ms
/// com o painel acendendo e aperta o motor (E), conferindo o foco
/// do jogo de novo antes da segunda tecla.
///
/// Um erro aqui nunca derruba os outros módulos: tudo é contido no
/// laço de leitura e registrado no log só quando a situação muda.
/// </summary>
internal sealed class ModuloEts2 : IDisposable
{
    /// <summary>Nomes da memória compartilhada do plugin, em ordem de tentativa.</summary>
    private static readonly string[] NomesDaMemoria =
        { @"Local\SCSTelemetry", "SCSTelemetry" };

    /// <summary>Bytes lidos por leitura (maior deslocamento usado: 6080).</summary>
    private const int TamanhoDaLeitura = 6144;

    /// <summary>Revisão do plugin que sabemos ler (RenCloud/scs-sdk-plugin).</summary>
    private const uint RevisaoEsperada = 12;

    /// <summary>Nome do processo do jogo, para saber se ele está aberto/em foco.</summary>
    private const string ProcessoDoJogo = "eurotrucks2";

    /// <summary>
    /// Ritmo de leitura com a telemetria ativa: 100 ms para o painel
    /// ser fluido (a 250 ms a velocidade pulava de 5 em 5 no celular).
    /// </summary>
    private static readonly TimeSpan LeituraNormal = TimeSpan.FromMilliseconds(100);

    /// <summary>Ritmo com o jogo aberto mas em erro (esperando o plugin/SDK).</summary>
    private static readonly TimeSpan LeituraEmErro = TimeSpan.FromMilliseconds(500);

    /// <summary>Ritmo com o jogo fechado: só confere de vez em quando.</summary>
    private static readonly TimeSpan LeituraFechado = TimeSpan.FromMilliseconds(1000);

    /// <summary>
    /// Tempo de silêncio antes de avisar o app (coalescência): curto
    /// (60 ms) para acompanhar a leitura de 100 ms sem atrasar o
    /// painel; a assinatura continua evitando reenviar retrato igual.
    /// </summary>
    private static readonly TimeSpan SilencioDoAviso = TimeSpan.FromMilliseconds(60);

    /// <summary>Mesmo com mudança contínua, avisa pelo menos neste ritmo.</summary>
    private static readonly TimeSpan AvisoMaximo = TimeSpan.FromMilliseconds(300);

    /// <summary>Uma tecla do kit: código virtual + Alt? + estendida?</summary>
    private readonly record struct BotaoTecla(
        byte Tecla, bool ComAlt = false, bool Estendida = false);

    /// <summary>
    /// Botões do app → tecla do perfil "Jhown" do Davi. O scan code
    /// sai do MapVirtualKey na hora de apertar (ver
    /// Teclas.ApertarCombinacaoComScanCode). Os ids antigos
    /// (farol, piscaEsquerdo, pilotoAutomatico...) foram mantidos
    /// para a organização guardada no celular continuar valendo —
    /// só a tecla das setas mudou ([ e ] no perfil dele são freio
    /// motor +/−, por isso seta virou Alt+Q/Alt+W).
    /// "giroChave" não está aqui: é sequência, ver AcionarBotao.
    /// </summary>
    private static readonly Dictionary<string, BotaoTecla> Botoes = new()
    {
        // Chave e motor
        ["eletrica"] = new(0x51),              // Q
        ["motor"] = new(0x45),                 // E
        // Luzes e setas
        ["piscaEsquerdo"] = new(0x51, ComAlt: true),   // Alt+Q
        ["piscaDireito"] = new(0x57, ComAlt: true),    // Alt+W
        ["alerta"] = new(0x46),                // F
        ["farol"] = new(0x4C),                 // L
        ["luzAlta"] = new(0x4B),               // K
        ["luzDesligada"] = new(0x31, ComAlt: true),    // Alt+1
        ["luzPosicao"] = new(0x32, ComAlt: true),      // Alt+2
        ["luzFarolDireto"] = new(0x33, ComAlt: true),  // Alt+3
        ["luzCabine"] = new(0x4C, ComAlt: true),       // Alt+L
        ["giroflex"] = new(0x4F),              // O
        ["sinalLuz"] = new(0x4A),              // J
        // Freios
        ["freioMotor"] = new(0x42),            // B
        ["freioMotorMais"] = new(0xDB),        // [  (VK_OEM_4)
        ["freioMotorMenos"] = new(0xDD),       // ]  (VK_OEM_6)
        ["retarderMais"] = new(0xBA),          // ;  (VK_OEM_1)
        ["retarderMenos"] = new(0xDE),         // '  (VK_OEM_7)
        ["retarderAutomatico"] = new(0x52, ComAlt: true), // Alt+R
        ["freioReboque"] = new(0x54, ComAlt: true),       // Alt+T
        ["freioEstacionamento"] = new(0x20),   // Espaço
        // Suspensão e eixos
        ["eixoElevavel"] = new(0x55),          // U
        ["eixoReboque"] = new(0x5A),           // Z
        ["diferencial"] = new(0x56),           // V
        ["modoPotencia"] = new(0xBF),          // /  (VK_OEM_2)
        ["suspDianteiraSobe"] = new(0x55, ComAlt: true),  // Alt+U
        ["suspDianteiraDesce"] = new(0x4A, ComAlt: true), // Alt+J
        ["suspTraseiraSobe"] = new(0x49, ComAlt: true),   // Alt+I
        ["suspTraseiraDesce"] = new(0xBD),     // -  (VK_OEM_MINUS)
        // Alt+=: o "=" sozinho no perfil do Davi abre o modo foto
        // (conflito visto no teste de 2026-12-28).
        ["suspensaoReset"] = new(0xBB, ComAlt: true), // Alt+= (VK_OEM_PLUS)
        ["suspReboqueSobe"] = new(0x4F, ComAlt: true),    // Alt+O
        ["suspReboqueDesce"] = new(0x4B, ComAlt: true),   // Alt+K
        ["deslizarEixoFrente"] = new(0x34, ComAlt: true), // Alt+4
        ["deslizarEixoTras"] = new(0x35, ComAlt: true),   // Alt+5
        // Cruzeiro (pilotoAutomatico é o id antigo do cruzeiro)
        ["pilotoAutomatico"] = new(0x43),      // C
        ["cruzeiroMais"] = new(0x26, ComAlt: true, Estendida: true),  // Alt+↑
        ["cruzeiroMenos"] = new(0x28, ComAlt: true, Estendida: true), // Alt+↓
        ["cruzeiroRetoma"] = new(0x43, ComAlt: true),     // Alt+C
        ["cruzeiroAdaptativo"] = new(0x41, ComAlt: true), // Alt+A
        ["assistenteFaixa"] = new(0x53, ComAlt: true),    // Alt+S
        // Cabine
        ["buzina"] = new(0x48),                // H
        ["buzinaAr"] = new(0x4E),              // N
        ["engatar"] = new(0x54),               // T
        ["limpador"] = new(0x50),              // P
        ["limpadorAtras"] = new(0x50, ComAlt: true),      // Alt+P
        ["janelaEsquerdaAbre"] = new(0xBC),    // ,  (VK_OEM_COMMA)
        ["janelaEsquerdaFecha"] = new(0xBE),   // .  (VK_OEM_PERIOD)
        ["janelaDireitaAbre"] = new(0x36, ComAlt: true),  // Alt+6
        ["janelaDireitaFecha"] = new(0x37, ComAlt: true), // Alt+7
        ["persianaEsquerdaSobe"] = new(0x38, ComAlt: true),  // Alt+8
        ["persianaEsquerdaDesce"] = new(0x39, ComAlt: true), // Alt+9
        ["persianaDireitaSobe"] = new(0x30, ComAlt: true),   // Alt+0
        ["persianaDireitaDesce"] = new(0x4D, ComAlt: true),  // Alt+M
        ["portas"] = new(0x44, ComAlt: true),  // Alt+D
    };

    /// <summary>Id do botão especial do giro de chave (sequência Q → E).</summary>
    private const string BotaoGiroChave = "giroChave";

    /// <summary>
    /// Botões de segurar: ficam apertados enquanto o dedo estiver
    /// no celular, igual segurar a tecla no jogo (buzinas, sinal de
    /// luz, freio do reboque, suspensões sobe/desce, vidros,
    /// persianas e deslizar eixo; o reset da suspensão e o resto
    /// continuam toque).
    /// </summary>
    private static readonly HashSet<string> BotoesDeSegurar = new()
    {
        "buzina", "buzinaAr", "sinalLuz", "freioReboque",
        "suspDianteiraSobe", "suspDianteiraDesce",
        "suspTraseiraSobe", "suspTraseiraDesce",
        "suspReboqueSobe", "suspReboqueDesce",
        "janelaEsquerdaAbre", "janelaEsquerdaFecha",
        "janelaDireitaAbre", "janelaDireitaFecha",
        "persianaEsquerdaSobe", "persianaEsquerdaDesce",
        "persianaDireitaSobe", "persianaDireitaDesce",
        "deslizarEixoFrente", "deslizarEixoTras",
    };

    /// <summary>
    /// Teto de tempo de um botão segurado: passado isso sem o
    /// "soltar" do app, o agente solta sozinho. É a rede de
    /// segurança final contra tecla presa (app travado, Wi-Fi caído
    /// sem fechar a conexão etc.).
    /// </summary>
    private static readonly TimeSpan TetoSegurando = TimeSpan.FromSeconds(30);

    /// <summary>Pausa entre a elétrica e o motor no giro de chave.</summary>
    private const int EsperaGiroChaveMs = 800;

    /// <summary>Quanto tempo a tecla fica apertada (o legado usava 180 ms).</summary>
    private const int SegurarTeclaMs = 150;

    private readonly object _cadeado = new();
    private readonly CancellationTokenSource _cancelar = new();

    // Estado atual (tudo sob _cadeado). Começa "fechado": a primeira
    // leitura acontece já na abertura do agente.
    private string _estado = "fechado"; // "ok" | "fechado" | "erro"
    private string? _erro;
    private bool _jogoRodando;
    private bool _pausado;
    private int _velocidadeKmh;
    private int _marcha;
    private int _rpm;
    private int _rpmMax;
    private double _combustivelPct;
    private double _danoPct;
    private int? _limiteViaKmh; // null = jogo não informou limite
    private double _temperaturaAguaC;
    private double _pressaoArBar;
    private string _carga = "";
    private string _destino = "";
    private string _caminhao = "";
    private bool _motor;
    private bool _freioEstacionamento;
    private bool _limpador;
    private bool _setaEsquerda;
    private bool _setaDireita;
    private int _luzes; // 0 apagado, 1 lanterna, 2 farol baixo, 3 farol alto
    private bool _reboqueConectado;

    // Última leitura feita (para o pedido do app não reler à toa se
    // acabou de ler) e última situação registrada no log, para o
    // laço não encher o arquivo repetindo o mesmo erro.
    private DateTime _ultimaLeitura = DateTime.MinValue;
    private string _ultimaSituacaoRegistrada = "";

    // Coalescência do aviso ao app + última assinatura enviada, para
    // não transmitir o mesmo estado duas vezes (igual ao módulo OBS).
    private int _geracaoAviso;
    private int _geracaoAvisada;
    private DateTime? _avisoDesde;
    private string _ultimaAssinatura = "";
    private readonly object _cadeadoAviso = new();

    // Botões de segurar atualmente abaixados: id do botão → quem
    // está segurando (id da conexão do app) e até quando pode ficar.
    // A tecla física só abaixa no primeiro dono e só solta quando o
    // último solta — dois aparelhos segurando a mesma buzina não se
    // atrapalham. Tudo sob _cadeadoSegurados.
    private readonly object _cadeadoSegurados = new();
    private readonly Dictionary<string, Dictionary<Guid, DateTime>> _segurados = new();

    /// <summary>Disparado quando o estado muda (dados prontos para o protocolo).</summary>
    public event Action<JsonObject>? EstadoMudou;

    /// <summary>Estado do módulo para o "nucleo.estado": ok/fechado/erro.</summary>
    public string EstadoModulo
    {
        get { lock (_cadeado) return _estado; }
    }

    public ModuloEts2()
    {
        // O laço de leitura roda a vida toda do agente, atrás da bandeja.
        _ = LacoDeLeituraAsync();
    }

    /// <summary>
    /// Retrato fresco do estado, para o protocolo ("gaming.estado"):
    /// lê a telemetria na hora antes de responder (reaproveitando a
    /// leitura se ela tem menos de 100 ms), nunca repete retrato velho.
    /// </summary>
    public JsonObject EstadoAtual()
    {
        bool precisaLer;
        lock (_cadeado)
            precisaLer = DateTime.Now - _ultimaLeitura
                         > TimeSpan.FromMilliseconds(100);
        if (precisaLer) LerAgora();
        return Retrato();
    }

    /// <summary>Retrato do estado guardado, sem ler a telemetria.</summary>
    private JsonObject Retrato()
    {
        lock (_cadeado)
        {
            return new JsonObject
            {
                ["conectado"] = _estado == "ok",
                ["estado"] = _estado,
                ["jogoRodando"] = _jogoRodando,
                ["pausado"] = _pausado,
                ["velocidadeKmh"] = _velocidadeKmh,
                ["marcha"] = _marcha,
                ["rpm"] = _rpm,
                ["rpmMax"] = _rpmMax,
                ["combustivelPct"] = _combustivelPct,
                ["danoPct"] = _danoPct,
                ["limiteViaKmh"] = _limiteViaKmh is null
                    ? null
                    : JsonValue.Create(_limiteViaKmh.Value),
                ["temperaturaAguaC"] = _temperaturaAguaC,
                ["pressaoArBar"] = _pressaoArBar,
                ["carga"] = _carga,
                ["destino"] = _destino,
                ["caminhao"] = _caminhao,
                ["motor"] = _motor,
                ["freioEstacionamento"] = _freioEstacionamento,
                ["limpador"] = _limpador,
                ["setaEsquerda"] = _setaEsquerda,
                ["setaDireita"] = _setaDireita,
                ["luzes"] = _luzes,
                ["reboqueConectado"] = _reboqueConectado,
                ["erro"] = _erro is null ? null : JsonValue.Create(_erro),
            };
        }
    }

    // ------------------------------------------------------------------
    // Botão do app (devolve null se deu certo, ou o erro em português)
    // ------------------------------------------------------------------

    /// <summary>
    /// "gaming.botao" com dados {"botao": nome}: aperta a tecla do
    /// kit (ou a sequência do giro de chave), só com o jogo em foco
    /// no PC. Fora de foco (ou com o jogo fechado) nenhuma tecla é
    /// apertada. O giro de chave segura a resposta por ~1 s (a pausa
    /// entre elétrica e motor); os demais botões respondem na hora.
    ///
    /// Botão de segurar (BotoesDeSegurar) aceita dados {"acao":
    /// "apertar"} — abaixa a tecla e mantém, até chegar {"acao":
    /// "soltar"} da mesma conexão (conexao identifica quem segura,
    /// para a desconexão soltar tudo dela). Sem "acao", continua o
    /// toque de sempre (~150 ms), então app antigo não quebra.
    /// "soltar" nunca exige o jogo em foco: soltar é sempre seguro.
    /// </summary>
    public string? AcionarBotao(JsonObject? dados, Guid conexao)
    {
        var botao = dados?["botao"] is JsonValue valor
                    && valor.TryGetValue<string>(out var texto)
            ? texto
            : "";
        var acao = dados?["acao"] is JsonValue valorAcao
                   && valorAcao.TryGetValue<string>(out var textoAcao)
            ? textoAcao
            : "";
        var ehGiroChave = botao == BotaoGiroChave;
        if (!ehGiroChave && !Botoes.TryGetValue(botao, out _))
            return $"Botão desconhecido: \"{botao}\".";

        if (acao == "soltar")
        {
            // Soltar vale para qualquer botão conhecido e nunca
            // depende de foco: se estava segurado por esta conexão,
            // solta; se não estava, é um "ok" sem efeito.
            SoltarSegurado(botao, conexao);
            return null;
        }
        if (acao == "apertar" && !BotoesDeSegurar.Contains(botao))
            return $"O botão \"{botao}\" não é de segurar.";
        if (acao is not ("" or "apertar"))
            return $"Ação desconhecida: \"{acao}\".";

        if (!JogoEmFoco())
        {
            bool rodando;
            lock (_cadeado) rodando = _jogoRodando;
            return rodando
                ? "O ETS2 não está em foco no PC. Clica na janela do jogo e tenta de novo."
                : "O ETS2 está fechado. Abre o jogo e tenta de novo.";
        }

        // Se um botão de segurar com Alt está abaixado (freio do
        // reboque, Alt+T), o Alt físico contaminaria este toque
        // (viraria Alt+tecla no jogo). Solta só o Alt durante o
        // toque e reaperta no fim, se o botão continua segurado.
        var altSegurado = acao != "apertar" && AltSegurado();
        if (altSegurado) Teclas.SoltarAlt();
        try
        {
            if (ehGiroChave)
            {
                // Giro de chave: elétrica primeiro, painel acende,
                // motor depois — como o Davi fazia na mão.
                var eletrica = Botoes["eletrica"];
                Teclas.ApertarCombinacaoComScanCode(
                    eletrica.ComAlt, eletrica.Tecla, SegurarTeclaMs);
                Thread.Sleep(EsperaGiroChaveMs);
                // Se o foco saiu do jogo na pausa, não aperta o
                // motor em outro programa: avisa o que aconteceu.
                if (!JogoEmFoco())
                    return "A elétrica ligou, mas o ETS2 saiu de foco " +
                           "antes do motor. Clica na janela do jogo e " +
                           "usa o botão Motor.";
                var motor = Botoes["motor"];
                Teclas.ApertarCombinacaoComScanCode(
                    motor.ComAlt, motor.Tecla, SegurarTeclaMs);
                return null;
            }
            var tecla = Botoes[botao];
            if (acao == "apertar")
            {
                ApertarSegurado(botao, tecla, conexao);
                return null;
            }
            Teclas.ApertarCombinacaoComScanCode(
                tecla.ComAlt, tecla.Tecla, SegurarTeclaMs, tecla.Estendida);
            return null;
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro apertando botão '{botao}' do ETS2: {ex.Message}");
            return "Não consegui apertar a tecla no PC. Tenta de novo.";
        }
        finally
        {
            if (altSegurado && AltSegurado()) Teclas.PressionarAlt();
        }
    }

    /// <summary>true se algum botão segurado agora usa Alt (freio do reboque).</summary>
    private bool AltSegurado()
    {
        lock (_cadeadoSegurados)
            return _segurados.Keys.Any(id => Botoes[id].ComAlt);
    }

    /// <summary>
    /// Abaixa a tecla de um botão de segurar para esta conexão e
    /// arma o teto de tempo. Se outro aparelho já segura o mesmo
    /// botão, a tecla já está abaixada: só registra o novo dono.
    /// </summary>
    private void ApertarSegurado(string botao, BotaoTecla tecla, Guid conexao)
    {
        lock (_cadeadoSegurados)
        {
            if (!_segurados.TryGetValue(botao, out var donos))
            {
                donos = new Dictionary<Guid, DateTime>();
                _segurados[botao] = donos;
            }
            var primeiroDono = donos.Count == 0;
            donos[conexao] = DateTime.Now + TetoSegurando;
            if (primeiroDono)
                Teclas.PressionarCombinacaoComScanCode(
                    tecla.ComAlt, tecla.Tecla, tecla.Estendida);
        }
    }

    /// <summary>
    /// Solta um botão segurado por esta conexão; a tecla física só
    /// sobe quando o último dono solta. Sem dono, não faz nada.
    /// </summary>
    private void SoltarSegurado(string botao, Guid conexao)
    {
        lock (_cadeadoSegurados)
        {
            if (!_segurados.TryGetValue(botao, out var donos)) return;
            if (!donos.Remove(conexao)) return;
            if (donos.Count > 0) return;
            _segurados.Remove(botao);
            var tecla = Botoes[botao];
            Teclas.SoltarCombinacaoComScanCode(
                tecla.ComAlt, tecla.Tecla, tecla.Estendida);
        }
    }

    /// <summary>
    /// Solta tudo que uma conexão estava segurando. Chamado pelo
    /// servidor quando o app desconecta (fechou, Wi-Fi caiu, token
    /// revogado): dedo que sumiu nunca deixa tecla presa.
    /// </summary>
    public void SoltarSeguradosDaConexao(Guid conexao)
    {
        List<string> botoes;
        lock (_cadeadoSegurados)
            botoes = _segurados
                .Where(par => par.Value.ContainsKey(conexao))
                .Select(par => par.Key)
                .ToList();
        foreach (var botao in botoes) SoltarSegurado(botao, conexao);
    }

    /// <summary>
    /// Vigia dos segurados, chamado a cada leitura da telemetria:
    /// solta quem passou do teto de tempo e, se o jogo perdeu o
    /// foco, solta tudo (tecla segurada fora do jogo só atrapalha).
    /// </summary>
    private void VerificarSegurados()
    {
        List<(string Botao, Guid Conexao)> vencidos;
        bool temSegurado;
        lock (_cadeadoSegurados)
        {
            temSegurado = _segurados.Count > 0;
            var agora = DateTime.Now;
            vencidos = _segurados
                .SelectMany(par => par.Value
                    .Where(dono => dono.Value <= agora)
                    .Select(dono => (par.Key, dono.Key)))
                .ToList();
        }
        if (!temSegurado) return;
        if (!JogoEmFoco())
        {
            List<(string, Guid)> todos;
            lock (_cadeadoSegurados)
                todos = _segurados
                    .SelectMany(par => par.Value.Keys
                        .Select(conexao => (par.Key, conexao)))
                    .ToList();
            foreach (var (botao, conexao) in todos)
                SoltarSegurado(botao, conexao);
            Configuracao.RegistrarLog(
                "ETS2 saiu de foco: botões segurados foram soltos");
            return;
        }
        foreach (var (botao, conexao) in vencidos)
        {
            SoltarSegurado(botao, conexao);
            Configuracao.RegistrarLog(
                $"botão '{botao}' segurado por tempo demais: solto pelo teto");
        }
    }

    /// <summary>
    /// true se a janela em foco no PC é do ETS2 (mesma conferência do
    /// legado: GetForegroundWindow → processo eurotrucks2).
    /// </summary>
    private static bool JogoEmFoco()
    {
        try
        {
            var janela = GetForegroundWindow();
            if (janela == IntPtr.Zero) return false;
            GetWindowThreadProcessId(janela, out var pid);
            if (pid == 0) return false;
            using var processo = Process.GetProcessById((int)pid);
            return string.Equals(processo.ProcessName, ProcessoDoJogo,
                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            // Processo sumiu no meio da conferência etc.: trata como
            // fora de foco — na dúvida, nenhuma tecla é apertada.
            return false;
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    // ------------------------------------------------------------------
    // Laço de leitura: lê, guarda, avisa se mudou; espera conforme a
    // situação e repete, a vida toda do agente.
    // ------------------------------------------------------------------

    private async Task LacoDeLeituraAsync()
    {
        while (!_cancelar.IsCancellationRequested)
        {
            TimeSpan espera;
            try
            {
                espera = LerAgora();
            }
            catch (Exception ex)
            {
                // Rede de segurança: o módulo nunca derruba o agente.
                Configuracao.RegistrarLog($"erro inesperado no módulo ETS2: {ex}");
                DefinirSituacao("erro",
                    "Algo deu errado lendo a telemetria do ETS2. " +
                    "Detalhes no log do Bastidor.",
                    jogoRodando: JogoRodando());
                espera = LeituraEmErro;
            }

            try
            {
                await Task.Delay(espera, _cancelar.Token);
            }
            catch (OperationCanceledException)
            {
                break; // agente encerrando
            }
        }
    }

    /// <summary>
    /// Uma leitura completa da telemetria: atualiza o estado guardado,
    /// avisa o app se mudou e devolve quanto esperar até a próxima.
    /// </summary>
    private TimeSpan LerAgora()
    {
        // Vigia dos botões segurados roda junto da leitura (100 ms
        // com o jogo aberto): foco perdido ou teto vencido solta.
        VerificarSegurados();
        lock (_cadeado) _ultimaLeitura = DateTime.Now;

        var bytes = LerMemoriaDoPlugin(out var falhaDeLeitura);
        if (bytes is null)
        {
            // Sem memória compartilhada: jogo fechado é o caso comum;
            // jogo aberto assim é plugin faltando/não aceito.
            if (!JogoRodando())
            {
                DefinirSituacao("fechado", null, jogoRodando: false);
                return LeituraFechado;
            }
            if (falhaDeLeitura is not null)
                RegistrarSituacao($"falha lendo SCSTelemetry: {falhaDeLeitura}");
            DefinirSituacao("erro",
                "O ETS2 está aberto, mas a telemetria não chegou. Confere se o " +
                "plugin de telemetria (scs-sdk-plugin) está instalado na pasta " +
                "de plugins do jogo e aceita o aviso de recursos avançados do " +
                "SDK ao abrir o jogo.",
                jogoRodando: true);
            return LeituraEmErro;
        }

        var sdkAtivo = bytes[0] != 0;
        var revisao = BitConverter.ToUInt32(bytes, 40);
        if (!sdkAtivo || revisao != RevisaoEsperada)
        {
            // Memória existe mas não serve: com o jogo fechado é só
            // resto parado (fechado); com ele aberto, orienta o conserto.
            if (!JogoRodando())
            {
                DefinirSituacao("fechado", null, jogoRodando: false);
                return LeituraFechado;
            }
            if (!sdkAtivo)
            {
                RegistrarSituacao($"sdkActive=0 rev={revisao}");
                DefinirSituacao("erro",
                    "O plugin de telemetria carregou, mas o SDK está inativo. " +
                    "Fecha e abre o ETS2 aceitando o aviso de recursos " +
                    "avançados do SDK que aparece ao abrir o jogo.",
                    jogoRodando: true);
            }
            else
            {
                RegistrarSituacao($"rev={revisao} esperada={RevisaoEsperada}");
                DefinirSituacao("erro",
                    $"O plugin de telemetria é de uma revisão incompatível " +
                    $"(lida {revisao}, esperada {RevisaoEsperada}). Instala a " +
                    "versão do scs-sdk-plugin de revisão 12 na pasta de " +
                    "plugins do jogo.",
                    jogoRodando: true);
            }
            return LeituraEmErro;
        }

        // Telemetria ativa e na revisão certa: traduz para o protocolo.
        // Arredondamentos aqui são o que segura a enxurrada de avisos:
        // velocidade em km/h inteiro e rpm na dezena só mudam quando
        // a mudança é de verdade.
        // Valor não finito (memória ainda inicializando) vira zero:
        // NaN/infinito nem JSON válido é, e derrubaria o aviso ao app.
        float Numero(int deslocamento)
        {
            var valor = BitConverter.ToSingle(bytes, deslocamento);
            return float.IsFinite(valor) ? valor : 0f;
        }
        var capacidade = Numero(704);
        var combustivel = Numero(1000);
        var dano = Math.Max(
            Math.Max(Numero(1036), Numero(1040)),
            Math.Max(Numero(1044), Math.Max(Numero(1048), Numero(1052))));
        var marca = Texto(bytes, 2364);
        var modelo = Texto(bytes, 2492);
        // Painel do caminhão: temperatura e limite passam por
        // conferência de sanidade antes de ir para o app (abaixo).
        var temperaturaAgua = Numero(1024);
        var limiteViaKmh = Numero(1068) * 3.6;

        lock (_cadeado)
        {
            _estado = "ok";
            _erro = null;
            _jogoRodando = true;
            _pausado = bytes[4] != 0;
            _velocidadeKmh = (int)Math.Round(Numero(948) * 3.6);
            _marcha = BitConverter.ToInt32(bytes, 508);
            _rpm = (int)(Math.Round(Numero(952) / 10.0) * 10);
            _rpmMax = (int)Math.Round(Numero(740));
            _combustivelPct = capacidade > 0
                ? Math.Round(Math.Clamp(combustivel / capacidade, 0f, 1f) * 100, 1)
                : 0;
            _danoPct = Math.Round(Math.Clamp(dano, 0f, 1f) * 100, 1);
            // Limite da via só vai quando o jogo informa um valor
            // plausível; sem limite (≤ 0 ou acima de 200 km/h) vai
            // null, sem inventar número para o painel.
            _limiteViaKmh = limiteViaKmh > 0 && limiteViaKmh <= 200
                ? (int)Math.Round(limiteViaKmh)
                : null;
            // Temperatura absurda (memória ainda inicializando)
            // vira zero, igual aos outros valores não finitos.
            _temperaturaAguaC = temperaturaAgua >= -50f
                                && temperaturaAgua <= 200f
                ? Math.Round(temperaturaAgua, 1)
                : 0;
            // Pressão do ar vem em psi no SDK; o painel mostra bar.
            _pressaoArBar = Math.Round(
                Math.Max(Numero(992) / 14.5038, 0), 1);
            _carga = Texto(bytes, 2620);
            _destino = Texto(bytes, 2748);
            _caminhao = $"{marca} {modelo}".Trim();
            _motor = bytes[1576] != 0;
            _freioEstacionamento = bytes[1566] != 0;
            _limpador = bytes[1577] != 0;
            _setaEsquerda = bytes[1580] != 0;
            _setaDireita = bytes[1581] != 0;
            _luzes = bytes[1584] != 0 ? 3
                : bytes[1583] != 0 ? 2
                : bytes[1582] != 0 ? 1
                : 0;
            _reboqueConectado = bytes[6080] != 0;
        }
        RegistrarSituacao("telemetria ativa");
        AvisarMudanca();
        return LeituraNormal;
    }

    /// <summary>
    /// Abre a memória do plugin só para leitura e copia os bytes.
    /// Null se ela não existir/não abrir; "falha" traz o detalhe
    /// técnico para o log quando não foi só ausência.
    /// Abrir e fechar a cada leitura (como o legado) evita ficar
    /// preso numa memória velha quando o jogo fecha e reabre.
    /// </summary>
    private static byte[]? LerMemoriaDoPlugin(out string? falha)
    {
        falha = null;
        foreach (var nome in NomesDaMemoria)
        {
            try
            {
                // OpenExisting(nome) sem direitos pede leitura+escrita
                // e o plugin pode negar; pedir só leitura.
                using var memoria = MemoryMappedFile.OpenExisting(
                    nome, MemoryMappedFileRights.Read);
                using var visao = memoria.CreateViewAccessor(
                    0, TamanhoDaLeitura, MemoryMappedFileAccess.Read);
                var bytes = new byte[TamanhoDaLeitura];
                visao.ReadArray(0, bytes, 0, TamanhoDaLeitura);
                return bytes;
            }
            catch (Exception ex) when (ex is FileNotFoundException
                                       or DirectoryNotFoundException)
            {
                // Nome não existe: tenta a variante seguinte.
            }
            catch (Exception ex)
            {
                falha = $"{ex.GetType().Name}: {ex.Message}";
            }
        }
        return null;
    }

    /// <summary>true se o processo do jogo está aberto neste PC.</summary>
    private static bool JogoRodando()
    {
        try
        {
            var processos = Process.GetProcessesByName(ProcessoDoJogo);
            foreach (var processo in processos) processo.Dispose();
            return processos.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Texto UTF-8 de 64 bytes terminado em zero, no deslocamento dado.</summary>
    private static string Texto(byte[] bytes, int deslocamento)
    {
        var fim = deslocamento;
        while (fim < deslocamento + 64 && bytes[fim] != 0) fim++;
        return fim == deslocamento
            ? ""
            : Encoding.UTF8.GetString(bytes, deslocamento, fim - deslocamento).Trim();
    }

    /// <summary>
    /// Marca a situação sem telemetria (fechado/erro), zera os valores
    /// do painel e avisa o app. Só registra no log quando muda.
    /// </summary>
    private void DefinirSituacao(string estado, string? erro, bool jogoRodando)
    {
        bool mudou;
        lock (_cadeado)
        {
            mudou = _estado != estado || _erro != erro
                    || _jogoRodando != jogoRodando;
            _estado = estado;
            _erro = erro;
            _jogoRodando = jogoRodando;
            _pausado = false;
            _velocidadeKmh = 0;
            _marcha = 0;
            _rpm = 0;
            _rpmMax = 0;
            _combustivelPct = 0;
            _danoPct = 0;
            _limiteViaKmh = null;
            _temperaturaAguaC = 0;
            _pressaoArBar = 0;
            _carga = "";
            _destino = "";
            _caminhao = "";
            _motor = false;
            _freioEstacionamento = false;
            _limpador = false;
            _setaEsquerda = false;
            _setaDireita = false;
            _luzes = 0;
            _reboqueConectado = false;
        }
        if (mudou)
        {
            Configuracao.RegistrarLog(erro is null
                ? "ETS2 fechado (modo Gaming em espera)"
                : $"ETS2 em erro: {erro}");
        }
        AvisarMudanca();
    }

    /// <summary>Registra a situação técnica no log só quando ela muda.</summary>
    private void RegistrarSituacao(string situacao)
    {
        lock (_cadeado)
        {
            if (situacao == _ultimaSituacaoRegistrada) return;
            _ultimaSituacaoRegistrada = situacao;
        }
        Configuracao.RegistrarLog($"ETS2: {situacao}");
    }

    // ------------------------------------------------------------------
    // Aviso ao app (coalescência igual à do módulo do OBS)
    // ------------------------------------------------------------------

    /// <summary>
    /// Avisa o app que o estado mudou, juntando rajadas: espera um
    /// instante de silêncio (velocidade/rpm mudam a cada leitura) e
    /// nunca repete o mesmo retrato duas vezes.
    /// </summary>
    private void AvisarMudanca()
    {
        int geracao;
        lock (_cadeado)
        {
            geracao = ++_geracaoAviso;
            _avisoDesde ??= DateTime.Now;
        }
        _ = EnviarAvisoAsync(geracao);
    }

    private async Task EnviarAvisoAsync(int geracao)
    {
        try
        {
            await Task.Delay(SilencioDoAviso);
            lock (_cadeado)
            {
                if (_avisoDesde is null) return; // outra geração já avisou
                var quieto = geracao == _geracaoAviso;
                var demorou = DateTime.Now - _avisoDesde.Value > AvisoMaximo;
                if (!quieto && !demorou) return; // a geração nova avisa
                _avisoDesde = null;
            }
            // Serializado: duas gerações nunca avisam fora de ordem.
            lock (_cadeadoAviso)
            {
                if (geracao < _geracaoAvisada) return;
                _geracaoAvisada = geracao;
                var estado = Retrato();
                var assinatura = estado.ToJsonString();
                lock (_cadeado)
                {
                    if (assinatura == _ultimaAssinatura) return;
                    _ultimaAssinatura = assinatura;
                }
                EstadoMudou?.Invoke(estado);
            }
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro avisando estado do ETS2: {ex.Message}");
        }
    }

    public void Dispose()
    {
        // Cancela o laço de leitura; o encerramento do agente não
        // espera a próxima leitura. E solta qualquer tecla segurada:
        // agente fechando nunca deixa tecla presa no Windows.
        _cancelar.Cancel();
        lock (_cadeadoSegurados)
        {
            foreach (var (botao, _) in _segurados)
            {
                var tecla = Botoes[botao];
                Teclas.SoltarCombinacaoComScanCode(
                    tecla.ComAlt, tecla.Tecla, tecla.Estendida);
            }
            _segurados.Clear();
        }
    }
}
