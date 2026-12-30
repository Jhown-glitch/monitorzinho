using System.Diagnostics;
using System.Drawing.Drawing2D;
using Bastidor.Agente.Deck;
using Bastidor.Agente.Gaming;
using Bastidor.Agente.Midia;
using Bastidor.Agente.Nucleo;
using Bastidor.Agente.Streamer;

namespace Bastidor.Agente.Bandeja;

/// <summary>
/// O agente morando na bandeja do Windows: ícone azul-noite perto do
/// relógio, janela principal (estado, aparelhos, atualização e
/// configurações), menu com parear/revogar/configurações/sair, e os
/// módulos rodando atrás. Todas as cores vêm da paleta "Noite calma"
/// (Nucleo/Paleta.cs); aqui só se decide onde cada cor entra.
/// </summary>
internal sealed class BandejaApp : ApplicationContext
{
    private readonly NotifyIcon _icone;
    private readonly PreferenciasAgente _preferencias =
        PreferenciasAgente.Carregar();
    private readonly Pareamento _pareamento = new();
    private readonly ModuloMidia _midia = new();
    private readonly ModuloDeck _deck = new();
    private readonly ModuloObs _obs = new();
    private readonly ModuloEts2 _gaming = new();
    private readonly ServidorWebSocket _servidor;
    private readonly DescobertaMdns _descoberta = new();
    private Form? _janelaPrincipal;
    private Form? _janelaPin;
    private Form? _janelaSenhaObs;
    private Form? _janelaSpotify;
    // Pedaços da janela principal que mudam com o estado do agente.
    private Label? _rotuloEstado;
    private ListBox? _listaAparelhos;
    private Label? _rotuloAtualizacao;
    private Button? _botaoVerificar;
    private Button? _botaoAtualizarAgora;
    private Button? _botaoRestaurar;
    private Label? _rotuloBackup;
    private RadioButton? _radioAvisarAtualizacao;
    private RadioButton? _radioAtualizarSozinho;
    private bool _encerrando;
    private bool _avisouQueMinimizou;
    private bool _liberacaoEmAndamento;

    // Atualização automática: item que só aparece quando há versão nova,
    // relógio de conferência e o contexto para voltar à thread da tela.
    private ToolStripMenuItem? _itemAtualizacao;
    private ToolStripMenuItem? _itemVerificarAtualizacoes;
    private Atualizacao.Disponivel? _atualizacaoDisponivel;
    private bool _atualizando;
    private SynchronizationContext? _threadDaTela;
    private System.Windows.Forms.Timer? _relogioDeAtualizacao;

