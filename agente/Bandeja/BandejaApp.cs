using System.Diagnostics;
using System.Drawing.Drawing2D;
using Bastidor.Agente.Deck;
using Bastidor.Agente.Gaming;
using Bastidor.Agente.Midia;
using Bastidor.Agente.Nucleo;
using Bastidor.Agente.Streamer;

namespace Bastidor.Agente.Bandeja;

/// <summary>
/// O agente morando na bandeja do Windows: ícone roxo perto do relógio,
/// menu com parear/revogar/configurações/sair, e os módulos rodando atrás.
/// </summary>
internal sealed class BandejaApp : ApplicationContext
{
    private readonly NotifyIcon _icone;
    private readonly Pareamento _pareamento = new();
    private readonly ModuloMidia _midia = new();
    private readonly ModuloDeck _deck = new();
    private readonly ModuloObs _obs = new();
    private readonly ModuloEts2 _gaming = new();
    private readonly ServidorWebSocket _servidor;
    private readonly DescobertaMdns _descoberta = new();
    private Form? _janelaPin;
    private Form? _janelaSenhaObs;
    private Form? _janelaSpotify;
    private ToolStripMenuItem? _itemLiberarRede;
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
        _icone.DoubleClick += (_, _) => MostrarPin();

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
                // Abre a janela do PIN ao iniciar: quem acabou de executar
                // o programa precisa ver alguma coisa acontecer, mesmo que
                // o ícone fique escondido na bandeja do Windows.
                MostrarPin();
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
        var menu = new ContextMenuStrip();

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

        // Só aparece enquanto a rede não estiver liberada; some depois.
        _itemLiberarRede = new ToolStripMenuItem("Liberar acesso da rede…");
        _itemLiberarRede.Click += (_, _) => OferecerLiberacao();
        menu.Items.Add(_itemLiberarRede);
        menu.Opening += (_, _) =>
        {
            if (_itemLiberarRede is not null)
                _itemLiberarRede.Visible = !_servidor.EscutandoNaRede;
        };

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


