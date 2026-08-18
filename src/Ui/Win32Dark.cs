using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Mw3AdminPanel.Ui
{
    /// <summary>
    /// Las partes de la ventana que pinta Windows y no WinForms: la barra de
    /// titulo y las barras de desplazamiento. Sin esto se quedan blancas en
    /// medio de una interfaz oscura.
    /// </summary>
    public static class Win32Dark
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string subApp, string subIdList);

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
        static extern int SetPreferredAppMode(int mode);

        [DllImport("uxtheme.dll", EntryPoint = "#136")]
        static extern void FlushMenuThemes();

        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;

        static bool _appModeSet;

        /// <summary>Pone todo el proceso en modo oscuro. Se llama una vez al arrancar.</summary>
        public static void EnableForApp()
        {
            if (_appModeSet) return;
            _appModeSet = true;
            try
            {
                SetPreferredAppMode(2);   // ForceDark
                FlushMenuThemes();
            }
            catch { /* en Windows antiguos no existe; se sigue igual */ }
        }

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        const uint SWP_NOMOVE = 0x0002;
        const uint SWP_NOSIZE = 0x0001;
        const uint SWP_NOZORDER = 0x0004;
        const uint SWP_FRAMECHANGED = 0x0020;

        /// <summary>
        /// Barra de titulo oscura. Hay que pedirlo dos veces (al crear el
        /// manejador y al mostrarse) y forzar el repintado del marco: si solo
        /// se hace antes de mostrar la ventana, Windows la dibuja clara igual.
        /// </summary>
        public static void TitleBar(Form form)
        {
            try
            {
                IntPtr h = form.Handle;
                int on = 1;
                if (DwmSetWindowAttribute(h, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, 4) != 0)
                    DwmSetWindowAttribute(h, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref on, 4);

                SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0,
                             SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);
            }
            catch { }
        }

        /// <summary>Barras de desplazamiento oscuras en un control y sus hijos.</summary>
        public static void Scrollbars(Control control)
        {
            try { SetWindowTheme(control.Handle, "DarkMode_Explorer", null); }
            catch { }

            foreach (Control child in control.Controls) Scrollbars(child);
        }
    }
}
