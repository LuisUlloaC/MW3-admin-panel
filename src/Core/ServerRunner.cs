using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Mw3AdminPanel.Core
{
    /// <summary>
    /// Arranca y vigila iw5mp_server.exe.
    ///
    /// Se comprobo sobre esta instalacion que el ejecutable:
    ///   - no escribe nada por su salida estandar aunque se redirija,
    ///   - no responde a rcon ni a getstatus por UDP en ningun puerto,
    ///   - pero abre su PROPIA ventana nativa ("Modern Warfare 3 Dedicated
    ///     Server") con su consola y su linea de comandos.
    ///
    /// Por eso no se intenta capturar su salida estandar: se lanza con la
    /// ventana visible. Lo que si funciona es hablar con esa ventana, y de eso
    /// se encarga ServerConsole.
    /// </summary>
    public class ServerRunner
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        const int SW_RESTORE = 9;

        Process _proc;
        readonly object _lock = new object();

        /// <summary>La consola de la ventana del servidor, enlazada mientras corre.</summary>
        public readonly ServerConsole Console = new ServerConsole();

        /// <summary>Mensajes de la propia aplicacion (arranque, parada, avisos).</summary>
        public event Action<string> Activity;
        public event Action<int> Exited;

        public string ConnectAddress { get; private set; }
        public string CommandLine { get; private set; }
        public DateTime StartedAt { get; private set; }

        public bool IsRunning
        {
            get
            {
                lock (_lock)
                {
                    try { return _proc != null && !_proc.HasExited; }
                    catch { return false; }
                }
            }
        }

        public TimeSpan Uptime
        {
            get { return IsRunning ? DateTime.Now - StartedAt : TimeSpan.Zero; }
        }

        public IntPtr WindowHandle
        {
            get
            {
                lock (_lock)
                {
                    try
                    {
                        if (_proc == null || _proc.HasExited) return IntPtr.Zero;
                        _proc.Refresh();
                        return _proc.MainWindowHandle;
                    }
                    catch { return IntPtr.Zero; }
                }
            }
        }

        public void Start(GameData game, Profile p, GeneratedFiles gen)
        {
            if (IsRunning) throw new InvalidOperationException("El servidor ya esta en marcha.");

            var args = new StringBuilder();
            args.Append("+set dedicated 1");
            if (!string.IsNullOrEmpty(p.BindIp)) args.Append(" +set net_ip ").Append(p.BindIp);
            args.Append(" +set net_port ").Append(p.NetPort);
            args.Append(" +set net_queryPort ").Append(p.QueryPort);
            args.Append(" +set net_authPort ").Append(p.AuthPort);
            args.Append(" +set net_masterServerPort ").Append(p.MasterPort);
            args.Append(" +set sv_config \"").Append(Path.GetFileName(gen.CfgPath)).Append("\"");
            args.Append(" +start_map_rotate");

            CommandLine = "iw5mp_server.exe " + args;
            ConnectAddress = (string.IsNullOrEmpty(p.BindIp) ? "127.0.0.1" : p.BindIp) + ":" + p.NetPort;

            var psi = new ProcessStartInfo(game.ServerExe, args.ToString());
            psi.WorkingDirectory = game.GameRoot;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = false;      // el servidor trae su propia ventana

            var proc = new Process();
            proc.StartInfo = psi;
            proc.EnableRaisingEvents = true;
            proc.Exited += (s, e) =>
            {
                int code = -1;
                try { code = proc.ExitCode; } catch { }
                Action<int> h = Exited;
                if (h != null) h(code);
            };

            proc.Start();

            lock (_lock) { _proc = proc; }
            Console.Attach(proc);
            StartedAt = DateTime.Now;

            Say("Servidor lanzado (PID " + proc.Id + ").");
            Say(CommandLine);
            Say("Archivos generados: " + Path.GetFileName(gen.CfgPath) + ", " +
                Path.GetFileName(gen.DsplPath) + ", " + gen.DsrPaths.Count + " receta(s).");
            Say("Direccion para tus amigos:  connect " + ConnectAddress);
        }

        /// <summary>Trae al frente la ventana propia del servidor.</summary>
        public bool ShowServerWindow()
        {
            IntPtr h = WindowHandle;
            if (h == IntPtr.Zero) return false;
            ShowWindowAsync(h, SW_RESTORE);
            SetForegroundWindow(h);
            return true;
        }

        public void Stop()
        {
            Process p;
            lock (_lock) { p = _proc; _proc = null; }
            if (p == null) return;

            try
            {
                if (!p.HasExited)
                {
                    p.Kill();
                    p.WaitForExit(4000);
                }
            }
            catch { }
            Console.Detach();
            Say("Servidor detenido.");
        }

        void Say(string line)
        {
            Action<string> h = Activity;
            if (h != null) h(line);
        }
    }
}
