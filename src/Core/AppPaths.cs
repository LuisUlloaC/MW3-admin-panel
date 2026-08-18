using System;
using System.IO;
using System.Reflection;

namespace Mw3AdminPanel.Core
{
    /// <summary>Donde vive cada cosa, relativo al ejecutable.</summary>
    public static class AppPaths
    {
        public static string ExeDir
        {
            get { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); }
        }

        /// <summary>
        /// La carpeta data/ del repositorio. Se busca junto al ejecutable y un
        /// nivel mas arriba, para que funcione tanto si el .exe esta en bin/
        /// como si se copia suelto a otra carpeta con su data/ al lado.
        /// </summary>
        public static string DataDir
        {
            get
            {
                string here = Path.Combine(ExeDir, "data");
                if (Directory.Exists(here)) return here;

                string up = Path.Combine(Path.GetDirectoryName(ExeDir) ?? ExeDir, "data");
                if (Directory.Exists(up)) return up;

                return here;
            }
        }

        public static string SettingsFile { get { return Path.Combine(ExeDir, "settings.json"); } }
        public static string ProfilesFile { get { return Path.Combine(ExeDir, "profiles.json"); } }
        public static string MapsFile { get { return Path.Combine(DataDir, "maps.json"); } }
        public static string PresetsFile { get { return Path.Combine(DataDir, "presets.json"); } }
    }
}
