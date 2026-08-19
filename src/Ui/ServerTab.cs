using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>Nombre, plazas, contrasenas, red y mensajes automaticos.</summary>
    public class ServerTab : Panel
    {
        readonly AppState _state;

        TextBox _hostName;
        Panel _hostPreview;
        NumericUpDown _maxClients;
        TextBox _password;
        NumericUpDown _privateClients;
        TextBox _privatePassword;
        TextBox _rconPassword;
        ComboBox _voice;
        CheckBox _allowVote;
        CheckBox _deadChat;
        NumericUpDown _inactivity;

        ComboBox _adapters;
        CheckBox _showUnsuitable;
        Label _adapterWarn;
        NumericUpDown _netPort;
        NumericUpDown _queryPort;
        NumericUpDown _authPort;
        NumericUpDown _masterPort;
        Label _portState;

        DataGridView _messages;
        MessagesFile _msgFile;

        List<NetAdapter> _adapterList = new List<NetAdapter>();
        bool _loading;

        public ServerTab(AppState state)
        {
            _state = state;
            BackColor = Theme.Bg;
            Build();

            _state.ProfileSwitched += LoadFromProfile;
            LoadFromProfile();
            LoadMessages();
        }

        void Build()
        {
            var scroll = new Panel();
            scroll.Dock = DockStyle.Fill;
            scroll.AutoScroll = true;
            scroll.BackColor = Theme.Bg;

            int y = 0;
            y = BuildIdentity(scroll, y);
            y = BuildNetwork(scroll, y);
            y = BuildMessages(scroll, y);
            BuildPaths(scroll, y);

            Controls.Add(scroll);
        }

        // ---------- identidad del servidor ----------

        int BuildIdentity(Control parent, int y)
        {
            Panel card = Section(parent, "Identidad del servidor", y, 250);

            Label l1 = Theme.Sub("Nombre visible en la lista de servidores");
            l1.Location = new Point(14, 36);
            card.Controls.Add(l1);

            _hostName = Theme.Txt("");
            _hostName.Location = new Point(14, 56);
            _hostName.Width = 420;
            _hostName.TextChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.HostName = _hostName.Text;
                _hostPreview.Invalidate();
                _state.RaiseProfileChanged();
            };
            card.Controls.Add(_hostName);

            // paleta de colores de COD
            for (int i = 0; i <= 7; i++)
            {
                int code = i;
                var swatch = new Button();
                swatch.Text = "^" + i;
                swatch.Font = Theme.Mono;
                swatch.Size = new Size(38, 24);
                swatch.Location = new Point(444 + i * 42, 56);
                swatch.FlatStyle = FlatStyle.Flat;
                swatch.BackColor = Theme.CodPalette[i];
                swatch.ForeColor = i == 0 || i == 4 ? Color.White : Color.FromArgb(20, 20, 20);
                swatch.FlatAppearance.BorderColor = Theme.Line;
                swatch.Cursor = Cursors.Hand;
                swatch.Click += (s, e) =>
                {
                    int at = _hostName.SelectionStart;
                    _hostName.Text = _hostName.Text.Insert(at, "^" + code);
                    _hostName.SelectionStart = at + 2;
                    _hostName.Focus();
                };
                card.Controls.Add(swatch);
            }

            Label l2 = Theme.Sub("Asi lo veran tus amigos:");
            l2.Location = new Point(14, 90);
            card.Controls.Add(l2);

            _hostPreview = new Panel();
            _hostPreview.Location = new Point(14, 110);
            _hostPreview.Size = new Size(760, 34);
            _hostPreview.BackColor = Color.FromArgb(14, 15, 17);
            _hostPreview.Paint += (s, e) =>
                Theme.DrawCod(e.Graphics, _state.Current.HostName, Theme.Big, 8, 5);
            card.Controls.Add(_hostPreview);

            _maxClients = AddNumeric(card, "Plazas totales", 14, 160, 1, 18);
            _maxClients.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.MaxClients = (int)_maxClients.Value;
                _privateClients.Maximum = _maxClients.Value;
                _state.RaiseProfileChanged();
            };

            _privateClients = AddNumeric(card, "Plazas privadas", 160, 160, 0, 18);
            _privateClients.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.PrivateClients = (int)_privateClients.Value;
                _state.RaiseProfileChanged();
            };

            _password = AddText(card, "Contrasena del servidor", 320, 160, 180);
            _password.TextChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.Password = _password.Text;
                _state.RaiseProfileChanged();
            };

            _privatePassword = AddText(card, "Contrasena de plazas privadas", 516, 160, 180);
            _privatePassword.TextChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.PrivatePassword = _privatePassword.Text;
                _state.RaiseProfileChanged();
            };

            _rconPassword = AddText(card, "Contrasena rcon", 712, 160, 180);
            _rconPassword.TextChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.RconPassword = _rconPassword.Text;
                _state.RaiseProfileChanged();
            };

            Label voiceLbl = Theme.Sub("Chat de voz");
            voiceLbl.Location = new Point(14, 202);
            card.Controls.Add(voiceLbl);
            _voice = Theme.Combo();
            _voice.Location = new Point(14, 220);
            _voice.Width = 160;
            _voice.Items.AddRange(new object[] { "Desactivado", "Todos", "Solo equipo" });
            _voice.SelectedIndexChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.Voice = _voice.SelectedIndex;
                _state.RaiseProfileChanged();
            };
            card.Controls.Add(_voice);

            _allowVote = Theme.Chk("Permitir votaciones", true);
            _allowVote.Location = new Point(196, 222);
            _allowVote.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.AllowVote = _allowVote.Checked ? 1 : 0;
                _state.RaiseProfileChanged();
            };
            card.Controls.Add(_allowVote);

            _deadChat = Theme.Chk("Los muertos pueden hablar", false);
            _deadChat.Location = new Point(348, 222);
            _deadChat.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.DeadChat = _deadChat.Checked ? 1 : 0;
                _state.RaiseProfileChanged();
            };
            card.Controls.Add(_deadChat);

            _inactivity = AddNumeric(card, "Expulsar por inactividad (s)", 550, 202, 0, 10000);
            _inactivity.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.Inactivity = (int)_inactivity.Value;
                _state.RaiseProfileChanged();
            };

            return y + card.Height + 10;
        }

        // ---------- red ----------

        int BuildNetwork(Control parent, int y)
        {
            Panel card = Section(parent, "Red", y, 200);

            Label l1 = Theme.Sub("Interfaz por la que escuchara el servidor");
            l1.Location = new Point(14, 36);
            card.Controls.Add(l1);

            _adapters = Theme.Combo();
            _adapters.Location = new Point(14, 56);
            _adapters.Width = 480;
            _adapters.SelectedIndexChanged += (s, e) => OnAdapterPicked();
            card.Controls.Add(_adapters);

            Button refresh = Theme.Btn("Actualizar");
            refresh.Location = new Point(502, 55);
            refresh.Width = 100;
            refresh.Click += (s, e) => ReloadAdapters();
            card.Controls.Add(refresh);

            _showUnsuitable = Theme.Chk("Mostrar tambien las no utilizables", false);
            _showUnsuitable.Location = new Point(14, 84);
            _showUnsuitable.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                ReloadAdapters();
            };
            card.Controls.Add(_showUnsuitable);

            _adapterWarn = Theme.Sub("");
            _adapterWarn.Location = new Point(14, 106);
            _adapterWarn.MaximumSize = new Size(880, 0);
            card.Controls.Add(_adapterWarn);

            _netPort = AddNumeric(card, "Puerto de juego", 14, 134, 1, 65535);
            _netPort.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.NetPort = (int)_netPort.Value;
                UpdatePortState();
                _state.RaiseProfileChanged();
            };

            _queryPort = AddNumeric(card, "Puerto de consulta", 160, 134, 1, 65535);
            _queryPort.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.QueryPort = (int)_queryPort.Value;
                _state.RaiseProfileChanged();
            };

            _authPort = AddNumeric(card, "Puerto de autenticacion", 320, 134, 1, 65535);
            _authPort.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.AuthPort = (int)_authPort.Value;
                _state.RaiseProfileChanged();
            };

            // Este es el puerto por el que el juego encuentra el servidor en la
            // lista. El nombre "maestro" venia del server.cfg de fabrica y
            // enganaba: no es el del master de Steam. Ver NetworkInfo.
            _masterPort = AddNumeric(card, "Puerto de la lista", 490, 134, 1, 65535);
            _masterPort.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                _state.Current.MasterPort = (int)_masterPort.Value;
                UpdatePortState();
                _state.RaiseProfileChanged();
            };

            _portState = Theme.Sub("");
            _portState.Location = new Point(650, 160);
            card.Controls.Add(_portState);

            ReloadAdapters();
            return y + card.Height + 10;
        }

        void ReloadAdapters()
        {
            List<NetAdapter> full = NetworkInfo.List();

            // La interfaz guardada, si la maquina todavia la tiene.
            NetAdapter saved = null;
            foreach (NetAdapter a in full)
            {
                if (a.Ip != _state.Current.BindIp) continue;
                saved = a;
                break;
            }
            bool savedIsUnsuitable = saved != null && !saved.SuitableForLan;

            // Cuantas quedarian ocultas de verdad si la casilla estuviera
            // desmarcada. La guardada no cuenta: el paso de mas abajo la
            // fuerza a mostrarse pase lo que pase, asi que nunca esta oculta.
            int unsuitableCount = 0;
            foreach (NetAdapter a in full)
                if (!a.SuitableForLan) unsuitableCount++;
            if (savedIsUnsuitable) unsuitableCount--;

            _showUnsuitable.Text = "Mostrar tambien las no utilizables (" + unsuitableCount + ")";
            // No esconder la casilla mientras esta marcada: si no, el
            // usuario se queda sin forma de volver a desmarcarla (pasa
            // cuando la unica no apta que quedaba era justo la guardada).
            _showUnsuitable.Visible = unsuitableCount > 0 || _showUnsuitable.Checked;

            // Lista limpia por defecto: solo las utilizables, salvo que la
            // casilla este marcada.
            _adapterList = new List<NetAdapter>();
            foreach (NetAdapter a in full)
                if (a.SuitableForLan || _showUnsuitable.Checked) _adapterList.Add(a);

            // La interfaz que ya tiene guardada el perfil se muestra SIEMPRE,
            // apta o no, marcada o no la casilla: si no, el desplegable no
            // encontraria su indice mas abajo, caeria al primero de la lista
            // y OnAdapterPicked reescribiria el BindIp guardado por detras del
            // usuario. Que decida el usuario la interfaz, el programa no se la cambia.
            // Si la casilla esta marcada, la no aptas (incluida la guardada)
            // ya entraron por el filtro de arriba: no hay que anadirla dos veces.
            if (savedIsUnsuitable && !_showUnsuitable.Checked) _adapterList.Add(saved);

            bool was = _loading;
            _loading = true;
            _adapters.Items.Clear();
            foreach (NetAdapter a in _adapterList) _adapters.Items.Add(a.ToString());

            int index = -1;
            for (int i = 0; i < _adapterList.Count; i++)
            {
                if (_adapterList[i].Ip != _state.Current.BindIp) continue;
                index = i;
                break;
            }
            if (index < 0 && _adapterList.Count > 0) index = 0;
            _adapters.SelectedIndex = index;
            _loading = was;

            OnAdapterPicked();
        }

        void OnAdapterPicked()
        {
            int i = _adapters.SelectedIndex;
            if (i < 0 || i >= _adapterList.Count) return;

            NetAdapter a = _adapterList[i];
            if (!_loading)
            {
                _state.Current.BindIp = a.Ip;
                _state.RaiseProfileChanged();
            }

            if (!a.SuitableForLan)
            {
                _adapterWarn.Text = "Esta interfaz no sirve para LAN: " + a.Note +
                                    ". Tus amigos no podran conectarse por aqui.";
                _adapterWarn.ForeColor = Theme.Danger;
            }
            else if (a.Virtual)
            {
                _adapterWarn.Text = "Interfaz virtual (VPN tipo Hamachi, Radmin o similar). " +
                                    "Sirve para jugar entre casas distintas, siempre que todos esten en la misma red virtual.";
                _adapterWarn.ForeColor = Theme.Accent;
            }
            else
            {
                _adapterWarn.Text = "Tus amigos se conectaran con:  connect " + a.Ip + ":" + _state.Current.NetPort;
                _adapterWarn.ForeColor = Theme.Ok;
            }

            UpdatePortState();
        }

        void UpdatePortState()
        {
            if (_netPort == null || _masterPort == null || _portState == null) return;
            int port = (int)_netPort.Value;
            bool free = NetworkInfo.IsPortFree(port);

            // El puerto de la lista importa tanto como el de juego: fuera del
            // rango que escanea el cliente, el servidor no aparece.
            int listPort = (int)_masterPort.Value;
            if (!NetworkInfo.IsLanVisiblePort(listPort))
            {
                _portState.Text = "NO SALDRA EN LA LISTA (usa " +
                                  NetworkInfo.LanScanFirstPort + "-" +
                                  NetworkInfo.LanScanLastPort + ")";
                _portState.ForeColor = Theme.Danger;
                return;
            }

            _portState.Text = free ? "puerto libre" : "PUERTO OCUPADO";
            _portState.ForeColor = free ? Theme.Ok : Theme.Danger;
        }

        // ---------- mensajes automaticos ----------

        int BuildMessages(Control parent, int y)
        {
            Panel card = Section(parent, "Mensajes automaticos en partida", y, 250);

            Label l1 = Theme.Sub("Se muestran a todos durante el juego. Admiten codigos de color ^1 a ^7. " +
                                 "Se guardan en CODMW3Massages.ini (se hace una copia .bak la primera vez).");
            l1.Location = new Point(14, 34);
            l1.MaximumSize = new Size(880, 0);
            card.Controls.Add(l1);

            _messages = new DataGridView();
            _messages.Location = new Point(14, 74);
            _messages.Size = new Size(880, 130);
            Theme.StyleGrid(_messages);
            _messages.AutoGenerateColumns = false;
            _messages.AllowUserToAddRows = true;
            _messages.AllowUserToDeleteRows = true;

            var textCol = new DataGridViewTextBoxColumn();
            textCol.Name = "texto";
            textCol.HeaderText = "Mensaje";
            textCol.Width = 700;
            _messages.Columns.Add(textCol);

            var secCol = new DataGridViewTextBoxColumn();
            secCol.Name = "segundos";
            secCol.HeaderText = "Cada (s)";
            secCol.Width = 90;
            _messages.Columns.Add(secCol);

            card.Controls.Add(_messages);

            Button save = Theme.Btn("Guardar mensajes");
            save.Location = new Point(14, 210);
            save.Width = 150;
            save.Click += (s, e) => SaveMessages();
            card.Controls.Add(save);

            Button reload = Theme.Btn("Recargar");
            reload.Location = new Point(172, 210);
            reload.Width = 100;
            reload.Click += (s, e) => LoadMessages();
            card.Controls.Add(reload);

            return y + card.Height + 10;
        }

        void LoadMessages()
        {
            try { _msgFile = MessagesFile.Read(_state.Game.MessagesFilePath); }
            catch { _msgFile = new MessagesFile(); }

            _messages.Rows.Clear();
            foreach (GameMessage m in _msgFile.Messages)
                _messages.Rows.Add(m.Text, m.IntervalSeconds.ToString());
        }

        void SaveMessages()
        {
            if (_msgFile == null) _msgFile = new MessagesFile();
            _msgFile.Messages.Clear();

            foreach (DataGridViewRow row in _messages.Rows)
            {
                if (row.IsNewRow) continue;
                object text = row.Cells["texto"].Value;
                if (text == null || text.ToString().Trim().Length == 0) continue;

                int seconds;
                object raw = row.Cells["segundos"].Value;
                if (!int.TryParse(raw == null ? "" : raw.ToString(), out seconds) || seconds < 1)
                    seconds = 60;

                _msgFile.Messages.Add(new GameMessage(text.ToString(), seconds));
            }

            try
            {
                _msgFile.Write(_state.Game.MessagesFilePath);
                MessageBox.Show("Guardados " + _msgFile.Messages.Count + " mensajes.\n\n" +
                                "Se hizo una copia de seguridad en CODMW3Massages.ini.bak",
                                "Mensajes", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudieron guardar los mensajes:\n\n" + ex.Message,
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ---------- rutas ----------

        void BuildPaths(Control parent, int y)
        {
            Panel card = Section(parent, "Instalacion del juego", y, 96);

            Label path = Theme.Lbl(_state.Game.GameRoot);
            path.Font = Theme.Mono;
            path.ForeColor = Theme.Muted;
            path.Location = new Point(14, 40);
            card.Controls.Add(path);

            Label info = Theme.Sub(_state.Game.Maps.Count + " mapas  ·  " +
                                   _state.Game.Modes.Count + " modos de juego detectados");
            info.Location = new Point(14, 64);
            card.Controls.Add(info);

            Button change = Theme.Btn("Cambiar carpeta...");
            change.Location = new Point(760, 40);
            change.Width = 140;
            change.Click += (s, e) =>
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "Carpeta de Call of Duty: Modern Warfare 3";
                    dlg.SelectedPath = _state.Game.GameRoot;
                    if (dlg.ShowDialog() != DialogResult.OK) return;

                    if (!GameData.LooksLikeGameRoot(dlg.SelectedPath))
                    {
                        MessageBox.Show("Esa carpeta no contiene iw5mp_server.exe y una carpeta admin.",
                                        "Carpeta incorrecta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    _state.Settings.GameRoot = dlg.SelectedPath;
                    _state.Settings.Save(AppPaths.SettingsFile);
                    MessageBox.Show("Ruta guardada. Reinicia la aplicacion para aplicarla.",
                                    "Carpeta del juego", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            card.Controls.Add(change);
        }

        // ---------- utilidades de composicion ----------

        Panel Section(Control parent, string title, int y, int height)
        {
            var card = Theme.Card();
            card.Location = new Point(0, y);
            card.Size = new Size(920, height);
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            Label t = Theme.Title(title);
            t.Location = new Point(14, 8);
            card.Controls.Add(t);

            parent.Controls.Add(card);
            return card;
        }

        NumericUpDown AddNumeric(Control parent, string label, int x, int y, int min, int max)
        {
            Label l = Theme.Sub(label);
            l.Location = new Point(x, y);
            parent.Controls.Add(l);

            NumericUpDown n = Theme.Num(min, max, min);
            n.Location = new Point(x, y + 18);
            n.Width = 132;
            parent.Controls.Add(n);
            return n;
        }

        TextBox AddText(Control parent, string label, int x, int y, int width)
        {
            Label l = Theme.Sub(label);
            l.Location = new Point(x, y);
            parent.Controls.Add(l);

            TextBox t = Theme.Txt("");
            t.Location = new Point(x, y + 18);
            t.Width = width;
            parent.Controls.Add(t);
            return t;
        }

        // ---------- carga ----------

        void LoadFromProfile()
        {
            _loading = true;
            Profile p = _state.Current;

            _hostName.Text = p.HostName;
            _maxClients.Value = Clamp(p.MaxClients, 1, 18);
            _privateClients.Maximum = _maxClients.Value;
            _privateClients.Value = Clamp(p.PrivateClients, 0, (int)_maxClients.Value);
            _password.Text = p.Password ?? "";
            _privatePassword.Text = p.PrivatePassword ?? "";
            _rconPassword.Text = p.RconPassword ?? "";
            _voice.SelectedIndex = Clamp(p.Voice, 0, 2);
            _allowVote.Checked = p.AllowVote == 1;
            _deadChat.Checked = p.DeadChat == 1;
            _inactivity.Value = Clamp(p.Inactivity, 0, 10000);

            _netPort.Value = Clamp(p.NetPort, 1, 65535);
            _queryPort.Value = Clamp(p.QueryPort, 1, 65535);
            _authPort.Value = Clamp(p.AuthPort, 1, 65535);
            _masterPort.Value = Clamp(p.MasterPort, 1, 65535);

            _loading = false;

            ReloadAdapters();
            _hostPreview.Invalidate();
        }

        static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
