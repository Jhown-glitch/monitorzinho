using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Descoberta na rede local (mDNS/DNS-SD), implementação própria e simples,
/// sem biblioteca externa:
/// - Escuta perguntas por "_bastidor._tcp.local" no grupo multicast
///   224.0.0.251:5353 e responde PTR + SRV + TXT + A.
/// - Também se anuncia sozinho a cada minuto (resposta não solicitada),
///   para o app encontrar o PC mesmo se perdeu a primeira resposta.
/// Se a rede bloquear multicast, o caminho garantido continua sendo
/// digitar endereço + PIN (mostrados na janela de pareamento).
/// </summary>
internal sealed class DescobertaMdns : IDisposable
{
    private static readonly IPAddress GrupoMulticast = IPAddress.Parse("224.0.0.251");
    private const int PortaMdns = 5353;
    private const string Servico = "_bastidor._tcp.local";

    private readonly string _instancia; // ex.: "PC do Davi._bastidor._tcp.local"
    private readonly string _hospedeiro; // ex.: "pc-do-davi.local"
    private UdpClient? _udp;
    private CancellationTokenSource? _cancelar;
    private System.Threading.Timer? _anuncioPeriodico;

    public DescobertaMdns()
    {
        var nomeSeguro = new string(Configuracao.NomeDoPc
            .ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray()).Trim('-');
        if (string.IsNullOrEmpty(nomeSeguro)) nomeSeguro = "pc";
        _instancia = $"{Configuracao.NomeDoPc}.{Servico}";
        _hospedeiro = $"{nomeSeguro}.local";
    }

    public void Iniciar()
    {
        try
        {
            _udp = new UdpClient();
            _udp.Client.SetSocketOption(SocketOptionLevel.Socket,
                SocketOptionName.ReuseAddress, true);
            _udp.Client.Bind(new IPEndPoint(IPAddress.Any, PortaMdns));
            _udp.JoinMulticastGroup(GrupoMulticast);
            _cancelar = new CancellationTokenSource();
            _ = EscutarAsync(_cancelar.Token);
            _anuncioPeriodico = new System.Threading.Timer(
                _ => Anunciar(), null, TimeSpan.FromSeconds(2), TimeSpan.FromMinutes(1));
            Configuracao.RegistrarLog("descoberta mDNS ativa (_bastidor._tcp)");
        }
        catch (Exception ex)
        {
            // Sem mDNS o agente continua útil: endereço + PIN na mão.
            Configuracao.RegistrarLog($"mDNS indisponível: {ex.Message}");
        }
    }

    private async Task EscutarAsync(CancellationToken cancelar)
    {
        while (!cancelar.IsCancellationRequested && _udp is not null)
        {
            try
            {
                var recebido = await _udp.ReceiveAsync(cancelar);
                if (EhPerguntaPeloServico(recebido.Buffer))
                    Anunciar();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Configuracao.RegistrarLog($"erro escutando mDNS: {ex.Message}");
                await Task.Delay(2000, cancelar).ContinueWith(_ => { });
            }
        }
    }

