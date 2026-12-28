# Bastidor — agente (PC)

Programa C#/.NET que mora na bandeja do Windows e conversa com o aplicativo
Android pela rede local. Contrato com o app: `../protocolo/PROTOCOLO.md`.

## O que já tem (MVP, Partes 0–2)

- **Bandeja** (`Bandeja/`): ícone roxo, menu de parear/revogar, janela do PIN.
- **Núcleo** (`Nucleo/`): servidor WebSocket na porta 8766, descoberta mDNS
  `_bastidor._tcp`, pareamento por PIN de 6 dígitos (5 min, uso único) com
  token por aparelho revogável, ping/pong e retrato inicial.
- **Mídia** (`Midia/`): Spotify via sessão de mídia do Windows (SMTC) com
  reserva pelo título da janela; comandos por teclas de mídia/volume.
- **Deck** (`Deck/`): grade de atalhos configurável em
  `%AppData%\Bastidor\deck.json` (criada com programas comuns + teclas).

Dados locais (tokens, grade, log) ficam em `%AppData%\Bastidor`, fora do
repositório. Nada de segredo no código.

## Compilar

Compilação oficial: GitHub Actions (`.github/workflows/agente.yml`), que
publica o `Bastidor.exe` como artifact a cada mudança em `agente/`.

Na mão, com o SDK do .NET 8 instalado:

```powershell
dotnet publish agente/Bastidor.Agente.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

## Primeira execução

- O SmartScreen pode avisar (programa sem assinatura digital):
  "Mais informações → Executar assim mesmo".
- Se o Windows ainda não tiver liberado a rede, o agente mostra uma
  janela explicando e oferece **"Liberar agora"**: com o clique, ele pede
  a confirmação de administrador (UAC) uma única vez e faz sozinho a
  reserva de URL (`http://+:8766/`) e a regra de firewall de entrada
  (TCP 8766, só rede Particular). Recusar não quebra nada: ele escuta só
  neste PC e o menu da bandeja guarda "Liberar acesso da rede…" para
  tentar depois. Nas próximas aberturas já nasce liberado.
- A descoberta (mDNS) e a janela do PIN anunciam só endereços da rede de
  casa (faixas privadas, cabo/Wi-Fi) — IP de VPN fica de fora.
