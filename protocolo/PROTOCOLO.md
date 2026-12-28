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
  "pc": "PC do Davi", "modulos": ["midia", "deck"] }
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
- `deck.estado` — grade de atalhos configurada (nome, ícone, grupo).
- `deck.acionar` — executar o atalho tocado (abrir programa ou tecla).

### Partes seguintes (desenho quando chegar a vez)
- `obs.*` (cenas, mixer), `feed.*` (Twitch/YouTube), `ets.*` (telemetria e
  botões), `standby.*` (fotos, clima, agenda), `voz.*` (push-to-talk).
  Cada um ganha sua seção aqui antes de virar código.

## 7. Erros e reconexão

- Erro de comando nunca derruba a conexão; volta como `resposta` com `ok: false`.
- Se o PC reiniciar ou o Wi-Fi cair, o app mostra "procurando o PC…" e
  reconecta sozinho quando o agente voltar, sem pedir PIN de novo.
- Se o token for revogado, o app apaga o token e volta ao pareamento.
