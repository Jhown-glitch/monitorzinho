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
