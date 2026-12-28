using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Net;
using System.Net.Sockets;
using Bastidor.Agente.Deck;
using Bastidor.Agente.Midia;
using Bastidor.Agente.Nucleo;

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
    private readonly ServidorWebSocket _servidor;
    private readonly DescobertaMdns _descoberta = new();
    private Form? _janelaPin;

    public BandejaApp()
    {
        _servidor = new ServidorWebSocket(_pareamento, _midia, _deck);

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
            if (!_servidor.EscutandoNaRede)
            {
                _icone.ShowBalloonTip(8000, "Bastidor",
                    "Não consegui escutar na rede local (permissão do Windows). " +
                    "Roda o Bastidor como administrador uma vez, ou libera a porta 8766.",
                    ToolTipIcon.Warning);
            }
            else
            {
                _icone.ShowBalloonTip(4000, "Bastidor no ar",
                    "Clica com o botão direito no ícone para parear um aparelho.",
                    ToolTipIcon.Info);
            }

            // Abre a janela do PIN ao iniciar: quem acabou de executar o
            // programa precisa ver alguma coisa acontecer, mesmo que o
            // ícone fique escondido na bandeja do Windows.
            MostrarPin();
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

    private static List<string> EnderecosLocais()
    {
        try
        {
            return Dns.GetHostAddresses(Dns.GetHostName())
                .Where(e => e.AddressFamily == AddressFamily.InterNetwork)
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
        _icone.Visible = false;
        _icone.Dispose();
        _descoberta.Dispose();
        _servidor.Dispose();
        _midia.Dispose();
        ExitThread();
    }
}
