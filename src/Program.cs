using System;
using System.Windows.Forms;
using Mw3AdminPanel.Core;
using Mw3AdminPanel.Ui;

namespace Mw3AdminPanel
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Win32Dark.EnableForApp();

            var state = new AppState();
            state.Settings = Settings.Load(AppPaths.SettingsFile);

            if (!GameData.LooksLikeGameRoot(state.Settings.GameRoot))
            {
                string chosen = AskForGameFolder();
                if (chosen == null) return;
                state.Settings.GameRoot = chosen;
                state.Settings.Save(AppPaths.SettingsFile);
            }

            try
            {
                state.Game = GameData.Load(state.Settings.GameRoot);
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo leer la instalacion del juego:\n\n" + ex.Message,
                                "MW3 Admin Panel", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            state.Store = ProfileStore.Load(AppPaths.ProfilesFile);
            state.Current = state.Store.Find(state.Settings.LastProfile) ?? state.Store.Profiles[0];

            if (string.IsNullOrEmpty(state.Current.BindIp))
            {
                NetAdapter best = NetworkInfo.BestGuess();
                if (best != null) state.Current.BindIp = best.Ip;
            }

            Application.Run(new MainForm(state));
        }

        static string AskForGameFolder()
        {
            MessageBox.Show(
                "No se encontro la instalacion de Modern Warfare 3.\n\n" +
                "Selecciona la carpeta del juego (la que contiene iw5mp_server.exe).",
                "MW3 Admin Panel", MessageBoxButtons.OK, MessageBoxIcon.Information);

            while (true)
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "Carpeta de Call of Duty: Modern Warfare 3";
                    if (dlg.ShowDialog() != DialogResult.OK) return null;

                    if (GameData.LooksLikeGameRoot(dlg.SelectedPath)) return dlg.SelectedPath;

                    DialogResult r = MessageBox.Show(
                        "Esa carpeta no contiene iw5mp_server.exe y una carpeta admin.\n\n" +
                        "Quieres intentarlo otra vez?",
                        "Carpeta incorrecta", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
                    if (r != DialogResult.Retry) return null;
                }
            }
        }
    }
}