    public BandejaApp()
    {
        _servidor = new ServidorWebSocket(_pareamento, _midia, _deck, _obs, _gaming);

        _icone = new NotifyIcon
        {
            Icon = CriarIcone(),
            Text = "Bastidor — agente do PC",
            Visible = true,
            ContextMenuStrip = MontarMenu(),
        };
        _icone.DoubleClick += (_, _) => MostrarJanelaPrincipal();

        // Depois que o menu (um controle) existe, o contexto da thread
        // da tela está instalado; guarda para os avisos de atualização
        // voltarem sempre para ela.
        _threadDaTela = SynchronizationContext.Current;

        try
        {
            _servidor.Iniciar();
            _descoberta.Iniciar();
            if (_servidor.EscutandoNaRede)
            {
                _icone.ShowBalloonTip(4000, "Bastidor no ar",
                    "Clica com o botão direito no ícone para parear um aparelho.",
                    ToolTipIcon.Info);
                // Janela principal na tela na primeira inicialização
                // (quem acabou de executar o programa precisa ver o
                // agente existir, mesmo com o ícone escondido na
                // bandeja) e nas seguintes só se ele configurou assim.
                if (!_preferencias.JanelaJaMostrada ||
                    _preferencias.AbrirJanelaAoIniciar)
                    MostrarJanelaPrincipal();
            }
            else
            {
                // Primeira execução sem liberação: explica e oferece
                // liberar agora, sem passo manual (ver LiberacaoDeRede).
                OferecerLiberacao();
            }

            // Subiu e está no ar: a reserva da atualização anterior já
            // pode ir embora, e a conferência de versão nova começa.
            Atualizacao.LimparReservaAnterior();
            AgendarConferenciasDeAtualizacao();
        }
        catch (Exception ex)
        {
            Configuracao.RegistrarLog($"falha ao iniciar: {ex}");
            MessageBox.Show(
                $"O Bastidor não conseguiu iniciar:\n\n{ex.Message}\n\n" +
                $"Detalhes no log: {Configuracao.ArquivoDeLog}",
                "Bastidor", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Sair();
        }
    }

    private ContextMenuStrip MontarMenu()
    {
        var menu = new ContextMenuStrip
        {
            BackColor = Paleta.Superficie,
            ForeColor = Paleta.Texto,
            Renderer = new RenderizadorDoMenu(),
            // Sem ícones nem marcas de seleção: some a faixa vazia da
            // esquerda e o menu fica só com o texto.
            ShowImageMargin = false,
            ShowCheckMargin = false,
        };

        var janela = new ToolStripMenuItem("Abrir janela do Bastidor…");
        janela.Click += (_, _) => MostrarJanelaPrincipal();
        menu.Items.Add(janela);

        var parear = new ToolStripMenuItem("Parear aparelho…");
        parear.Click += (_, _) => MostrarPin();
        menu.Items.Add(parear);

        // Submenu de aparelhos pareados, reconstruído a cada abertura
        // para sempre mostrar a lista atual; clicar num nome revoga.
        var aparelhos = new ToolStripMenuItem("Aparelhos pareados");
        aparelhos.DropDownOpening += (_, _) =>
        {
            aparelhos.DropDownItems.Clear();
            var lista = _pareamento.Aparelhos;
            if (lista.Count == 0)
            {
                aparelhos.DropDownItems.Add(
                    new ToolStripMenuItem("Nenhum aparelho pareado") { Enabled = false });
                return;
            }
            foreach (var aparelho in lista)
            {
                var item = new ToolStripMenuItem(
                    $"{aparelho.Nome} — revogar (pareado em {aparelho.PareadoEm:dd/MM HH:mm})");
                var token = aparelho.Token;
                item.Click += (_, _) =>
                {
                    var confirma = MessageBox.Show(
                        $"Revogar o aparelho \"{aparelho.Nome}\"?\n" +
                        "Ele vai precisar parear de novo com um PIN novo.",
                        "Bastidor", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (confirma == DialogResult.Yes)
                        _pareamento.Revogar(token);
                };
                aparelhos.DropDownItems.Add(item);
            }
        };
        menu.Items.Add(aparelhos);

        // Sempre visível (v0.8.0): mesmo já liberado, serve para
        // refazer a liberação quando a rede muda de perfil
        // (Particular/Pública) ou a regra do firewall some — sem
        // precisar caçar onde a opção foi parar.
        var liberarRede = new ToolStripMenuItem("Liberar acesso da rede…");
        liberarRede.Click += (_, _) => OferecerLiberacao();
        menu.Items.Add(liberarRede);

        menu.Items.Add(new ToolStripSeparator());

        var senhaObs = new ToolStripMenuItem("Senha do OBS…");
        senhaObs.Click += (_, _) => MostrarSenhaObs();
        menu.Items.Add(senhaObs);

        var spotify = new ToolStripMenuItem("Spotify (volume)…");
        spotify.Click += (_, _) => MostrarSpotify();
        menu.Items.Add(spotify);

        menu.Items.Add(new ToolStripSeparator());

        // Só aparece quando há versão nova esperando o clique dele.
        _itemAtualizacao = new ToolStripMenuItem("Atualização disponível")
        {
            Visible = false,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            // O renderizador lê esta marca e pinta o item de
            // informação (azul suave) em vez do texto comum.
            Tag = "informacao",
        };
        _itemAtualizacao.Click += (_, _) => ConfirmarAtualizacao();
        menu.Items.Add(_itemAtualizacao);

        _itemVerificarAtualizacoes =
            new ToolStripMenuItem("Verificar atualizações");
        _itemVerificarAtualizacoes.Click += (_, _) =>
            _ = ConferirAtualizacaoAsync(manual: true);
        menu.Items.Add(_itemVerificarAtualizacoes);

        var versao = new ToolStripMenuItem(
            $"Versão {Configuracao.VersaoAgente}") { Enabled = false };
        menu.Items.Add(versao);

        menu.Items.Add(new ToolStripSeparator());

        var pasta = new ToolStripMenuItem("Abrir pasta de configurações");
        pasta.Click += (_, _) => Process.Start(new ProcessStartInfo
        {
            FileName = Configuracao.PastaDeDados,
            UseShellExecute = true,
        });
        menu.Items.Add(pasta);

        var sair = new ToolStripMenuItem("Sair");
        sair.Click += (_, _) => Sair();
        menu.Items.Add(sair);

        return menu;
    }


    // ------------------------------------------------------------------
    // Janela principal do agente
    // ------------------------------------------------------------------

    /// <summary>
    /// Mostra a janela principal (criando na primeira vez): estado do
    /// agente, aparelhos pareados, atualização/backup e as
    /// configurações de comportamento. O X minimiza para a bandeja por
    /// padrão; encerrar de verdade é escolha dele nas configurações
    /// (ou pelo menu da bandeja).
    /// </summary>
    private void MostrarJanelaPrincipal()
    {
        if (_janelaPrincipal is { IsDisposed: false })
        {
            _janelaPrincipal.Show();
            _janelaPrincipal.WindowState = FormWindowState.Normal;
            _janelaPrincipal.Activate();
            AtualizarJanelaPrincipal();
            return;
        }

        var janela = NovaJanela("Bastidor — agente do PC",
            new Size(580, 840));
        // Janela principal não fica por cima de tudo nem sem minimizar,
        // diferente das janelinhas de tarefa única (PIN, senha, Spotify).
        janela.TopMost = false;
        janela.MinimizeBox = true;

        var titulo = new Label
        {
            Text = "Bastidor",
            Font = new Font("Segoe UI", 20, FontStyle.Bold),
            ForeColor = Paleta.Principal,
            AutoSize = true,
            Location = new Point(24, 18),
        };
        var versao = new Label
        {
            Text = $"Agente do PC · versão {Configuracao.VersaoAgente}",
            Font = new Font("Segoe UI", 11),
            ForeColor = Paleta.TextoSecundario,
            AutoSize = true,
            Location = new Point(170, 32),
        };
        _rotuloEstado = new Label
        {
            Font = new Font("Segoe UI", 11),
            Location = new Point(24, 60),
            Size = new Size(532, 40),
        };

        var cabecalhoAparelhos = NovoCabecalho("Aparelhos pareados", 108);
        _listaAparelhos = new ListBox
        {
            Font = new Font("Segoe UI", 11),
            Location = new Point(24, 136),
            Size = new Size(532, 88),
            BackColor = Paleta.Superficie,
            ForeColor = Paleta.Texto,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
        };
        var parear = NovoBotao("Parear aparelho…", new Point(24, 232),
            new Size(200, 38), ativo: true);
        parear.Click += (_, _) => MostrarPin();

        var cabecalhoAtualizacao = NovoCabecalho("Atualização", 286);
        _rotuloAtualizacao = new Label
        {
            Font = new Font("Segoe UI", 11),
            Location = new Point(24, 314),
            Size = new Size(532, 36),
        };
        _botaoVerificar = NovoBotao("Verificar atualizações",
            new Point(24, 354), new Size(230, 38), ativo: false);
        _botaoVerificar.Click += (_, _) =>
            _ = ConferirAtualizacaoAsync(manual: true);
        _botaoAtualizarAgora = NovoBotao("Atualizar agora",
            new Point(266, 354), new Size(190, 38), ativo: true);
        _botaoAtualizarAgora.Click += (_, _) => ConfirmarAtualizacao();
        _botaoRestaurar = NovoBotao("Restaurar versão anterior",
            new Point(24, 402), new Size(260, 38), ativo: false,
            corDoTexto: Paleta.Aviso);
        _botaoRestaurar.Click += (_, _) => RestaurarVersaoAnterior();
        _rotuloBackup = new Label
        {
            Font = new Font("Segoe UI", 10),
            ForeColor = Paleta.TextoSecundario,
            Location = new Point(296, 402),
            Size = new Size(260, 38),
        };

        var cabecalhoConfiguracoes = NovoCabecalho("Configurações", 456);
        var abrirAoIniciar = new CheckBox
        {
            Text = "Abrir esta janela ao iniciar o Bastidor",
            Font = new Font("Segoe UI", 11),
            ForeColor = Paleta.Texto,
            BackColor = Paleta.Fundo,
            Location = new Point(24, 484),
            AutoSize = true,
            Checked = _preferencias.AbrirJanelaAoIniciar,
        };
        abrirAoIniciar.CheckedChanged += (_, _) =>
        {
            _preferencias.AbrirJanelaAoIniciar = abrirAoIniciar.Checked;
            SalvarPreferencias();
        };

        var rotuloFechar = NovoRotulo("Ao clicar no X desta janela:", 514);
        // Cada par de rádios mora no seu próprio painel: no WinForms,
        // rádios no mesmo container são um grupo só, e sem separar os
        // painéis clicar num par desligava o outro (bug da v0.7.0).
        var painelFechar = NovoPainelDeRadios(new Point(24, 536));
        var radioMinimizar = NovoRadio("Minimizar para a bandeja",
            new Point(0, 4), _preferencias.FecharMinimizaParaBandeja);
        var radioEncerrar = NovoRadio("Encerrar o Bastidor",
            new Point(276, 4), !_preferencias.FecharMinimizaParaBandeja);
        painelFechar.Controls.AddRange(
            new Control[] { radioMinimizar, radioEncerrar });
        radioMinimizar.CheckedChanged += (_, _) =>
        {
            if (!radioMinimizar.Checked) return;
            _preferencias.FecharMinimizaParaBandeja = true;
            SalvarPreferencias();
        };
        radioEncerrar.CheckedChanged += (_, _) =>
        {
            if (!radioEncerrar.Checked) return;
            _preferencias.FecharMinimizaParaBandeja = false;
            SalvarPreferencias();
        };

        var rotuloComportamento =
            NovoRotulo("Quando sair uma versão nova:", 574);
        var painelAtualizacao = NovoPainelDeRadios(new Point(24, 596));
        _radioAvisarAtualizacao = NovoRadio("Avisar e esperar meu clique",
            new Point(0, 4),
            _preferencias.Atualizacao ==
                ComportamentoAtualizacao.AvisarEEsperarClique);
        _radioAtualizarSozinho = NovoRadio("Atualizar sozinho ao receber",
            new Point(276, 4),
            _preferencias.Atualizacao ==
                ComportamentoAtualizacao.AtualizarSozinho);
        painelAtualizacao.Controls.AddRange(new Control[]
            { _radioAvisarAtualizacao, _radioAtualizarSozinho });
        _radioAvisarAtualizacao.CheckedChanged += (_, _) =>
        {
            if (_radioAvisarAtualizacao?.Checked != true) return;
            _preferencias.Atualizacao =
                ComportamentoAtualizacao.AvisarEEsperarClique;
            SalvarPreferencias();
        };
        _radioAtualizarSozinho.CheckedChanged += (_, _) =>
        {
            if (_radioAtualizarSozinho?.Checked != true) return;
            _preferencias.Atualizacao =
                ComportamentoAtualizacao.AtualizarSozinho;
            SalvarPreferencias();
            // Já há versão esperando? "Atualizar sozinho" vale para ela
            // também, sem precisar esperar a próxima conferência.
            if (_atualizacaoDisponivel is not null && !_atualizando)
                AplicarAtualizacao(_atualizacaoDisponivel, automatica: true);
        };

        var cabecalhoCopia = NovoCabecalho("Cópia das configurações", 632);
        var exportar = NovoBotao("Exportar configurações…",
            new Point(24, 660), new Size(260, 38), ativo: false);
        exportar.Click += (_, _) => ExportarConfiguracoes();
        var importar = NovoBotao("Importar configurações…",
            new Point(296, 660), new Size(260, 38), ativo: false);
        importar.Click += (_, _) => ImportarConfiguracoes();

        var nota = new Label
        {
            Text = "As configurações salvam na hora, neste PC. Antes de " +
                   "cada atualização, a versão atual fica guardada como " +
                   "backup para poder voltar.",
            Font = new Font("Segoe UI", 10),
            ForeColor = Paleta.TextoSecundario,
            Location = new Point(24, 706),
            Size = new Size(532, 36),
        };
        var pasta = NovoBotao("Abrir pasta de configurações",
            new Point(24, 748), new Size(260, 38), ativo: false);
        pasta.Click += (_, _) => Process.Start(new ProcessStartInfo
        {
            FileName = Configuracao.PastaDeDados,
            UseShellExecute = true,
        });
        var encerrar = NovoBotao("Encerrar o Bastidor",
            new Point(366, 748), new Size(190, 38), ativo: false,
            corDoTexto: Paleta.Perigo);
        encerrar.Click += (_, _) => Sair();

        janela.Controls.AddRange(new Control[]
        {
            titulo, versao, _rotuloEstado, cabecalhoAparelhos,
            _listaAparelhos, parear, cabecalhoAtualizacao,
            _rotuloAtualizacao, _botaoVerificar, _botaoAtualizarAgora,
            _botaoRestaurar, _rotuloBackup, cabecalhoConfiguracoes,
            abrirAoIniciar, rotuloFechar, painelFechar,
            rotuloComportamento, painelAtualizacao,
            cabecalhoCopia, exportar, importar,
            nota, pasta, encerrar,
        });

        janela.FormClosing += (_, e) =>
        {
            if (_encerrando) return;
            if (_preferencias.FecharMinimizaParaBandeja)
            {
                // X minimiza: o agente continua rodando na bandeja.
                e.Cancel = true;
                janela.Hide();
                if (!_avisouQueMinimizou)
                {
                    _avisouQueMinimizou = true;
                    _icone.ShowBalloonTip(4000, "Bastidor",
                        "O Bastidor continua rodando aqui na bandeja. " +
                        "Dois cliques no ícone reabrem a janela.",
                        ToolTipIcon.Info);
                }
            }
            else
            {
                Sair();
            }
        };

        // Estado e lista acompanham o agente enquanto a janela estiver
        // aberta (aparelho pareando/revogado, rede liberada etc.).
        var relogio = new System.Windows.Forms.Timer { Interval = 2000 };
        relogio.Tick += (_, _) =>
        {
            if (janela.Visible) AtualizarJanelaPrincipal();
        };
        relogio.Start();
        janela.FormClosed += (_, _) => relogio.Dispose();

        _janelaPrincipal = janela;
        janela.Show();
        janela.Activate();
        AtualizarJanelaPrincipal();

        if (!_preferencias.JanelaJaMostrada)
        {
            _preferencias.JanelaJaMostrada = true;
            SalvarPreferencias();
        }
    }

    /// <summary>Reescreve estado, aparelhos e atualização na janela aberta.</summary>
    private void AtualizarJanelaPrincipal()
    {
        if (_janelaPrincipal is not { IsDisposed: false }) return;

        if (_rotuloEstado is not null)
        {
            var enderecos = EnderecosLocais();
            _rotuloEstado.Text = _servidor.EscutandoNaRede
                ? "● No ar na rede de casa" +
                  (enderecos.Count > 0
                      ? $" — {enderecos[0]}:{Configuracao.Porta}"
                      : $" — porta {Configuracao.Porta}") +
                  $"\nPC: {Configuracao.NomeDoPc}"
                : "● Só neste PC — a rede ainda não foi liberada, então " +
                  "o celular não alcança.\nLibera pelo menu da bandeja: " +
                  "\"Liberar acesso da rede…\".";
            _rotuloEstado.ForeColor = _servidor.EscutandoNaRede
                ? Paleta.Ligado
                : Paleta.Aviso;
        }

        if (_listaAparelhos is not null)
        {
            var linhas = _pareamento.Aparelhos
                .Select(a =>
                    $"{a.Nome} — pareado em {a.PareadoEm:dd/MM/yyyy HH:mm}")
                .ToList();
            if (linhas.Count == 0)
                linhas.Add("Nenhum aparelho pareado ainda.");
            // Só reconstrói se mudou, para a lista não piscar a cada 2 s.
            var atuais = _listaAparelhos.Items.Cast<string>().ToList();
            if (!atuais.SequenceEqual(linhas))
            {
                _listaAparelhos.Items.Clear();
                _listaAparelhos.Items.AddRange(linhas.ToArray());
            }
        }

        if (_rotuloAtualizacao is not null)
        {
            _rotuloAtualizacao.Text = _atualizando
                ? "Baixando e trocando o programa… o celular desconecta " +
                  "por alguns segundos."
                : _atualizacaoDisponivel is not null
                    ? $"Versão {_atualizacaoDisponivel.Versao} disponível " +
                      $"(você está na {Configuracao.VersaoAgente})."
                    : $"Você está na versão {Configuracao.VersaoAgente}. " +
                      "Nenhuma atualização esperando.";
            _rotuloAtualizacao.ForeColor = _atualizacaoDisponivel is not null
                ? Paleta.Informacao
                : Paleta.TextoSecundario;
        }
        if (_botaoVerificar is not null)
            _botaoVerificar.Enabled = !_atualizando;
        if (_botaoAtualizarAgora is not null)
            _botaoAtualizarAgora.Enabled =
                _atualizacaoDisponivel is not null && !_atualizando;

        var backup = Atualizacao.InfoDoBackup();
        if (_botaoRestaurar is not null)
        {
            _botaoRestaurar.Text = backup is null
                ? "Restaurar versão anterior"
                : $"Restaurar versão {backup.Versao}";
            _botaoRestaurar.Enabled = backup is not null && !_atualizando;
        }
        if (_rotuloBackup is not null)
            _rotuloBackup.Text = backup is null
                ? "Sem backup ainda: ele nasce sozinho antes da próxima " +
                  "atualização."
                : $"Backup guardado em {backup.GuardadoEm:dd/MM/yyyy HH:mm}.";
    }

    /// <summary>Salva as preferências; falhar avisa no balão, sem travar a janela.</summary>
    private void SalvarPreferencias()
    {
        if (!_preferencias.Salvar())
            _icone.ShowBalloonTip(5000, "Bastidor",
                "Não consegui gravar a configuração neste PC. " +
                $"Detalhes no log: {Configuracao.ArquivoDeLog}",
                ToolTipIcon.Warning);
    }

    /// <summary>
    /// Exporta as configurações num arquivo JSON legível (v0.8.0).
    /// Avisa antes o que vai e o que fica de fora: os tokens dos
    /// aparelhos vão (arquivo sensível), a senha do OBS e a
    /// autorização do Spotify não.
    /// </summary>
    private void ExportarConfiguracoes()
    {
        var confirma = MessageBox.Show(
            "Exportar as configurações do Bastidor num arquivo?\n\n" +
            "Vai no arquivo: aparelhos pareados (com os tokens, para " +
            "continuarem pareados ao importar), grade do Deck, " +
            "preferências e o Client ID do Spotify.\n\n" +
            "Não vai: a senha do OBS nem a autorização do Spotify " +
            "(cifrada neste PC). Depois de importar, informe a senha " +
            "do OBS e conecte o Spotify de novo, se usar.\n\n" +
            "Como o arquivo contém os tokens, guarde ele como uma " +
            "senha e não compartilhe.",
            "Bastidor", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirma != DialogResult.Yes) return;

        using var dialogo = new SaveFileDialog
        {
            Title = "Exportar configurações do Bastidor",
            Filter = "Configurações do Bastidor (*.json)|*.json",
            FileName =
                $"bastidor-configuracoes-{DateTime.Now:yyyy-MM-dd}.json",
            AddExtension = true,
        };
        if (dialogo.ShowDialog() != DialogResult.OK) return;

        try
        {
            var resumo = ExportacaoConfiguracoes.Exportar(
                dialogo.FileName, _pareamento, _deck, _preferencias,
                _midia.Spotify);
            MessageBox.Show(
                $"Configurações exportadas: {resumo}.\n\n" +
                $"Arquivo: {dialogo.FileName}",
                "Bastidor", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Bastidor",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>
    /// Importa um arquivo exportado, substituindo aparelhos, Deck e
    /// preferências. A importação valida o arquivo e guarda backup
    /// dos arquivos atuais antes de aplicar (ver
    /// ExportacaoConfiguracoes); aparelho que sair da lista é
    /// revogado na hora, e o Deck novo chega ao app conectado.
    /// </summary>
    private void ImportarConfiguracoes()
    {
        using var dialogo = new OpenFileDialog
        {
            Title = "Importar configurações do Bastidor",
            Filter = "Configurações do Bastidor (*.json)|*.json",
        };
        if (dialogo.ShowDialog() != DialogResult.OK) return;

        var confirma = MessageBox.Show(
            "Importar as configurações deste arquivo?\n\n" +
            "Aparelhos pareados, grade do Deck e preferências atuais " +
            "serão substituídos pelos do arquivo. Aparelho que não " +
            "estiver no arquivo perde o pareamento.\n\n" +
            "Antes de aplicar, o Bastidor guarda uma cópia das " +
            "configurações atuais para poder voltar atrás.",
            "Bastidor", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirma != DialogResult.Yes) return;

        try
        {
            var resultado = ExportacaoConfiguracoes.Importar(
                dialogo.FileName, _pareamento, _deck, _preferencias,
                _midia.Spotify);
            _servidor.AvisarDeckMudou();
            AtualizarJanelaPrincipal();
            MessageBox.Show(
                $"Configurações importadas: {resultado.Resumo}.\n\n" +
                "Se usar OBS ou Spotify, informe a senha do OBS e " +
                "conecte o Spotify de novo: eles não viajam no arquivo.\n\n" +
                "Cópia das configurações anteriores guardada em:\n" +
                resultado.PastaBackup,
                "Bastidor", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Bastidor",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>Cabeçalho de seção da janela principal.</summary>
    private static Label NovoCabecalho(string texto, int y) => new()
    {
        Text = texto,
        Font = new Font("Segoe UI", 12, FontStyle.Bold),
        ForeColor = Paleta.Texto,
        AutoSize = true,
        Location = new Point(24, y),
    };

    /// <summary>Rótulo comum da janela principal.</summary>
    private static Label NovoRotulo(string texto, int y) => new()
    {
        Text = texto,
        Font = new Font("Segoe UI", 11),
        ForeColor = Paleta.Texto,
        AutoSize = true,
        Location = new Point(24, y),
    };

    /// <summary>
    /// Painel invisível que separa um grupo de rádios do outro: no
    /// WinForms, rádios só se desligam entre si dentro do mesmo
    /// container. Fundo igual ao da janela, sem borda — quem vê a
    /// tela nem percebe que ele existe.
    /// </summary>
    private static Panel NovoPainelDeRadios(Point local) => new()
    {
        Location = local,
        Size = new Size(532, 30),
        BackColor = Paleta.Fundo,
    };

    /// <summary>Opção de escolha (radio) na paleta, fundo igual ao da janela.</summary>
    private static RadioButton NovoRadio(string texto, Point local, bool marcado) =>
        new()
        {
            Text = texto,
            Font = new Font("Segoe UI", 11),
            ForeColor = Paleta.Texto,
            BackColor = Paleta.Fundo,
            Location = local,
            AutoSize = true,
            Checked = marcado,
        };

    /// <summary>
    /// Janela da primeira execução: explica por que o Windows precisa de
    /// uma liberação e oferece fazer agora. Elevar só depois do clique
    /// em "Liberar agora" — nunca sozinho.
    /// </summary>
    private void OferecerLiberacao()
    {
        if (_liberacaoEmAndamento) return;
        // Já liberado: o item continua no menu (v0.8.0) para refazer a
        // liberação se a rede trocar de perfil ou a regra sumir. Nesse
        // caso a janela explica a situação e não empurra o PIN depois.
        var jaLiberado = _servidor.EscutandoNaRede;

        var janela = NovaJanela("Bastidor — liberar acesso da rede",
            new Size(460, 330));
        var texto = new Label
        {
            Text = jaLiberado
                ? "O acesso da rede já está liberado: o Bastidor está " +
                  $"escutando na porta {Configuracao.Porta} para a rede " +
                  "de casa.\n\n" +
                  "Se o celular parou de alcançar o PC (a rede pode ter " +
                  "mudado de Particular para Pública, por exemplo), " +
                  "\"Liberar de novo\" refaz a liberação: o Windows vai " +
                  "pedir sua confirmação de administrador."
                : "Para o aplicativo no celular alcançar este PC, o Windows " +
                  "precisa de uma liberação única:\n\n" +
                  $"• permitir o Bastidor escutar na porta {Configuracao.Porta};\n" +
                  "• abrir essa porta no firewall só para a rede Particular " +
                  "(a rede de casa).\n\n" +
                  "Ao clicar em \"Liberar agora\", o Windows vai pedir sua " +
                  "confirmação de administrador. É uma vez só: nas próximas " +
                  "aberturas o Bastidor já nasce liberado.",
            Font = new Font("Segoe UI", 11),
            Location = new Point(24, 24),
            Size = new Size(412, 190),
        };
        var liberar = NovoBotao(jaLiberado ? "Liberar de novo" : "Liberar agora",
            new Point(24, 232), new Size(180, 40), ativo: true);
        var agoraNao = NovoBotao(jaLiberado ? "Fechar" : "Agora não",
            new Point(220, 232), new Size(140, 40), ativo: false);
        liberar.Click += (_, _) =>
        {
            janela.Close();
            PedirLiberacao(jaEstavaLiberado: jaLiberado);
        };
        agoraNao.Click += (_, _) =>
        {
            janela.Close();
            if (jaLiberado) return;
            AvisarSemRede();
            MostrarPin();
        };
        janela.Controls.AddRange(new Control[] { texto, liberar, agoraNao });
        janela.Show();
        janela.Activate();
    }

    /// <summary>
    /// Lança a cópia elevada e fica de olho: quando a liberação vale,
    /// o servidor passa a escutar na rede sem reiniciar o agente.
    /// </summary>
    private void PedirLiberacao(bool jaEstavaLiberado = false)
    {
        if (_liberacaoEmAndamento) return;
        var (resultado, processo) = LiberacaoDeRede.Solicitar();
        if (resultado != LiberacaoDeRede.ResultadoDoPedido.Lancado)
        {
            if (jaEstavaLiberado)
            {
                _icone.ShowBalloonTip(5000, "Bastidor",
                    "Não consegui refazer a liberação agora. O acesso " +
                    "que já existia continua como estava.",
                    ToolTipIcon.Warning);
                return;
            }
            AvisarSemRede();
            MostrarPin();
            return;
        }

        _liberacaoEmAndamento = true;
        var tentativas = 0;
        var relogio = new System.Windows.Forms.Timer { Interval = 2000 };
        relogio.Tick += (_, _) =>
        {
            tentativas++;
            if (_servidor.TentarPromoverParaRede())
            {
                relogio.Stop();
                relogio.Dispose();
                _liberacaoEmAndamento = false;
                processo?.Dispose();
                _icone.ShowBalloonTip(5000, "Bastidor no ar",
                    jaEstavaLiberado
                        ? "Liberação refeita. O celular já pode alcançar o PC."
                        : "Rede liberada. Agora é só parear o aparelho com o PIN.",
                    ToolTipIcon.Info);
                if (!jaEstavaLiberado) MostrarPin();
                return;
            }
            // Cópia elevada já terminou e mesmo assim não liberou (ou
            // demorou demais): avisa e deixa o caminho do menu aberto.
            var copiaTerminou = processo is null || processo.HasExited;
            if ((copiaTerminou && tentativas >= 3) || tentativas >= 60)
            {
                relogio.Stop();
                relogio.Dispose();
                _liberacaoEmAndamento = false;
                processo?.Dispose();
                Configuracao.RegistrarLog(
                    "liberação de rede não valeu; segue só neste PC");
                if (jaEstavaLiberado)
                {
                    _icone.ShowBalloonTip(5000, "Bastidor",
                        "Não consegui confirmar a liberação refeita. " +
                        "Confere se a rede está como Particular no Windows.",
                        ToolTipIcon.Warning);
                    return;
                }
                AvisarSemRede();
                MostrarPin();
            }
        };
        relogio.Start();
    }

    /// <summary>Aviso de que, por enquanto, o celular não alcança o agente.</summary>
    private void AvisarSemRede()
    {
        _icone.ShowBalloonTip(8000, "Bastidor",
            "Sem a liberação, o Bastidor escuta só neste PC e o celular " +
            "não alcança. Para liberar depois: botão direito no ícone → " +
            "\"Liberar acesso da rede…\".",
            ToolTipIcon.Warning);
    }

    /// <summary>
    /// Gera um PIN novo e mostra a janelinha "Noite calma": PIN grande
    /// na cor principal, endereço do PC e contagem dos 5 minutos.
    /// </summary>
    private void MostrarPin()
    {
        var (pin, expiraEm) = _pareamento.GerarPin();
        _janelaPin?.Close();

        var janela = NovaJanela("Bastidor — parear aparelho",
            new Size(420, 320));

        var titulo = new Label
        {
            Text = "Digita este PIN no aplicativo Bastidor:",
            Font = new Font("Segoe UI", 12),
            AutoSize = true,
            Location = new Point(24, 24),
        };
        var pinLabel = new Label
        {
            Text = pin,
            Font = new Font("Segoe UI", 48, FontStyle.Bold),
            ForeColor = Paleta.Principal,
            AutoSize = true,
            Location = new Point(24, 58),
        };
        var enderecos = EnderecosLocais();
        var detalhe = new Label
        {
            Text = enderecos.Count > 0
                ? $"PC: {Configuracao.NomeDoPc}\nEndereço: {enderecos[0]}:{Configuracao.Porta}"
                : $"PC: {Configuracao.NomeDoPc} · porta {Configuracao.Porta}",
            Font = new Font("Segoe UI", 11),
            ForeColor = Paleta.TextoSecundario,
            AutoSize = true,
            Location = new Point(24, 168),
        };
        var validade = new Label
        {
            Font = new Font("Segoe UI", 11),
            ForeColor = Paleta.Informacao,
            AutoSize = true,
            Location = new Point(24, 224),
        };

        var relogio = new System.Windows.Forms.Timer { Interval = 500 };
        relogio.Tick += (_, _) =>
        {
            var restante = expiraEm - DateTime.Now;
            if (restante <= TimeSpan.Zero)
            {
                validade.Text = "PIN vencido. Fecha e gera um novo pelo ícone da bandeja.";
                validade.ForeColor = Paleta.Aviso;
                pinLabel.ForeColor = Paleta.TextoSecundario;
                relogio.Stop();
            }
            else
            {
                validade.Text = $"Vale por mais {restante.Minutes}:{restante.Seconds:D2} · uso único";
            }
        };
        relogio.Start();
        janela.FormClosed += (_, _) => relogio.Dispose();

        janela.Controls.AddRange(new Control[] { titulo, pinLabel, detalhe, validade });
        _janelaPin = janela;
        janela.Show();
        janela.Activate();
    }

    /// <summary>
    /// Janela da senha do OBS (modo Streamer), no mesmo estilo "Noite
    /// calma" das outras: campo mascarado, Salvar, Limpar senha e
    /// Cancelar. Salvar/limpar grava em %AppData%\Bastidor\obs.json e
    /// força o módulo a reconectar já com a senha nova.
    /// </summary>
    private void MostrarSenhaObs()
    {
        _janelaSenhaObs?.Close();

        var janela = NovaJanela("Bastidor — senha do OBS",
            new Size(460, 360));
        var texto = new Label
        {
            Text =
                "Se o OBS tiver senha no servidor WebSocket dele " +
                "(no OBS: Ferramentas → Configurações do servidor " +
                "WebSocket), informa a mesma senha aqui para o modo " +
                "Streamer conectar.\n\n" +
                "Sem senha no OBS? Deixa o campo vazio e salva, ou usa " +
                "\"Limpar senha\". A senha fica só neste PC, em " +
                "%AppData%\\Bastidor\\obs.json.",
            Font = new Font("Segoe UI", 11),
            Location = new Point(24, 24),
            Size = new Size(412, 132),
        };
        var campo = NovoCampo(new Point(24, 168), new Size(412, 32));
        campo.Text = SenhaObs.Ler() ?? "";
        campo.UseSystemPasswordChar = true;
        var mostrar = new CheckBox
        {
            Text = "Mostrar senha",
            Font = new Font("Segoe UI", 11),
            ForeColor = Paleta.Texto,
            Location = new Point(24, 210),
            AutoSize = true,
        };
        mostrar.CheckedChanged += (_, _) =>
            campo.UseSystemPasswordChar = !mostrar.Checked;

        var salvar = NovoBotao("Salvar", new Point(24, 258),
            new Size(130, 40), ativo: true);
        // Apagar a senha é a ação destrutiva da janela: texto em
        // vermelho suave de perigo, sem pintar o botão inteiro.
        var limpar = NovoBotao("Limpar senha", new Point(166, 258),
            new Size(150, 40), ativo: false, corDoTexto: Paleta.Perigo);
        var cancelar = NovoBotao("Cancelar", new Point(328, 258),
            new Size(108, 40), ativo: false);

        salvar.Click += (_, _) =>
        {
            // Campo vazio = sem senha: apaga o arquivo em vez de gravar "".
            var gravou = campo.Text.Length == 0
                ? SenhaObs.Limpar()
                : SenhaObs.Salvar(campo.Text);
            if (!gravou)
            {
                MessageBox.Show(
                    "Não consegui gravar a senha do OBS neste PC.\n" +
                    $"Detalhes no log: {Configuracao.ArquivoDeLog}",
                    "Bastidor", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            _obs.ForcarReconexao();
            _icone.ShowBalloonTip(4000, "Bastidor",
                campo.Text.Length == 0
                    ? "Senha do OBS apagada. Reconectando sem senha…"
                    : "Senha do OBS salva. Reconectando com o OBS…",
                ToolTipIcon.Info);
            janela.Close();
        };
        limpar.Click += (_, _) =>
        {
            SenhaObs.Limpar();
            _obs.ForcarReconexao();
            _icone.ShowBalloonTip(4000, "Bastidor",
                "Senha do OBS apagada. Reconectando sem senha…",
                ToolTipIcon.Info);
            janela.Close();
        };
        cancelar.Click += (_, _) => janela.Close();

        janela.AcceptButton = salvar;
        janela.CancelButton = cancelar;
        janela.Controls.AddRange(new Control[]
            { texto, campo, mostrar, salvar, limpar, cancelar });
        _janelaSenhaObs = janela;
        janela.Show();
        janela.Activate();
        campo.Focus();
        campo.SelectAll();
    }

    /// <summary>
    /// Janela da conta do Spotify: cola o Client ID do app que ele
    /// criou no Spotify Developer, conecta uma vez pelo navegador
    /// (retorno local) e a barra de volume do aplicativo passa a ser
    /// a barrinha dentro do Spotify. Sem conectar, o volume segue
    /// sendo o do Windows, como antes.
    /// </summary>
    private void MostrarSpotify()
    {
        _janelaSpotify?.Close();
        var conta = _midia.Spotify;

        var janela = NovaJanela("Bastidor — Spotify (volume)",
            new Size(520, 520));
        var texto = new Label
        {
            Text =
                "Para a barra de volume do aplicativo controlar a " +
                "barrinha dentro do Spotify (e não o volume do " +
                "Windows), conecta sua conta uma vez:\n\n" +
                "1. Entra em developer.spotify.com/dashboard e cria " +
                "um app (nome qualquer, ex.: Bastidor).\n" +
                "2. Nas configurações do app, cadastra este endereço " +
                "de retorno (Redirect URI), exatamente assim:\n" +
                $"   {ContaSpotify.RedirectUri}\n" +
                "3. Copia o Client ID do app e cola aqui embaixo.\n" +
                "4. Clica em \"Conectar conta\" e aceita na página " +
                "do Spotify que abrir.\n\n" +
                "Controlar o player pela API exige conta Premium. " +
                "A autorização fica só neste PC, cifrada; nenhum " +
                "segredo vai para o código nem para o GitHub.",
            Font = new Font("Segoe UI", 11),
            Location = new Point(24, 24),
            Size = new Size(472, 252),
        };
        var rotulo = new Label
        {
            Text = "Client ID do seu app do Spotify:",
            Font = new Font("Segoe UI", 11),
            AutoSize = true,
            Location = new Point(24, 284),
        };
        var campo = NovoCampo(new Point(24, 310), new Size(472, 32));
        campo.Text = conta.ClientId ?? "";
        var situacao = new Label
        {
            Font = new Font("Segoe UI", 11),
            AutoSize = true,
            Location = new Point(24, 352),
        };
        // Verde suave quando conectado, amarelo suave quando não: a
        // cor diz a situação antes de ler o texto.
        void AtualizarSituacao()
        {
            situacao.Text = conta.Conectado
                ? "Situação: conta conectada. A barra é a do Spotify."
                : "Situação: não conectado. A barra é o volume do Windows.";
            situacao.ForeColor = conta.Conectado ? Paleta.Ligado : Paleta.Aviso;
        }
        AtualizarSituacao();

        var conectar = NovoBotao("Conectar conta", new Point(24, 392),
            new Size(180, 40), ativo: true);
        var desconectar = NovoBotao("Desconectar", new Point(216, 392),
            new Size(150, 40), ativo: false, corDoTexto: Paleta.Perigo);
        desconectar.Enabled = conta.Conectado;
        var fechar = NovoBotao("Fechar", new Point(388, 392),
            new Size(108, 40), ativo: false);

        conectar.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(campo.Text))
            {
                MessageBox.Show(
                    "Cola primeiro o Client ID do seu app do Spotify.",
                    "Bastidor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!conta.DefinirClientId(campo.Text))
            {
                MessageBox.Show(
                    "Não consegui gravar a configuração neste PC.\n" +
                    $"Detalhes no log: {Configuracao.ArquivoDeLog}",
                    "Bastidor", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            conectar.Enabled = false;
            conectar.Text = "Esperando o login…";
            situacao.Text = "Aceita na página do Spotify que abriu no navegador…";
            situacao.ForeColor = Paleta.Informacao;
            var erro = await conta.ConectarAsync(CancellationToken.None);
            conectar.Enabled = true;
            conectar.Text = "Conectar conta";
            desconectar.Enabled = conta.Conectado;
            AtualizarSituacao();
            if (erro is not null)
                MessageBox.Show(erro, "Bastidor",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else
                _icone.ShowBalloonTip(5000, "Bastidor",
                    "Spotify conectado. A barra de volume agora é a do Spotify.",
                    ToolTipIcon.Info);
        };
        desconectar.Click += (_, _) =>
        {
            conta.Desconectar();
            desconectar.Enabled = false;
            AtualizarSituacao();
        };
        fechar.Click += (_, _) => janela.Close();

        janela.CancelButton = fechar;
        janela.Controls.AddRange(new Control[]
            { texto, rotulo, campo, situacao, conectar, desconectar, fechar });
        _janelaSpotify = janela;
        janela.Show();
        janela.Activate();
    }

    private static List<string> EnderecosLocais()
    {
        // Só endereços da rede de casa: mostrar o IP de uma VPN aqui
        // faz a pessoa digitar o endereço errado no celular.
        try
        {
            return EnderecosDeRede.DaRedeDeCasa()
                .Select(e => e.ToString())
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    /// <summary>
    /// Ícone da bandeja desenhado na hora: cartão azul-noite com borda
    /// na cor principal e um "B" no texto claro. A borda separa o
    /// ícone tanto da barra de tarefas escura quanto da clara.
    /// </summary>
    private static Icon CriarIcone()
    {
        using var imagem = new Bitmap(32, 32);
        using (var desenho = Graphics.FromImage(imagem))
        {
            desenho.SmoothingMode = SmoothingMode.AntiAlias;
            using var fundo = new SolidBrush(Paleta.Superficie);
            desenho.FillRectangle(fundo, 0, 0, 32, 32);
            using var borda = new Pen(Paleta.Principal, 2);
            desenho.DrawRectangle(borda, 1, 1, 30, 30);
            using var fonte = new Font("Segoe UI", 18, FontStyle.Bold);
            using var texto = new SolidBrush(Paleta.Texto);
            var formato = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            };
            desenho.DrawString("B", fonte, texto, new RectangleF(0, 0, 32, 32), formato);
        }
        // Clona o ícone: o Bitmap é descartado ao sair daqui, e um ícone
        // emprestado dele pode sumir da bandeja sem deixar rastro.
        using var emprestado = Icon.FromHandle(imagem.GetHicon());
        return (Icon)emprestado.Clone();
    }

    // ------------------------------------------------------------------
    // Peças das janelas, todas na paleta "Noite calma" (Nucleo/Paleta.cs)
    // ------------------------------------------------------------------

    /// <summary>
    /// Janela padrão da bandeja: fixa no centro, sem maximizar, fundo
    /// escuro e texto claro. Os rótulos herdam o texto claro daqui;
    /// quem é secundário ou de estado recebe a cor na própria janela.
    /// </summary>
    private static Form NovaJanela(string titulo, Size tamanho) => new()
    {
        Text = titulo,
        Size = tamanho,
        StartPosition = FormStartPosition.CenterScreen,
        FormBorderStyle = FormBorderStyle.FixedDialog,
        MaximizeBox = false,
        MinimizeBox = false,
        BackColor = Paleta.Fundo,
        ForeColor = Paleta.Texto,
        TopMost = true,
    };

    /// <summary>
    /// Botão padrão: o ativo (ação principal da janela) em azul mais
    /// fechado e negrito; o inativo na superfície, clareando para o
    /// azul do ativo ao passar o mouse — sem brilho nem cor fora da
    /// paleta. A borda na cor principal separa o botão do fundo.
    /// </summary>
    private static Button NovoBotao(string texto, Point local, Size tamanho,
        bool ativo, Color? corDoTexto = null)
    {
        var botao = new Button
        {
            Text = texto,
            Font = new Font("Segoe UI", 11,
                ativo ? FontStyle.Bold : FontStyle.Regular),
            Location = local,
            Size = tamanho,
            BackColor = ativo ? Paleta.BotaoAtivo : Paleta.BotaoInativo,
            ForeColor = corDoTexto ?? Paleta.Texto,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        botao.FlatAppearance.BorderColor = Paleta.Principal;
        botao.FlatAppearance.MouseOverBackColor = Paleta.BotaoAtivo;
        botao.FlatAppearance.MouseDownBackColor = Paleta.BotaoAtivo;
        return botao;
    }

    /// <summary>Campo de texto padrão: superfície um degrau acima do fundo.</summary>
    private static TextBox NovoCampo(Point local, Size tamanho) => new()
    {
        Font = new Font("Segoe UI", 12),
        Location = local,
        Size = tamanho,
        BackColor = Paleta.Superficie,
        ForeColor = Paleta.Texto,
        BorderStyle = BorderStyle.FixedSingle,
    };

    /// <summary>
    /// Menu da bandeja na paleta: fundo de superfície, item sob o mouse
    /// no azul do botão ativo, separadores discretos e texto sempre
    /// legível — desativado em texto secundário (o cinza padrão do
    /// Windows some no escuro) e o item marcado "informacao" em azul
    /// suave. Sem isto, o menu nasceria claro no meio das janelas
    /// escuras.
    /// </summary>
    private sealed class RenderizadorDoMenu : ToolStripProfessionalRenderer
    {
        public RenderizadorDoMenu() : base(new CoresDoMenu()) { }

        protected override void OnRenderItemText(
            ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled
                ? Paleta.TextoSecundario
                : e.Item.Tag as string == "informacao"
                    ? Paleta.Informacao
                    : Paleta.Texto;
            base.OnRenderItemText(e);
        }

        /// <summary>As cores que o renderizador profissional consulta.</summary>
        private sealed class CoresDoMenu : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Paleta.Superficie;
            public override Color ImageMarginGradientBegin => Paleta.Superficie;
            public override Color ImageMarginGradientMiddle => Paleta.Superficie;
            public override Color ImageMarginGradientEnd => Paleta.Superficie;
            public override Color MenuBorder => Paleta.Principal;
            public override Color ToolStripBorder => Paleta.Principal;
            public override Color MenuItemBorder => Paleta.Principal;
            public override Color MenuItemSelected => Paleta.BotaoAtivo;
            public override Color MenuItemSelectedGradientBegin => Paleta.BotaoAtivo;
            public override Color MenuItemSelectedGradientEnd => Paleta.BotaoAtivo;
            public override Color MenuItemPressedGradientBegin => Paleta.BotaoAtivo;
            public override Color MenuItemPressedGradientMiddle => Paleta.BotaoAtivo;
            public override Color MenuItemPressedGradientEnd => Paleta.BotaoAtivo;
            public override Color CheckBackground => Paleta.Superficie;
            public override Color CheckSelectedBackground => Paleta.BotaoAtivo;
            public override Color CheckPressedBackground => Paleta.BotaoAtivo;
            public override Color SeparatorDark => Paleta.Principal;
            public override Color SeparatorLight => Paleta.Superficie;
        }
    }

    // ------------------------------------------------------------------
    // Atualização automática (comportamento escolhido na janela:
    // avisar e esperar o clique, ou atualizar sozinho; ver Atualizacao)
    // ------------------------------------------------------------------

    /// <summary>
    /// Confere ao abrir (com uma folga para não disputar com a subida) e
    /// depois a cada 6 horas. A verificação manual mora no menu.
    /// </summary>
    private void AgendarConferenciasDeAtualizacao()
    {
        var primeira = new System.Windows.Forms.Timer { Interval = 15_000 };
        primeira.Tick += (_, _) =>
        {
            primeira.Stop();
            primeira.Dispose();
            _ = ConferirAtualizacaoAsync(manual: false);
        };
        primeira.Start();

        _relogioDeAtualizacao = new System.Windows.Forms.Timer
        {
            Interval = (int)Atualizacao.IntervaloDeConferencia.TotalMilliseconds,
        };
        _relogioDeAtualizacao.Tick += (_, _) =>
            _ = ConferirAtualizacaoAsync(manual: false);
        _relogioDeAtualizacao.Start();
    }

    /// <summary>
    /// Uma conferência: se houver versão nova, item no menu + balão uma
    /// vez por versão — ou, se ele configurou "atualizar sozinho",
    /// baixa e troca na hora, só avisando pelo balão. Conferência
    /// automática que falha fica só no log; a manual responde na tela,
    /// porque ele pediu.
    /// </summary>
    private async Task ConferirAtualizacaoAsync(bool manual)
    {
        if (_atualizando) return;
        if (manual && _itemVerificarAtualizacoes is not null)
        {
            _itemVerificarAtualizacoes.Enabled = false;
            _itemVerificarAtualizacoes.Text = "Verificando atualizações…";
        }

        try
        {
            var disponivel = await Atualizacao.VerificarAsync();
            NaTela(() =>
            {
                if (disponivel is null)
                {
                    _atualizacaoDisponivel = null;
                    if (_itemAtualizacao is not null)
                        _itemAtualizacao.Visible = false;
                    AtualizarJanelaPrincipal();
                    if (manual)
                        _icone.ShowBalloonTip(4000, "Bastidor",
                            $"Você já está na versão mais recente " +
                            $"({Configuracao.VersaoAgente}).",
                            ToolTipIcon.Info);
                    return;
                }

                var jaSabia = _atualizacaoDisponivel?.Versao == disponivel.Versao;
                _atualizacaoDisponivel = disponivel;
                if (_itemAtualizacao is not null)
                {
                    _itemAtualizacao.Text =
                        $"Atualização disponível: {disponivel.Versao}";
                    _itemAtualizacao.Visible = true;
                }
                AtualizarJanelaPrincipal();
                if (_preferencias.Atualizacao ==
                    ComportamentoAtualizacao.AtualizarSozinho)
                {
                    // Escolha dele na janela: atualiza sem esperar clique.
                    AplicarAtualizacao(disponivel, automatica: true);
                    return;
                }
                if (!jaSabia)
                    _icone.ShowBalloonTip(8000, "Bastidor",
                        $"Saiu a versão {disponivel.Versao} do Bastidor. " +
                        "Para atualizar: botão direito no ícone → " +
                        $"\"Atualização disponível: {disponivel.Versao}\".",
                        ToolTipIcon.Info);
            });
        }
        catch (InvalidOperationException ex)
        {
            if (manual)
                NaTela(() => MessageBox.Show(ex.Message, "Bastidor",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning));
            // Automática: o log já registrou; nada de balão de erro sozinho.
        }
        finally
        {
            NaTela(() =>
            {
                if (_itemVerificarAtualizacoes is not null)
                {
                    _itemVerificarAtualizacoes.Enabled = true;
                    _itemVerificarAtualizacoes.Text = "Verificar atualizações";
                }
            });
        }
    }

    /// <summary>O clique dele: confirma e manda aplicar.</summary>
    private void ConfirmarAtualizacao()
    {
        var disponivel = _atualizacaoDisponivel;
        if (disponivel is null || _atualizando) return;

        var confirma = MessageBox.Show(
            $"Atualizar o Bastidor da versão {Configuracao.VersaoAgente} " +
            $"para a {disponivel.Versao}?\n\n" +
            "Ele baixa a versão nova do GitHub, confere a soma de " +
            "verificação, guarda a versão atual como backup, troca o " +
            "programa e reinicia sozinho. " +
            "O celular desconecta por alguns segundos.",
            "Bastidor", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirma != DialogResult.Yes) return;

        AplicarAtualizacao(disponivel, automatica: false);
    }

    /// <summary>
    /// Baixa, confere a soma, guarda o backup e troca o programa.
    /// Automática (ele configurou "atualizar sozinho"): falha vira só
    /// balão + item no menu para tentar de novo, sem caixa de diálogo
    /// pipocando no meio de uma live. Manual: falha responde na tela.
    /// </summary>
    private void AplicarAtualizacao(
        Atualizacao.Disponivel disponivel, bool automatica)
    {
        if (_atualizando) return;
        _atualizando = true;
        if (_itemAtualizacao is not null)
        {
            _itemAtualizacao.Text = $"Baixando a versão {disponivel.Versao}…";
            _itemAtualizacao.Enabled = false;
            _itemAtualizacao.Visible = true;
        }
        _icone.ShowBalloonTip(5000, "Bastidor",
            automatica
                ? $"Saiu a versão {disponivel.Versao}. Atualizando " +
                  "sozinho, como configurado…"
                : $"Baixando a versão {disponivel.Versao}…",
            ToolTipIcon.Info);
        AtualizarJanelaPrincipal();

        _ = Task.Run(async () =>
        {
            try
            {
                await Atualizacao.BaixarEAplicarAsync(disponivel);
                // A versão nova já foi lançada e espera o mutex: sair.
                NaTela(Sair);
            }
            catch (InvalidOperationException ex)
            {
                NaTela(() =>
                {
                    _atualizando = false;
                    if (_itemAtualizacao is not null)
                    {
                        _itemAtualizacao.Text =
                            $"Atualização disponível: {disponivel.Versao}";
                        _itemAtualizacao.Enabled = true;
                    }
                    AtualizarJanelaPrincipal();
                    if (automatica)
                        _icone.ShowBalloonTip(8000, "Bastidor",
                            "A atualização automática não deu certo e " +
                            "nada mudou. Para tentar de novo: botão " +
                            "direito no ícone → " +
                            $"\"Atualização disponível: {disponivel.Versao}\".",
                            ToolTipIcon.Warning);
                    else
                        MessageBox.Show(ex.Message, "Bastidor",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
            }
        });
    }

    /// <summary>
    /// Botão "Restaurar versão anterior" da janela: volta o backup
    /// guardado antes da última atualização. Se a atualização estiver
    /// em "atualizar sozinho", volta para "avisar e esperar clique"
    /// antes de restaurar — senão a versão restaurada atualizaria de
    /// novo sozinha na primeira conferência, em círculo.
    /// </summary>
    private void RestaurarVersaoAnterior()
    {
        if (_atualizando) return;
        var backup = Atualizacao.InfoDoBackup();
        if (backup is null) return;

        var voltaParaAvisar = _preferencias.Atualizacao ==
            ComportamentoAtualizacao.AtualizarSozinho;
        var confirma = MessageBox.Show(
            $"Voltar o Bastidor da versão {Configuracao.VersaoAgente} " +
            $"para a {backup.Versao} (backup de " +
            $"{backup.GuardadoEm:dd/MM/yyyy HH:mm})?\n\n" +
            "Ele troca o programa e reinicia sozinho. O celular " +
            "desconecta por alguns segundos." +
            (voltaParaAvisar
                ? "\n\nA atualização automática volta para " +
                  "\"avisar e esperar meu clique\", para a versão " +
                  "restaurada não atualizar de novo sozinha."
                : ""),
            "Bastidor", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirma != DialogResult.Yes) return;

        if (voltaParaAvisar)
        {
            _preferencias.Atualizacao =
                ComportamentoAtualizacao.AvisarEEsperarClique;
            SalvarPreferencias();
            // Reflete na janela sem disparar os handlers de novo à toa:
            // marcar um radio desmarca o outro e o handler só salva o
            // mesmo valor.
            if (_radioAvisarAtualizacao is not null)
                _radioAvisarAtualizacao.Checked = true;
        }

        _atualizando = true;
        AtualizarJanelaPrincipal();
        _icone.ShowBalloonTip(5000, "Bastidor",
            $"Restaurando a versão {backup.Versao}…", ToolTipIcon.Info);

        _ = Task.Run(() =>
        {
            try
            {
                Atualizacao.RestaurarBackup();
                // A versão restaurada já foi lançada e espera o mutex.
                NaTela(Sair);
            }
            catch (InvalidOperationException ex)
            {
                NaTela(() =>
                {
                    _atualizando = false;
                    AtualizarJanelaPrincipal();
                    MessageBox.Show(ex.Message, "Bastidor",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
            }
        });
    }

    /// <summary>Roda a ação na thread da tela, venha ela de onde vier.</summary>
    private void NaTela(Action acao)
    {
        _threadDaTela ??= SynchronizationContext.Current;
        if (_threadDaTela is null) acao();
        else _threadDaTela.Post(_ => acao(), null);
    }

    private void Sair()
    {
        // Marca antes de fechar as janelas: o X da janela principal,
        // configurado para minimizar, não pode segurar o encerramento.
        _encerrando = true;
        _relogioDeAtualizacao?.Stop();
        _relogioDeAtualizacao?.Dispose();
        _janelaPrincipal?.Close();
        _janelaPin?.Close();
        _janelaSenhaObs?.Close();
        _janelaSpotify?.Close();
        _icone.Visible = false;
        _icone.Dispose();
        _descoberta.Dispose();
        _servidor.Dispose();
        _obs.Dispose();
        _gaming.Dispose();
        _midia.Dispose();
        ExitThread();
    }
}
