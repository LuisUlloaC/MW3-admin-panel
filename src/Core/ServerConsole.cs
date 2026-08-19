using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Mw3AdminPanel.Core
{
    /// <summary>
    /// Habla con la ventana nativa de iw5mp_server.exe.
    ///
    /// MEDIDO el 2026-08-18: la ventana tiene dos controles Edit estandar de
    /// Windows, el 100 con todo lo que ha escrito el servidor y el 101 con la
    /// linea de comandos. Al ser estandar se manejan entre procesos sin
    /// inyectar nada:
    ///
    ///   leer     WM_GETTEXTLENGTH + WM_GETTEXT sobre el 100
    ///   escribir WM_CHAR por cada caracter, y un WM_CHAR 13 final, sobre el 101
    ///
    /// WM_SETTEXT NO sirve para escribir: deja el texto en la caja pero la
    /// consola lleva su propio buffer de tecleo y solo ejecuto la primera letra.
    /// Hay que simular las pulsaciones una a una.
    ///
    /// Esta clase es solo transporte, a proposito: no interpreta nada. Lo que
    /// se lee lo entiende ServerStatus, que es puro y si tiene pruebas.
    /// </summary>
    public class ServerConsole
    {
        const int OutputControlId = 100;
        const int InputControlId = 101;
        const int WM_GETTEXT = 0x000D;
        const int WM_GETTEXTLENGTH = 0x000E;
        const int WM_CHAR = 0x0102;
        const int Enter = 13;

        delegate bool EnumProc(IntPtr handle, IntPtr param);

        [DllImport("user32.dll")]
        static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr param);
        [DllImport("user32.dll")]
        static extern int GetDlgCtrlID(IntPtr handle);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern int SendMessage(IntPtr handle, int msg, int wparam, StringBuilder lparam);
        [DllImport("user32.dll")]
        static extern int SendMessage(IntPtr handle, int msg, int wparam, int lparam);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr handle, int msg, int wparam, int lparam);

        Process _proc;

        public void Attach(Process proc) { _proc = proc; }

        public void Detach() { _proc = null; }

        public bool IsAttached
        {
            get { return Window() != IntPtr.Zero; }
        }

        /// <summary>Todo lo que el servidor ha escrito en su consola.</summary>
        public string ReadAll()
        {
            IntPtr output = Control(OutputControlId);
            if (output == IntPtr.Zero) return "";
            try
            {
                int len = SendMessage(output, WM_GETTEXTLENGTH, 0, 0);
                if (len <= 0) return "";
                var sb = new StringBuilder(len + 2);
                SendMessage(output, WM_GETTEXT, sb.Capacity, sb);
                return sb.ToString();
            }
            catch { return ""; }
        }

        /// <summary>Teclea un comando en la linea de comandos y pulsa Enter.</summary>
        public void Send(string command)
        {
            if (string.IsNullOrEmpty(command)) return;
            IntPtr input = Control(InputControlId);
            if (input == IntPtr.Zero) return;
            try
            {
                foreach (char c in command) PostMessage(input, WM_CHAR, (int)c, 0);
                PostMessage(input, WM_CHAR, Enter, 0);
            }
            catch { }
        }

        IntPtr Window()
        {
            try
            {
                if (_proc == null || _proc.HasExited) return IntPtr.Zero;
                _proc.Refresh();
                return _proc.MainWindowHandle;
            }
            catch { return IntPtr.Zero; }
        }

        /// <summary>
        /// Se resuelve en cada llamada en vez de cachearse: es barato y evita
        /// quedarse con un handle muerto si el servidor se reinicia.
        /// </summary>
        IntPtr Control(int id)
        {
            IntPtr parent = Window();
            if (parent == IntPtr.Zero) return IntPtr.Zero;

            IntPtr found = IntPtr.Zero;
            try
            {
                EnumChildWindows(parent, delegate(IntPtr h, IntPtr p)
                {
                    if (GetDlgCtrlID(h) != id) return true;
                    found = h;
                    return false;
                }, IntPtr.Zero);
            }
            catch { return IntPtr.Zero; }
            return found;
        }
    }
}
