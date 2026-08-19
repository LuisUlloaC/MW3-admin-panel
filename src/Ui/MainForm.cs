using System;
using System.Drawing;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    public class MainForm : Form
    {
        readonly AppState _state;

        TabStrip _tabs;
        ComboBox _profileBox;
        Label _statusDot;
        Label _statusText;
        Label _connectLabel;

        PlayTab _play;
        RotationTab _rotation;
        RulesTab _rules;
        ServerTab _server;
        ConsoleTab _console;

        bool _switching;

        public MainForm(AppState state)
        {
            _state = state;

            Text = "MW3 Admin Panel  --  servidor LAN";
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            Font = Theme.Base;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1000, 680);
            Size = new Size(1180, 800);

            // El icono se saca del propio ejecutable, donde lo mete build.bat
            // con -win32icon. Asi no hay dos copias que se puedan desincronizar:
            // el que se ve en la ventana y en la barra de tareas es el mismo que
            // se ve en el Explorador. Si fallara, la ventana se queda con el
            // icono generico de siempre, que no es motivo para no arrancar.
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            BuildHeader();
            BuildTabs();
            BuildStatusBar();

            _state.ServerStateChanged += UpdateServerStatus;
            _state.ProfileSwitched += ReloadProfileBox;

            _state.Runner.Exited += code => BeginInvoke((Action)(() =>
            {
                _state.RaiseServerStateChanged();
            }));

            UpdateServerStatus();

            HandleCreated += (s, e) => Win32Dark.TitleBar(this);
            Shown += (s, e) =>
            {
                Win32Dark.TitleBar(this);
                Win32Dark.Scrollbars(this);
                ActiveControl = null;   // sin resalte azul en el desplegable de perfiles
            };

            FormClosing += (s, e) =>
            {
                if (_state.Runner.IsRunning)
                {
                    DialogResult r = MessageBox.Show(
                        "El servidor sigue en marcha. Quieres detenerlo y salir?",
                        "Salir", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (r != DialogResult.Yes) { e.Cancel = true; return; }
                    _state.Runner.Stop();
                }
                _state.SaveProfiles();
            };
        }

        void BuildHeader()
        {
            var header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 62;
            header.BackColor = Theme.Panel;

            var title = new Label();
            title.Text = "MW3  LAN";
            title.Font = new Font("Segoe UI Black", 15f);
            title.ForeColor = Theme.Accent;
            title.AutoSize = true;
            title.Location = new Point(18, 16);
            header.Controls.Add(title);

            Label profLbl = Theme.Sub("Perfil");
            profLbl.Location = new Point(160, 8);
            header.Controls.Add(profLbl);

            _profileBox = Theme.Combo();
            _profileBox.Location = new Point(160, 26);
            _profileBox.Width = 240;
            _profileBox.SelectedIndexChanged += (s, e) => OnProfilePicked();
            header.Controls.Add(_profileBox);

            int x = 416;
            x = AddHeaderButton(header, "Guardar", x, OnSave);
            x = AddHeaderButton(header, "Guardar como...", x, OnSaveAs);
            AddHeaderButton(header, "Eliminar", x, OnDelete);

            header.Controls.Add(Theme.Rule());
            Controls.Add(header);
            ReloadProfileBox();
        }

        int AddHeaderButton(Panel parent, string text, int x, Action onClick)
        {
            Button b = Theme.Btn(text);
            b.Location = new Point(x, 26);
            b.Width = text.Length > 10 ? 120 : 90;
            b.Click += (s, e) => onClick();
            parent.Controls.Add(b);
            return x + b.Width + 8;
        }

        void BuildTabs()
        {
            _tabs = new TabStrip(132, 34);
            _tabs.Dock = DockStyle.Fill;

            _play = new PlayTab(_state);
            _rotation = new RotationTab(_state);
            _rules = new RulesTab(_state);
            _server = new ServerTab(_state);
            _console = new ConsoleTab(_state);

            _tabs.AddTab("Jugar", _play);
            _tabs.AddTab("Rotacion", _rotation);
            _tabs.AddTab("Reglas", _rules);
            _tabs.AddTab("Servidor", _server);
            _tabs.AddTab("Estado", _console);

            _play.EditRotationRequested += () => _tabs.SelectedIndex = 1;

            // La pestana Estado es la unica que sondea el servidor: que lo haga
            // solo cuando se la esta mirando.
            _tabs.SelectedChanged += i => _console.SetTabVisible(i == 4);
            _console.SetTabVisible(_tabs.SelectedIndex == 4);

            var host = new Panel();
            host.Dock = DockStyle.Fill;
            host.Padding = new Padding(10, 8, 10, 8);
            host.BackColor = Theme.Bg;
            host.Controls.Add(_tabs);
            Controls.Add(host);
            host.BringToFront();
        }

        /// <summary>Salta a la pestana de Consola (al arrancar el servidor).</summary>
        public void ShowConsole()
        {
            if (_tabs != null) _tabs.SelectedIndex = 4;
        }

        void BuildStatusBar()
        {
            var bar = new Panel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 40;
            bar.BackColor = Theme.Panel;

            _statusDot = new Label();
            _statusDot.Text = "●";
            _statusDot.Font = new Font("Segoe UI", 12f);
            _statusDot.AutoSize = true;
            _statusDot.Location = new Point(16, 10);
            bar.Controls.Add(_statusDot);

            _statusText = Theme.Lbl("");
            _statusText.Location = new Point(38, 12);
            bar.Controls.Add(_statusText);

            _connectLabel = new Label();
            _connectLabel.Font = Theme.Mono;
            _connectLabel.ForeColor = Theme.Accent;
            _connectLabel.AutoSize = true;
            _connectLabel.Location = new Point(240, 12);
            bar.Controls.Add(_connectLabel);

            Controls.Add(bar);
        }

        bool _wasRunning;

        void UpdateServerStatus()
        {
            bool running = _state.Runner.IsRunning;
            _statusDot.ForeColor = running ? Theme.Ok : Theme.Muted;
            _statusText.Text = running ? "Servidor en marcha" : "Servidor detenido";
            _connectLabel.Text = running && _state.Runner.ConnectAddress != null
                ? "connect " + _state.Runner.ConnectAddress
                : "";

            // Al arrancar, saltar a Estado: ahi esta la direccion que hay que repartir.
            if (running && !_wasRunning) ShowConsole();
            _wasRunning = running;
        }

        // ---------- perfiles ----------

        void ReloadProfileBox()
        {
            _switching = true;
            _profileBox.Items.Clear();
            foreach (Profile p in _state.Store.Profiles) _profileBox.Items.Add(p.Name);
            _profileBox.SelectedItem = _state.Current.Name;
            if (_profileBox.SelectedIndex < 0 && _profileBox.Items.Count > 0)
                _profileBox.SelectedIndex = 0;
            _switching = false;
        }

        void OnProfilePicked()
        {
            if (_switching) return;
            string name = _profileBox.SelectedItem as string;
            if (name == null) return;

            Profile p = _state.Store.Find(name);
            if (p == null || p == _state.Current) return;

            _state.Store.AddOrReplace(_state.Current);
            _state.Current = p;
            _state.RaiseProfileSwitched();
        }

        void OnSave()
        {
            _state.SaveProfiles();
            MessageBox.Show("Perfil '" + _state.Current.Name + "' guardado.",
                            "Guardado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void OnSaveAs()
        {
            string name = Prompt.Ask("Guardar perfil como", "Nombre del perfil:", _state.Current.Name + " (copia)");
            if (string.IsNullOrEmpty(name)) return;

            if (_state.Store.Find(name) != null)
            {
                DialogResult r = MessageBox.Show("Ya existe un perfil con ese nombre. Sobrescribirlo?",
                                                 "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
            }

            Profile copy = _state.Current.Clone();
            copy.Name = name;
            _state.Store.AddOrReplace(copy);
            _state.Current = copy;
            _state.SaveProfiles();
            _state.RaiseProfileSwitched();
        }

        void OnDelete()
        {
            if (_state.Store.Profiles.Count <= 1)
            {
                MessageBox.Show("No puedes eliminar el unico perfil que queda.",
                                "Eliminar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult r = MessageBox.Show(
                "Eliminar el perfil '" + _state.Current.Name + "'?\n\n" +
                "Tambien se borraran sus archivos generados en admin/.",
                "Eliminar perfil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;

            try { ConfigWriter.CleanUp(_state.Game, _state.Current); } catch { }

            _state.Store.Remove(_state.Current.Name);
            _state.Current = _state.Store.Profiles[0];
            _state.Store.Save(AppPaths.ProfilesFile);
            _state.RaiseProfileSwitched();
        }
    }

    /// <summary>Cuadro de dialogo de una sola linea de texto.</summary>
    public static class Prompt
    {
        public static string Ask(string title, string question, string initial)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.BackColor = Theme.Bg;
                f.ForeColor = Theme.Fg;
                f.Font = Theme.Base;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MinimizeBox = false;
                f.MaximizeBox = false;
                f.ClientSize = new Size(420, 140);

                Label l = Theme.Lbl(question);
                l.Location = new Point(16, 18);
                f.Controls.Add(l);

                TextBox t = Theme.Txt(initial);
                t.Location = new Point(16, 46);
                t.Width = 388;
                f.Controls.Add(t);

                Button ok = Theme.Btn("Aceptar");
                ok.Location = new Point(228, 92);
                ok.Width = 84;
                ok.DialogResult = DialogResult.OK;
                f.Controls.Add(ok);

                Button cancel = Theme.Btn("Cancelar");
                cancel.Location = new Point(320, 92);
                cancel.Width = 84;
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(cancel);

                f.AcceptButton = ok;
                f.CancelButton = cancel;

                if (f.ShowDialog() != DialogResult.OK) return null;
                string value = t.Text.Trim();
                return value.Length == 0 ? null : value;
            }
        }
    }
}
