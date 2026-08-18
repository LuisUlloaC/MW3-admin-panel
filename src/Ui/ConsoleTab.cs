using System;
using System.Drawing;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>Salida del servidor, comandos, y la direccion que hay que repartir.</summary>
    public class ConsoleTab : Panel
    {
        readonly AppState _state;

        Label _connect;
        Button _copy;
        RichTextBox _log;
        TextBox _input;
        Button _sendBtn;

        public ConsoleTab(AppState state)
        {
            _state = state;
            BackColor = Theme.Bg;
            Build();

            _state.Runner.Output += OnOutput;
            _state.ServerStateChanged += UpdateState;
            UpdateState();
        }

        void Build()
        {
            // ---- cabecera: la direccion para los amigos ----
            var head = Theme.Card();
            head.Dock = DockStyle.Top;
            head.Height = 84;

            Label caption = Theme.Sub("Diles a tus amigos que abran la consola del juego y escriban:");
            caption.Location = new Point(14, 10);
            head.Controls.Add(caption);

            _connect = new Label();
            _connect.Font = Theme.MonoBig;
            _connect.ForeColor = Theme.Accent;
            _connect.AutoSize = true;
            _connect.Location = new Point(14, 36);
            head.Controls.Add(_connect);

            _copy = Theme.Btn("Copiar");
            _copy.Width = 90;
            _copy.Location = new Point(14, 36);
            _copy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(_connect.Text);
                    _copy.Text = "Copiado";
                    var t = new Timer();
                    t.Interval = 1200;
                    t.Tick += (s2, e2) => { _copy.Text = "Copiar"; t.Stop(); t.Dispose(); };
                    t.Start();
                }
                catch { }
            };
            head.Controls.Add(_copy);

            head.Resize += (s, e) => LayoutHead();

            // ---- pie: entrada de comandos ----
            var foot = new Panel();
            foot.Dock = DockStyle.Bottom;
            foot.Height = 82;
            foot.BackColor = Theme.Bg;
            foot.Padding = new Padding(0, 8, 0, 0);

            var footCard = Theme.Card();
            footCard.Dock = DockStyle.Fill;

            _input = Theme.Txt("");
            _input.Font = Theme.Mono;
            _input.Location = new Point(14, 12);
            _input.Width = 420;
            _input.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                SendCommand();
            };
            footCard.Controls.Add(_input);

            _sendBtn = Theme.Btn("Enviar");
            _sendBtn.Location = new Point(442, 11);
            _sendBtn.Width = 84;
            _sendBtn.Click += (s, e) => SendCommand();
            footCard.Controls.Add(_sendBtn);

            int x = 14;
            x = AddQuick(footCard, "Rotar mapa", "map_rotate", x);
            x = AddQuick(footCard, "Reiniciar", "map_restart", x);
            x = AddQuick(footCard, "Estado", "status", x);

            Button stop = Theme.Btn("Detener servidor");
            stop.Width = 130;
            stop.Location = new Point(x, 44);
            stop.ForeColor = Theme.Danger;
            stop.Click += (s, e) =>
            {
                _state.Runner.Stop();
                _state.RaiseServerStateChanged();
            };
            footCard.Controls.Add(stop);

            foot.Controls.Add(footCard);

            // ---- centro: el log ----
            var center = new Panel();
            center.Dock = DockStyle.Fill;
            center.BackColor = Theme.Bg;
            center.Padding = new Padding(0, 8, 0, 0);

            _log = new RichTextBox();
            _log.Dock = DockStyle.Fill;
            _log.BackColor = Color.FromArgb(14, 15, 17);
            _log.ForeColor = Color.FromArgb(198, 202, 208);
            _log.Font = Theme.Mono;
            _log.BorderStyle = BorderStyle.None;
            _log.ReadOnly = true;
            _log.WordWrap = false;
            _log.ScrollBars = RichTextBoxScrollBars.Both;
            center.Controls.Add(_log);

            Controls.Add(center);
            Controls.Add(foot);
            Controls.Add(head);
        }

        void LayoutHead()
        {
            Control head = _connect.Parent;
            if (head == null) return;
            _connect.Location = new Point(14, 40);
            _copy.Location = new Point(Math.Max(160, _connect.Right + 18), 40);
        }

        int AddQuick(Control parent, string text, string command, int x)
        {
            Button b = Theme.Btn(text);
            b.Width = 106;
            b.Location = new Point(x, 44);
            b.Click += (s, e) => Send(command);
            parent.Controls.Add(b);
            return x + b.Width + 6;
        }

        void SendCommand()
        {
            string cmd = _input.Text.Trim();
            if (cmd.Length == 0) return;
            _input.Clear();
            Send(cmd);
        }

        void Send(string command)
        {
            if (!_state.Runner.IsRunning)
            {
                Append("El servidor no esta en marcha.");
                return;
            }
            if (!_state.Runner.Send(command))
                Append("No se pudo enviar el comando (la consola integrada no esta disponible).");
        }

        void OnOutput(string line)
        {
            if (InvokeRequired) { BeginInvoke((Action<string>)OnOutput, line); return; }
            Append(line);
        }

        void Append(string line)
        {
            _log.AppendText(line + Environment.NewLine);
            _log.SelectionStart = _log.TextLength;
            _log.ScrollToCaret();
        }

        void UpdateState()
        {
            bool running = _state.Runner.IsRunning;

            _connect.Text = running && _state.Runner.ConnectAddress != null
                ? "connect " + _state.Runner.ConnectAddress
                : "(el servidor no esta en marcha)";
            _connect.ForeColor = running ? Theme.Accent : Theme.Muted;
            _copy.Visible = running;
            LayoutHead();

            _input.Enabled = running;
            _sendBtn.Enabled = running;

            if (!running) return;
            if (_state.Runner.OutputAvailable) return;

            Append("Aviso: este iw5mp_server.exe no permite capturar su salida, " +
                   "asi que se abrio en su propia ventana. Los comandos hay que " +
                   "escribirlos alli.");
        }
    }
}
