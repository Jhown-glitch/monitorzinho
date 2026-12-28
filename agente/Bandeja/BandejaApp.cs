using System.Diagnostics;
using System.Drawing.Drawing2D;
using Bastidor.Agente.Deck;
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
    private readonly ServidorWebSocket _servidor;
    private readonly DescobertaMdns _descoberta = new();
    private Form? _janelaPin;
    private Form? _janelaSenhaObs;
    private ToolStripMenuItem? _itemLiberarRede;
    private bool _liberacaoEmAndamento;

    public BandejaApp()
    {
        _servidor = new ServidorWebSocket(_pareamento, _midia, _deck, _obs);

        _icone = new NotifyIcon
        {
            Icon = CriarIcone(),
            Text = "Bastidor — agente do PC",
            Visible = true,
            ContextMenuStrip = MontarMenu(),
        };
        _icone.DoubleClick += (_, _) => MostrarPin();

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

    private void Sair()
    {
        _janelaPin?.Close();
        _janelaSenhaObs?.Close();
        _icone.Visible = false;
        _icone.Dispose();
        _descoberta.Dispose();
        _servidor.Dispose();
        _obs.Dispose();
        _midia.Dispose();
        ExitThread();
    }
}
