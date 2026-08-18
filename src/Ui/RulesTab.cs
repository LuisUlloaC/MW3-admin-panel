using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    public class RulePreset
    {
        public string name;
        public string description;
        public bool reset;
        public Dictionary<string, string> values;
    }

    public class PresetsFile
    {
        public string comment;
        public List<RulePreset> presets;
    }

    /// <summary>
    /// Editor de reglas generado a partir del esquema que el propio .dsr
    /// declara en sus comentarios. No hay ni una lista de armas, perks o
    /// killstreaks escrita en el programa.
    /// </summary>
    public class RulesTab : Panel
    {
        readonly AppState _state;

        ComboBox _modePick;
        ComboBox _presetPick;
        Label _presetInfo;
        TabControl _sub;
        Label _changeCount;

        ModeInfo _mode;
        DsrFile _dsr;
        List<RulePreset> _presets = new List<RulePreset>();
        bool _building;

        public RulesTab(AppState state)
        {
            _state = state;
            BackColor = Theme.Bg;
            LoadPresets();
            Build();

            _state.ProfileSwitched += () => SelectMode(_mode);
            SelectDefaultMode();
        }

        void LoadPresets()
        {
            try
            {
                PresetsFile f = Json.ReadFile<PresetsFile>(AppPaths.PresetsFile);
                if (f != null && f.presets != null) _presets = f.presets;
            }
            catch { _presets = new List<RulePreset>(); }
        }

        void Build()
        {
            var top = Theme.Card();
            top.Dock = DockStyle.Top;
            top.Height = 100;

            Label l1 = Theme.Sub("Reglas del modo");
            l1.Location = new Point(14, 10);
            top.Controls.Add(l1);

            _modePick = Theme.Combo();
            _modePick.Location = new Point(14, 30);
            _modePick.Width = 250;
            foreach (ModeInfo m in _state.Game.Modes) _modePick.Items.Add(m.DisplayName);
            _modePick.SelectedIndexChanged += (s, e) =>
            {
                if (_building) return;
                int i = _modePick.SelectedIndex;
                if (i >= 0) SelectMode(_state.Game.Modes[i]);
            };
            top.Controls.Add(_modePick);

            Label l2 = Theme.Sub("Preset");
            l2.Location = new Point(280, 10);
            top.Controls.Add(l2);

            _presetPick = Theme.Combo();
            _presetPick.Location = new Point(280, 30);
            _presetPick.Width = 200;
            foreach (RulePreset p in _presets) _presetPick.Items.Add(p.name);
            _presetPick.SelectedIndexChanged += (s, e) => ShowPresetInfo();
            top.Controls.Add(_presetPick);

            Button apply = Theme.Btn("Aplicar preset");
            apply.Location = new Point(490, 29);
            apply.Width = 120;
            apply.Click += (s, e) => ApplyPreset();
            top.Controls.Add(apply);

            Button restore = Theme.Btn("Restaurar original");
            restore.Location = new Point(622, 29);
            restore.Width = 140;
            restore.Click += (s, e) => RestoreOriginal();
            top.Controls.Add(restore);

            _changeCount = Theme.Sub("");
            _changeCount.Location = new Point(776, 35);
            top.Controls.Add(_changeCount);

            _presetInfo = Theme.Sub("");
            _presetInfo.Location = new Point(14, 66);
            _presetInfo.MaximumSize = new Size(900, 0);
            top.Controls.Add(_presetInfo);

            _sub = new TabControl();
            _sub.Dock = DockStyle.Fill;
            _sub.DrawMode = TabDrawMode.OwnerDrawFixed;
            _sub.ItemSize = new Size(118, 28);
            _sub.SizeMode = TabSizeMode.Fixed;
            _sub.DrawItem += DrawSubTab;

            var center = new Panel();
            center.Dock = DockStyle.Fill;
            center.BackColor = Theme.Bg;
            center.Padding = new Padding(0, 8, 0, 0);
            center.Controls.Add(_sub);

            Controls.Add(center);
            Controls.Add(top);
        }

        void DrawSubTab(object sender, DrawItemEventArgs e)
        {
            TabPage page = _sub.TabPages[e.Index];
            bool selected = _sub.SelectedIndex == e.Index;

            using (var bg = new SolidBrush(selected ? Theme.PanelHi : Theme.Panel))
                e.Graphics.FillRectangle(bg, e.Bounds);
            if (selected)
                using (var a = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(a, e.Bounds.Left, e.Bounds.Bottom - 2, e.Bounds.Width, 2);

            var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            using (var fg = new SolidBrush(selected ? Theme.Fg : Theme.Muted))
                e.Graphics.DrawString(page.Text, selected ? Theme.Bold : Theme.Base, fg, e.Bounds, fmt);
        }

        void SelectDefaultMode()
        {
            ModeInfo m = null;
            if (_state.Current.Rotation.Count > 0)
                m = _state.Game.FindMode(_state.Current.Rotation[0].Recipe);
            if (m == null && _state.Game.Modes.Count > 0) m = _state.Game.Modes[0];
            SelectMode(m);
        }

        void SelectMode(ModeInfo mode)
        {
            if (mode == null) return;
            _mode = mode;

            _building = true;
            _modePick.SelectedIndex = _state.Game.Modes.IndexOf(mode);
            _building = false;

            try { _dsr = DsrFile.Read(mode.DsrPath); }
            catch { _dsr = null; return; }

            BuildSubTabs();
            UpdateChangeCount();
        }

        // ---------- generacion de controles ----------

        void BuildSubTabs()
        {
            _building = true;
            int previous = _sub.SelectedIndex;
            _sub.TabPages.Clear();

            AddPage("Juego", o => o.Group == "commonOption" && !o.Name.Contains("Restricted"));
            AddPage("Armas", o => o.Name.StartsWith("weaponRestricted."));
            AddPage("Perks", o => o.Name.StartsWith("perkRestricted."));
            AddPage("Killstreaks", o => o.Name.StartsWith("killstreakRestricted.") ||
                                        o.Name.StartsWith("killstreakClassRestricted."));
            AddPage("Accesorios", o => o.Name.StartsWith("attachmentRestricted."));
            AddPage("Del modo", o => o.Group != "commonOption" &&
                                     o.Group != "defaultClasses" &&
                                     o.Group != "");

            if (previous >= 0 && previous < _sub.TabPages.Count) _sub.SelectedIndex = previous;
            _building = false;
        }

        void AddPage(string title, Predicate<DsrOption> match)
        {
            var matched = new List<DsrOption>();
            foreach (DsrOption o in _dsr.Options) if (match(o)) matched.Add(o);
            if (matched.Count == 0) return;

            var page = new TabPage(title);
            page.BackColor = Theme.Bg;

            var scroll = new Panel();
            scroll.Dock = DockStyle.Fill;
            scroll.AutoScroll = true;
            scroll.BackColor = Theme.Bg;
            scroll.Padding = new Padding(10, 10, 10, 10);

            bool restrictions = title != "Juego" && title != "Del modo";
            int y = 0;

            if (restrictions)
            {
                Label hint = Theme.Sub("Marcado = PROHIBIDO en la partida.");
                hint.ForeColor = Theme.Accent;
                hint.Location = new Point(4, y);
                scroll.Controls.Add(hint);

                Button none = Theme.Btn("Permitir todo");
                none.Location = new Point(240, y - 5);
                none.Width = 118;
                none.Click += (s, e) => SetAllInPage(matched, "0");
                scroll.Controls.Add(none);

                Button all = Theme.Btn("Prohibir todo");
                all.Location = new Point(366, y - 5);
                all.Width = 118;
                all.Click += (s, e) => SetAllInPage(matched, "1");
                scroll.Controls.Add(all);

                y += 32;
            }

            const int colWidth = 340;
            int columns = restrictions ? 3 : 2;
            int i = 0;

            foreach (DsrOption o in matched)
            {
                int col = i % columns;
                int row = i / columns;
                var at = new Point(4 + col * colWidth, y + row * 30);
                Control c = MakeControl(o, at, colWidth - 16);
                if (c != null) scroll.Controls.Add(c);
                i++;
            }

            page.Controls.Add(scroll);
            _sub.TabPages.Add(page);
        }

        Control MakeControl(DsrOption o, Point at, int width)
        {
            string current = CurrentValue(o.Key);

            if (o.Kind == OptionKind.Toggle)
            {
                CheckBox c = Theme.Chk(Pretty(o.Name), current == "1");
                c.Location = at;
                c.AutoSize = false;
                c.Width = width;
                c.Height = 24;
                c.CheckedChanged += (s, e) =>
                {
                    if (_building) return;
                    SetValue(o.Key, c.Checked ? "1" : "0");
                };
                return c;
            }

            var host = new Panel();
            host.Location = at;
            host.Size = new Size(width, 26);
            host.BackColor = Color.Transparent;

            Label lbl = Theme.Lbl(Pretty(o.Name));
            lbl.Location = new Point(0, 5);
            lbl.AutoSize = false;
            lbl.Width = width - 130;
            lbl.Height = 18;
            host.Controls.Add(lbl);

            if (o.Kind == OptionKind.Choice)
            {
                ComboBox box = Theme.Combo();
                box.Location = new Point(width - 126, 0);
                box.Width = 122;
                foreach (string c in o.Choices) box.Items.Add(c);
                box.SelectedItem = current;
                if (box.SelectedIndex < 0 && box.Items.Count > 0) box.SelectedIndex = 0;
                box.SelectedIndexChanged += (s, e) =>
                {
                    if (_building) return;
                    SetValue(o.Key, (string)box.SelectedItem);
                };
                host.Controls.Add(box);
            }
            else if (o.Kind == OptionKind.Range)
            {
                var n = new NumericUpDown();
                n.Location = new Point(width - 126, 0);
                n.Width = 122;
                n.Font = Theme.Base;
                n.ForeColor = Theme.Fg;
                n.BackColor = Theme.Panel;
                n.BorderStyle = BorderStyle.FixedSingle;
                n.DecimalPlaces = (o.Max - o.Min) <= 10 ? 1 : 0;
                n.Increment = n.DecimalPlaces > 0 ? 0.5m : 1m;
                n.Minimum = (decimal)o.Min;
                n.Maximum = (decimal)o.Max;

                decimal parsed;
                if (decimal.TryParse(current, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
                    n.Value = Math.Max(n.Minimum, Math.Min(n.Maximum, parsed));

                n.ValueChanged += (s, e) =>
                {
                    if (_building) return;
                    SetValue(o.Key, n.Value.ToString("0.0000", CultureInfo.InvariantCulture));
                };
                host.Controls.Add(n);
            }
            else
            {
                TextBox t = Theme.Txt(current);
                t.Location = new Point(width - 126, 0);
                t.Width = 122;
                t.TextChanged += (s, e) =>
                {
                    if (_building) return;
                    SetValue(o.Key, t.Text);
                };
                host.Controls.Add(t);
            }

            return host;
        }

        /// <summary>Convierte iw5_deserteagle o allowKillstreaks en algo legible.</summary>
        static string Pretty(string name)
        {
            int dot = name.LastIndexOf('.');
            string s = dot >= 0 ? name.Substring(dot + 1) : name;

            if (s.StartsWith("iw5_")) s = s.Substring(4);
            if (s.StartsWith("streaktype_")) s = s.Substring(11);

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(s[i - 1])) sb.Append(' ');
                if (c == '_') { sb.Append(' '); continue; }
                sb.Append(i == 0 ? char.ToUpperInvariant(c) : c);
            }
            return sb.ToString();
        }

        // ---------- valores ----------

        string CurrentValue(string key)
        {
            Dictionary<string, string> ov;
            if (_state.Current.RuleOverrides.TryGetValue(_mode.Recipe, out ov) && ov != null)
            {
                string v;
                if (ov.TryGetValue(key, out v)) return v;
            }
            return _dsr.Get(key);
        }

        void SetValue(string key, string value)
        {
            Dictionary<string, string> ov = _state.Current.OverridesFor(_mode.Recipe);

            // Si vuelve al valor de fabrica, se quita el cambio en vez de guardarlo.
            if (_dsr.Get(key) == value) ov.Remove(key);
            else ov[key] = value;

            UpdateChangeCount();
            _state.RaiseProfileChanged();
        }

        void SetAllInPage(List<DsrOption> options, string value)
        {
            foreach (DsrOption o in options)
                if (o.Kind == OptionKind.Toggle) SetValue(o.Key, value);

            BuildSubTabs();
            UpdateChangeCount();
        }

        void UpdateChangeCount()
        {
            Dictionary<string, string> ov;
            int n = 0;
            if (_mode != null && _state.Current.RuleOverrides.TryGetValue(_mode.Recipe, out ov) && ov != null)
                n = ov.Count;

            _changeCount.Text = n == 0 ? "sin cambios" : n + (n == 1 ? " cambio" : " cambios");
            _changeCount.ForeColor = n == 0 ? Theme.Muted : Theme.Accent;
        }

        void ShowPresetInfo()
        {
            int i = _presetPick.SelectedIndex;
            _presetInfo.Text = i >= 0 && i < _presets.Count ? _presets[i].description : "";
        }

        void ApplyPreset()
        {
            int i = _presetPick.SelectedIndex;
            if (i < 0 || i >= _presets.Count || _mode == null) return;

            RulePreset preset = _presets[i];
            Dictionary<string, string> ov = _state.Current.OverridesFor(_mode.Recipe);

            if (preset.reset) ov.Clear();

            if (preset.values != null)
            {
                foreach (KeyValuePair<string, string> kv in preset.values)
                {
                    if (!_dsr.Has(kv.Key)) continue;         // el .dsr manda
                    if (_dsr.Get(kv.Key) == kv.Value) ov.Remove(kv.Key);
                    else ov[kv.Key] = kv.Value;
                }
            }

            BuildSubTabs();
            UpdateChangeCount();
            _state.RaiseProfileChanged();
        }

        void RestoreOriginal()
        {
            if (_mode == null) return;

            DialogResult r = MessageBox.Show(
                "Descartar todos los cambios de reglas de '" + _mode.DisplayName + "'?",
                "Restaurar original", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;

            _state.Current.OverridesFor(_mode.Recipe).Clear();
            BuildSubTabs();
            UpdateChangeCount();
            _state.RaiseProfileChanged();
        }
    }
}
