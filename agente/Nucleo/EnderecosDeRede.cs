using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Bastidor.Agente.Nucleo;

/// <summary>
/// Endereços IPv4 que o agente anuncia (mDNS) e mostra na janela do PIN.
///
/// Só entram endereços da rede de casa (faixas privadas 192.168/16,
/// 10/8 e 172.16/12), preferindo cabo (Ethernet) e Wi-Fi. Túneis e VPNs
/// ficam de fora: no teste real de 2026-12-28 o mDNS anunciou também o
/// IP da VPN Radmin (26.206.x) e o celular tentou o endereço errado.
/// Se nenhum endereço privado existir, mantém o comportamento antigo
/// (todos os IPv4 ativos, sem loopback) para não ficar sem anúncio.
/// </summary>
internal static class EnderecosDeRede
{
    // Nomes/descrições típicos de adaptadores virtuais e VPNs. Um endereço
    // desses só é usado se não houver nenhuma interface "de verdade".
    private static readonly string[] SinaisDeVirtual =
    {
        "vpn", "radmin", "hamachi", "tailscale", "zerotier", "wireguard",
        "openvpn", "virtual", "vmware", "virtualbox", "hyper-v", "wsl",
        "docker", "tunnel", "tun", "tap",
    };

    /// <summary>IPv4 da rede de casa, do mais provável para o menos.</summary>
    public static List<IPAddress> DaRedeDeCasa()
    {
        var candidatos = new List<(IPAddress Endereco, int Pontos)>();
        var reserva = new List<IPAddress>();

        foreach (var placa in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (placa.OperationalStatus != OperationalStatus.Up) continue;
            if (placa.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

            var tunel = placa.NetworkInterfaceType is
                NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp;
            var virtual_ = tunel || PareceVirtual(placa);

            foreach (var info in placa.GetIPProperties().UnicastAddresses)
            {
                var endereco = info.Address;
                if (endereco.AddressFamily != AddressFamily.InterNetwork) continue;
                if (IPAddress.IsLoopback(endereco)) continue;

                reserva.Add(endereco);
                if (virtual_ || !EhPrivado(endereco)) continue;

                // Pontuação: cabo/Wi-Fi primeiro; entre faixas privadas,
                // 192.168 é a cara típica de rede de casa, depois 10 e
                // por último 172.16/12 (muito usada por VPN/empresa).
                var pontos = placa.NetworkInterfaceType switch
                {
                    NetworkInterfaceType.Ethernet => 0,
                    NetworkInterfaceType.Wireless80211 => 10,
                    _ => 20,
                };
                var primeiro = endereco.GetAddressBytes()[0];
                pontos += primeiro switch { 192 => 0, 10 => 1, _ => 2 };
                candidatos.Add((endereco, pontos));
            }
        }

        var ordenados = candidatos
            .OrderBy(c => c.Pontos)
            .Select(c => c.Endereco)
            .Distinct()
            .ToList();
        return ordenados.Count > 0 ? ordenados : reserva.Distinct().ToList();
    }

    /// <summary>Faixas privadas IPv4: 192.168/16, 10/8 e 172.16/12.</summary>
    private static bool EhPrivado(IPAddress endereco)
    {
        var b = endereco.GetAddressBytes();
        return b[0] == 192 && b[1] == 168
            || b[0] == 10
            || b[0] == 172 && b[1] >= 16 && b[1] <= 31;
    }

    private static bool PareceVirtual(NetworkInterface placa)
    {
        var texto = $"{placa.Name} {placa.Description}".ToLowerInvariant();
        return SinaisDeVirtual.Any(sinal => texto.Contains(sinal));
    }
}
