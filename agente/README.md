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
- Escutar na rede toda com `HttpListener` pode exigir permissão no Windows.
  Se o agente avisar que só escuta neste PC, roda uma vez como administrador
  ou libera a URL uma única vez:

```powershell
netsh http add urlacl url=http://+:8766/ user=Todos
```

- O firewall do Windows pode pedir liberação na primeira conexão do app;
  libera só para redes privadas.
