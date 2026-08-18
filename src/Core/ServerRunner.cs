using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Mw3AdminPanel.Core
{
    /// <summary>
    /// Arranca y vigila iw5mp_server.exe.
    ///
    /// La captura de salida por stdout es un intento: si el ejecutable no
    /// escribe por ahi de forma capturable, OutputAvailable queda en false y
    /// la interfaz lo dice en vez de mostrar una consola vacia y muda.
    /// </summary>
    public class ServerRunner
    {
        Process _proc;
        readonly object _lock = new object();

        public event Action<string> Output;
        public event Action<int> Exited;

        public bool OutputAvailable { get; private set; }
        public string ConnectAddress { get; private set; }
        public string CommandLine { get; private set; }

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
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardInput = true;
            psi.StandardOutputEncoding = TextFile.Latin1;
            psi.StandardErrorEncoding = TextFile.Latin1;

            var proc = new Process();
            proc.StartInfo = psi;
            proc.EnableRaisingEvents = true;

            proc.OutputDataReceived += (s, e) => { if (e.Data != null) Emit(e.Data); };
            proc.ErrorDataReceived += (s, e) => { if (e.Data != null) Emit(e.Data); };
            proc.Exited += (s, e) =>
            {
                int code = -1;
                try { code = proc.ExitCode; } catch { }
                Action<int> h = Exited;
                if (h != null) h(code);
            };

            try
            {
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                OutputAvailable = true;
            }
            catch (Exception ex)
            {
                // Algunos ejecutables antiguos no aceptan la redireccion de
                // consola. En ese caso se lanza sin capturar y se avisa.
                Emit("No se pudo capturar la salida del servidor: " + ex.Message);
                Emit("Se lanza sin consola integrada.");
                OutputAvailable = false;

                psi.RedirectStandardOutput = false;
                psi.RedirectStandardError = false;
                psi.RedirectStandardInput = false;
                psi.CreateNoWindow = false;

                proc = new Process();
                proc.StartInfo = psi;
                proc.EnableRaisingEvents = true;
                proc.Exited += (s, e) =>
                {
                    Action<int> h = Exited;
                    if (h != null) h(-1);
                };
                proc.Start();
            }

            lock (_lock) { _proc = proc; }

            Emit("Servidor lanzado.");
            Emit(CommandLine);
            Emit("Tus amigos deben escribir en la consola del juego:  connect " + ConnectAddress);
        }

        /// <summary>Envia un comando por la entrada estandar del servidor.</summary>
        public bool Send(string command)
        {
            if (!IsRunning || !OutputAvailable) return false;
            try
            {
                lock (_lock) { _proc.StandardInput.WriteLine(command); _proc.StandardInput.Flush(); }
                Emit("> " + command);
                return true;
            }
            catch (Exception ex)
            {
                Emit("No se pudo enviar el comando: " + ex.Message);
                return false;
            }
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
            Emit("Servidor detenido.");
        }

        void Emit(string line)
        {
            Action<string> h = Output;
            if (h != null) h(line);
        }
    }
}
