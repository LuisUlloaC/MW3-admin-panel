using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>Elegir modo y mapas, y arrancar. La pantalla del dia a dia.</summary>
    public class PlayTab : Panel
    {
        readonly AppState _state;

        FlowLayoutPanel _modeFlow;
        FlowLayoutPanel _mapFlow;
        readonly List<ModeChip> _chips = new List<ModeChip>();
        readonly List<MapTile> _tiles = new List<MapTile>();

        ComboBox _timeLimit;
        ComboBox _scoreLimit;
        CheckBox _killstreaks;
        CheckBox _hardcore;
        Label _summary;
        Label _rotationList;
        Button _editRotation;
        Button _startButton;

        ModeInfo _mode;
        DsrFile _modeDsr;
        bool _loading;

        public PlayTab(AppState state)
        {
            _state = state;
            BackColor = Theme.Bg;
            Build();

            _state.ProfileSwitched += LoadFromProfile;
            _state.ProfileChanged += OnProfileChanged;
            _state.ServerStateChanged += UpdateStartButton;

            LoadFromProfile();
        }

        /// <summary>Pide saltar a la pestana Rotacion. Lo atiende MainForm.</summary>
        public event Action EditRotationRequested;

        void OnProfileChanged()
        {
            // Puede venir de la pestana Rotacion. Cuando esta misma pestana es
            // la que dispara el evento (via RaiseProfileChangedQuietly), ya
            // esta al dia y _loading corta la reentrada.
            if (_loading) return;
            RefreshTiles();
            UpdateSummary();
        }

        /// <summary>Avisa del cambio sin recibir el eco: esta pestana ya esta al dia.</summary>
        void RaiseProfileChangedQuietly()
        {
            bool was = _loading;
            _loading = true;
            try { _state.RaiseProfileChanged(); }
            finally { _loading = was; }
        }

        void RaiseEditRotation()
        {
            Action h = EditRotationRequested;
            if (h != null) h();
        }

        void Build()
        {
            // ---- columna izquierda: modos ----
            var left = new Panel();
            left.Dock = DockStyle.Left;
            left.Width = 224;
            left.BackColor = Theme.Bg;

            Label modeTitle = Theme.Title("Modo de juego");
            modeTitle.Location = new Point(2, 2);
            left.Controls.Add(modeTitle);

            _modeFlow = new FlowLayoutPanel();
            _modeFlow.Location = new Point(0, 30);
            _modeFlow.Size = new Size(220, 400);
            _modeFlow.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            _modeFlow.AutoScroll = true;
            _modeFlow.FlowDirection = FlowDirection.TopDown;
            _modeFlow.WrapContents = false;
            _modeFlow.BackColor = Theme.Bg;
            left.Controls.Add(_modeFlow);

            foreach (ModeInfo m in _state.Game.Modes)
            {
                var chip = new ModeChip(m);
                chip.Picked += OnModePicked;
                _chips.Add(chip);
                _modeFlow.Controls.Add(chip);
            }

            // Los botones se ajustan al ancho util: si sobresalen aunque sea un
            // pixel, WinForms saca una barra de desplazamiento horizontal.
            _modeFlow.Resize += (s, e) => FitChips();
            left.Resize += (s, e) =>
            {
                _modeFlow.Height = left.Height - 34;
                FitChips();
            };

            // ---- zona inferior: ajustes rapidos y arranque ----
            var bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 150;
            bottom.BackColor = Theme.Bg;
            bottom.Padding = new Padding(0, 10, 0, 0);

            var card = Theme.Card();
            card.Dock = DockStyle.Fill;

            Label t1 = Theme.Sub("Tiempo (min)");
            t1.Location = new Point(14, 12);
            card.Controls.Add(t1);
            _timeLimit = Theme.Combo();
            _timeLimit.Location = new Point(14, 32);
            _timeLimit.Width = 110;
            card.Controls.Add(_timeLimit);

            Label t2 = Theme.Sub("Puntaje limite");
            t2.Location = new Point(140, 12);
            card.Controls.Add(t2);
            _scoreLimit = Theme.Combo();
            _scoreLimit.Location = new Point(140, 32);
            _scoreLimit.Width = 110;
            card.Controls.Add(_scoreLimit);

            _killstreaks = Theme.Chk("Killstreaks", true);
            _killstreaks.Location = new Point(272, 16);
            card.Controls.Add(_killstreaks);

            _hardcore = Theme.Chk("Modo hardcore", false);
            _hardcore.Location = new Point(272, 40);
            card.Controls.Add(_hardcore);

            _summary = Theme.Sub("");
            _summary.Location = new Point(14, 66);
            _summary.MaximumSize = new Size(420, 0);
            card.Controls.Add(_summary);

            _rotationList = Theme.Sub("");
            _rotationList.Location = new Point(14, 84);
            _rotationList.MaximumSize = new Size(620, 0);
            _rotationList.Font = Theme.Mono;
            card.Controls.Add(_rotationList);

            _editRotation = Theme.Btn("Editar rotacion ->");
            _editRotation.Width = 150;
            _editRotation.Click += (s, e) => RaiseEditRotation();
            card.Controls.Add(_editRotation);

            _startButton = Theme.Primary("INICIAR SERVIDOR LAN");
            _startButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _startButton.Width = 300;
            _startButton.Click += (s, e) => OnStartOrStop();
            card.Controls.Add(_startButton);
            card.Resize += (s, e) =>
            {
                _startButton.Location = new Point(card.Width - _startButton.Width - 14, 24);
                _editRotation.Location = new Point(card.Width - _editRotation.Width - 14, 68);
            };

            bottom.Controls.Add(card);

            // ---- centro: mapas ----
            var center = new Panel();
            center.Dock = DockStyle.Fill;
            center.BackColor = Theme.Bg;
            center.Padding = new Padding(12, 0, 0, 0);

            var mapHeader = new Panel();
            mapHeader.Dock = DockStyle.Top;
            mapHeader.Height = 30;
            mapHeader.BackColor = Theme.Bg;

            Label mapTitle = Theme.Title("Mapas");
            mapTitle.Location = new Point(2, 2);
            mapHeader.Controls.Add(mapTitle);

            Button all = Theme.Btn("Todos");
            all.Width = 78;
            all.Location = new Point(96, 0);
            all.Click += (s, e) => SetAllMaps(true);
            mapHeader.Controls.Add(all);

            Button none = Theme.Btn("Ninguno");
            none.Width = 78;
            none.Location = new Point(180, 0);
            none.Click += (s, e) => SetAllMaps(false);
            mapHeader.Controls.Add(none);

            Button applyMode = Theme.Btn("Poner este modo a todos");
            applyMode.Width = 190;
            applyMode.Location = new Point(264, 0);
            applyMode.Click += (s, e) => ApplyModeToWholeRotation();
            mapHeader.Controls.Add(applyMode);

            _mapFlow = new FlowLayoutPanel();
            _mapFlow.Dock = DockStyle.Fill;
            _mapFlow.AutoScroll = true;
            _mapFlow.BackColor = Theme.Bg;
            _mapFlow.Padding = new Padding(0, 4, 0, 0);

            // La tarjeta RANDOM representa el comodin "*" del formato .dspl
            // (cualquier mapa). Se crea aqui, no en GameData.Maps: no es un
            // mapa instalado de verdad y meterlo alli romperia FindMap y la
            // pestana Rotacion.
            var randomMap = new MapInfo();
            randomMap.Id = "*";
            // Mismo texto que usa el resumen de rotacion (RotationOneLiner)
            // para una entrada "*": una sola forma de llamar a esto en toda
            // la interfaz.
            randomMap.DisplayName = "RANDOM";
            var randomTile = new MapTile(randomMap);
            randomTile.Toggled += OnMapToggled;
            _tiles.Add(randomTile);
            _mapFlow.Controls.Add(randomTile);

            foreach (MapInfo m in _state.Game.Maps)
            {
                var tile = new MapTile(m);
                tile.Toggled += OnMapToggled;
                _tiles.Add(tile);
                _mapFlow.Controls.Add(tile);
            }

            center.Controls.Add(_mapFlow);
            center.Controls.Add(mapHeader);

            Controls.Add(center);
            Controls.Add(bottom);
            Controls.Add(left);
        }

        void FitChips()
        {
            int width = _modeFlow.ClientSize.Width - 8;
            if (width < 60) return;
            foreach (ModeChip c in _chips)
                if (c.Width != width) c.Width = width;
        }

        // ---------- carga y guardado ----------

        void LoadFromProfile()
        {
            _loading = true;

            Profile p = _state.Current;

            // El modo activo solo decide que modo sale resaltado y con cual
            // entraran los mapas que se marquen a partir de ahora. No reescribe
            // la rotacion.
            string recipe = p.Rotation.Count > 0 ? p.Rotation[0].Recipe : "TDM_default";
            ModeInfo mode = _state.Game.FindMode(recipe) ??
                            (_state.Game.Modes.Count > 0 ? _state.Game.Modes[0] : null);

            SelectMode(mode);
            RefreshTiles();

            _loading = false;
            UpdateSummary();
            UpdateStartButton();
        }

        void OnModePicked(ModeChip chip)
        {
            SelectMode(chip.Mode);
            UpdateSummary();
        }

        void SelectMode(ModeInfo mode)
        {
            _mode = mode;
            foreach (ModeChip c in _chips) c.Selected = c.Mode == mode;

            if (mode == null) return;
            try { _modeDsr = DsrFile.Read(mode.DsrPath); }
            catch { _modeDsr = null; return; }

            bool wasLoading = _loading;
            _loading = true;

            FillFromSchema(_timeLimit, "commonOption.timeLimit");
            FillFromSchema(_scoreLimit, "commonOption.scoreLimit");

            _killstreaks.Checked = CurrentValue("commonOption.allowKillstreaks") != "0";
            _hardcore.Checked = CurrentValue("commonOption.hardcoreModeOn") == "1";

            _loading = wasLoading;
        }

        string CurrentValue(string key)
        {
            Dictionary<string, string> ov;
            if (_state.Current.RuleOverrides.TryGetValue(_mode.Recipe, out ov) && ov != null)
            {
                string v;
                if (ov.TryGetValue(key, out v)) return v;
            }
            return _modeDsr != null ? _modeDsr.Get(key) : null;
        }

        /// <summary>Rellena un desplegable con los valores que el propio .dsr declara validos.</summary>
        void FillFromSchema(ComboBox box, string key)
        {
            box.Items.Clear();
            if (_modeDsr == null) return;

            DsrOption o = _modeDsr.Option(key);
            if (o == null) { box.Enabled = false; return; }
            box.Enabled = true;

            if (o.Kind == OptionKind.Choice)
            {
                foreach (string c in o.Choices) box.Items.Add(c);
            }
            else if (o.Kind == OptionKind.Range)
            {
                for (int v = (int)o.Min; v <= (int)o.Max; v++) box.Items.Add(v.ToString());
            }

            string current = CurrentValue(key) ?? "";
            string normalized = Normalize(current);

            for (int i = 0; i < box.Items.Count; i++)
            {
                if (Normalize((string)box.Items[i]) != normalized) continue;
                box.SelectedIndex = i;
                return;
            }
            if (box.Items.Count > 0) box.SelectedIndex = 0;
        }

        static string Normalize(string numeric)
        {
            double d;
            if (double.TryParse(numeric, System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out d))
                return d.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            return numeric;
        }

        /// <summary>
        /// El clic actua solo sobre el modo activo: si el mapa ya esta con ese
        /// modo lo quita, si no lo pone. Las entradas de otros modos del mismo
        /// mapa no se tocan nunca, asi que marcar en un modo distinto ya no
        /// borra lo montado en otro (era el fallo reportado). Consecuencia
        /// asumida: pulsar una tarjeta marcada puede dejarla marcada, si sigue
        /// en otro modo.
        /// </summary>
        void OnMapToggled(MapTile tile)
        {
            if (_loading) return;
            if (_mode == null) return;

            Profile p = _state.Current;
            if (p.ContainsMap(tile.Map.Id, _mode.Recipe))
                p.RemoveMap(tile.Map.Id, _mode.Recipe);
            else
                p.AddMap(tile.Map.Id, _mode.Recipe);

            RefreshTiles();
            UpdateSummary();
            RaiseProfileChangedQuietly();
        }

        /// <summary>
        /// "Todos"/"Ninguno" tambien actuan solo sobre el modo activo, como el
        /// clic en una tarjeta. Nunca tocan la tarjeta RANDOM ('*'), para no
        /// llenar la rotacion de comodines sin querer: para vaciar la rotacion
        /// entera esta el boton "Vaciar" de la pestana Rotacion.
        /// </summary>
        void SetAllMaps(bool on)
        {
            if (_mode == null) return;
            Profile p = _state.Current;

            foreach (MapTile t in _tiles)
            {
                if (t.Map.Id == "*") continue;
                if (on) p.AddMap(t.Map.Id, _mode.Recipe);
                else p.RemoveMap(t.Map.Id, _mode.Recipe);
            }

            RefreshTiles();
            UpdateSummary();
            RaiseProfileChangedQuietly();
        }

        void ApplyModeToWholeRotation()
        {
            if (_mode == null) return;
            Profile p = _state.Current;
            if (p.Rotation.Count == 0) return;

            p.SetRecipeForAll(_mode.Recipe);
            RefreshTiles();
            UpdateSummary();
            RaiseProfileChangedQuietly();
        }

        /// <summary>Las tarjetas son una vista de la rotacion, no su dueno.</summary>
        void RefreshTiles()
        {
            bool was = _loading;
            _loading = true;

            Profile p = _state.Current;
            foreach (MapTile t in _tiles)
            {
                t.Selected = p.ContainsMap(t.Map.Id);
                t.RotationLabel = BuildModeLabel(p, t.Map.Id);
            }

            _loading = was;
        }

        /// <summary>
        /// "FFA · JUG x2": todos los modos con los que este mapa esta en la
        /// rotacion, con "xN" cuando una receta se repite. Vacio si el mapa no
        /// esta en la rotacion con ningun modo.
        /// </summary>
        static string BuildModeLabel(Profile p, string map)
        {
            var recipes = new List<string>();
            var counts = new List<int>();

            foreach (DsplEntry e in p.Rotation)
            {
                if (!string.Equals(e.Map, map, StringComparison.OrdinalIgnoreCase)) continue;

                int idx = recipes.FindIndex(r => string.Equals(r, e.Recipe, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) counts[idx]++;
                else { recipes.Add(e.Recipe); counts.Add(1); }
            }

            var parts = new List<string>();
            for (int i = 0; i < recipes.Count; i++)
            {
                string tag = MapTile.ShortRecipe(recipes[i]);
                if (counts[i] > 1) tag += " x" + counts[i];
                parts.Add(tag);
            }
            return string.Join(MapTile.ModeSeparator, parts.ToArray());
        }

        void UpdateSummary()
        {
            if (_loading) return;

            Profile p = _state.Current;
            int entries = p.Rotation.Count;

            var modes = new List<string>();
            foreach (DsplEntry e in p.Rotation)
                if (!modes.Contains(e.Recipe)) modes.Add(e.Recipe);

            string modeName = _mode != null ? _mode.DisplayName : "(ninguno)";
            string text = modeName + "  ·  " + entries +
                          (entries == 1 ? " entrada en rotacion" : " entradas en rotacion");
            if (modes.Count > 1) text += "  ·  " + modes.Count + " modos distintos";
            if (entries == 0) text += "   — marca al menos un mapa";

            _summary.Text = text;
            _summary.ForeColor = entries == 0 ? Theme.Danger : Theme.Muted;

            _rotationList.Text = RotationOneLiner(p);
        }

        /// <summary>La rotacion en una linea: "1 Dome TDM x1  ·  2 Carbon SD x3".</summary>
        string RotationOneLiner(Profile p)
        {
            if (p.Rotation.Count == 0) return "";

            var parts = new List<string>();
            int shown = 0;
            foreach (DsplEntry e in p.Rotation)
            {
                if (shown == 6) { parts.Add("y " + (p.Rotation.Count - 6) + " mas"); break; }

                string mapName;
                if (e.IsAnyMap)
                {
                    // El mismo texto que lleva la tarjeta RANDOM, para que el
                    // usuario reconozca lo que ve en la rejilla al leer este
                    // resumen. FindMap("*") daria null: "*" no es un mapa
                    // instalado, es el comodin de PlayTab.
                    mapName = "RANDOM";
                }
                else
                {
                    MapInfo m = _state.Game.FindMap(e.Map);
                    mapName = m != null ? m.DisplayName : e.Map;
                }
                string mode = MapTile.ShortRecipe(e.Recipe);
                parts.Add((shown + 1) + ". " + mapName + " " + mode + " x" + e.Weight);
                shown++;
            }
            return string.Join("   ", parts.ToArray());
        }

        void UpdateStartButton()
        {
            bool running = _state.Runner.IsRunning;
            _startButton.Text = running ? "DETENER SERVIDOR" : "INICIAR SERVIDOR LAN";
            _startButton.BackColor = running ? Theme.Danger : Theme.Accent;
            _startButton.ForeColor = running ? Color.White : Color.FromArgb(24, 20, 10);
            _startButton.FlatAppearance.BorderColor = _startButton.BackColor;
        }

        /// <summary>
        /// Vuelca al perfil SOLO los cuatro ajustes rapidos. La rotacion ya esta
        /// puesta al dia: se modifica al marcar y desmarcar mapas, no aqui.
        ///
        /// Antes este metodo hacia p.Rotation.Clear() y la reconstruia con el
        /// modo activo, y por eso arrancar desde esta pestana borraba la
        /// rotacion montada en la pestana Rotacion.
        /// </summary>
        public void ApplyToProfile()
        {
            if (_mode == null) return;
            Profile p = _state.Current;

            Dictionary<string, string> ov = p.OverridesFor(_mode.Recipe);
            if (_timeLimit.Enabled && _timeLimit.SelectedItem != null)
                Put(ov, "commonOption.timeLimit", (string)_timeLimit.SelectedItem);
            if (_scoreLimit.Enabled && _scoreLimit.SelectedItem != null)
                Put(ov, "commonOption.scoreLimit", (string)_scoreLimit.SelectedItem);
            Put(ov, "commonOption.allowKillstreaks", _killstreaks.Checked ? "1" : "0");
            Put(ov, "commonOption.hardcoreModeOn", _hardcore.Checked ? "1" : "0");
        }

        /// <summary>
        /// Guarda el cambio solo si difiere del valor de fabrica. Asi un perfil
        /// que no toco nada no genera receta ninguna y la rotacion apunta
        /// directamente a la original.
        /// </summary>
        void Put(Dictionary<string, string> ov, string key, string value)
        {
            if (_modeDsr == null) { ov[key] = value; return; }

            string factory = _modeDsr.Get(key);
            if (factory != null && SameNumber(factory, value)) ov.Remove(key);
            else ov[key] = value;
        }

        static bool SameNumber(string a, string b)
        {
            if (a == b) return true;
            double da, db;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var any = System.Globalization.NumberStyles.Any;
            if (double.TryParse(a, any, inv, out da) && double.TryParse(b, any, inv, out db))
                return Math.Abs(da - db) < 0.0001;
            return false;
        }

        void OnStartOrStop()
        {
            if (_state.Runner.IsRunning)
            {
                _state.Runner.Stop();
                _state.RaiseServerStateChanged();
                return;
            }

            ApplyToProfile();
            RaiseProfileChangedQuietly();
            ServerLauncher.Launch(_state, this);
        }
    }
}
