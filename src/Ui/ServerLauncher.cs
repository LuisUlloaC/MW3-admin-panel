using System;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>
    /// Los pasos entre pulsar el boton y tener el servidor en marcha:
    /// validar, comprobar el puerto, generar los archivos y lanzar.
    /// </summary>
    public static class ServerLauncher
    {
        public static void Launch(AppState state, Control owner)
        {
            Profile p = state.Current;

            Validation v = ConfigWriter.Validate(state.Game, p);
            if (!v.Ok)
            {
                var sb = new StringBuilder("No se puede iniciar el servidor:\n");
                foreach (string e in v.Errors) sb.Append("\n  -  ").Append(e);
                MessageBox.Show(owner, sb.ToString(), "Revisa la configuracion",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!CheckNoOtherServer(state, owner)) return;

            if (!CheckPort(state, owner)) return;

            if (v.Warnings.Count > 0)
            {
                var sb = new StringBuilder("Aviso:\n");
                foreach (string w in v.Warnings) sb.Append("\n  -  ").Append(w);
                sb.Append("\n\nQuieres continuar igualmente?");
                if (MessageBox.Show(owner, sb.ToString(), "Aviso",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
            }

            GeneratedFiles gen;
            try
            {
                gen = ConfigWriter.Generate(state.Game, p);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, "No se pudieron generar los archivos de configuracion:\n\n" + ex.Message,
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                state.Runner.Start(state.Game, p, gen);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, "No se pudo lanzar iw5mp_server.exe:\n\n" + ex.Message,
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            state.SaveProfiles();
            state.RaiseServerStateChanged();
        }

        /// <summary>
        /// Dos servidores a la vez no se llevan bien: pelean por el puerto (el
        /// segundo se mueve solo sin decirlo) y los dos escriben en el mismo
        /// scripts/games_mp.log, asi que la vista en vivo no sabria de cual
        /// habla. Mejor pararlo antes.
        /// </summary>
        static bool CheckNoOtherServer(AppState state, Control owner)
        {
            Process[] others;
            try { others = Process.GetProcessesByName("iw5mp_server"); }
            catch { return true; }

            if (others.Length == 0) return true;

            // Boton por defecto Cancelar (Button3), no Si: un Enter
            // distraido no puede matar una partida en curso.
            DialogResult r = MessageBox.Show(owner,
                "Ya hay " + others.Length + " servidor(es) de MW3 en marcha.\n\n" +
                "Dos servidores a la vez se pisan el puerto y se mezclan en el " +
                "registro de partidas.\n\n" +
                "Quieres cerrarlos antes de arrancar este?\n" +
                "(Si eliges No, se arranca igualmente.)",
                "Ya hay un servidor abierto", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button3);

            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.No) return true;

            foreach (Process p in others)
            {
                try { p.Kill(); p.WaitForExit(4000); }
                catch { }
            }
            return true;
        }

        static bool CheckPort(AppState state, Control owner)
        {
            Profile p = state.Current;
            if (NetworkInfo.IsPortFree(p.NetPort)) return true;

            int alternative = NetworkInfo.NextFreePort(p.NetPort + 1);

            DialogResult r = MessageBox.Show(owner,
                "El puerto " + p.NetPort + " ya esta ocupado.\n\n" +
                "Lo mas probable es que tengas otro servidor abierto.\n\n" +
                "Quieres usar el puerto " + alternative + " en su lugar?\n" +
                "(Si eliges No, se intentara arrancar igualmente en el " + p.NetPort + ".)",
                "Puerto ocupado", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);

            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) p.NetPort = alternative;
            return true;
        }
    }
}
