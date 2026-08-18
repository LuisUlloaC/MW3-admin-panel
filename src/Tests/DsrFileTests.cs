using System.IO;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class DsrFileTests
    {
        static string Dsr(string name)
        {
            return Path.Combine(TestPaths.Admin, name + ".dsr");
        }

        public static void All()
        {
            T.Section("DsrFile -- fidelidad (la prueba que protege la instalacion)");

            T.Run("las 19 recetas vuelven identicas byte a byte", () =>
            {
                TestPaths.RequireGame();
                string[] files = Directory.GetFiles(TestPaths.Admin, "*.dsr");
                T.True(files.Length >= 19, "hay al menos 19 recetas (hay " + files.Length + ")");
                foreach (string f in files)
                {
                    byte[] original = File.ReadAllBytes(f);
                    byte[] again = DsrFile.Read(f).ToBytes();
                    T.BytesEq(original, again, Path.GetFileName(f));
                }
            });

            T.Section("DsrFile -- lectura y esquema");

            T.Run("lee el gametype de cada receta conocida", () =>
            {
                TestPaths.RequireGame();
                T.Eq("war", DsrFile.Read(Dsr("TDM_default")).GameType, "TDM_default");
                T.Eq("dm", DsrFile.Read(Dsr("FFA_default")).GameType, "FFA_default");
                T.Eq("gun", DsrFile.Read(Dsr("GG_default")).GameType, "GG_default");
                T.Eq("infect", DsrFile.Read(Dsr("INF_default")).GameType, "INF_default");
                T.Eq("sd", DsrFile.Read(Dsr("SD_default")).GameType, "SD_default");
            });

            T.Run("clasifica [ 0, 1 ] como casilla", () =>
            {
                TestPaths.RequireGame();
                DsrOption o = DsrFile.Read(Dsr("TDM_default")).Option("commonOption.friendlyFire");
                T.Eq(OptionKind.Toggle, o.Kind, "tipo de control");
            });

            T.Run("clasifica [ 0-30 ] como rango", () =>
            {
                TestPaths.RequireGame();
                DsrOption o = DsrFile.Read(Dsr("TDM_default")).Option("commonOption.timeLimit");
                T.Eq(OptionKind.Range, o.Kind, "tipo de control");
                T.Eq(0d, o.Min, "minimo");
                T.Eq(30d, o.Max, "maximo");
            });

            T.Run("clasifica [ 5, 0-10 ] como rango de 0 a 10", () =>
            {
                TestPaths.RequireGame();
                DsrOption o = DsrFile.Read(Dsr("TDM_default")).Option("commonOption.healthRegen");
                T.Eq(OptionKind.Range, o.Kind, "tipo de control");
                T.Eq(0d, o.Min, "minimo");
                T.Eq(10d, o.Max, "maximo");
            });

            T.Run("clasifica [ 30, 50, 100, 200 ] como desplegable", () =>
            {
                TestPaths.RequireGame();
                DsrOption o = DsrFile.Read(Dsr("TDM_default")).Option("commonOption.maxHealth");
                T.Eq(OptionKind.Choice, o.Kind, "tipo de control");
                T.Eq(4, o.Choices.Count, "numero de opciones");
                T.Eq("30", o.Choices[0], "primera opcion");
                T.Eq("200", o.Choices[3], "ultima opcion");
            });

            T.Run("clasifica [ 0, 1, 2 ] como desplegable, no como casilla", () =>
            {
                TestPaths.RequireGame();
                DsrOption o = DsrFile.Read(Dsr("TDM_default")).Option("commonOption.spectateModeAllowed");
                T.Eq(OptionKind.Choice, o.Kind, "tipo de control");
                T.Eq(3, o.Choices.Count, "numero de opciones");
            });

            T.Run("lee las claves con corchetes de la escalera de Gun Game", () =>
            {
                TestPaths.RequireGame();
                DsrFile d = DsrFile.Read(Dsr("GG_default"));
                DsrOption o = d.Option("gunData.guns.[0]");
                T.True(o != null, "existe gunData.guns.[0]");
                T.Eq(OptionKind.Choice, o.Kind, "tipo de control");
                T.True(o.Choices.Count > 40, "hay mas de 40 armas (hay " + o.Choices.Count + ")");
                T.True(o.Choices.Contains("iw5_acr"), "la lista incluye iw5_acr");
            });

            T.Run("agrupa las opciones por prefijo", () =>
            {
                TestPaths.RequireGame();
                DsrFile d = DsrFile.Read(Dsr("TDM_default"));
                int common = 0;
                foreach (DsrOption o in d.InGroup("commonOption")) common++;
                T.Eq(176, common, "opciones en commonOption");
            });

            T.Section("DsrFile -- escritura de cambio minimo");

            T.Run("cambiar una clave altera exactamente una linea", () =>
            {
                TestPaths.RequireGame();
                string src = Dsr("TDM_default");
                string[] before = File.ReadAllLines(src);

                DsrFile d = DsrFile.Read(src);
                d.Set("commonOption.timeLimit", "20.0000");

                string tmp = Path.Combine(TestPaths.Temp, "minimal.dsr");
                d.Write(tmp);
                string[] after = File.ReadAllLines(tmp);

                T.Eq(before.Length, after.Length, "numero de lineas");
                int diff = 0, whichLine = -1;
                for (int i = 0; i < before.Length; i++)
                    if (before[i] != after[i]) { diff++; whichLine = i; }

                T.Eq(1, diff, "lineas distintas");
                T.True(after[whichLine].Contains("commonOption.timeLimit"),
                       "la linea distinta es la de timeLimit");
                T.True(after[whichLine].Contains("\"20.0000\""), "el valor nuevo esta escrito");
                T.True(after[whichLine].Contains("// [ 0-30 ]"), "el comentario de esquema sigue ahi");
            });

            T.Run("cambiar y volver al valor original deja el archivo identico", () =>
            {
                TestPaths.RequireGame();
                string src = Dsr("DOM_default");
                byte[] original = File.ReadAllBytes(src);

                DsrFile d = DsrFile.Read(src);
                string was = d.Get("commonOption.timeLimit");
                d.Set("commonOption.timeLimit", "7.0000");
                d.Set("commonOption.timeLimit", was);

                T.BytesEq(original, d.ToBytes(), "ida y vuelta tras cambio revertido");
            });

            T.Run("una clave desconocida lanza excepcion en vez de escribir basura", () =>
            {
                TestPaths.RequireGame();
                DsrFile d = DsrFile.Read(Dsr("TDM_default"));
                T.Throws(() => d.Set("commonOption.noExisteEstaClave", "1"), "Set con clave inventada");
            });
        }
    }
}
