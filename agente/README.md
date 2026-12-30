# Bastidor — agente (PC)

Programa C#/.NET que mora na bandeja do Windows e conversa com o aplicativo
Android pela rede local. Contrato com o app: `../protocolo/PROTOCOLO.md`.

## O que já tem (MVP + Streamer/OBS + Gaming/ETS2)

- **Bandeja** (`Bandeja/`): ícone azul-noite, menu de parear/revogar, janela
  do PIN e janela "Senha do OBS…". As cores das janelas, do menu e do ícone
  vêm todas da paleta "Noite calma" em `Nucleo/Paleta.cs` (único lugar).
- **Núcleo** (`Nucleo/`): servidor WebSocket na porta 8766, descoberta mDNS
  `_bastidor._tcp`, pareamento por PIN de 6 dígitos (5 min, uso único) com
  token por aparelho revogável, ping/pong e retrato inicial.
- **Mídia** (`Midia/`): Spotify via sessão de mídia do Windows (SMTC) com
  reserva pelo título da janela; comandos por teclas de mídia. O volume
  é a barrinha dentro do Spotify quando a conta está conectada (Web API
  oficial, OAuth PKCE; janela "Spotify (volume)…" na bandeja — criar um
  app em developer.spotify.com/dashboard, cadastrar o retorno
  `http://127.0.0.1:8767/callback` e colar o Client ID; exige Premium);
  sem conta, volta ao volume mestre do Windows. Autorização cifrada em
  `%AppData%\Bastidor\spotify.json`, fora do repositório.
- **Deck** (`Deck/`): grade de atalhos configurável em
  `%AppData%\Bastidor\deck.json` (criada com programas comuns + teclas).
- **Streamer** (`Streamer/`): OBS Studio pelo obs-websocket v5
  (`ws://127.0.0.1:4455`): cenas, fontes de áudio com volume/mudo e
  iniciar/parar live e gravação, com reconexão automática. OBS fechado
  aparece no app como "fechado", sem derrubar os outros módulos.
- **Gaming** (`Gaming/`): telemetria do Euro Truck Simulator 2 pelo
  plugin RenCloud/scs-sdk-plugin (revisão 12) e botões que apertam as
  teclas padrão do jogo, só com o ETS2 em foco no PC. Jogo fechado
  aparece no app como "fechado"; jogo aberto sem telemetria aparece
  como erro orientando o conserto, sem derrubar os outros módulos.

Dados locais (tokens, grade, senha do OBS, log) ficam em
`%AppData%\Bastidor`, fora do repositório. Nada de segredo no código.

## OBS (modo Streamer)

- No OBS, liga o servidor WebSocket em **Ferramentas → Configurações do
  servidor WebSocket** (porta padrão 4455). Sem isso, o app mostra o OBS
  como fechado.
- Se lá tiver senha, informa a mesma no agente: botão direito no ícone da
  bandeja → **"Senha do OBS…"**. Ela fica em `%AppData%\Bastidor\obs.json`,
  fora do repositório, e salvar/limpar reconecta na hora. Sem senha no OBS,
  não precisa fazer nada (ou limpa a salva).
- Senha recusada aparece no app como erro pedindo para conferir a senha na
  bandeja; o agente tenta de novo a cada ~15s (e a cada ~5s com o OBS
  fechado), então abrir o OBS depois já conecta sozinho.

## ETS2 (modo Gaming)

- Instala o plugin **RenCloud/scs-sdk-plugin** (revisão 12) na pasta
  de plugins do jogo (`bin/win_x64/plugins` da instalação do ETS2) e,
  ao abrir o jogo, aceita o aviso de recursos avançados do SDK. Sem
  isso, o app mostra o erro orientando instalar/aceitar; com o jogo
  fechado, mostra só "fechado".
- Os botões do app são o **kit completo** (55 botões em 6 seções),
  apertando pelo scan code, segurando ~150 ms, e só com o jogo em
  foco no PC. As teclas são as do perfil **"Jhown"** do Davi:
  controles que não tinham tecla nesse perfil ganharam combinações
  com Alt no `controls.sii` dele (tabela completa id → tecla no
  `../protocolo/PROTOCOLO.md`, Parte 4). Em outro perfil, o botão só
  funciona se a mesma tecla estiver atribuída ao mesmo controle.
  O botão **Giro de chave** é sequência: elétrica `Q`, espera
  ~800 ms, motor `E`. Buzina, buzina a ar, sinal de luz e freio do
  reboque são **de segurar** (tecla abaixada enquanto o dedo
  estiver no botão; o agente solta na desconexão do app, na perda
  de foco do jogo ou após 30 s).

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

## Atualização automática

O agente confere a release mais nova do repositório oficial
(`Jhown-glitch/monitorzinho`) ao abrir e a cada 6 horas, e também pelo
menu da bandeja → **"Verificar atualizações"**. Havendo versão nova,
aparece o item **"Atualização disponível: X.Y.Z"** e um balão — nada é
baixado antes do clique. Ao clicar e confirmar, ele baixa o
`Bastidor.exe` da release para uma pasta temporária, confere o SHA-256
contra o `SHA256SUMS.txt` da mesma release (não conferiu, descarta),
renomeia o executável atual para `Bastidor.exe.anterior`, coloca o novo
no lugar e relança; a reserva `.anterior` é apagada na subida seguinte,
depois que a versão nova provou que abre. Falha em qualquer passo deixa
a versão atual intacta e explica em português, com detalhe no log.

A versão que o agente anuncia e compara vem embutida no executável: o
workflow de release injeta a da tag; compilação comum usa a do
`.csproj`. A 0.2.0 é a estreia do sistema e ainda é baixada na mão uma
última vez — daí em diante, atualização é um clique na bandeja.
