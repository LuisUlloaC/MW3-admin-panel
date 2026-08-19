using System;
using System.Drawing;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>
    /// Estado del servidor en marcha.
    ///
    /// No hay consola integrada a proposito: se comprobo que este
    /// iw5mp_server.exe no emite nada por stdout ni responde a rcon, pero abre
    /// su propia ventana con consola. Aqui se muestra lo que si es util (la
    /// direccion para conectarse, el estado y el registro de la aplicacion) y
    /// se ofrece traer esa ventana al frente.
    /// </summary>
    public class ConsoleTab : Panel
    {
        readonly AppState _state;

        Label _connect;
        Button _copy;
        Label _copied;
        Label _stateLine;
        Label _uptime;
        Button _showWindow;
        Button _stop;
        RichTextBox _log;
        Timer _tick;
        Label _mapLine;
        Timer _poll;        // manda `status` cada 5 s
        Timer _read;        // lee la respuesta 700 ms despues, una sola vez
        ServerStatus _status = new ServerStatus();
        bool _tabVisible;

        public ConsoleTab(AppState state)
        {
            _state = state;
            BackColor = Theme.Bg;
            Build();

            _state.Runner.Activity += OnActivity;
            _state.ServerStateChanged += UpdateState;

            _tick = new Timer();
            _tick.Interval = 1000;
            _tick.Tick += (s, e) => UpdateUptime();
            _tick.Start();

            _poll = new Timer();
            _poll.Interval = 5000;
            _poll.Tick += (s, e) => PollStatus();

            _read = new Timer();
            _read.Interval = 700;
            _read.Tick += (s, e) => ReadStatus();

            UpdateState();
        }

        void Build()
        {
            // ---- la direccion, que es lo que de verdad hace falta ----
            var head = Theme.Card();
            head.Dock = DockStyle.Top;
            head.Height = 162;

            Label caption = Theme.Sub("Diles a tus amigos que abran la consola del juego y escriban:");
            caption.Location = new Point(16, 14);
            head.Controls.Add(caption);

            _connect = new Label();
            _connect.Font = new Font("Consolas", 19f, FontStyle.Bold);
            _connect.ForeColor = Theme.Accent;
            _connect.AutoSize = true;
            _connect.Location = new Point(16, 40);
            head.Controls.Add(_connect);

            _copy = Theme.Btn("Copiar");
            _copy.Width = 96;
            _copy.Height = 32;
            _copy.Click += (s, e) => CopyAddress();
            head.Controls.Add(_copy);

            _copied = Theme.Lbl("copiado");
            _copied.ForeColor = Theme.Ok;
            _copied.Visible = false;
            head.Controls.Add(_copied);

            _stateLine = Theme.Sub("");
            _stateLine.Location = new Point(16, 88);
            head.Controls.Add(_stateLine);

            _uptime = Theme.Sub("");
            _uptime.Location = new Point(16, 108);
            head.Controls.Add(_uptime);

            _mapLine = Theme.Lbl("");
            _mapLine.Font = Theme.Head;
            _mapLine.ForeColor = Theme.Fg;
            _mapLine.Location = new Point(16, 128);
            head.Controls.Add(_mapLine);

            head.Resize += (s, e) => LayoutHead();

            // ---- acciones ----
            var actions = new Panel();
            actions.Dock = DockStyle.Top;
            actions.Height = 56;
            actions.BackColor = Theme.Bg;
            actions.Padding = new Padding(0, 12, 0, 0);

            _showWindow = Theme.Btn("Abrir la consola del servidor");
            _showWindow.Location = new Point(0, 12);
            _showWindow.Width = 230;
            _showWindow.Height = 32;
            _showWindow.Click += (s, e) =>
            {
                if (!_state.Runner.ShowServerWindow())
                    Append("No se encontro la ventana del servidor.");
            };
            actions.Controls.Add(_showWindow);

            _stop = Theme.Btn("Detener servidor");
            _stop.Location = new Point(240, 12);
            _stop.Width = 160;
            _stop.Height = 32;
            _stop.ForeColor = Theme.Danger;
            _stop.Click += (s, e) =>
            {
                _state.Runner.Stop();
                _state.RaiseServerStateChanged();
            };
            actions.Controls.Add(_stop);

            Label hint = Theme.Sub("Los comandos se mandan a la ventana del servidor desde aqui. " +
                                   "Para cualquier otro (map mp_dome, say...) abre su consola.");
            hint.Location = new Point(412, 22);
            hint.MaximumSize = new Size(700, 0);
            actions.Controls.Add(hint);

            // ---- registro de la aplicacion ----
            var center = new Panel();
            center.Dock = DockStyle.Fill;
            center.BackColor = Theme.Bg;
            center.Padding = new Padding(0, 10, 0, 0);

            Label logTitle = Theme.Sub("Registro de la aplicacion");
            logTitle.Dock = DockStyle.Top;
            logTitle.Height = 20;

            _log = new RichTextBox();
            _log.Dock = DockStyle.Fill;
            _log.BackColor = Color.FromArgb(14, 15, 17);
            _log.ForeColor = Color.FromArgb(186, 192, 200);
            _log.Font = Theme.Mono;
            _log.BorderStyle = BorderStyle.None;
            _log.ReadOnly = true;
            _log.WordWrap = false;
            _log.ScrollBars = RichTextBoxScrollBars.Both;

            center.Controls.Add(_log);
            center.Controls.Add(logTitle);

            Controls.Add(center);
            Controls.Add(actions);
            Controls.Add(head);
        }

        void LayoutHead()
        {
            if (_connect == null) return;
            _copy.Location = new Point(Math.Max(200, _connect.Right + 20), 44);
            _copied.Location = new Point(_copy.Right + 10, 51);
        }

        void CopyAddress()
        {
            if (!_state.Runner.IsRunning) return;
            try
            {
                Clipboard.SetText("connect " + _state.Runner.ConnectAddress);
                _copied.Visible = true;
                var t = new Timer();
                t.Interval = 1500;
                t.Tick += (s, e) => { _copied.Visible = false; t.Stop(); t.Dispose(); };
                t.Start();
            }
            catch { }
        }

        void OnActivity(string line)
        {
            if (InvokeRequired) { BeginInvoke((Action<string>)OnActivity, line); return; }
            Append(line);
        }

        void Append(string line)
        {
            _log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + line + Environment.NewLine);
            _log.SelectionStart = _log.TextLength;
            _log.ScrollToCaret();
        }

        void UpdateUptime()
        {
            if (!_state.Runner.IsRunning) { _uptime.Text = ""; return; }
            TimeSpan up = _state.Runner.Uptime;
            _uptime.Text = "En marcha desde hace " +
                           (int)up.TotalMinutes + " min " + up.Seconds + " s";
        }

        /// <summary>
        /// Manda `status` a la consola del servidor. La respuesta se recoge en
        /// el tick siguiente: leer aqui mismo obligaria a bloquear la interfaz
        /// esperando a que el servidor conteste.
        /// </summary>
        void PollStatus()
        {
            if (!_state.Runner.IsRunning) { StopPolling(); return; }
            if (!_state.Runner.Console.IsAttached) return;

            _state.Runner.Console.Send("status");
            _read.Stop();
            _read.Start();
        }

        void ReadStatus()
        {
            _read.Stop();
            if (!_state.Runner.IsRunning) return;

            string text = _state.Runner.Console.ReadAll();
            if (text.Length == 0) return;

            _status = ServerStatus.Parse(text);
            UpdateLiveView();
        }

        /// <summary>Sondea ya, sin esperar al ciclo. Se usa tras cada comando.</summary>
        public void RefreshNow()
        {
            PollStatus();
        }

        void StartPolling()
        {
            if (!_tabVisible || !_state.Runner.IsRunning) return;
            _poll.Start();
            PollStatus();
        }

        void StopPolling()
        {
            _poll.Stop();
            _read.Stop();
        }

        /// <summary>
        /// Solo se sondea con la pestana a la vista: cada sondeo deja dos lineas
        /// en la consola del servidor, y llenarla durante una partida entera sin
        /// que nadie mire no tiene sentido.
        /// </summary>
        public void SetTabVisible(bool visible)
        {
            _tabVisible = visible;
            if (visible) StartPolling();
            else StopPolling();
        }

        void UpdateLiveView()
        {
            if (!_state.Runner.IsRunning)
            {
                _mapLine.Text = "";
                return;
            }

            string map = _status.CurrentMap.Length > 0 ? _status.CurrentMap : "(cargando)";
            _mapLine.Text = "Mapa: " + map + "   ·   " +
                            _status.Players.Count + " de " + _state.Current.MaxClients + " jugando";
        }

        void UpdateState()
        {
            bool running = _state.Runner.IsRunning;

            _connect.Text = running && _state.Runner.ConnectAddress != null
                ? "connect " + _state.Runner.ConnectAddress
                : "servidor detenido";
            _connect.ForeColor = running ? Theme.Accent : Theme.Muted;

            _copy.Visible = running;
            _copied.Visible = false;
            _showWindow.Enabled = running;
            _stop.Enabled = running;

            if (running)
            {
                _stateLine.Text = "Perfil '" + _state.Current.Name + "'  ·  " +
                                  _state.Current.Rotation.Count + " entradas en rotacion  ·  " +
                                  _state.Current.MaxClients + " plazas";
                _stateLine.ForeColor = Theme.Muted;
            }
            else
            {
                _stateLine.Text = "Ve a la pestana Jugar, elige modo y mapas, y pulsa Iniciar.";
                _stateLine.ForeColor = Theme.Muted;
            }

            if (running) StartPolling();
            else { StopPolling(); _status = new ServerStatus(); }

            UpdateLiveView();
            UpdateUptime();
            LayoutHead();
        }
    }
}