    /// <summary>É uma pergunta DNS (não resposta) pelo nosso serviço?</summary>
    private static bool EhPerguntaPeloServico(byte[] pacote)
    {
        if (pacote.Length < 12) return false;
        var flags = (pacote[2] << 8) | pacote[3];
        if ((flags & 0x8000) != 0) return false; // é resposta, não pergunta
        var perguntas = (pacote[4] << 8) | pacote[5];
        var pos = 12;
        for (var i = 0; i < perguntas && pos < pacote.Length; i++)
        {
            var nome = LerNome(pacote, ref pos);
            pos += 4; // tipo + classe
            if (nome.Equals(Servico, StringComparison.OrdinalIgnoreCase) ||
                nome.Equals("_services._dns-sd._udp.local", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>Monta e envia a resposta mDNS com PTR, SRV, TXT e A.</summary>
    private void Anunciar()
    {
        if (_udp is null) return;
        try
        {
            var pacote = MontarResposta();
            _udp.Send(pacote, pacote.Length, new IPEndPoint(GrupoMulticast, PortaMdns));
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"erro anunciando mDNS: {ex.Message}");
        }
    }

    private byte[] MontarResposta()
    {
        using var fluxo = new MemoryStream();
        void U16(int valor)
        {
            fluxo.WriteByte((byte)(valor >> 8));
            fluxo.WriteByte((byte)valor);
        }
        void U32(int valor)
        {
            U16(valor >> 16);
            U16(valor & 0xFFFF);
        }
        void Nome(string nome)
        {
            foreach (var rotulo in nome.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                var bytes = Encoding.UTF8.GetBytes(rotulo);
                fluxo.WriteByte((byte)bytes.Length);
                fluxo.Write(bytes);
            }
            fluxo.WriteByte(0);
        }
        void Registro(string nome, int tipo, Action escreverDados)
        {
            Nome(nome);
            U16(tipo);
            U16(0x8001); // classe IN + bit "cache flush"
            U32(120);    // TTL de 2 minutos
            // Comprimento dos dados: reserva 2 bytes e volta para preencher.
            var posicaoComprimento = fluxo.Position;
            U16(0);
            var inicio = fluxo.Position;
            escreverDados();
            var comprimento = (int)(fluxo.Position - inicio);
            fluxo.Position = posicaoComprimento;
            U16(comprimento);
            fluxo.Position = inicio + comprimento;
        }

        var enderecos = EnderecosLocais();
        var totalRegistros = 3 + enderecos.Count;

        U16(0);        // id (mDNS usa 0)
        U16(0x8400);   // resposta autoritativa
        U16(0);        // perguntas
        U16(totalRegistros);
        U16(0);        // autoridade
        U16(0);        // adicionais

        // PTR: _bastidor._tcp.local -> instância
        Registro(Servico, 12, () => Nome(_instancia));
        // SRV: instância -> hospedeiro:porta
        Registro(_instancia, 33, () =>
        {
            U16(0); // prioridade
            U16(0); // peso
            U16(Configuracao.Porta);
            Nome(_hospedeiro);
        });
        // TXT: informações extras para o app
        Registro(_instancia, 16, () =>
        {
            foreach (var texto in new[]
                     {
                         $"nome={Configuracao.NomeDoPc}",
                         $"versao={Configuracao.VersaoAgente}",
                         $"protocolo={Configuracao.VersaoProtocolo}",
                     })
            {
                var bytes = Encoding.UTF8.GetBytes(texto);
                fluxo.WriteByte((byte)bytes.Length);
                fluxo.Write(bytes);
            }
        });
        // A: hospedeiro -> cada IPv4 local
        foreach (var endereco in enderecos)
        {
            Registro(_hospedeiro, 1, () =>
            {
                var bytes = endereco.GetAddressBytes();
                fluxo.Write(bytes, 0, bytes.Length);
            });
        }

        return fluxo.ToArray();
    }

    /// <summary>IPv4 das interfaces ativas (sem loopback).</summary>
    private static List<IPAddress> EnderecosLocais()
    {
        var lista = new List<IPAddress>();
        foreach (var placa in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (placa.OperationalStatus != OperationalStatus.Up) continue;
            if (placa.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var info in placa.GetIPProperties().UnicastAddresses)
            {
                if (info.Address.AddressFamily == AddressFamily.InterNetwork)
                    lista.Add(info.Address);
            }
        }
        return lista;
    }

    /// <summary>Lê um nome DNS (com ponteiros de compressão) e avança a posição.</summary>
    private static string LerNome(byte[] pacote, ref int pos)
    {
        var partes = new List<string>();
        var saltos = 0;
        while (pos < pacote.Length)
        {
            var tamanho = pacote[pos];
            if (tamanho == 0)
            {
                pos++;
                break;
            }
            if ((tamanho & 0xC0) == 0xC0)
            {
                // Ponteiro para outro ponto do pacote.
                if (pos + 1 >= pacote.Length || ++saltos > 10) break;
                var destino = ((tamanho & 0x3F) << 8) | pacote[pos + 1];
                pos += 2;
                var copia = destino;
                partes.Add(LerNome(pacote, ref copia));
                break;
            }
            pos++;
            if (pos + tamanho > pacote.Length) break;
            partes.Add(Encoding.UTF8.GetString(pacote, pos, tamanho));
            pos += tamanho;
        }
        return string.Join(".", partes.Where(p => p.Length > 0));
    }

    public void Dispose()
    {
        _anuncioPeriodico?.Dispose();
        _cancelar?.Cancel();
        _udp?.Dispose();
    }
}
