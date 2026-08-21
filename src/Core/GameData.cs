using System;
using System.Collections.Generic;
using System.IO;

namespace Mw3AdminPanel.Core
{
    public class MapInfo
    {
        public string Id;              // mp_dome
        public string DisplayName;     // Dome
        public string ThumbnailPath;   // null si no hay imagen

        public override string ToString() { return DisplayName; }
    }

    public class ModeInfo
    {
        public string Recipe;          // TDM_default
        public string GameType;        // war
        public string DisplayName;     // Duelo por equipos
        public string DsrPath;

        public override string ToString() { return DisplayName; }
    }

    public class MapMeta
    {
        public string name;
        public string thumb;
    }

    /// <summary>Contenido de data/maps.json.</summary>
    public class MapsFile
    {
        public string comment;
        public Dictionary<string, MapMeta> maps;
    }

    /// <summary>
    /// Lo que hay instalado de verdad. Nada se codifica en el programa: los
    /// mapas salen de escanear zone/ y los modos de leer admin/*.dsr, asi que
    /// anadir contenido al juego lo hace aparecer solo en la interfaz.
    /// </summary>
    public class GameData
    {
        public string GameRoot;
        public readonly List<MapInfo> Maps = new List<MapInfo>();
        public readonly List<ModeInfo> Modes = new List<ModeInfo>();

