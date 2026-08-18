using System;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Ui
{
    /// <summary>
    /// Estado compartido entre las pestanas. Cada pestana lee de aqui y avisa
    /// por los eventos cuando cambia algo, para no acoplarse entre si.
    /// </summary>
    public class AppState
    {
        public Settings Settings;
        public GameData Game;
        public ProfileStore Store;
        public Profile Current;
        public readonly ServerRunner Runner = new ServerRunner();

        /// <summary>El perfil activo cambio de contenido (rotacion, reglas, servidor).</summary>
        public event Action ProfileChanged;

        /// <summary>Se cargo o se creo otro perfil distinto.</summary>
        public event Action ProfileSwitched;

        /// <summary>Cambio el estado del servidor (arrancado o detenido).</summary>
        public event Action ServerStateChanged;

        public void RaiseProfileChanged()
        {
            Action h = ProfileChanged;
            if (h != null) h();
        }

        public void RaiseProfileSwitched()
        {
            Action h = ProfileSwitched;
            if (h != null) h();
            RaiseProfileChanged();
        }

        public void RaiseServerStateChanged()
        {
            Action h = ServerStateChanged;
            if (h != null) h();
        }

        public void SaveProfiles()
        {
            Store.AddOrReplace(Current);
            Store.Save(AppPaths.ProfilesFile);
            Settings.LastProfile = Current.Name;
            Settings.Save(AppPaths.SettingsFile);
        }
    }
}
