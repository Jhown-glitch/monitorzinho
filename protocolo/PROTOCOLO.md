# Bastidor — protocolo agente ⇄ app

Versão do protocolo: **1** · Status: rascunho da Parte 0 (2026-12-28), aprovado em essência pelo Davi em 2026-12-28

Este documento é o contrato entre o agente no PC (C#/.NET) e o aplicativo
Android (Kotlin). Os dois lados nascem separados, mas falam exatamente isto.
Mudou o protocolo, muda a versão e este documento no mesmo commit.

## 1. Princípios

- Tudo na rede local. Sem nuvem, sem conta, sem abrir porta no roteador.
- O PC é a fonte da verdade; o app exibe e comanda.
- Tempo real: o agente avisa o app quando algo muda (WebSocket), em vez de
  o app ficar perguntando.
- Um módulo quebrado não derruba os outros: cada módulo anuncia seu estado
  (`ok`, `fechado`, `erro`) e o app mostra isso sem travar.
- Mensagem desconhecida é ignorada, nunca quebra a conexão.

## 2. Descoberta do PC na rede

- O agente se anuncia por **mDNS** com o serviço `_bastidor._tcp`, nome
  amigável do PC (ex.: "PC do Davi") e a porta do servidor local.
- O app lista os agentes encontrados; o usuário toca no dele.
- Caminho garantido (se a descoberta falhar): **QR code** na tela do PC com
  endereço, porta e PIN de pareamento.
- Porta padrão do agente: **8766** (uma acima da 8765 do monitorzinho
  antigo, para os dois poderem coexistir durante a transição).
- Endereço da conversa: **`ws://IP-DO-PC:8766/ws`**. Um GET comum na
  porta responde um JSON de saúde (serviço, versão, nome do PC).

## 3. Pareamento e confiança

1. No PC, o usuário clica em "Parear aparelho" na bandeja. O agente gera um
   **PIN de 6 dígitos**, válido por 5 minutos e para um uso só, e mostra
   também o QR code equivalente.
2. O app envia o PIN uma única vez, na mesma conexão, como
   `nucleo.parear` com `dados {pin, aparelho}` e um `id`. Se conferir, o
   agente responde `resposta` com `ok: true` e um **token** longo e
   aleatório, guardado pelo app, que então reconecta apresentando o token.
3. Dali em diante, toda conexão apresenta o token. Sem token válido, o
   agente não aceita comando nenhum.
4. O PC lista os aparelhos pareados e pode **revogar** qualquer um; aparelho
   revogado volta para a tela de pareamento.
5. Tentativas erradas de PIN têm espera crescente (anti-força-bruta simples).

## 4. Conexão e apresentação

Ao conectar, os dois lados se apresentam antes de qualquer outra coisa:

```json
{ "tipo": "ola", "de": "app", "protocolo": 1, "app": "1.0.0",
  "aparelho": "Galaxy Tab", "token": "..." }
{ "tipo": "ola", "de": "agente", "protocolo": 1, "agente": "1.0.0",
  "pc": "PC do Davi", "modulos": ["midia", "deck", "streamer"] }
```

- Se as versões de protocolo forem incompatíveis, quem percebe avisa o
  usuário ("atualize o agente/app") e encerra com educação, sem erro feio.
- O agente manda um sinal de vida (`ping`) a cada 15 segundos; o app
  responde (`pong`). Silêncio por 45 segundos = conexão caiu, app tenta
  reconectar sozinho com espera crescente.

## 5. Formato das mensagens

Toda mensagem é um JSON com `tipo` no formato `modulo.acao`:

```json
{ "tipo": "midia.estado", "dados": { "tocando": true, "musica": "...", "artista": "..." } }
{ "tipo": "midia.comando", "dados": { "comando": "proxima" }, "id": "a1" }
{ "tipo": "resposta", "id": "a1", "ok": true }
```

- **Estado** (agente → app): o agente manda quando muda, e um retrato
  completo logo após a conexão.
- **Comando** (app → agente): leva um `id`; o agente responde `resposta`
  com o mesmo `id`, `ok` verdadeiro/falso e, se falhar, `erro` em português
  simples para mostrar na tela.
- Nomes de campos em português, sem acento, minúsculos.

## 6. Módulos e mensagens (cresce por parte)

### Parte 0–1: núcleo
- `nucleo.estado` — módulos disponíveis e estado de cada um.
- `nucleo.parear` / `nucleo.revogar` — fluxo da seção 3.

### Parte 2: mídia (Spotify) e deck — o MVP
- `midia.estado` — aberto/tocando, música, artista, capa, posição, duração, volume.
- `midia.comando` — `play`, `pausar`, `proxima`, `anterior`, `volume` (0–100).

#### Volume do Spotify (0.4.0)
A barra de volume é a barrinha **dentro do Spotify** quando a conta
está conectada no PC (Web API oficial: `GET /me/player` lê o
`volume_percent` do dispositivo ativo, `PUT /me/player/volume`
define). Sem conta, sem Premium ou sem dispositivo ativo, volta ao
volume mestre do Windows. Campos a mais em `midia.estado`:

- `volumeOrigem` — `"spotify"` ou `"windows"`: de quem é a barra.
- `spotifyConectado` — conta conectada no agente.
- `spotifyErro` — por que o volume do Spotify não está valendo
  (português simples), ou nulo.

O comando `volume` aceita absoluto (`{"comando":"volume","volume":60}`)
ou delta (`{"comando":"volume","delta":10}`) e não muda de formato:
quem decide o destino é o agente. Arrastar o slider gera pedidos
juntados dos dois lados (app no máximo a cada 250 ms, agente só o
último valor, um envio por vez) por causa do limite de taxa da API.
A leitura do volume do Spotify é conferida a cada ~6 s.

Conexão da conta (uma vez, no PC): OAuth Authorization Code + PKCE,
sem client secret. O usuário cria um app no Spotify Developer,
cadastra o retorno `http://127.0.0.1:8767/callback`, cola o
Client ID na janela "Spotify (volume)…" da bandeja e aceita no
navegador. Client ID e autorização (cifrada com DPAPI) ficam em
`%AppData%\Bastidor\spotify.json`, fora do repositório; a renovação
do token é automática. Controlar o player pela API exige Premium.
- `deck.estado` — grade de atalhos configurada (nome, ícone, grupo).
- `deck.acionar` — executar o atalho tocado (abrir programa ou tecla).

### Parte 3: streamer (OBS)
O agente conversa com o **obs-websocket v5** do OBS na porta 4455
(autenticação SHA-256 quando houver senha; a senha fica em arquivo local
do PC, fora do repositório) e traduz para o protocolo do Bastidor. O app
nunca fala direto com o OBS.

- `streamer.estado` — agente → app, no retrato inicial e quando muda; o
  app também pode pedir mandando `{"tipo": "streamer.estado"}`.

```json
{ "tipo": "streamer.estado", "dados": {
    "conectado": true, "estado": "ok",
    "cenaAtual": "Gameplay", "cenas": ["Início", "Gameplay", "Fim"],
    "aoVivo": false, "gravando": false,
    "fontes": [ { "nome": "Microfone", "volume": 80, "mudo": false } ],
    "erro": null } }
```

  - `estado`: `ok` (OBS conectado), `fechado` (OBS não está aberto ou o
    servidor WebSocket dele está desligado) ou `erro` (ex.: senha errada),
    com a explicação em `erro`, em português simples. Sem conexão,
    `conectado` é falso e as listas vêm vazias — o resto do Bastidor
    segue funcionando.
  - `fontes`: só as fontes de áudio do OBS, volume 0–100 e mudo.
- `streamer.cena` — comando, `dados {"cena": "Gameplay"}`: troca a cena
  atual do OBS.
- `streamer.audio` — comando, `dados {"fonte": "Microfone", "volume": 60}`
  e/ou `{"fonte": "Microfone", "mudo": true}`: volume (0–100) e/ou mudo
  de uma fonte.
- `streamer.transmissao` — comando, `dados {"acao": "..."}` com `acao`
  sendo `iniciar-live`, `parar-live`, `iniciar-gravacao` ou
  `parar-gravacao`. Parar live/gravação pede confirmação no app antes
  de enviar; o agente executa o que chegar.
- Comando com OBS desconectado ou recusado pelo OBS volta como `resposta`
  com `ok: false` e `erro` em português simples, sem derrubar a conexão.

### Parte 4: gaming (ETS2)
O agente lê a telemetria que o plugin **RenCloud/scs-sdk-plugin
(revisão 12)** publica na memória compartilhada `Local\SCSTelemetry`
(só leitura) enquanto o Euro Truck Simulator 2 roda, e aperta as
teclas padrão do jogo pelos botões do app. O app nunca fala direto
com o jogo nem com o plugin. Módulo aditivo: entra no `ola` e no
`nucleo.estado` como `gaming`, sem mudar a versão do protocolo.

- `gaming.estado` — agente → app, no retrato inicial e quando muda
  de forma relevante (velocidade em km/h inteiro, rpm na dezena;
  leitura a cada 100 ms e avisos coalescidos em 60 ms, até ~10 por
  segundo com o caminhão andando e os valores mudando — retrato
  igual ao anterior não é reenviado); o app também pode pedir mandando
  `{"tipo": "gaming.estado"}`, e aí o agente lê a telemetria na hora
  antes de responder.

```json
{ "tipo": "gaming.estado", "dados": {
    "conectado": true, "estado": "ok", "jogoRodando": true,
    "pausado": false, "velocidadeKmh": 82, "marcha": 12,
    "rpm": 1450, "rpmMax": 2500, "combustivelPct": 63.5,
    "danoPct": 2.0, "limiteViaKmh": 80, "temperaturaAguaC": 86.0,
    "pressaoArBar": 8.6, "carga": "Eletrônicos", "destino": "Berlim",
    "caminhao": "Scania S", "motor": true,
    "freioEstacionamento": false, "limpador": false,
    "setaEsquerda": false, "setaDireita": true, "luzes": 2,
    "reboqueConectado": true, "erro": null } }
```

  - `estado`: `ok` (telemetria ativa), `fechado` (jogo fechado) ou
    `erro` (jogo aberto sem telemetria: plugin não instalado/não
    carregou, SDK inativo por falta de aceitar o aviso de recursos
    avançados ao abrir o jogo, ou revisão do plugin incompatível),
    com a orientação em `erro`, em português simples. Sem telemetria,
    `conectado` é falso, os números vêm zerados (`limiteViaKmh`
    nulo) e os textos vazios —
    o resto do Bastidor segue funcionando. `jogoRodando` diz se o
    processo do jogo está aberto, mesmo em `erro`.
  - `velocidadeKmh` inteiro (negativo de ré), `marcha` (negativa =
    ré, 0 = neutro), `rpm` arredondado à dezena, `combustivelPct` e
    `danoPct` de 0 a 100 com uma casa (dano é o maior entre motor,
    câmbio, cabine, chassi e rodas), `luzes` de 0 a 3 (0 apagado,
    1 lanterna, 2 farol baixo, 3 farol alto), `carga`/`destino`/
    `caminhao` texto (pode vir vazio).
  - `limiteViaKmh` inteiro: limite de velocidade da via; `null` =
    o jogo não informou limite (sem inventar número).
  - `temperaturaAguaC`: temperatura da água do motor, em °C, com
    uma casa.
  - `pressaoArBar`: pressão do ar dos freios, em bar, com uma casa.
- `gaming.botao` — comando, `dados {"botao": "farol"}`: aperta a
  tecla combinada pelo scan code, segurando ~150 ms (Alt = combinação
  com Alt). Kit completo aprovado pelo Davi sobre o perfil "Jhown"
  dele (controles que não tinham tecla ganharam as combinações com
  Alt no `controls.sii` desse perfil; os ids antigos foram mantidos
  para a organização guardada no celular continuar valendo):

  | Seção no app | Botões (id → tecla) |
  |---|---|
  | Chave e motor | `eletrica` Q · `motor` E · `giroChave` (sequência, abaixo) |
  | Luzes e setas | `piscaEsquerdo` Alt+Q · `piscaDireito` Alt+W · `alerta` F · `farol` L · `luzAlta` K · `luzDesligada` Alt+1 · `luzPosicao` Alt+2 · `luzFarolDireto` Alt+3 · `luzCabine` Alt+L · `giroflex` O · `sinalLuz` J |
  | Freios | `freioMotor` B · `freioMotorMais` `[` · `freioMotorMenos` `]` · `retarderMais` `;` · `retarderMenos` `'` · `retarderAutomatico` Alt+R · `freioReboque` Alt+T · `freioEstacionamento` Espaço |
  | Suspensão e eixos | `eixoElevavel` U · `eixoReboque` Z · `diferencial` V · `modoPotencia` `/` · `suspDianteiraSobe` Alt+U · `suspDianteiraDesce` Alt+J · `suspTraseiraSobe` Alt+I · `suspTraseiraDesce` `-` · `suspensaoReset` Alt+=` · `suspReboqueSobe` Alt+O · `suspReboqueDesce` Alt+K · `deslizarEixoFrente` Alt+4 · `deslizarEixoTras` Alt+5 |
  | Cruzeiro | `pilotoAutomatico` C · `cruzeiroMais` Alt+↑ · `cruzeiroMenos` Alt+↓ · `cruzeiroRetoma` Alt+C · `cruzeiroAdaptativo` Alt+A · `assistenteFaixa` Alt+S |
  | Cabine | `buzina` H · `buzinaAr` N · `engatar` T · `limpador` P · `limpadorAtras` Alt+P · `janelaEsquerdaAbre` `,` · `janelaEsquerdaFecha` `.` · `janelaDireitaAbre` Alt+6 · `janelaDireitaFecha` Alt+7 · `persianaEsquerdaSobe` Alt+8 · `persianaEsquerdaDesce` Alt+9 · `persianaDireitaSobe` Alt+0 · `persianaDireitaDesce` Alt+M · `portas` Alt+D |

  - `giroChave` não é tecla única: o agente simula o giro de chave —
    aperta a elétrica (Q), espera ~800 ms e aperta o motor (E),
    conferindo o foco do jogo de novo antes da segunda tecla (se o
    foco saiu na pausa, volta `ok: false` avisando que a elétrica
    ligou e o motor não). A resposta desse comando demora ~1 s.
  - Quatro botões são **de segurar** — `buzina`, `buzinaAr`,
    `sinalLuz` e `freioReboque`: com `dados {"botao": "buzina",
    "acao": "apertar"}` a tecla abaixa e fica apertada enquanto o
    dedo estiver no botão; `{"acao": "soltar"}` solta. Sem `acao`,
    continua o toque de ~150 ms (app antigo não quebra). Nunca fica
    tecla presa: o agente solta também se o app desconectar, se o
    jogo perder o foco ou após um teto de 30 s segurando. `soltar`
    não exige o jogo em foco; `apertar` em botão que não é de
    segurar volta `ok: false`.
  - `suspensaoReset` aperta **Alt+=**: o `=` sozinho no perfil do
    Davi abre o modo foto (conflito visto no teste).
  - As setas mudaram de tecla em relação ao kit inicial: no perfil
    do Davi, `[`/`]` são freio motor +/− (não setas), por isso
    `piscaEsquerdo`/`piscaDireito` apertam Alt+Q/Alt+W. Em outro
    perfil, os botões só funcionam se as teclas acima estiverem
    atribuídas aos mesmos controles no `controls.sii` dele.
- Botão só é apertado com o **ETS2 em foco no PC**. Fora de foco ou
  com o jogo fechado, volta `resposta` com `ok: false` e `erro` em
  português simples, sem apertar tecla nenhuma e sem derrubar a
  conexão. Botão desconhecido também volta `ok: false`.

### Partes seguintes (desenho quando chegar a vez)
- `feed.*` (Twitch/YouTube), `standby.*` (fotos, clima, agenda),
  `voz.*` (push-to-talk). Cada um ganha sua seção aqui antes de
  virar código.

## 7. Erros e reconexão

- Erro de comando nunca derruba a conexão; volta como `resposta` com `ok: false`.
- Se o PC reiniciar ou o Wi-Fi cair, o app mostra "procurando o PC…" e
  reconecta sozinho quando o agente voltar, sem pedir PIN de novo.
- Se o token for revogado, o app apaga o token e volta ao pareamento.
