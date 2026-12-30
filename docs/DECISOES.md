# Decisões do Bastidor

Registro curto do que foi decidido, quando e por quem. Decisão nova entra
aqui no mesmo commit em que passa a valer.

- **2026-12-28 — Nome: Bastidor.** Escolhido pela Lume a pedido do Davi.
  O repositório continua `monitorzinho` por enquanto.
- **2026-12-28 — Arquitetura:** agente C#/.NET no PC + app Android Kotlin,
  descoberta mDNS, pareamento PIN/QR com token revogável, WebSocket em
  tempo real, configuração fora do código. Planta em
  `docs/PLANTA-ARQUITETURA.md`.
- **2026-12-28 — Compilação oficial no GitHub Actions;** agente como
  executável único no começo, instalador só no acabamento. Sem assinatura
  digital no início (SmartScreen avisa na primeira execução).
- **2026-12-28 — MVP:** Deck + Spotify, depois de fundação (Parte 0) e
  pareamento (Parte 1).
- **2026-12-28 — Android mínimo provisório:** a menor versão que o Android
  Studio permitir; pode mudar antes da criação do projeto mobile.
- **2026-12-28 — Visual:** escuro com roxo, identidade do Davi, desde a
  primeira tela.
- **2026-12-28 — Porta do agente: 8766,** para coexistir com o
  monitorzinho antigo (8765) durante a transição.
- **2026-12-28 — Jeito de trabalhar no código:** o Davi vê o código no
  VS Code/Android Studio, faz commit pelo GitHub Desktop, cria branches se
  necessário e realiza os merges. A Lume prepara e revisa os arquivos, mas
  não envia nem mescla por conta própria.
- **2026-12-28 — Instalação sem passos manuais:** se o Windows não tiver
  liberado a rede, o agente explica numa janela e, só após clique em
  "Liberar agora", relança a si mesmo elevado (UAC) para fazer a reserva
  de URL e a regra de firewall (TCP 8766, Particular); a instância normal
  passa a escutar na rede sem reiniciar. mDNS e janela do PIN anunciam só
  endereços privados de cabo/Wi-Fi (IP de VPN fora).
- **2026-12-28 — Atualização automática:** versões numeradas publicadas
  como GitHub Release a partir de tag `vX.Y.Z` (workflow
  `.github/workflows/release.yml`, com `Bastidor.exe`, `bastidor.apk` e
  `SHA256SUMS.txt`); compilação comum não vira atualização. Agente e
  aplicativo conferem a release mais nova do repositório oficial
  (`Jhown-glitch/monitorzinho`) ao abrir e a cada 6 horas, mais
  verificação manual, e **avisam esperando o clique/toque** — nada
  atualiza escondido nem reinicia no meio da live. Só aceitam arquivo
  do repositório oficial e conferem o SHA-256 antes de trocar/instalar.
  Estreia na **0.2.0**, que ainda é baixada na mão uma última vez.
  Assinatura do APK: com os secrets `BASTIDOR_KEYSTORE_*` preenchidos, a
  release sai sempre com a mesma chave e instala por cima; sem eles, sai
  com a chave de depuração do runner (muda a cada compilação) e o
  Android pode exigir desinstalar antes de atualizar.

- **2026-12-28 — Modo Gaming (Parte 4): telemetria + botões do ETS2.**
  O agente lê a memória compartilhada do plugin RenCloud/scs-sdk-plugin
  (revisão 12, `Local\SCSTelemetry`, só leitura, offsets já provados
  pelo monitorzinho antigo) e anuncia `gaming.estado`; os botões do app
  (`gaming.botao`) apertam as teclas padrão do jogo pelo scan code, só
  com o ETS2 em foco no PC. Jogo fechado = `fechado`; jogo aberto sem
  telemetria/SDK inativo/revisão incompatível = `erro` orientando
  instalar o plugin e aceitar o aviso do SDK. A organização da tela
  (o que aparece onde) fica no celular; o contador fica fora do
  escopo desta parte.

- **2026-12-28 — Modo Gaming: kit completo sobre o perfil "Jhown".**
  Lendo o `controls.sii` desse perfil (novo, nível 6, feito para a
  live de quarta), o Davi aprovou a lista completa: 55 botões em 6
  seções no app (Chave e motor, Luzes e setas, Freios, Suspensão e
  eixos, Cruzeiro, Cabine). Controles sem tecla no perfil ganharam
  combinações com Alt (atribuídas no arquivo do jogo); os ids antigos
  foram mantidos e a organização guardada no celular migra sem
  quebrar (botão novo entra na seção dele). As setas saíram de
  `[`/`]` — no perfil dele essas teclas são freio motor +/− — para
  Alt+Q/Alt+W. E entrou o **giro de chave**: botão que simula o giro
  que o Davi fazia na mão (elétrica Q, espera ~800 ms, motor E),
  ao lado dos botões só-elétrica e só-motor. Versão 0.3.1.
