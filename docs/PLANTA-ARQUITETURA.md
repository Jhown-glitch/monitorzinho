# Planta da arquitetura nova — Bastidor (lado do Davi)

Data: 2026-12-28 · Status: **decisões iniciais aprovadas pelo Davi em 2026-12-28** · Base: fork `Jhown-glitch/monitorzinho` (v9.56 do Uéslei)

## 1. Ideia em uma frase

Um **agente leve no PC** (C#/.NET, mora na bandeja do Windows) conversa em **tempo real** com um **aplicativo Android nativo** (Kotlin) no celular/tablet, pareados por **PIN/QR code**, tudo dentro da rede de casa — sem nuvem, sem conta, sem navegador.

## 2. O que muda em relação ao monitorzinho atual

| Hoje (Uéslei) | Novo desenho (Davi) |
|---|---|
| `servidor.ps1` em PowerShell, ~1.800 linhas num arquivo só | Agente C#/.NET modular, um módulo por integração |
| Tablet abre página no navegador | Aplicativo Android nativo (Kotlin + Jetpack Compose) |
| Página pergunta ao PC a cada poucos segundos (polling) | PC avisa o app na hora (WebSocket) |
| Sem senha: qualquer aparelho no Wi-Fi comanda | Pareamento por PIN/QR + token salvo no aparelho |
| Precisa saber e digitar o IP do PC | Descoberta automática na rede (mDNS) + QR code |
| Nome, canal, cidade escritos no código | Configuração fora do código, editável no app/PC |
| Atualização baixando arquivos do GitHub | Releases versionadas (instalador do agente + APK) |

O que **não** muda: a essência. PC hospeda, tela exibe, tudo local, roda em aparelho antigo, sem depender de internet para o básico.

## 3. Peças do sistema

### 3.1 Agente no PC — C#/.NET (Windows)

Programa pequeno na bandeja do sistema (perto do relógio), inicia com o Windows se o Davi quiser. Módulos:

- **Núcleo** — servidor local (API + WebSocket), pareamento, configuração, logs, atualização.
- **Mídia/Spotify** — sessão de mídia do Windows (SMTC): faixa, capa, play/pause/próxima, volume do aplicativo.
- **Mixer de áudio** — volume por aplicativo (sessões de áudio do Windows).
- **OBS** — WebSocket oficial do OBS (cenas, fontes, mixer, gravar/transmitir).
- **ETS2** — telemetria do jogo (memória compartilhada do plugin SCS) + botões do caminhão.
- **Feed de lives** — eventos Twitch (subs, raids, bits) e status YouTube/Twitch, canal vindo da configuração.
- **Voz** — push-to-talk no app, reconhecimento no PC ou no Android (decidir na parte dela).
- **Atalhos/Deck** — abrir programas e teclas, grade configurável.
- **Clima/agenda/fotos** — dados do standby, localização da configuração.

Regra de ouro: **um módulo quebrado não derruba os outros**. Se o OBS fechar, o resto continua; o app mostra "OBS fechado" e segue a vida.

### 3.2 Aplicativo Android — Kotlin + Jetpack Compose

- Telas: Pareamento, Standby, Deck, Mixer, Streamer, Gaming, Configurações.
- Tela sempre ligada enquanto o app está aberto (com modo descanso de brilho baixo).
- Reconecta sozinho se o Wi-Fi oscilar ou o PC reiniciar.
- Guarda o token de pareamento; trocar de PC é parear de novo.
- Visual próprio do Davi (não copiar a identidade do Uéslei).

### 3.3 Conversa entre os dois (protocolo)

- **Descoberta:** o agente se anuncia na rede local (mDNS, nome tipo `monitorzinho.local`); o app encontra sem digitar IP. QR code na tela do PC como caminho garantido.
- **Pareamento:** PC mostra PIN de 6 dígitos (ou QR com o PIN dentro); app digita uma vez e recebe um **token**; depois disso, só aparelho com token comanda. Dá para revogar aparelho na bandeja do PC.
- **Tempo real:** WebSocket com mensagens nomeadas e versionadas (`midia.estado`, `obs.cenas`, `ets.telemetria`, `feed.evento`...). Comandos do app para o PC seguem o mesmo canal, com confirmação.
- **Versão do protocolo:** agente e app anunciam a versão que falam; se forem incompatíveis, o app avisa "atualize o agente/app" em vez de quebrar em silêncio.

## 4. Segurança (decisões conscientes)

- Só rede local. Nada de abrir porta no roteador; o agente avisa se detectar exposição.
- HTTP local liberado no app **somente** para a rede de casa, protegido pelo token de pareamento. HTTPS local com certificado próprio fica como evolução futura, não como trava do MVP.
- Token por aparelho, revogável. PIN expira em poucos minutos e só vale uma vez.
- Senha do OBS e outros segredos ficam em arquivo local do PC, fora do GitHub (como já é hoje).

## 5. Repositório e jeito de trabalhar (equipe de verdade)

Monorepo no fork, pastas separadas:

```text
monitorzinho/
  agente/      (C#/.NET — PC)
  android/     (Kotlin — aplicativo)
  protocolo/   (contrato das mensagens, documentado)
  docs/        (planta, decisões, guia de instalação)
```

- Cada parte aprovada pelo Davi vira um passo pequeno, testável, com commit próprio.
- GitHub Actions compila agente e APK a cada push: se quebrou, a gente sabe na hora, não na live.
- Releases com número de versão único para agente + app (ex.: 1.0.0), changelog em português.
- Chave de assinatura do APK guardada com o mesmo cuidado de senha; sem ela não há atualização do app.

## 6. Ordem de construção (partes aprovadas uma a uma)

1. **Parte 0 — Fundação:** estrutura do repositório, documento do protocolo, agente mínimo que sobe na bandeja e responde "estou vivo"; app mínimo que encontra o PC na rede.
2. **Parte 1 — Pareamento:** PIN/QR + token + revogar aparelho. (É a ideia que foi para a Mucia.)
3. **Parte 2 — Primeira tela útil:** Deck de atalhos + mídia/Spotify em tempo real. Aqui já dá para usar de verdade.
4. **Parte 3 — Streamer:** OBS (cenas/mixer) + feed Twitch/YouTube com canal da configuração.
5. **Parte 4 — Gaming:** telemetria e botões do ETS2; mapa/checklist só se o Davi quiser os dele.
6. **Parte 5 — Standby:** fotos, clima, agenda, stats, modo descanso.
7. **Parte 6 — Voz e acabamento:** push-to-talk, configurações completas, instalador, guia de instalação, release 1.0.

MVP de verdade = Partes 0 a 2. O resto entra um modo por vez, sem pressa e sem quebrar o que já funciona.

## 7. Limitações assumidas

- **Distribuição:** APK fora da Play Store mostra aviso de fonte desconhecida. Play Store (US$ 25, uma vez) só se um dia for produto para outros.
- **Android mínimo:** decidir na Parte 0. Mirar aparelho antigo (Tab A6 do Weel) amplia o alcance, mas aumenta teste. Decisão provisória do Davi: mirar a menor versão que o Android Studio permitir, podendo mudar antes da criação do projeto mobile.
- **Bateria/calor:** tela ligada direto pede modo descanso e brilho baixo automático.
- **Teste real:** Lume escreve/compila/revisa; Davi instala e valida no aparelho e no PC dele, parte a parte.
- **Windows apenas** no agente (é onde OBS/ETS2/Spotify vivem). Sem promessa de Mac/Linux.

## 8. Decisões iniciais (2026-12-28)

1. **Nome: Bastidor** — escolhido pela Lume a pedido do Davi. A ideia: o painel de bastidores de quem produz a live, fora do PC. O fork continua se chamando `monitorzinho` no GitHub por enquanto; renomear o repositório é decisão separada, mais tarde.
2. **Android mínimo:** mirar a menor versão que o Android Studio permitir. Nada decidido em definitivo; pode mudar antes da criação do projeto mobile.
3. **MVP:** começar por **Deck + Spotify** (Parte 2), depois da fundação e do pareamento.
4. **Visual:** já nasce na identidade do Davi, escuro com roxo, desde o começo.
5. **Compilação (decidido em 2026-12-28):** código escrito no VS Code/repositório; compilação oficial no **GitHub Actions** (máquina Windows temporária do GitHub compila agente e APK a cada mudança). Agente começa como **executável único** (baixar e rodar, sem instalar); instalador só no acabamento, se fizer sentido. Sem assinatura digital no início, então o SmartScreen do Windows vai avisar na primeira execução.