        /// <summary>Los 16 gametypes del motor IW5.</summary>
        public static readonly Dictionary<string, string> GameTypeNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "war",    "Duelo por equipos" },
            { "dm",     "Todos contra todos" },
            { "sd",     "Buscar y destruir" },
            { "sab",    "Sabotaje" },
            { "dom",    "Dominacion" },
            { "koth",   "Cuartel general" },
            { "ctf",    "Captura la bandera" },
            { "dd",     "Demolicion" },
            { "tdef",   "Defensor de equipo" },
            { "conf",   "Baja confirmada" },
            { "grnd",   "Zona de caida" },
            { "tjugg",  "Juggernaut por equipos" },
            { "jugg",   "Juggernaut" },
            { "gun",    "Guerra de armas" },
            { "infect", "Infectados" },
            { "oic",    "Una en la recamara" },
        };

        public string AdminDir { get { return Path.Combine(GameRoot, "admin"); } }
        public string ZoneDir { get { return Path.Combine(GameRoot, "zone"); } }
        public string MapImagesDir { get { return Path.Combine(GameRoot, "mapimages"); } }
        public string ServerExe { get { return Path.Combine(GameRoot, "iw5mp_server.exe"); } }
        public string MessagesFilePath { get { return Path.Combine(GameRoot, "CODMW3Massages.ini"); } }

        /// <summary>Una ruta sirve si tiene el ejecutable del servidor y la carpeta admin.</summary>
        public static bool LooksLikeGameRoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return File.Exists(Path.Combine(path, "iw5mp_server.exe")) &&
                   Directory.Exists(Path.Combine(path, "admin"));
        }

        public static GameData Load(string gameRoot)
        {
            if (!LooksLikeGameRoot(gameRoot))
                throw new DirectoryNotFoundException(
                    "No parece una instalacion de MW3 (falta iw5mp_server.exe o la carpeta admin): " + gameRoot);

            var g = new GameData();
            g.GameRoot = gameRoot;
            g.LoadMaps();
            g.LoadModes();
            return g;
        }

        void LoadMaps()
        {
            Dictionary<string, MapMeta> meta = null;
            try
            {
                MapsFile mf = Json.ReadFileOrEmbedded<MapsFile>(AppPaths.MapsFile, "maps.json");
                if (mf != null) meta = mf.maps;
            }
            catch { /* si maps.json esta corrupto seguimos con nombres internos */ }
            if (meta == null) meta = new Dictionary<string, MapMeta>();

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(ZoneDir)) return;

            foreach (string file in Directory.GetFiles(ZoneDir, "mp_*.ff", SearchOption.AllDirectories))
            {
                string id = Path.GetFileNameWithoutExtension(file);
                if (id.EndsWith("_load", StringComparison.OrdinalIgnoreCase)) continue;
                if (!seen.Add(id)) continue;

                var m = new MapInfo();
                m.Id = id;

                MapMeta info;
                if (meta.TryGetValue(id, out info) && info != null)
                {
                    m.DisplayName = string.IsNullOrEmpty(info.name) ? id : info.name;
                    if (!string.IsNullOrEmpty(info.thumb))
                    {
                        string thumb = Path.Combine(MapImagesDir, info.thumb);
                        if (File.Exists(thumb)) m.ThumbnailPath = thumb;
                    }
                }
                else
                {
                    m.DisplayName = id;
                }
                Maps.Add(m);
            }

            Maps.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
        }

        void LoadModes()
        {
            if (!Directory.Exists(AdminDir)) return;

            foreach (string file in Directory.GetFiles(AdminDir, "*.dsr"))
            {
                string recipe = Path.GetFileNameWithoutExtension(file);

                // Las recetas que genera esta aplicacion no son plantillas.
                if (recipe.StartsWith("lan_", StringComparison.OrdinalIgnoreCase)) continue;

                string gameType;
                try { gameType = DsrFile.Read(file).GameType; }
                catch { continue; }
                if (string.IsNullOrEmpty(gameType)) continue;

                var mode = new ModeInfo();
                mode.Recipe = recipe;
                mode.GameType = gameType;
                mode.DsrPath = file;
                mode.DisplayName = BuildModeName(recipe, gameType);
                Modes.Add(mode);
            }

            // Dos recetas "_default" pueden compartir gametype (FFA_default e
            // iSniper_default son las dos "dm"): la primera pasada les da el
            // mismo nombre limpio y quedan indistinguibles en la lista. Se
            // desambigua en una segunda pasada, sobre la lista ya completa.
            DisambiguateModeNames(Modes);

            Modes.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// La receta "X_default" recibe el nombre limpio del modo; cualquier otra
        /// variante lleva su nombre de archivo entre parentesis para poder
        /// distinguirlas (FFA_default vs FFA_sniper).
        /// </summary>
        static string BuildModeName(string recipe, string gameType)
        {
            string baseName;
            if (!GameTypeNames.TryGetValue(gameType, out baseName)) baseName = gameType;

            if (recipe.EndsWith("_default", StringComparison.OrdinalIgnoreCase))
                return baseName;

            return baseName + " (" + recipe + ")";
        }

        /// <summary>
        /// Cuando dos o mas modos terminan con el mismo nombre visible, se les
        /// anade su receta entre parentesis a TODOS los que empatan (no solo a
        /// los que ya la llevaban). Puro: no toca disco, solo lee/escribe
        /// DisplayName, asi que se puede probar sin instalacion del juego.
        /// </summary>
        internal static void DisambiguateModeNames(List<ModeInfo> modes)
        {
            var groups = new Dictionary<string, List<ModeInfo>>(StringComparer.Ordinal);
            foreach (ModeInfo m in modes)
            {
                List<ModeInfo> group;
                if (!groups.TryGetValue(m.DisplayName, out group))
                {
                    group = new List<ModeInfo>();
                    groups[m.DisplayName] = group;
                }
                group.Add(m);
            }

            foreach (List<ModeInfo> group in groups.Values)
            {
                if (group.Count < 2) continue;
                foreach (ModeInfo m in group)
                {
                    string baseName;
                    if (!GameTypeNames.TryGetValue(m.GameType, out baseName)) baseName = m.GameType;
                    m.DisplayName = baseName + " (" + m.Recipe + ")";
                }
            }
        }

        public ModeInfo FindMode(string recipe)
        {
            foreach (ModeInfo m in Modes)
                if (string.Equals(m.Recipe, recipe, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        public MapInfo FindMap(string id)
        {
            foreach (MapInfo m in Maps)
                if (string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        public bool HasMap(string id)
        {
            return id == "*" || FindMap(id) != null;
        }
    }
}