- **2026-12-28 — Modo Gaming: ajustes do primeiro teste (0.3.2).**
  O Davi testou o kit no caminhão e pediu três ajustes:
  (1) `suspensaoReset` passa a apertar **Alt+=** — o `=` sozinho no
  perfil dele abre o modo foto; (2) **buzina, buzina a ar, sinal de
  luz e freio do reboque viram botões de segurar** (`gaming.botao`
  ganha `acao: apertar|soltar`; a tecla fica abaixada enquanto o
  dedo estiver no botão, e o agente solta também na desconexão do
  app, na perda de foco do jogo ou após teto de 30 s — nunca tecla
  presa), e o editar-ao-segurar sai: organizar a grade passa a ser
  pelo botão visível **Editar/Concluir**; (3) os **selos de estado**
  (motor, freio de mão, setas, luzes) no celular viram fileira
  discreta de altura fixa, que nunca move o layout ao acender ou
  apagar; em tela maior (tablet, a partir de ~600dp) ficam os selos
  espaçados de sempre.

- **2026-12-29 — Volume do Spotify pela API oficial (0.4.0).**
  O Davi pediu a barrinha de volume **dentro do Spotify** (o
  Bastidor auxilia nas lives), não o volume mestre do Windows.
  Caminho: Web API (`GET /me/player`, `PUT /me/player/volume`) com
  OAuth Authorization Code + PKCE no agente, sem client secret no
  código. O Client ID é do próprio usuário: ele cria um app em
  developer.spotify.com/dashboard, cadastra o retorno
  `http://127.0.0.1:8767/callback`, cola o Client ID na janela
  "Spotify (volume)…" da bandeja e aceita no navegador uma vez.
  Autorização cifrada com DPAPI em `%AppData%\Bastidor\spotify.json`,
  fora do repositório, renovação automática, token nunca no log.
  Sem conta, sem Premium ou sem dispositivo ativo, a aba continua
  como antes e o volume volta ao do Windows, com a origem e o
  motivo mostrados no app (`volumeOrigem`, `spotifyConectado`,
  `spotifyErro` em `midia.estado`). Arrastar o slider junta os
  pedidos dos dois lados (limite de taxa da API); leitura do volume
  a cada ~6 s. Riscos: a API de player exige Premium; limite de
  taxa (429) vira aviso em português e espera; o app do Spotify
  Developer em modo de desenvolvimento só aceita usuários
  cadastrados nele (o próprio Davi, no caso).

## Como publicar uma versão nova

1. Confere que a `main` está no estado que você quer publicar e que as
   compilações comuns (agente e Android) estão verdes.
2. Cria a tag da versão: no **GitHub Desktop**, menu **Repository →
   Create Tag…**, nome no formato `vX.Y.Z` (ex.: `v0.3.0`), e depois
   **Push origin** para enviar a tag. (Não cria a release na mão pela
   página do GitHub antes: o workflow cria a release já com os arquivos,
   e uma release manual com a mesma tag faz o passo de publicação
   falhar — se acontecer, apaga a release manual mantendo a tag e roda
   o workflow de novo pela aba Actions.)
3. O workflow **Release do Bastidor** compila os dois lados com a versão
   da tag embutida (agente: versão do executável; Android:
   `versionName` X.Y.Z e `versionCode` derivado, ex.: 0.3.0 → 300) e
   publica a release com `Bastidor.exe`, `bastidor.apk` e
   `SHA256SUMS.txt`.
4. Quem já tem o Bastidor recebe o aviso na próxima conferência (ao
   abrir, em até 6 horas, ou no botão manual) e atualiza com um
   clique/toque. Tag fora do formato `vX.Y.Z` não publica nada.

