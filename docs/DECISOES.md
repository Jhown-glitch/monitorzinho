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
