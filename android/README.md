# Bastidor — aplicativo Android

Aplicativo Kotlin (Jetpack Compose), visual escuro com roxo, que encontra o
PC na rede local, pareia por PIN e exibe/comanda os módulos do agente.
Contrato com o agente: `../protocolo/PROTOCOLO.md`.

## O que já tem (MVP, Partes 0–2, e o OBS da Parte 3)

1. **Procurar PC** — descoberta mDNS do serviço `_bastidor._tcp` e campo
   manual de IP como reserva.
2. **Parear** — PIN de 6 dígitos mostrado no PC; o token recebido fica
   guardado e as próximas aberturas conectam direto.
3. **Principal** — abas **Deck** (grade de botões de `deck.estado`, toque
   manda `deck.acionar`), **Spotify** (capa, música, artista, progresso,
   play/pausar/anterior/próxima e volume, de `midia.estado` /
   `midia.comando`) e **Streamer** (controle do OBS, de
   `streamer.estado`): situação da conexão com o OBS e ajuda para ligar o
   servidor WebSocket dele (porta 4455) quando fechado/com erro; com o
   OBS conectado, grade de cenas (a atual destacada em roxo), selos
   AO VIVO/GRAVANDO, iniciar/parar live e gravação (parar pede
   confirmação) e mixer simples (volume e mudo por fonte).

Tela sempre ligada, reconexão automática com espera crescente e trava de
rede local: o app só conecta em endereços privados/link-local.

## Decisões de protocolo tomadas aqui (o agente deve seguir)

O `PROTOCOLO.md` não fechava alguns detalhes; o app define assim, e o
documento do protocolo deve ser atualizado no mesmo commit do agente:

- **Endereço do WebSocket:** `ws://IP:8766/ws`.
- **Pareamento:** na mesma conexão, o app manda `ola` sem token e depois
  `nucleo.parear` com `dados: { pin, aparelho }` e um `id`. O agente
  responde `resposta` com o mesmo `id`, `ok: true` e o `token` (na raiz
  ou em `dados`). O app guarda o token, desconecta e reconecta já com
  `ola` + token.
- **Token recusado/revogado:** agente responde erro contendo "token"
  (em `resposta` ou `nucleo.erro`); o app apaga o token e volta ao PIN.
- **`deck.estado`:** `dados.itens` (ou `dados.atalhos`) com itens
  `{ id, nome, icone, grupo }`; `icone` é texto curto/emoji.
  `deck.acionar` leva `dados: { id, nome }`.
- **`midia.estado`:** `dados` com `aberto`, `tocando`, `musica`, `artista`,
  `capa` (base64, com ou sem prefixo `data:`), `posicao` e `duracao` em
  segundos, `volume` de 0 a 100. Volume vai como
  `midia.comando` com `dados: { comando: "volume", volume: N }`.
- **`streamer.estado`:** o agente manda no retrato inicial e quando muda;
  o app também pede com `{ "tipo": "streamer.estado" }` (sem dados/id) ao
  abrir a aba e no botão "Verificar de novo". `dados` com `conectado`,
  `estado` (`ok`/`fechado`/`erro`), `cenaAtual` (ou nulo), `cenas`,
  `aoVivo`, `gravando`, `fontes` (`{ nome, volume 0–100, mudo }`) e
  `erro` (ou nulo). Comandos (com `id`, resposta/erro como os demais):
  `streamer.cena` com `dados: { cena }`; `streamer.audio` com
  `dados: { fonte, volume?, mudo? }` (só o que mudou);
  `streamer.transmissao` com `dados: { acao }`, sendo `iniciar-live`,
  `parar-live`, `iniciar-gravacao` ou `parar-gravacao`.

## Versões

- minSdk **21** (Android 5.0), o menor viável com Jetpack Compose —
  decisão provisória do Davi, pode subir antes do lançamento.
- compile/target SDK **35**, AGP 8.7.3, Kotlin 2.0.21, Compose BOM
  2024.12.01, OkHttp 4.12.0, JDK 17, Gradle 8.9.

## Como compilar

- **GitHub Actions** (oficial): workflow `.github/workflows/android.yml`
  compila `assembleDebug` e publica o APK como artifact
  `bastidor-apk-debug`. O `gradle-wrapper.jar` é binário e ainda não foi
  gerado; o runner instala o Gradle 8.9. Para gerar o wrapper completo:
  `gradle wrapper --gradle-version 8.9` dentro de `android/`.
- **Local:** Android Studio abrindo a pasta `android/`, ou
  `gradle :app:assembleDebug` com JDK 17 e SDK 35 instalados.

O APK de depuração instala direto no aparelho (o Android avisa que é de
fonte desconhecida). Assinatura própria e release entram no acabamento.