- **2026-12-30 — Paleta "Noite calma" (v0.5.0):** fundo #101820, superfície #1C2733, principal #7FA8C9, texto #E8EEF2, secundário #A7B6C2, ligado #8FC1A9, perigo #D29A9A, aviso #D8C58F, informação #93B8D4, botão ativo #3E6B8F, inativo #1C2733. Escura para não cegar no escuro, sem brilho excessivo; substitui o roxo como identidade por enquanto. Tema centralizado no Android (Tema.kt) e no agente (Nucleo/Paleta.cs).
- **2026-12-30 — Painel do caminhão (v0.6.0):** painel compacto aprovado em mockup substitui a área de telemetria do Gaming no app (os botões ficam como estão). O `gaming.estado` ganha `limiteViaKmh`, `temperaturaAguaC` e `pressaoArBar`, lidos do plugin RenCloud revisão 12; o limite da via vai `null` quando o jogo não informa, sem inventar número. A leitura da telemetria sobe para 100 ms (avisos coalescidos em 60 ms) para o painel ser fluido, sem os valores pularem.
- **2026-12-30 — Botões de segurar ampliados (v0.6.1):** além de buzinas, sinal de luz e freio do reboque, suspensões sobe/desce (dianteira, traseira e reboque), vidros, persianas e deslizar eixo ficam apertados enquanto o dedo estiver no botão, igual segurar a tecla no jogo (o reset da suspensão continua toque). A lista existe nos dois lados: `BotoesDeSegurar` no agente e `BOTOES_GAMING_SEGURAR` + `segurar = true` no catálogo do app; mudar um lado exige mudar o outro.
- **2026-12-30 — Janela do agente no PC (v0.7.0):** o agente ganha janela principal (estado, aparelhos pareados, versão, verificar/atualizar e configurações), aberta na primeira inicialização e depois só se configurado; dois cliques no ícone da bandeja abrem a janela (antes abriam o PIN, que continua no menu e em botão na janela). O X minimiza para a bandeja por padrão, com opção de encerrar. Comportamento da atualização automática vira escolha: avisar e esperar clique (padrão) ou atualizar sozinho ao receber (falha no modo sozinho vira balão, sem caixa de diálogo no meio da live). Antes de cada atualização, o executável atual é guardado como backup único em `%AppData%\Bastidor\backup` e a janela tem botão de restaurar a versão anterior; restaurar volta a atualização para "avisar" para não atualizar de novo em círculo. Preferências em `%AppData%\Bastidor\preferencias.json`. Só o agente mudou; o Android acompanha a versão nos arquivos (0.7.0) pelo padrão de release única.
- **2026-12-30 — Cuidado e diagnóstico (v0.8.0):** exportar/importar configurações nos dois lados, em JSON legível com validação e backup do estado atual antes de importar (agente: `%AppData%\Bastidor\backup-configuracoes\<data-hora>`; app: cópia interna). Agente exporta aparelhos pareados **com tokens** (arquivo sensível, avisado na janela e no próprio arquivo), Deck, preferências e Client ID do Spotify; senha do OBS e autorização do Spotify (DPAPI) ficam de fora e são refeitas depois de importar. App exporta organização do Gaming e PC conhecido, **sem o token** (importar em outro aparelho/outro PC pede PIN novo). App ganha aba Ajustes com log de diagnóstico em memória (últimos 300 eventos, copiar/compartilhar, sem token — sequências com cara de segredo são mascaradas) e recebe verificar atualizações/esquecer pareamento que ficavam no rodapé. Item "Liberar acesso da rede…" sempre visível no menu da bandeja, com "Liberar de novo" quando já liberado. Executável enxugado só com o seguro: compressão do arquivo único, idiomas satélite pt-BR/en e Release sem símbolos; trimming fica de fora (WinForms incompatível) e runtime fora do executável só com o instalador da v1.0.0.
- **2026-12-30 — Pacote híbrido de ícones (v0.8.1):** Deck e os 55 botões do Gaming ganham ícones de verdade no lugar dos genéricos/texto: marcas oficiais do Simple Icons (Spotify, Chrome, OBS Studio; CC0, marca do dono), mídia e Explorador do Material Symbols do Google (Apache 2.0) e símbolos reais de painel ISO 2575/7000 do Wikimedia Commons (domínio público, exceto luz de posição, giroflex, freio do reboque e freio motor em CC BY-SA 3.0), recolores Noite calma com cores de significado, como no catálogo aprovado pelo Davi. Convertidos para VectorDrawable (`res/drawable/ic_deck_*` e `ic_ets2_*`), desenhados sem tint para preservar as cores; nome, segurar, editar e ocultar/reordenar dos botões não mudam. Atribuições na aba Ajustes do app e em `docs/LICENCAS-ICONES.md`. Só o Android mudou; o agente acompanha a versão nos arquivos (0.8.1).
