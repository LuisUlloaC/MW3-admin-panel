using System;
using System.Collections.Generic;
using System.Text;

namespace Mw3AdminPanel.Core
{
    /// <summary>
    /// Una configuracion completa de partida, guardable con nombre.
    ///
    /// Los cambios de reglas se guardan por receta (RuleOverrides["TDM_default"]
    /// = { clave -> valor }) porque una rotacion puede mezclar varios modos, y
    /// cada uno necesita sus propios ajustes.
    /// </summary>
    public class Profile
    {
        public string Name = "Predeterminado";

        public List<DsplEntry> Rotation = new List<DsplEntry>();

        public Dictionary<string, Dictionary<string, string>> RuleOverrides =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        // --- servidor ---
        public string HostName = "MW3 LAN";
        public int MaxClients = 18;
        public string Password = "";
        public int PrivateClients = 0;
        public string PrivatePassword = "";
        public string RconPassword = "";
        public int Voice = 2;
        public int AllowVote = 1;
        public int DeadChat = 0;
        public int Inactivity = 120;
        public int KickBanTime = 300;
        public int FloodProtect = 1;

        // --- red ---
        public string BindIp = "";
        public int NetPort = 27015;
        public int QueryPort = 27014;
        public int AuthPort = 8766;
        /// <summary>
        /// El puerto por el que el servidor contesta a quien pregunta "que
        /// servidor eres". Tiene que estar entre 27017 y 27027 o el juego no
        /// lo listara nunca: ver <see cref="NetworkInfo.LanScanFirstPort"/>.
        /// </summary>
        public int MasterPort = NetworkInfo.LanScanFirstPort;

        public Dictionary<string, string> OverridesFor(string recipe)
        {
            Dictionary<string, string> d;
            if (!RuleOverrides.TryGetValue(recipe, out d))
            {
                d = new Dictionary<string, string>(StringComparer.Ordinal);
                RuleOverrides[recipe] = d;
            }
            return d;
        }

        /// <summary>Nombre de archivo seguro derivado del nombre del perfil.</summary>
        public string Slug
        {
            get
            {
                var sb = new StringBuilder();
                foreach (char c in Name)
                {
                    if (char.IsLetterOrDigit(c) && c < 128) sb.Append(char.ToLowerInvariant(c));
                    else if (c == '-' || c == '_') sb.Append(c);
                    else sb.Append('_');
                }
                string s = sb.ToString().Trim('_');
                return s.Length == 0 ? "perfil" : s;
            }
        }

        public Profile Clone()
        {
            return Json.Read<Profile>(Json.Write(this));
        }

        public static Profile Default()
        {
            var p = new Profile();
            p.Name = "Predeterminado";
            p.HostName = "^1MW3 ^7LAN";
            return p;
        }
    }

    public class ProfileStore
    {
        public List<Profile> Profiles = new List<Profile>();

        public static ProfileStore Load(string path)
        {
            ProfileStore s = null;
            try { s = Json.ReadFile<ProfileStore>(path); }
            catch { s = null; }

            if (s == null) s = new ProfileStore();
            if (s.Profiles == null) s.Profiles = new List<Profile>();
            if (s.Profiles.Count == 0) s.Profiles.Add(Profile.Default());

            // JavaScriptSerializer deja los diccionarios ausentes en null.
            foreach (Profile p in s.Profiles)
            {
                if (p.Rotation == null) p.Rotation = new List<DsplEntry>();
                if (p.RuleOverrides == null)
                    p.RuleOverrides = new Dictionary<string, Dictionary<string, string>>(
                        StringComparer.OrdinalIgnoreCase);

                // Los perfiles guardados antes de 2026-08-18 llevan 27016, que
                // deja el servidor fuera del rango que escanea el juego y por
                // tanto invisible en la lista. Era el valor por defecto, no una
                // eleccion; se corrige. Cualquier otro puerto se respeta.
                if (p.MasterPort == 27016) p.MasterPort = NetworkInfo.LanScanFirstPort;
            }
            return s;
        }

        public void Save(string path) { Json.WriteFile(path, this); }

        public Profile Find(string name)
        {
            foreach (Profile p in Profiles)
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        public void AddOrReplace(Profile p)
        {
            for (int i = 0; i < Profiles.Count; i++)
            {
                if (!string.Equals(Profiles[i].Name, p.Name, StringComparison.OrdinalIgnoreCase)) continue;
                Profiles[i] = p;
                return;
            }
            Profiles.Add(p);
        }

        public void Remove(string name)
        {
            Profiles.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (Profiles.Count == 0) Profiles.Add(Profile.Default());
        }
    }

    public class Settings
    {
        public string GameRoot = "";
        public string LastProfile = "";

        static readonly string[] Candidates =
        {
            @"D:\Games\Call of Duty Modern Warfare 3",
            @"C:\Games\Call of Duty Modern Warfare 3",
            @"C:\Program Files (x86)\Call of Duty Modern Warfare 3",
            @"C:\Program Files\Call of Duty Modern Warfare 3",
        };

        public static Settings Load(string path)
        {
            Settings s = null;
            try { s = Json.ReadFile<Settings>(path); }
            catch { s = null; }
            if (s == null) s = new Settings();

            if (!GameData.LooksLikeGameRoot(s.GameRoot))
                s.GameRoot = AutoDetect() ?? "";

            return s;
        }

        public void Save(string path) { Json.WriteFile(path, this); }

        public static string AutoDetect()
        {
            foreach (string c in Candidates)
                if (GameData.LooksLikeGameRoot(c)) return c;
            return null;
        }
    }
}