    /// <summary>
    /// Janela da primeira execução: explica por que o Windows precisa de
    /// uma liberação e oferece fazer agora. Elevar só depois do clique
    /// em "Liberar agora" — nunca sozinho.
    /// </summary>
    private void OferecerLiberacao()
    {
        if (_liberacaoEmAndamento || _servidor.EscutandoNaRede) return;

        var janela = new Form
        {
            Text = "Bastidor — liberar acesso da rede",
            Size = new Size(460, 330),
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.FromArgb(0x0D, 0x0A, 0x14),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            TopMost = true,
        };
        var texto = new Label
        {
            Text =
                "Para o aplicativo no celular alcançar este PC, o Windows " +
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
        var liberar = new Button
        {
            Text = "Liberar agora",
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            Location = new Point(24, 232),
            Size = new Size(180, 40),
            BackColor = Color.FromArgb(0x8B, 0x5C, 0xF6),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
        };
        var agoraNao = new Button
        {
            Text = "Agora não",
            Font = new Font("Segoe UI", 11),
            Location = new Point(220, 232),
            Size = new Size(140, 40),
            BackColor = Color.FromArgb(0x24, 0x1B, 0x38),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            FlatStyle = FlatStyle.Flat,
        };
        liberar.Click += (_, _) =>
        {
            janela.Close();
            PedirLiberacao();
        };
        agoraNao.Click += (_, _) =>
        {
            janela.Close();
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
    private void PedirLiberacao()
    {
        if (_liberacaoEmAndamento) return;
        var (resultado, processo) = LiberacaoDeRede.Solicitar();
        if (resultado != LiberacaoDeRede.ResultadoDoPedido.Lancado)
        {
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
                    "Rede liberada. Agora é só parear o aparelho com o PIN.",
                    ToolTipIcon.Info);
                MostrarPin();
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
    /// Gera um PIN novo e mostra a janelinha escura com roxo: PIN grande,
    /// endereço do PC e contagem regressiva dos 5 minutos.
    /// </summary>
    private void MostrarPin()
    {
        var (pin, expiraEm) = _pareamento.GerarPin();
        _janelaPin?.Close();

        var janela = new Form
        {
            Text = "Bastidor — parear aparelho",
            Size = new Size(420, 320),
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.FromArgb(0x0D, 0x0A, 0x14),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            TopMost = true,
        };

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
            ForeColor = Color.FromArgb(0xC4, 0xA6, 0xFF),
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
            AutoSize = true,
            Location = new Point(24, 168),
        };
        var validade = new Label
        {
            Font = new Font("Segoe UI", 11),
            ForeColor = Color.FromArgb(0xB9, 0xA8, 0xD9),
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
                pinLabel.ForeColor = Color.Gray;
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
    /// Janela da senha do OBS (modo Streamer), no mesmo estilo escuro
    /// com roxo das outras: campo mascarado, Salvar, Limpar senha e
    /// Cancelar. Salvar/limpar grava em %AppData%\Bastidor\obs.json e
    /// força o módulo a reconectar já com a senha nova.
    /// </summary>
    private void MostrarSenhaObs()
    {
        _janelaSenhaObs?.Close();

        var janela = new Form
        {
            Text = "Bastidor — senha do OBS",
            Size = new Size(460, 360),
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.FromArgb(0x0D, 0x0A, 0x14),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            TopMost = true,
        };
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
        var campo = new TextBox
        {
            Text = SenhaObs.Ler() ?? "",
            Font = new Font("Segoe UI", 12),
            Location = new Point(24, 168),
            Size = new Size(412, 32),
            UseSystemPasswordChar = true,
            BackColor = Color.FromArgb(0x24, 0x1B, 0x38),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            BorderStyle = BorderStyle.FixedSingle,
        };
        var mostrar = new CheckBox
        {
            Text = "Mostrar senha",
            Font = new Font("Segoe UI", 11),
            Location = new Point(24, 210),
            AutoSize = true,
        };
        mostrar.CheckedChanged += (_, _) =>
            campo.UseSystemPasswordChar = !mostrar.Checked;

        var salvar = new Button
        {
            Text = "Salvar",
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            Location = new Point(24, 258),
            Size = new Size(130, 40),
            BackColor = Color.FromArgb(0x8B, 0x5C, 0xF6),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
        };
        var limpar = new Button
        {
            Text = "Limpar senha",
            Font = new Font("Segoe UI", 11),
            Location = new Point(166, 258),
            Size = new Size(150, 40),
            BackColor = Color.FromArgb(0x24, 0x1B, 0x38),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            FlatStyle = FlatStyle.Flat,
        };
        var cancelar = new Button
        {
            Text = "Cancelar",
            Font = new Font("Segoe UI", 11),
            Location = new Point(328, 258),
            Size = new Size(108, 40),
            BackColor = Color.FromArgb(0x24, 0x1B, 0x38),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            FlatStyle = FlatStyle.Flat,
        };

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

        var janela = new Form
        {
            Text = "Bastidor — Spotify (volume)",
            Size = new Size(520, 520),
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.FromArgb(0x0D, 0x0A, 0x14),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            TopMost = true,
        };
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
        var campo = new TextBox
        {
            Text = conta.ClientId ?? "",
            Font = new Font("Segoe UI", 12),
            Location = new Point(24, 310),
            Size = new Size(472, 32),
            BackColor = Color.FromArgb(0x24, 0x1B, 0x38),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            BorderStyle = BorderStyle.FixedSingle,
        };
        var situacao = new Label
        {
            Font = new Font("Segoe UI", 11),
            ForeColor = Color.FromArgb(0xB9, 0xA8, 0xD9),
            AutoSize = true,
            Location = new Point(24, 352),
        };
        void AtualizarSituacao() => situacao.Text = conta.Conectado
            ? "Situação: conta conectada 💜 A barra é a do Spotify."
            : "Situação: não conectado. A barra é o volume do Windows.";
        AtualizarSituacao();

        var conectar = new Button
        {
            Text = "Conectar conta",
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            Location = new Point(24, 392),
            Size = new Size(180, 40),
            BackColor = Color.FromArgb(0x8B, 0x5C, 0xF6),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
        };
        var desconectar = new Button
        {
            Text = "Desconectar",
            Font = new Font("Segoe UI", 11),
            Location = new Point(216, 392),
            Size = new Size(150, 40),
            BackColor = Color.FromArgb(0x24, 0x1B, 0x38),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            FlatStyle = FlatStyle.Flat,
            Enabled = conta.Conectado,
        };
        var fechar = new Button
        {
            Text = "Fechar",
            Font = new Font("Segoe UI", 11),
            Location = new Point(388, 392),
            Size = new Size(108, 40),
            BackColor = Color.FromArgb(0x24, 0x1B, 0x38),
            ForeColor = Color.FromArgb(0xF2, 0xEE, 0xFC),
            FlatStyle = FlatStyle.Flat,
        };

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

    /// <summary>Ícone da bandeja desenhado na hora: quadrado roxo com um "B".</summary>
    private static Icon CriarIcone()
    {
        using var imagem = new Bitmap(32, 32);
        using (var desenho = Graphics.FromImage(imagem))
        {
            desenho.SmoothingMode = SmoothingMode.AntiAlias;
            using var fundo = new SolidBrush(Color.FromArgb(0x2A, 0x1B, 0x4D));
            desenho.FillRectangle(fundo, 0, 0, 32, 32);
            using var borda = new Pen(Color.FromArgb(0x8B, 0x5C, 0xF6), 2);
            desenho.DrawRectangle(borda, 1, 1, 30, 30);
            using var fonte = new Font("Segoe UI", 18, FontStyle.Bold);
            using var texto = new SolidBrush(Color.FromArgb(0xF2, 0xEE, 0xFC));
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
    // Atualização automática (avisa e espera o clique; ver Atualizacao)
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
    /// vez por versão. Conferência automática que falha fica só no log;
    /// a manual responde na tela, porque ele pediu.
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

    /// <summary>O clique dele: confirma, baixa, confere a soma e troca.</summary>
    private void ConfirmarAtualizacao()
    {
        var disponivel = _atualizacaoDisponivel;
        if (disponivel is null || _atualizando) return;

        var confirma = MessageBox.Show(
            $"Atualizar o Bastidor da versão {Configuracao.VersaoAgente} " +
            $"para a {disponivel.Versao}?\n\n" +
            "Ele baixa a versão nova do GitHub, confere a soma de " +
            "verificação, troca o programa e reinicia sozinho. " +
            "O celular desconecta por alguns segundos.",
            "Bastidor", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirma != DialogResult.Yes) return;

        _atualizando = true;
        if (_itemAtualizacao is not null)
        {
            _itemAtualizacao.Text = $"Baixando a versão {disponivel.Versao}…";
            _itemAtualizacao.Enabled = false;
        }
        _icone.ShowBalloonTip(5000, "Bastidor",
            $"Baixando a versão {disponivel.Versao}…", ToolTipIcon.Info);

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
        _relogioDeAtualizacao?.Stop();
        _relogioDeAtualizacao?.Dispose();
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
