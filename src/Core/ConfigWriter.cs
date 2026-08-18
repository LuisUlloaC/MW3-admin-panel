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

        /// <summary>
        /// El servidor valida los nombres de receta y rechaza los que no
        /// siguen la forma de los originales, con este error:
        ///
        ///   recipe name 'lan_juegazo_TDM_default' is invalid. skipping
        ///   Loaded 0 map entries
        ///   Could not load map rotation. Shutting down
        ///
        /// Las 8 recetas que se usan en los .dspl de fabrica (CTF_default,
        /// DOM_default, FFA_default, KC_default, SD_default, TDEF_default,
        /// TDM_default, TJ_default) comparten dos rasgos: exactamente UN guion
        /// bajo y como mucho 12 caracteres. Los nombres generados aqui
        /// respetan ambos.
        ///
        /// El nombre del .dspl si admite varios guiones bajos: el servidor leyo
        /// "lan_juegazo.dspl" sin problema. La restriccion es solo del nombre
        /// de receta.
        /// </summary>
        public const int MaxRecipeNameLength = 12;

        public static bool IsValidRecipeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Length > MaxRecipeNameLength) return false;

            int underscores = 0;
            foreach (char c in name)
            {
                if (c == '_') underscores++;
                else if (!char.IsLetterOrDigit(c)) return false;
            }
            return underscores == 1;
        }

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

            if (!NetworkInfo.IsLanVisiblePort(p.MasterPort))
                v.Warnings.Add(
                    "El puerto de visibilidad es " + p.MasterPort + ", y el juego solo busca " +
                    "entre " + NetworkInfo.LanScanFirstPort + " y " + NetworkInfo.LanScanLastPort +
                    ". El servidor arrancara bien, pero no saldra en la lista de servidores: " +
                    "solo se podra entrar escribiendo 'connect'.");
            else if (!NetworkInfo.IsUdpPortFree(p.MasterPort))
                v.Warnings.Add(
                    "El puerto de visibilidad " + p.MasterPort + " ya esta ocupado por otro " +
                    "programa. Si no se libera, el servidor no saldra en la lista de servidores.");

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

            // Una receta generada por cada modo distinto de la rotacion, pero
            // SOLO si ese modo tiene reglas cambiadas. Si no se toco nada, se
            // apunta directamente a la receta de fabrica: menos archivos, y el
            // caso normal usa nombres que el servidor ya acepta con seguridad.
            var recipeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (DsplEntry e in p.Rotation)
            {
                if (recipeMap.ContainsKey(e.Recipe)) continue;

                ModeInfo mode = game.FindMode(e.Recipe);
                if (mode == null)
                    throw new InvalidOperationException("Receta desconocida: " + e.Recipe);

                Dictionary<string, string> overrides;
                bool hasChanges = p.RuleOverrides.TryGetValue(e.Recipe, out overrides) &&
                                  overrides != null && overrides.Count > 0;

                if (!hasChanges)
                {
                    recipeMap[e.Recipe] = e.Recipe;
                    continue;
                }

                DsrFile dsr = DsrFile.Read(mode.DsrPath);
                foreach (KeyValuePair<string, string> kv in overrides)
                {
                    if (!dsr.Has(kv.Key)) continue;   // el .dsr manda
                    dsr.Set(kv.Key, kv.Value);
                }

                string genName = MakeRecipeName(e.Recipe, usedNames);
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

        /// <summary>
        /// Nombre de receta generado: "lan_" mas el trozo anterior al primer
        /// guion bajo del original. TDM_default -> lan_TDM. Un solo guion bajo
        /// y bien por debajo de los 12 caracteres, que es lo que el servidor
        /// acepta. Si dos originales coinciden (FFA_default y FFA_sniper), el
        /// segundo lleva un numero: lan_FFA2.
        /// </summary>
        static string MakeRecipeName(string original, HashSet<string> used)
        {
            int underscore = original.IndexOf('_');
            string stem = underscore > 0 ? original.Substring(0, underscore) : original;

            var clean = new System.Text.StringBuilder();
            foreach (char c in stem)
            {
                if (char.IsLetterOrDigit(c) && c < 128) clean.Append(c);
                if (clean.Length == 6) break;
            }
            if (clean.Length == 0) clean.Append("x");

            string baseName = Prefix + clean;
            string name = baseName;
            int n = 2;
            while (used.Contains(name))
            {
                name = baseName + n;
                n++;
            }

            if (!IsValidRecipeName(name))
                throw new InvalidOperationException(
                    "El nombre de receta generado no es valido para el servidor: " + name);

            used.Add(name);
            return name;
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

        /// <summary>
        /// Borra los archivos generados. La rotacion y el .cfg son del perfil;
        /// las recetas generadas se comparten entre perfiles (solo se ejecuta
        /// un servidor a la vez y se regeneran en cada arranque), asi que se
        /// limpian todas.
        /// </summary>
        public static void CleanUp(GameData game, Profile p)
        {
            var targets = new List<string>();
            targets.AddRange(Directory.GetFiles(game.AdminDir, Prefix + p.Slug + ".dspl"));
            targets.AddRange(Directory.GetFiles(game.AdminDir, Prefix + p.Slug + ".cfg"));
            targets.AddRange(Directory.GetFiles(game.AdminDir, Prefix + "*.dsr"));

            foreach (string f in targets)
            {
                try { File.Delete(f); } catch { }
            }
        }

        /// <summary>Borra todo lo generado por la aplicacion, de cualquier perfil.</summary>
        public static int CleanUpAll(GameData game)
        {
            int removed = 0;
            foreach (string f in Directory.GetFiles(game.AdminDir, Prefix + "*"))
            {
                try { File.Delete(f); removed++; } catch { }
            }
            return removed;
        }
    }
}
