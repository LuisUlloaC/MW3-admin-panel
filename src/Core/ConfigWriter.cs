using System;
using System.Collections.Generic;
using System.IO;

namespace Mw3AdminPanel.Core
{
    public class GeneratedFiles
    {
        public string DsplPath;
        public string CfgPath;
        public string RotationName;              // "lan_mi_perfil" (sin extension)
        public readonly List<string> DsrPaths = new List<string>();
    }

    public class Validation
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public bool Ok { get { return Errors.Count == 0; } }
    }

    /// <summary>
    /// Convierte un perfil en los archivos que el servidor sabe leer.
    ///
    /// Nunca toca los archivos originales: todo lo que escribe lleva el
    /// prefijo "lan_" y vive en admin/. Las recetas de fabrica solo se leen,
    /// como plantilla.
    /// </summary>
    public static class ConfigWriter
    {
        public const string Prefix = "lan_";

        public static Validation Validate(GameData game, Profile p)
        {
            var v = new Validation();

            if (p.Rotation.Count == 0)
                v.Errors.Add("La rotacion esta vacia: anade al menos un mapa.");

            foreach (DsplEntry e in p.Rotation)
            {
                if (!game.HasMap(e.Map))
                    v.Errors.Add("El mapa '" + e.Map + "' no esta instalado en zone/.");
                if (game.FindMode(e.Recipe) == null)
                    v.Errors.Add("No existe la receta '" + e.Recipe + "' en admin/.");
            }

            if (p.MaxClients < 1 || p.MaxClients > 18)
                v.Errors.Add("Las plazas deben estar entre 1 y 18 (hay " + p.MaxClients + ").");

            if (p.PrivateClients > p.MaxClients)
                v.Errors.Add("Las plazas privadas no pueden superar el total.");

            if (!File.Exists(game.ServerExe))
                v.Errors.Add("No se encuentra iw5mp_server.exe en " + game.GameRoot);

            if (!Directory.Exists(game.AdminDir))
                v.Errors.Add("No se encuentra la carpeta admin/ en " + game.GameRoot);
            else if (!CanWrite(game.AdminDir))
                v.Errors.Add("No hay permiso de escritura en " + game.AdminDir);

            if (string.IsNullOrEmpty(p.BindIp))
                v.Warnings.Add("No se ha elegido interfaz de red; el servidor escuchara en todas.");

            return v;
        }

        static bool CanWrite(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".mw3admin_probe");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        public static GeneratedFiles Generate(GameData game, Profile p)
        {
            var gen = new GeneratedFiles();
            gen.RotationName = Prefix + p.Slug;

            // Una receta generada por cada modo distinto que aparezca en la
            // rotacion, con los ajustes de ese modo aplicados.
            var recipeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (DsplEntry e in p.Rotation)
            {
                if (recipeMap.ContainsKey(e.Recipe)) continue;

                ModeInfo mode = game.FindMode(e.Recipe);
                if (mode == null)
                    throw new InvalidOperationException("Receta desconocida: " + e.Recipe);

                DsrFile dsr = DsrFile.Read(mode.DsrPath);

                Dictionary<string, string> overrides;
                if (p.RuleOverrides.TryGetValue(e.Recipe, out overrides) && overrides != null)
                {
                    foreach (KeyValuePair<string, string> kv in overrides)
                    {
                        if (!dsr.Has(kv.Key)) continue;   // el .dsr manda
                        dsr.Set(kv.Key, kv.Value);
                    }
                }

                string genName = Prefix + p.Slug + "_" + e.Recipe;
                string genPath = Path.Combine(game.AdminDir, genName + ".dsr");
                dsr.Write(genPath);

                gen.DsrPaths.Add(genPath);
                recipeMap[e.Recipe] = genName;
            }

            // La rotacion apunta a las recetas generadas, no a las de fabrica.
            var dspl = new DsplFile();
            dspl.Ending = LineEnding.CrLf;
            dspl.TrailingNewline = true;
            foreach (DsplEntry e in p.Rotation)
                dspl.Entries.Add(new DsplEntry(e.Map, recipeMap[e.Recipe], e.Weight));

            gen.DsplPath = Path.Combine(game.AdminDir, gen.RotationName + ".dspl");
            dspl.Write(gen.DsplPath);

            gen.CfgPath = Path.Combine(game.AdminDir, gen.RotationName + ".cfg");
            WriteCfg(gen.CfgPath, p, gen.RotationName);

            return gen;
        }

        static void WriteCfg(string path, Profile p, string rotationName)
        {
            var lines = new List<string>
            {
                "// Generado por MW3 Admin Panel -- los cambios a mano se pierden al iniciar.",
                "// Perfil: " + p.Name,
                "",
                "seta sv_hostname \"" + Escape(p.HostName) + "\"",
                "seta sv_maprotation \"" + rotationName + "\"",
                "seta sv_maxclients " + p.MaxClients,
                "seta g_password \"" + Escape(p.Password) + "\"",
                "seta sv_privateClients " + p.PrivateClients,
                "seta sv_privatePassword \"" + Escape(p.PrivatePassword) + "\"",
                "seta rcon_password \"" + Escape(p.RconPassword) + "\"",
                "seta sv_voice " + p.Voice,
                "seta g_allowVote " + p.AllowVote,
                "seta g_deadChat " + p.DeadChat,
                "seta g_inactivity " + p.Inactivity,
                "seta sv_kickBanTime " + p.KickBanTime,
                "seta sv_floodProtect " + p.FloodProtect,
            };

            var tf = new TextFile();
            tf.Lines = lines.ToArray();
            tf.Ending = LineEnding.CrLf;
            tf.TrailingNewline = true;
            tf.Write(path);
        }

        static string Escape(string s)
        {
            return (s ?? "").Replace("\"", "'");
        }

        /// <summary>Borra los archivos generados de un perfil.</summary>
        public static void CleanUp(GameData game, Profile p)
        {
            string pattern = Prefix + p.Slug;
            foreach (string f in Directory.GetFiles(game.AdminDir, pattern + "*"))
            {
                try { File.Delete(f); } catch { }
            }
        }
    }
}
