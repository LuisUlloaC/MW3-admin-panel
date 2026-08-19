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

        // WM_GETTEXT y WM_GETTEXTLENGTH son sincronos entre procesos: si la
        // ventana destino no bombea mensajes (servidor cargando un
        // fastfile, o colgado) SendMessage normal bloquearia la interfaz
        // indefinidamente. Con SendMessageTimeout se limita la espera y se
        // aborta si la ventana esta colgada.
        const uint SMTO_ABORTIFHUNG = 0x0002;
        const uint SMTO_BLOCK = 0x0001;
        const uint ReadTimeoutMs = 1000;

        delegate bool EnumProc(IntPtr handle, IntPtr param);

        [DllImport("user32.dll")]
        static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr param);
        [DllImport("user32.dll")]
        static extern int GetDlgCtrlID(IntPtr handle);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SendMessageTimeout(IntPtr handle, int msg, int wparam, StringBuilder lparam,
                                                uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessageTimeout(IntPtr handle, int msg, int wparam, int lparam,
                                                uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr handle, int msg, int wparam, int lparam);

        Process _proc;

        public void Attach(Process proc) { _proc = proc; }

        public void Detach() { _proc = null; }

        public bool IsAttached
        {
            get { return Window() != IntPtr.Zero; }
        }

        /// <summary>
        /// Todo lo que el servidor ha escrito en su consola. Si la ventana
        /// no contesta en <see cref="ReadTimeoutMs"/> (colgada, o cargando
        /// un fastfile) devuelve cadena vacia igual que si no hubiera
        /// ventana: no se queda esperando indefinidamente.
        /// </summary>
        public string ReadAll()
        {
            IntPtr output = Control(OutputControlId);
            if (output == IntPtr.Zero) return "";
            try
            {
                IntPtr lenResult;
                IntPtr ok1 = SendMessageTimeout(output, WM_GETTEXTLENGTH, 0, 0,
                                                SMTO_ABORTIFHUNG | SMTO_BLOCK, ReadTimeoutMs, out lenResult);
                if (ok1 == IntPtr.Zero) return "";
                int len = lenResult.ToInt32();
                if (len <= 0) return "";

                var sb = new StringBuilder(len + 2);
                IntPtr copiedResult;
                IntPtr ok2 = SendMessageTimeout(output, WM_GETTEXT, sb.Capacity, sb,
                                                SMTO_ABORTIFHUNG | SMTO_BLOCK, ReadTimeoutMs, out copiedResult);
                if (ok2 == IntPtr.Zero) return "";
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
