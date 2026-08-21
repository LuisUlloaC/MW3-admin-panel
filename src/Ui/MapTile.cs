using System;
using System.Drawing;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>Tarjeta de mapa con miniatura y estado de seleccion.</summary>
    public class MapTile : Control
    {
        public readonly MapInfo Map;
        Image _thumb;
        bool _selected;
        bool _hover;

        public event Action<MapTile> Toggled;

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        /// <summary>
        /// Separador entre modos dentro de RotationLabel. Publico para que
        /// PlayTab arme la etiqueta con el mismo separador que usa esta clase
        /// para contar cuantos modos trae, si hay que acortarla.
        /// </summary>
        public const string ModeSeparator = "  ·  ";

        string _rotationLabel;

        /// <summary>
        /// Etiqueta ya formada con todos los modos con los que este mapa esta
        /// en la rotacion ("FFA · JUG x2"), separados por ModeSeparator, o
        /// null si no esta en ninguno. PlayTab la calcula: la tarjeta solo la
        /// pinta (y la acorta si no cabe).
        /// </summary>
        public string RotationLabel
        {
            get { return _rotationLabel; }
            set { if (_rotationLabel != value) { _rotationLabel = value; Invalidate(); } }
        }

        public MapTile(MapInfo map)
        {
            Map = map;
            Size = new Size(156, 116);
            Margin = new Padding(5);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            if (!string.IsNullOrEmpty(map.ThumbnailPath))
            {
                try { _thumb = Image.FromFile(map.ThumbnailPath); }
                catch { _thumb = null; }
            }

            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            Click += (s, e) =>
            {
                // Ya no es un interruptor: la tarjeta solo avisa del clic.
                // PlayTab decide que hacer con el modo activo y repinta con
                // RefreshTiles; por eso pulsar una tarjeta ya marcada puede
                // dejarla marcada, si el mapa sigue en la rotacion con otro
                // modo.
                Action<MapTile> h = Toggled;
                if (h != null) h(this);
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            var full = new Rectangle(0, 0, Width - 1, Height - 1);
            var imageArea = new Rectangle(1, 1, Width - 3, Height - 26);

            using (var bg = new SolidBrush(_selected ? Theme.PanelHi : Theme.Panel))
                g.FillRectangle(bg, full);

            if (_thumb != null)
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(_thumb, imageArea);
                if (!_selected)
                {
                    using (var veil = new SolidBrush(Color.FromArgb(110, 12, 12, 14)))
                        g.FillRectangle(veil, imageArea);
                }
            }
            else
            {
                using (var bg = new SolidBrush(Color.FromArgb(38, 40, 45)))
                    g.FillRectangle(bg, imageArea);
                var fmt = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                using (var fg = new SolidBrush(Color.FromArgb(80, 84, 92)))
                    g.DrawString("sin imagen", Theme.Base, fg, imageArea, fmt);
            }

            // franja del nombre
            var strip = new Rectangle(1, Height - 25, Width - 3, 24);
            using (var bg = new SolidBrush(_selected ? Theme.Accent : Color.FromArgb(24, 25, 29)))
                g.FillRectangle(bg, strip);

            var nameFmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };
            using (var fg = new SolidBrush(_selected ? Color.FromArgb(24, 20, 10) : Theme.Fg))
                g.DrawString(Map.DisplayName, _selected ? Theme.Bold : Theme.Base, fg, strip, nameFmt);

            // Etiqueta con los modos REALES de la entrada, no con el modo activo
            // de la pestana: asi una rotacion mixta se lee de un vistazo.
            if (_selected && !string.IsNullOrEmpty(RotationLabel))
            {
                string tag = RotationLabel;
                SizeF size = g.MeasureString(tag, Theme.Bold);

                // Con varios modos a la vez el texto entero puede no caber en
                // el ancho de la tarjeta. Si no cabe, se acorta a "N modos":
                // sigue diciendo que hay mas de uno aunque no entren los
                // nombres. Con un solo modo no hay nada que acortar.
                //
                // La caja se pinta con box.X = 4 y box.Width = size.Width+10;
                // para que su borde derecho no pase de Width-4 (el mismo
                // margen que el izquierdo), el texto tiene que caber en
                // Width - 18.
                int usableWidth = Width - 18;
                string[] modes = tag.Split(new string[] { ModeSeparator }, StringSplitOptions.None);
                if (modes.Length > 1 && size.Width > usableWidth)
                {
                    tag = modes.Length + " modos";
                    size = g.MeasureString(tag, Theme.Bold);
                }

                var box = new Rectangle(4, 4, (int)size.Width + 10, (int)size.Height + 4);

                using (var bg = new SolidBrush(Color.FromArgb(220, 18, 19, 22)))
                    g.FillRectangle(bg, box);
                using (var pen = new Pen(Theme.Accent))
                    g.DrawRectangle(pen, box);
                using (var fg = new SolidBrush(Theme.Accent))
                    g.DrawString(tag, Theme.Bold, fg, box.X + 5, box.Y + 2);
            }

            Color border = _selected ? Theme.Accent : (_hover ? Theme.Line : Color.FromArgb(40, 42, 48));
            using (var pen = new Pen(border, _selected ? 2f : 1f))
                g.DrawRectangle(pen, full);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _thumb != null) { _thumb.Dispose(); _thumb = null; }
            base.Dispose(disposing);
        }

        /// <summary>"TDM_default" -> "TDM". Lo que cabe en la esquina.</summary>
        public static string ShortRecipe(string recipe)
        {
            int i = recipe.IndexOf('_');
            return i > 0 ? recipe.Substring(0, i) : recipe;
        }
    }

    /// <summary>Boton de modo de juego, con aspecto de pastilla seleccionable.</summary>
    public class ModeChip : Control
    {
        public readonly ModeInfo Mode;
        bool _selected;
        bool _hover;

        public event Action<ModeChip> Picked;

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        public ModeChip(ModeInfo mode)
        {
            Mode = mode;
            Size = new Size(198, 34);
            Margin = new Padding(3);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            Click += (s, e) =>
            {
                Action<ModeChip> h = Picked;
                if (h != null) h(this);
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            var full = new Rectangle(0, 0, Width - 1, Height - 1);

            Color bgColor = _selected ? Theme.Accent : (_hover ? Theme.PanelHi : Theme.Panel);
            using (var bg = new SolidBrush(bgColor)) g.FillRectangle(bg, full);

            using (var pen = new Pen(_selected ? Theme.Accent : Color.FromArgb(46, 49, 55)))
                g.DrawRectangle(pen, full);

            var fmt = new StringFormat
            {
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };
            var textArea = new Rectangle(10, 0, Width - 14, Height);
            using (var fg = new SolidBrush(_selected ? Color.FromArgb(24, 20, 10) : Theme.Fg))
                g.DrawString(Mode.DisplayName, _selected ? Theme.Bold : Theme.Base, fg, textArea, fmt);
        }
    }
}
