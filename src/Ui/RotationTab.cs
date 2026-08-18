using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>Editor de la lista de rotacion: mapa, modo y peso.</summary>
    public class RotationTab : Panel
    {
        readonly AppState _state;

        DataGridView _grid;
        ComboBox _mapPick;
        ComboBox _modePick;
        NumericUpDown _weightPick;
        Label _count;

        bool _loading;

        public RotationTab(AppState state)
        {
            _state = state;
            BackColor = Theme.Bg;
            Build();

            _state.ProfileSwitched += Reload;
            _state.ProfileChanged += Reload;

            Reload();
        }

        void Build()
        {
            // ---- barra de anadir ----
            var top = Theme.Card();
            top.Dock = DockStyle.Top;
            top.Height = 116;

            Label t = Theme.Title("Anadir a la rotacion");
            t.Location = new Point(14, 8);
            top.Controls.Add(t);

            Label l1 = Theme.Sub("Mapa");
            l1.Location = new Point(14, 40);
            top.Controls.Add(l1);
            _mapPick = Theme.Combo();
            _mapPick.Location = new Point(14, 58);
            _mapPick.Width = 220;
            _mapPick.Items.Add("*  (cualquier mapa)");
            foreach (MapInfo m in _state.Game.Maps) _mapPick.Items.Add(m.DisplayName + "   [" + m.Id + "]");
            _mapPick.SelectedIndex = 0;
            top.Controls.Add(_mapPick);

            Label l2 = Theme.Sub("Modo");
            l2.Location = new Point(244, 40);
            top.Controls.Add(l2);
            _modePick = Theme.Combo();
            _modePick.Location = new Point(244, 58);
            _modePick.Width = 230;
            foreach (ModeInfo m in _state.Game.Modes) _modePick.Items.Add(m.DisplayName);
            if (_modePick.Items.Count > 0) _modePick.SelectedIndex = 0;
            top.Controls.Add(_modePick);

            Label l3 = Theme.Sub("Peso");
            l3.Location = new Point(484, 40);
            top.Controls.Add(l3);
            _weightPick = Theme.Num(1, 20, 1);
            _weightPick.Location = new Point(484, 58);
            _weightPick.Width = 60;
            top.Controls.Add(_weightPick);

            Button add = Theme.Btn("Anadir");
            add.Location = new Point(556, 57);
            add.Width = 90;
            add.Click += (s, e) => OnAdd();
            top.Controls.Add(add);

            Button fill = Theme.Btn("Rellenar con todos los mapas");
            fill.Location = new Point(656, 57);
            fill.Width = 200;
            fill.Click += (s, e) => OnFillAll();
            top.Controls.Add(fill);

            Button import = Theme.Btn("Importar .dspl...");
            import.Location = new Point(864, 57);
            import.Width = 140;
            import.Click += (s, e) => OnImport();
            top.Controls.Add(import);

            // ---- pie: acciones sobre la lista ----
            var foot = new Panel();
            foot.Dock = DockStyle.Bottom;
            foot.Height = 46;
            foot.BackColor = Theme.Bg;

            int x = 0;
            x = AddFootButton(foot, "Subir", x, () => MoveEntry(-1));
            x = AddFootButton(foot, "Bajar", x, () => MoveEntry(1));
            x = AddFootButton(foot, "Quitar", x, RemoveSelected);
            AddFootButton(foot, "Vaciar", x, () =>
            {
                if (MessageBox.Show("Vaciar toda la rotacion?", "Confirmar",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                _state.Current.Rotation.Clear();
                Save();
            });

            _count = Theme.Sub("");
            _count.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _count.Location = new Point(foot.Width - 200, 14);
            foot.Controls.Add(_count);
            foot.Resize += (s, e) => _count.Location = new Point(foot.Width - 220, 14);

            // ---- la lista ----
            var center = new Panel();
            center.Dock = DockStyle.Fill;
            center.BackColor = Theme.Bg;
            center.Padding = new Padding(0, 8, 0, 0);

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            Theme.StyleGrid(_grid);
            _grid.AutoGenerateColumns = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.MultiSelect = false;

            _grid.Columns.Add(TextColumn("orden", "#", 46, true));
            _grid.Columns.Add(TextColumn("mapa", "Mapa", 240, true));
            _grid.Columns.Add(TextColumn("modo", "Modo", 260, true));

            var weightCol = new DataGridViewTextBoxColumn();
            weightCol.Name = "peso";
            weightCol.HeaderText = "Peso";
            weightCol.Width = 70;
            weightCol.ReadOnly = false;
            _grid.Columns.Add(weightCol);

            _grid.CellEndEdit += (s, e) => OnWeightEdited(e.RowIndex);
            center.Controls.Add(_grid);

            Controls.Add(center);
            Controls.Add(foot);
            Controls.Add(top);
        }

        static DataGridViewTextBoxColumn TextColumn(string name, string header, int width, bool readOnly)
        {
            var c = new DataGridViewTextBoxColumn();
            c.Name = name;
            c.HeaderText = header;
            c.Width = width;
            c.ReadOnly = readOnly;
            return c;
        }

        int AddFootButton(Control parent, string text, int x, Action onClick)
        {
            Button b = Theme.Btn(text);
            b.Location = new Point(x, 10);
            b.Width = 90;
            b.Click += (s, e) => onClick();
            parent.Controls.Add(b);
            return x + b.Width + 6;
        }

        // ---------- datos ----------

        void Reload()
        {
            _loading = true;
            _grid.Rows.Clear();

            List<DsplEntry> rot = _state.Current.Rotation;
            for (int i = 0; i < rot.Count; i++)
            {
                DsplEntry e = rot[i];

                string mapName;
                if (e.IsAnyMap) mapName = "*  (cualquier mapa)";
                else
                {
                    MapInfo m = _state.Game.FindMap(e.Map);
                    mapName = m != null ? m.DisplayName + "   [" + e.Map + "]" : e.Map + "   [no instalado]";
                }

                ModeInfo mode = _state.Game.FindMode(e.Recipe);
                string modeName = mode != null ? mode.DisplayName : e.Recipe + "   [no existe]";

                int row = _grid.Rows.Add((i + 1).ToString(), mapName, modeName, e.Weight.ToString());

                if (!e.IsAnyMap && _state.Game.FindMap(e.Map) == null)
                    _grid.Rows[row].Cells["mapa"].Style.ForeColor = Theme.Danger;
                if (mode == null)
                    _grid.Rows[row].Cells["modo"].Style.ForeColor = Theme.Danger;
            }

            int total = 0;
            foreach (DsplEntry e in rot) total += e.Weight;
            _count.Text = rot.Count + (rot.Count == 1 ? " entrada" : " entradas") + "  ·  peso total " + total;

            _loading = false;
        }

        void Save()
        {
            _state.RaiseProfileChanged();
        }

        void OnAdd()
        {
            if (_modePick.SelectedIndex < 0) return;

            string map = _mapPick.SelectedIndex == 0
                ? "*"
                : _state.Game.Maps[_mapPick.SelectedIndex - 1].Id;
            string recipe = _state.Game.Modes[_modePick.SelectedIndex].Recipe;

            _state.Current.Rotation.Add(new DsplEntry(map, recipe, (int)_weightPick.Value));
            Save();
        }

        void OnFillAll()
        {
            if (_modePick.SelectedIndex < 0) return;
            string recipe = _state.Game.Modes[_modePick.SelectedIndex].Recipe;
            int weight = (int)_weightPick.Value;

            foreach (MapInfo m in _state.Game.Maps)
                _state.Current.Rotation.Add(new DsplEntry(m.Id, recipe, weight));

            Save();
        }

        void OnImport()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Importar una rotacion existente";
                dlg.InitialDirectory = _state.Game.AdminDir;
                dlg.Filter = "Listas de rotacion (*.dspl)|*.dspl|Todos los archivos (*.*)|*.*";
                if (dlg.ShowDialog() != DialogResult.OK) return;

                DsplFile file;
                try { file = DsplFile.Read(dlg.FileName); }
                catch (Exception ex)
                {
                    MessageBox.Show("No se pudo leer el archivo:\n\n" + ex.Message,
                                    "Importar", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var skipped = new List<string>();
                int added = 0;

                foreach (DsplEntry e in file.Entries)
                {
                    if (!_state.Game.HasMap(e.Map)) { skipped.Add(e.Map + " (mapa no instalado)"); continue; }
                    if (_state.Game.FindMode(e.Recipe) == null) { skipped.Add(e.Recipe + " (receta inexistente)"); continue; }
                    _state.Current.Rotation.Add(new DsplEntry(e.Map, e.Recipe, e.Weight));
                    added++;
                }

                Save();

                string msg = "Importadas " + added + " entradas de " + Path.GetFileName(dlg.FileName) + ".";
                if (skipped.Count > 0)
                    msg += "\n\nSe omitieron " + skipped.Count + ":\n  -  " +
                           string.Join("\n  -  ", skipped.ToArray());

                MessageBox.Show(msg, "Importar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        int SelectedIndex()
        {
            if (_grid.SelectedRows.Count > 0) return _grid.SelectedRows[0].Index;
            if (_grid.CurrentRow != null) return _grid.CurrentRow.Index;
            return -1;
        }

        void MoveEntry(int delta)
        {
            int i = SelectedIndex();
            if (i < 0) return;
            int j = i + delta;
            List<DsplEntry> rot = _state.Current.Rotation;
            if (j < 0 || j >= rot.Count) return;

            DsplEntry tmp = rot[i];
            rot[i] = rot[j];
            rot[j] = tmp;

            Save();
            if (j < _grid.Rows.Count) _grid.Rows[j].Selected = true;
        }

        void RemoveSelected()
        {
            int i = SelectedIndex();
            if (i < 0 || i >= _state.Current.Rotation.Count) return;
            _state.Current.Rotation.RemoveAt(i);
            Save();
        }

        void OnWeightEdited(int row)
        {
            if (_loading || row < 0 || row >= _state.Current.Rotation.Count) return;

            object value = _grid.Rows[row].Cells["peso"].Value;
            int w;
            if (!int.TryParse(value == null ? "" : value.ToString(), out w) || w < 1) w = 1;
            if (w > 20) w = 20;

            _state.Current.Rotation[row].Weight = w;
            Save();
        }
    }
}
