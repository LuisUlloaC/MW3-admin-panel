using System.Collections.Generic;
using System.IO;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class GameDataTests
    {
        static ModeInfo Mode(string recipe, string gameType, string displayName)
        {
            var m = new ModeInfo();
            m.Recipe = recipe;
            m.GameType = gameType;
            m.DisplayName = displayName;
            return m;
        }

        /// <summary>
        /// Instalacion sintetica en la carpeta temporal: copia solo dos recetas
        /// reales y crea unos .ff vacios. Asi las pruebas de escritura nunca
        /// tocan la instalacion de verdad.
        /// </summary>
        public static string MakeFakeGame(string name)
        {
            string root = Path.Combine(TestPaths.Temp, name);
            if (Directory.Exists(root)) Directory.Delete(root, true);

            Directory.CreateDirectory(Path.Combine(root, "admin"));
            Directory.CreateDirectory(Path.Combine(root, "zone", "spanish"));
            Directory.CreateDirectory(Path.Combine(root, "mapimages"));

            File.WriteAllText(Path.Combine(root, "iw5mp_server.exe"), "no es un exe de verdad");

            foreach (string recipe in new[] { "TDM_default", "DOM_default", "GG_default" })
            {
                File.Copy(Path.Combine(TestPaths.Admin, recipe + ".dsr"),
                          Path.Combine(root, "admin", recipe + ".dsr"));
            }

            foreach (string map in new[] { "mp_dome", "mp_carbon", "mp_village" })
            {
                File.WriteAllText(Path.Combine(root, "zone", "spanish", map + ".ff"), "");
                File.WriteAllText(Path.Combine(root, "zone", "spanish", map + "_load.ff"), "");
            }

            return root;
        }

        public static void All()
        {
            T.Section("GameData -- descubrimiento");

            T.Run("detecta los 34 mapas y las 19 recetas de la instalacion real", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(TestPaths.GameRoot);
                T.Eq(34, g.Maps.Count, "numero de mapas");
                T.Eq(19, g.Modes.Count, "numero de recetas");
            });

            T.Run("excluye los archivos _load.ff", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(MakeFakeGame("game_load"));
                T.Eq(3, g.Maps.Count, "numero de mapas");
                foreach (MapInfo m in g.Maps)
                    T.False(m.Id.EndsWith("_load"), "el mapa " + m.Id + " no es un _load");
            });

            T.Run("traduce los nombres internos a nombres comerciales", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(TestPaths.GameRoot);
                T.Eq("Dome", g.FindMap("mp_dome").DisplayName, "mp_dome");
                T.Eq("Arkaden", g.FindMap("mp_plaza2").DisplayName, "mp_plaza2");
                T.Eq("Bakaara", g.FindMap("mp_mogadishu").DisplayName, "mp_mogadishu");
            });

            T.Run("un mapa sin entrada en maps.json conserva su nombre interno", () =>
            {
                TestPaths.RequireGame();
                string root = MakeFakeGame("game_desconocido");
                File.WriteAllText(Path.Combine(root, "zone", "spanish", "mp_inventado.ff"), "");
                GameData g = GameData.Load(root);
                MapInfo m = g.FindMap("mp_inventado");
                T.True(m != null, "el mapa aparece igualmente");
                T.Eq("mp_inventado", m.DisplayName, "nombre mostrado");
            });

            T.Run("encuentra las miniaturas que existen", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(TestPaths.GameRoot);
                T.True(g.FindMap("mp_dome").ThumbnailPath != null, "mp_dome tiene miniatura");
                T.True(g.FindMap("mp_terminal_cls").ThumbnailPath == null,
                       "mp_terminal_cls no tiene miniatura y no falla");
            });

            T.Run("nombra los modos por su gametype", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(TestPaths.GameRoot);
                T.Eq("Duelo por equipos", g.FindMode("TDM_default").DisplayName, "TDM_default");
                T.Eq("Guerra de armas", g.FindMode("GG_default").DisplayName, "GG_default");
            });

            T.Run("distingue las variantes de un mismo modo", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(TestPaths.GameRoot);
                // FFA_default e iSniper_default comparten gametype "dm" y los
                // dos terminan en "_default", asi que chocan y los dos quedan
                // desambiguados por receta; FFA_sniper ya llevaba su propio
                // nombre y no cambia.
                T.Eq("Todos contra todos (FFA_default)", g.FindMode("FFA_default").DisplayName, "FFA_default");
                T.Eq("Todos contra todos (iSniper_default)", g.FindMode("iSniper_default").DisplayName, "iSniper_default");
                T.Eq("Todos contra todos (FFA_sniper)", g.FindMode("FFA_sniper").DisplayName, "FFA_sniper");
            });

            T.Section("GameData -- desambiguacion de nombres de modo (pura, sin disco)");

            T.Run("dos modos que chocan se desambiguan los dos por receta", () =>
            {
                var modes = new List<ModeInfo>
                {
                    Mode("FFA_default", "dm", "Todos contra todos"),
                    Mode("iSniper_default", "dm", "Todos contra todos"),
                    Mode("TDM_default", "war", "Duelo por equipos"),
                };

                GameData.DisambiguateModeNames(modes);

                T.Eq("Todos contra todos (FFA_default)", modes[0].DisplayName, "el primero de la colision");
                T.Eq("Todos contra todos (iSniper_default)", modes[1].DisplayName, "el segundo de la colision");
                T.Eq("Duelo por equipos", modes[2].DisplayName, "el que no choca con nadie se queda igual");
            });

            T.Run("tres modos que chocan se desambiguan los tres", () =>
            {
                var modes = new List<ModeInfo>
                {
                    Mode("FFA_default", "dm", "Todos contra todos"),
                    Mode("iSniper_default", "dm", "Todos contra todos"),
                    Mode("dm_default", "dm", "Todos contra todos"),
                };

                GameData.DisambiguateModeNames(modes);

                T.Eq("Todos contra todos (FFA_default)", modes[0].DisplayName, "primero");
                T.Eq("Todos contra todos (iSniper_default)", modes[1].DisplayName, "segundo");
                T.Eq("Todos contra todos (dm_default)", modes[2].DisplayName, "tercero");
            });

            T.Run("un modo que no choca con nadie no se toca", () =>
            {
                var modes = new List<ModeInfo>
                {
                    Mode("TDM_default", "war", "Duelo por equipos"),
                    Mode("SD_default", "sd", "Buscar y destruir"),
                    Mode("FFA_sniper", "dm", "Todos contra todos (FFA_sniper)"),
                };

                GameData.DisambiguateModeNames(modes);

                T.Eq("Duelo por equipos", modes[0].DisplayName, "sin colision, igual");
                T.Eq("Buscar y destruir", modes[1].DisplayName, "sin colision, igual");
                T.Eq("Todos contra todos (FFA_sniper)", modes[2].DisplayName, "ya tenia su propio nombre");
            });

            T.Run("rechaza una carpeta que no es MW3", () =>
            {
                T.False(GameData.LooksLikeGameRoot(TestPaths.Temp), "la carpeta temporal no es MW3");
                T.Throws(() => GameData.Load(TestPaths.Temp), "Load sobre una carpeta cualquiera");
            });

            T.Section("Json -- respaldo incrustado (exe portable sin data/)");

            T.Run("sin archivo en disco, ReadFileOrEmbedded trae el contenido incrustado de maps.json", () =>
            {
                string rutaInexistente = Path.Combine(TestPaths.Temp, "no_existe_" + System.Guid.NewGuid() + ".json");
                MapsFile mf = Json.ReadFileOrEmbedded<MapsFile>(rutaInexistente, "maps.json");
                T.True(mf != null, "se cargo la copia incrustada");
                T.True(mf.maps != null, "el diccionario de mapas no es null");
                MapMeta dome;
                T.True(mf.maps.TryGetValue("mp_dome", out dome), "mp_dome esta en la copia incrustada");
                T.Eq("Dome", dome.name, "nombre de mp_dome en la copia incrustada");
            });

            T.Run("una ruta de archivo inexistente no devuelve null: cae al recurso incrustado", () =>
            {
                string rutaInexistente = Path.Combine(TestPaths.Temp, "carpeta_que_no_existe_" + System.Guid.NewGuid(), "maps.json");
                MapsFile mf = Json.ReadFileOrEmbedded<MapsFile>(rutaInexistente, "maps.json");
                T.True(mf != null, "no devolvio null pese a que el archivo no existe");
            });

            T.Run("si el archivo de disco existe, gana sobre el recurso incrustado", () =>
            {
                string ruta = Path.Combine(TestPaths.Temp, "maps_disco_" + System.Guid.NewGuid() + ".json");
                try
                {
                    File.WriteAllText(ruta,
                        "{ \"maps\": { \"mp_dome\": { \"name\": \"DomeDeDisco\", \"thumb\": \"dome.gif\" } } }");

                    MapsFile mf = Json.ReadFileOrEmbedded<MapsFile>(ruta, "maps.json");
                    T.True(mf != null, "se cargo el archivo de disco");
                    T.Eq("DomeDeDisco", mf.maps["mp_dome"].name, "el archivo de disco manda sobre el incrustado");
                }
                finally
                {
                    if (File.Exists(ruta)) File.Delete(ruta);
                }
            });

            T.Run("un archivo de disco presente pero mal formado no cae en silencio al incrustado", () =>
            {
                string ruta = Path.Combine(TestPaths.Temp, "maps_corrupto_" + System.Guid.NewGuid() + ".json");
                try
                {
                    File.WriteAllText(ruta, "{ esto no es json valido ][");

                    T.Throws(() => Json.ReadFileOrEmbedded<MapsFile>(ruta, "maps.json"),
                        "un JSON de disco mal formado debe lanzar, no caer en silencio a la copia incrustada");
                }
                finally
                {
                    if (File.Exists(ruta)) File.Delete(ruta);
                }
            });

            T.Run("un archivo de disco presente pero vacio no cae en silencio al incrustado", () =>
            {
                string ruta = Path.Combine(TestPaths.Temp, "maps_vacio_" + System.Guid.NewGuid() + ".json");
                try
                {
                    File.WriteAllText(ruta, "   ");

                    T.Throws(() => Json.ReadFileOrEmbedded<MapsFile>(ruta, "maps.json"),
                        "un archivo de disco vacio debe lanzar, no caer en silencio a la copia incrustada");
                }
                finally
                {
                    if (File.Exists(ruta)) File.Delete(ruta);
                }
            });

            T.Run("pedir un recurso incrustado que no existe devuelve null y no lanza", () =>
            {
                string rutaInexistente = Path.Combine(TestPaths.Temp, "no_existe_" + System.Guid.NewGuid() + ".json");
                MapsFile mf = Json.ReadFileOrEmbedded<MapsFile>(rutaInexistente, "recurso_que_no_existe.json");
                T.True(mf == null, "no hay recurso con ese nombre, debe devolver null");
            });
        }
    }
}
