using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Mw3AdminPanel.Ui
{
    /// <summary>Paleta oscura y controles con estilo uniforme.</summary>
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(20, 21, 24);
        public static readonly Color Panel = Color.FromArgb(30, 32, 36);
        public static readonly Color PanelHi = Color.FromArgb(42, 45, 50);
        public static readonly Color Line = Color.FromArgb(58, 62, 68);
        public static readonly Color Fg = Color.FromArgb(226, 228, 232);
        public static readonly Color Muted = Color.FromArgb(138, 143, 152);
        public static readonly Color Accent = Color.FromArgb(214, 154, 46);
        public static readonly Color AccentDim = Color.FromArgb(96, 71, 28);
        public static readonly Color Ok = Color.FromArgb(88, 168, 100);
        public static readonly Color Danger = Color.FromArgb(198, 72, 60);

        public static readonly Font Base = new Font("Segoe UI", 9f);
        public static readonly Font Bold = new Font("Segoe UI", 9f, FontStyle.Bold);
        public static readonly Font Head = new Font("Segoe UI Semibold", 12f);
        public static readonly Font Big = new Font("Segoe UI Semibold", 14f);
        public static readonly Font Mono = new Font("Consolas", 9.5f);
        public static readonly Font MonoBig = new Font("Consolas", 12f, FontStyle.Bold);

        /// <summary>Colores ^0 a ^7 de Call of Duty.</summary>
        public static readonly Color[] CodPalette =
        {
            Color.FromArgb(30, 30, 30),      // ^0 negro
            Color.FromArgb(226, 63, 52),     // ^1 rojo
            Color.FromArgb(106, 200, 90),    // ^2 verde
            Color.FromArgb(232, 200, 70),    // ^3 amarillo
            Color.FromArgb(80, 130, 224),    // ^4 azul
            Color.FromArgb(88, 202, 216),    // ^5 cian
            Color.FromArgb(214, 96, 200),    // ^6 rosa
            Color.FromArgb(238, 238, 238),   // ^7 blanco
        };

        public static string Strip(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '^' && i + 1 < text.Length && text[i + 1] >= '0' && text[i + 1] <= '7')
                {
                    i++;
                    continue;
                }
                sb.Append(text[i]);
            }
            return sb.ToString();
        }

        /// <summary>Dibuja texto interpretando los codigos ^0..^7.</summary>
        public static void DrawCod(Graphics g, string text, Font font, float x, float y)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color current = CodPalette[7];
            var chunk = new System.Text.StringBuilder();

            Action flush = () =>
            {
                if (chunk.Length == 0) return;
                string s = chunk.ToString();
                using (var b = new SolidBrush(current)) g.DrawString(s, font, b, x, y);
                x += g.MeasureString(s, font).Width - 4f;
                chunk.Length = 0;
            };

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '^' && i + 1 < text.Length && text[i + 1] >= '0' && text[i + 1] <= '7')
                {
                    flush();
                    current = CodPalette[text[i + 1] - '0'];
                    i++;
                    continue;
                }
                chunk.Append(text[i]);
            }
            flush();
        }

        // ---------- fabricas de controles ----------

        public static Label Lbl(string text)
        {
            var l = new Label();
            l.Text = text;
            l.ForeColor = Fg;
            l.Font = Base;
            l.AutoSize = true;
            l.BackColor = Color.Transparent;
            return l;
        }

        public static Label Sub(string text)
        {
            Label l = Lbl(text);
            l.ForeColor = Muted;
            return l;
        }

        public static Label Title(string text)
        {
            Label l = Lbl(text);
            l.Font = Head;
            l.ForeColor = Fg;
            return l;
        }

        public static Button Btn(string text)
        {
            var b = new Button();
            b.Text = text;
            b.Font = Base;
            b.ForeColor = Fg;
            b.BackColor = PanelHi;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Line;
            b.FlatAppearance.MouseOverBackColor = Line;
            b.Height = 28;
            b.AutoSize = false;
            b.Cursor = Cursors.Hand;
            return b;
        }

        public static Button Primary(string text)
        {
            Button b = Btn(text);
            b.BackColor = Accent;
            b.ForeColor = Color.FromArgb(24, 20, 10);
            b.Font = Big;
            b.FlatAppearance.BorderColor = Accent;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 175, 70);
            b.Height = 48;
            return b;
        }

        public static TextBox Txt(string text)
        {
            var t = new TextBox();
            t.Text = text ?? "";
            t.Font = Base;
            t.ForeColor = Fg;
            t.BackColor = Panel;
            t.BorderStyle = BorderStyle.FixedSingle;
            return t;
        }

        public static NumericUpDown Num(int min, int max, int value)
        {
            var n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Value = Math.Max(min, Math.Min(max, value));
            n.Font = Base;
            n.ForeColor = Fg;
            n.BackColor = Panel;
            n.BorderStyle = BorderStyle.FixedSingle;
            return n;
        }

        public static ComboBox Combo()
        {
            var c = new ComboBox();
            c.Font = Base;
            c.ForeColor = Fg;
            c.BackColor = Panel;
            c.FlatStyle = FlatStyle.Flat;
            c.DropDownStyle = ComboBoxStyle.DropDownList;

            // Sin esto, la lista que se despliega sale blanca del sistema.
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.ItemHeight = 20;
            c.DrawItem += (s, e) =>
            {
                var box = (ComboBox)s;
                bool highlighted = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

                using (var bg = new SolidBrush(highlighted ? AccentDim : Panel))
                    e.Graphics.FillRectangle(bg, e.Bounds);

                if (e.Index < 0 || e.Index >= box.Items.Count) return;

                string text = box.Items[e.Index].ToString();
                var fmt = new StringFormat { LineAlignment = StringAlignment.Center };
                var area = new RectangleF(e.Bounds.X + 3, e.Bounds.Y, e.Bounds.Width - 4, e.Bounds.Height);
                using (var fg = new SolidBrush(Fg))
                    e.Graphics.DrawString(text, box.Font, fg, area, fmt);
            };
            return c;
        }

        public static CheckBox Chk(string text, bool value)
        {
            var c = new CheckBox();
            c.Text = text;
            c.Checked = value;
            c.Font = Base;
            c.ForeColor = Fg;
            c.BackColor = Color.Transparent;
            c.AutoSize = true;
            c.Cursor = Cursors.Hand;
            return c;
        }

        public static Panel Card()
        {
            var p = new Panel();
            p.BackColor = Panel;
            p.Padding = new Padding(12);
            return p;
        }

        /// <summary>Linea separadora horizontal.</summary>
        public static Panel Rule()
        {
            var p = new Panel();
            p.Height = 1;
            p.BackColor = Line;
            p.Dock = DockStyle.Top;
            return p;
        }

        public static void StyleGrid(DataGridView g)
        {
            g.BackgroundColor = Panel;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Line;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = PanelHi;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Fg;
            g.ColumnHeadersDefaultCellStyle.Font = Bold;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = PanelHi;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.DefaultCellStyle.BackColor = Panel;
            g.DefaultCellStyle.ForeColor = Fg;
            g.DefaultCellStyle.SelectionBackColor = AccentDim;
            g.DefaultCellStyle.SelectionForeColor = Fg;
            g.DefaultCellStyle.Font = Base;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToResizeRows = false;
            g.RowTemplate.Height = 26;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        }
    }
}
