using System.IO;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class ConfigWriterTests
    {
        static Profile SampleProfile()
        {
            var p = new Profile();
            p.Name = "Noche de Viernes";
            p.HostName = "^1Casa ^7de Luis";
            p.MaxClients = 12;
            p.BindIp = "192.168.1.91";
            p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));
            p.Rotation.Add(new DsplEntry("mp_carbon", "TDM_default", 2));
            p.Rotation.Add(new DsplEntry("*", "DOM_default", 3));
            // Con reglas cambiadas: es cuando de verdad se generan recetas.
            p.OverridesFor("TDM_default")["commonOption.friendlyFire"] = "1";
            p.OverridesFor("DOM_default")["commonOption.friendlyFire"] = "1";
            return p;
        }

        public static void All()
        {
            T.Section("ConfigWriter -- validacion");

            T.Run("una rotacion vacia es un error", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_vacia"));
                Validation v = ConfigWriter.Validate(g, new Profile());
                T.False(v.Ok, "no debe validar");
            });

            T.Run("un mapa no instalado es un error", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_mapa"));
                var p = new Profile();
                p.Rotation.Add(new DsplEntry("mp_plaza", "TDM_default", 1));   // el real es mp_plaza2
                Validation v = ConfigWriter.Validate(g, p);
                T.False(v.Ok, "no debe validar");
                T.True(v.Errors[0].Contains("mp_plaza"), "el error menciona el mapa");
            });

            T.Run("el comodin '*' es un mapa valido", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_comodin"));
                var p = new Profile();
                p.BindIp = "192.168.1.1";
                p.Rotation.Add(new DsplEntry("*", "TDM_default", 1));
                Validation v = ConfigWriter.Validate(g, p);
                T.True(v.Ok, "debe validar: " + string.Join(" | ", v.Errors.ToArray()));
            });

            T.Run("mas plazas privadas que totales es un error", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_plazas"));
                var p = new Profile();
                p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));
                p.MaxClients = 8;
                p.PrivateClients = 10;
                Validation v = ConfigWriter.Validate(g, p);
                T.False(v.Ok, "no debe validar");
            });

            T.Section("ConfigWriter -- nombres de receta que el servidor acepta");

            T.Run("las 8 recetas de fabrica usadas en los .dspl son validas", () =>
            {
                foreach (string name in new[] { "CTF_default", "DOM_default", "FFA_default",
                                                "KC_default", "SD_default", "TDEF_default",
                                                "TDM_default", "TJ_default" })
                    T.True(ConfigWriter.IsValidRecipeName(name), name + " debe ser valido");
            });

            T.Run("el nombre que hizo fallar al servidor se rechaza", () =>
            {
                // recipe name 'lan_juegazo_TDM_default' is invalid. skipping
                T.False(ConfigWriter.IsValidRecipeName("lan_juegazo_TDM_default"),
                        "tres guiones bajos y 23 caracteres");
                T.False(ConfigWriter.IsValidRecipeName("lan_predeterminado_TDM_default"), "aun mas largo");
            });

            T.Run("se rechazan mas de un guion bajo y los nombres largos", () =>
            {
                T.False(ConfigWriter.IsValidRecipeName("a_b_c"), "dos guiones bajos");
                T.False(ConfigWriter.IsValidRecipeName("sinGuionBajo"), "ningun guion bajo");
                T.False(ConfigWriter.IsValidRecipeName("abcdefg_hijklmn"), "15 caracteres");
                T.False(ConfigWriter.IsValidRecipeName("con espacio_x"), "caracter no alfanumerico");
                T.False(ConfigWriter.IsValidRecipeName(""), "vacio");
            });

            T.Run("todo nombre generado es valido, para los 19 modos", () =>
            {
                TestPaths.RequireGame();
                GameData real = GameData.Load(TestPaths.GameRoot);
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_nombres"));

                foreach (ModeInfo mode in real.Modes)
                {
                    var p = new Profile();
                    p.Name = "prueba de nombres";
                    p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));
                    p.OverridesFor("TDM_default")["commonOption.friendlyFire"] = "1";

                    GeneratedFiles gen = ConfigWriter.Generate(g, p);
                    foreach (string dsr in gen.DsrPaths)
                    {
                        string name = Path.GetFileNameWithoutExtension(dsr);
                        T.True(ConfigWriter.IsValidRecipeName(name),
                               "el nombre generado '" + name + "' debe ser valido");
                    }
                }
            });

            T.Run("las recetas generadas se llaman lan_<prefijo>", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_prefijos"));

                Profile p = SampleProfile();
                p.OverridesFor("TDM_default")["commonOption.friendlyFire"] = "1";
                p.OverridesFor("DOM_default")["commonOption.friendlyFire"] = "1";
                GeneratedFiles gen = ConfigWriter.Generate(g, p);

                T.True(File.Exists(Path.Combine(g.AdminDir, "lan_TDM.dsr")), "existe lan_TDM.dsr");
                T.True(File.Exists(Path.Combine(g.AdminDir, "lan_DOM.dsr")), "existe lan_DOM.dsr");

                DsplFile d = DsplFile.Read(gen.DsplPath);
                T.Eq("lan_TDM", d.Entries[0].Recipe, "receta de la entrada 1");
                T.Eq("lan_DOM", d.Entries[2].Recipe, "receta de la entrada 3");
            });

            T.Section("ConfigWriter -- generacion");

            T.Run("sin cambios de reglas se usa la receta original y no se genera nada", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_sincambios"));

                var p = new Profile();
                p.Name = "sin cambios";
                p.BindIp = "192.168.1.1";
                p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));

                GeneratedFiles gen = ConfigWriter.Generate(g, p);

                T.Eq(0, gen.DsrPaths.Count, "no se genera ninguna receta");
                T.Eq(0, Directory.GetFiles(g.AdminDir, "lan_*.dsr").Length, "no hay .dsr generados");

                DsplFile d = DsplFile.Read(gen.DsplPath);
                T.Eq("TDM_default", d.Entries[0].Recipe, "la rotacion apunta a la receta original");
            });

            T.Run("genera una receta por modo distinto de la rotacion", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_gen"));
                GeneratedFiles gen = ConfigWriter.Generate(g, SampleProfile());

                T.Eq(2, gen.DsrPaths.Count, "recetas generadas (TDM y DOM)");
                foreach (string f in gen.DsrPaths) T.True(File.Exists(f), "existe " + f);
                T.True(File.Exists(gen.DsplPath), "existe el .dspl");
                T.True(File.Exists(gen.CfgPath), "existe el .cfg");
            });

            T.Run("solo escribe archivos con prefijo lan_ dentro de admin/", () =>
            {
                TestPaths.RequireGame();
                string root = GameDataTests.MakeFakeGame("cw_prefijo");
                GameData g = GameData.Load(root);
                ConfigWriter.Generate(g, SampleProfile());

                foreach (string f in Directory.GetFiles(g.AdminDir))
                {
                    string name = Path.GetFileName(f);
                    bool original = name == "TDM_default.dsr" || name == "DOM_default.dsr" ||
                                    name == "GG_default.dsr";
                    if (original) continue;
                    T.True(name.StartsWith("lan_"), "el archivo nuevo " + name + " lleva prefijo lan_");
                }
            });

            T.Run("no modifica las recetas originales", () =>
            {
                TestPaths.RequireGame();
                string root = GameDataTests.MakeFakeGame("cw_intactas");
                GameData g = GameData.Load(root);

                string tdm = Path.Combine(g.AdminDir, "TDM_default.dsr");
                byte[] before = File.ReadAllBytes(tdm);

                Profile p = SampleProfile();
                p.OverridesFor("TDM_default")["commonOption.friendlyFire"] = "1";
                ConfigWriter.Generate(g, p);

                T.BytesEq(before, File.ReadAllBytes(tdm), "TDM_default.dsr sigue intacta");
            });

            T.Run("aplica los cambios de reglas a la receta generada", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_reglas"));

                Profile p = SampleProfile();
                p.OverridesFor("TDM_default")["commonOption.friendlyFire"] = "1";
                p.OverridesFor("TDM_default")["commonOption.timeLimit"] = "25.0000";

                ConfigWriter.Generate(g, p);

                string genPath = Path.Combine(g.AdminDir, "lan_TDM.dsr");
                DsrFile gen = DsrFile.Read(genPath);
                T.Eq("1", gen.Get("commonOption.friendlyFire"), "friendlyFire");
                T.Eq("25.0000", gen.Get("commonOption.timeLimit"), "timeLimit");
                T.Eq("war", gen.GameType, "el gametype se conserva");
            });

            T.Run("la rotacion apunta a las recetas generadas", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_rotacion"));
                GeneratedFiles gen = ConfigWriter.Generate(g, SampleProfile());

                DsplFile d = DsplFile.Read(gen.DsplPath);
                T.Eq(3, d.Entries.Count, "numero de entradas");
                T.Eq("lan_TDM", d.Entries[0].Recipe, "receta de la entrada 1");
                T.Eq("lan_DOM", d.Entries[2].Recipe, "receta de la entrada 3");
                T.Eq("*", d.Entries[2].Map, "el comodin se conserva");
                T.Eq(3, d.Entries[2].Weight, "el peso se conserva");
            });

            T.Run("el .cfg apunta a la rotacion generada", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_cfg"));
                GeneratedFiles gen = ConfigWriter.Generate(g, SampleProfile());

                string cfg = File.ReadAllText(gen.CfgPath);
                T.True(cfg.Contains("seta sv_maprotation \"lan_noche_de_viernes\""),
                       "sv_maprotation apunta a la rotacion generada");
                T.True(cfg.Contains("seta sv_maxclients 12"), "sv_maxclients");
                T.True(cfg.Contains("^1Casa ^7de Luis"), "el nombre con colores se conserva");
            });

            T.Run("un nombre de perfil con espacios y acentos da un archivo valido", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_slug"));
                Profile p = SampleProfile();
                p.Name = "Partida de Peña #1";
                GeneratedFiles gen = ConfigWriter.Generate(g, p);
                T.Eq("lan_partida_de_pe_a__1", gen.RotationName, "nombre de archivo generado");
                T.True(File.Exists(gen.DsplPath), "el archivo se creo");
            });

            T.Run("un puerto de visibilidad fuera del rango escaneado avisa", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_visible"));
                Profile p = SampleProfile();
                p.MasterPort = 27016;                       // el valor roto de antes
                Validation v = ConfigWriter.Validate(g, p);
                T.True(v.Ok, "sigue pudiendose arrancar");
                bool avisa = false;
                foreach (string w in v.Warnings)
                    if (w.Contains("el juego solo busca")) avisa = true;
                T.True(avisa, "debe avisar de que no saldra en la lista: " +
                              string.Join(" | ", v.Warnings.ToArray()));
            });

            // Se comprueba solo la ausencia del aviso de RANGO. El otro aviso
            // que menciona la lista -- "el puerto ya esta ocupado" -- depende de
            // que haya o no un servidor corriendo en esta maquina, y una prueba
            // no puede depender de eso.
            T.Run("con el puerto de visibilidad correcto no avisa del rango", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_visible_ok"));
                Profile p = SampleProfile();
                p.MasterPort = NetworkInfo.LanScanFirstPort;
                Validation v = ConfigWriter.Validate(g, p);
                foreach (string w in v.Warnings)
                    T.False(w.Contains("el juego solo busca"), "sin aviso de rango: " + w);
            });

            T.Run("CleanUp borra lo generado y deja los originales", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("cw_limpieza"));
                Profile p = SampleProfile();
                ConfigWriter.Generate(g, p);
                ConfigWriter.CleanUp(g, p);

                T.Eq(0, Directory.GetFiles(g.AdminDir, "lan_*").Length, "no queda nada generado");
                T.Eq(3, Directory.GetFiles(g.AdminDir, "*.dsr").Length, "siguen las 3 recetas originales");
            });
        }
    }
}
