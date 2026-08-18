using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Mw3AdminPanel.Ui
{
    /// <summary>
    /// Barra de pestanas propia.
    ///
    /// Sustituye al TabControl de WinForms, que pinta el fondo de la fila de
    /// pestanas con el color del sistema y deja una franja blanca imposible de
    /// quitar en una interfaz oscura. Aqui se pinta cada pixel.
    /// </summary>
    public class TabStrip : Panel
    {
        class Item
        {
            public string Title;
            public Control Content;
            public Rectangle Bounds;
        }

        readonly List<Item> _items = new List<Item>();
        readonly Panel _bar;
        readonly Panel _host;

        int _selected = -1;
        int _hover = -1;
        int _tabWidth = 132;
        int _tabHeight = 34;

        public event Action<int> SelectedChanged;

        public int SelectedIndex
        {
            get { return _selected; }
            set { Select(value); }
        }

        public int Count { get { return _items.Count; } }

        public TabStrip(int tabWidth, int tabHeight)
        {
            _tabWidth = tabWidth;
            _tabHeight = tabHeight;

            BackColor = Theme.Bg;

            _bar = new Panel();
            _bar.Dock = DockStyle.Top;
            _bar.Height = _tabHeight;
            _bar.BackColor = Theme.Bg;
            _bar.Paint += PaintBar;
            _bar.MouseMove += (s, e) => UpdateHover(e.X, e.Y);
            _bar.MouseLeave += (s, e) => { _hover = -1; _bar.Invalidate(); };
            _bar.MouseClick += (s, e) =>
            {
                int i = HitTest(e.X, e.Y);
                if (i >= 0) Select(i);
            };
            _bar.SetStyle2();

            _host = new Panel();
            _host.Dock = DockStyle.Fill;
            _host.BackColor = Theme.Bg;
            _host.Padding = new Padding(0, 8, 0, 0);

            Controls.Add(_host);
            Controls.Add(_bar);
        }

        public void AddTab(string title, Control content)
        {
            content.Dock = DockStyle.Fill;
            content.Visible = false;
            _host.Controls.Add(content);

            _items.Add(new Item { Title = title, Content = content });
            Layout2();

            if (_selected < 0) Select(0);
        }

        public void ClearTabs()
        {
            foreach (Item it in _items) _host.Controls.Remove(it.Content);
            _items.Clear();
            _selected = -1;
            _bar.Invalidate();
        }

        void Layout2()
        {
            int x = 0;
            foreach (Item it in _items)
            {
                it.Bounds = new Rectangle(x, 0, _tabWidth, _tabHeight);
                x += _tabWidth + 2;
            }
            _bar.Invalidate();
        }

        void Select(int index)
        {
            if (index < 0 || index >= _items.Count) return;
            if (index == _selected) return;

            if (_selected >= 0) _items[_selected].Content.Visible = false;
            _selected = index;
            _items[_selected].Content.Visible = true;
            _items[_selected].Content.BringToFront();

            _bar.Invalidate();

            Action<int> h = SelectedChanged;
            if (h != null) h(index);
        }

        int HitTest(int x, int y)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Bounds.Contains(x, y)) return i;
            return -1;
        }

        void UpdateHover(int x, int y)
        {
            int i = HitTest(x, y);
            if (i == _hover) return;
            _hover = i;
            _bar.Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            _bar.Invalidate();
        }

        void PaintBar(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            using (var bg = new SolidBrush(Theme.Bg))
                g.FillRectangle(bg, _bar.ClientRectangle);

            var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };

            for (int i = 0; i < _items.Count; i++)
            {
                Item it = _items[i];
                bool selected = i == _selected;
                bool hover = i == _hover;

                Color face = selected ? Theme.PanelHi : (hover ? Theme.Panel : Color.FromArgb(26, 27, 31));
                using (var b = new SolidBrush(face)) g.FillRectangle(b, it.Bounds);

                if (selected)
                    using (var a = new SolidBrush(Theme.Accent))
                        g.FillRectangle(a, it.Bounds.Left, it.Bounds.Bottom - 3, it.Bounds.Width, 3);

                using (var fg = new SolidBrush(selected ? Theme.Fg : Theme.Muted))
                    g.DrawString(it.Title, selected ? Theme.Bold : Theme.Base, fg, it.Bounds, fmt);
            }
        }
    }

    static class ControlStyleHelper
    {
        /// <summary>Doble bufer para que la barra no parpadee al repintar.</summary>
        public static void SetStyle2(this Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(c, true, null);
        }
    }
}
