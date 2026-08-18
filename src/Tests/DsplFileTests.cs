using System.IO;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class DsplFileTests
    {
        public static void All()
        {
            T.Section("DsplFile -- rotaciones");

            T.Run("lee default.dspl", () =>
            {
                TestPaths.RequireGame();
                DsplFile d = DsplFile.Read(Path.Combine(TestPaths.Admin, "default.dspl"));
                T.Eq(16, d.Entries.Count, "numero de entradas");
                T.Eq("mp_interchange", d.Entries[0].Map, "primer mapa");
                T.Eq("FFA_default", d.Entries[0].Recipe, "primera receta");
                T.Eq(1, d.Entries[0].Weight, "primer peso");
            });

            T.Run("lee la entrada comodin '*' de ale.dspl", () =>
            {
                TestPaths.RequireGame();
                DsplFile d = DsplFile.Read(Path.Combine(TestPaths.Admin, "ale.dspl"));
                T.Eq(6, d.Entries.Count, "numero de entradas");
                T.Eq("*", d.Entries[0].Map, "primer mapa");
                T.True(d.Entries[0].IsAnyMap, "se reconoce como comodin");
                T.Eq("TDEF_default", d.Entries[0].Recipe, "primera receta");
                T.Eq(4, d.Entries[0].Weight, "primer peso");
            });

            T.Run("ida y vuelta de las entradas", () =>
            {
                TestPaths.RequireGame();
                string src = Path.Combine(TestPaths.Admin, "ale.dspl");
                DsplFile a = DsplFile.Read(src);

                string tmp = Path.Combine(TestPaths.Temp, "roundtrip.dspl");
                a.Write(tmp);
                DsplFile b = DsplFile.Read(tmp);

                T.Eq(a.Entries.Count, b.Entries.Count, "numero de entradas");
                for (int i = 0; i < a.Entries.Count; i++)
                    T.Eq(a.Entries[i].ToString(), b.Entries[i].ToString(), "entrada " + i);
            });

            T.Run("descarta lineas que no son entradas de rotacion", () =>
            {
                string tmp = Path.Combine(TestPaths.Temp, "basura.dspl");
                File.WriteAllText(tmp, "start_map_rotate\r\nmp_dome,TDM_default,2\r\n\r\n");
                DsplFile d = DsplFile.Read(tmp);
                T.Eq(1, d.Entries.Count, "solo queda la entrada valida");
                T.Eq("mp_dome", d.Entries[0].Map, "mapa");
                T.Eq(2, d.Entries[0].Weight, "peso");
            });

            T.Run("un peso ausente o invalido pasa a 1", () =>
            {
                string tmp = Path.Combine(TestPaths.Temp, "peso.dspl");
                File.WriteAllText(tmp, "mp_dome,TDM_default\r\nmp_carbon,TDM_default,cero\r\n");
                DsplFile d = DsplFile.Read(tmp);
                T.Eq(2, d.Entries.Count, "numero de entradas");
                T.Eq(1, d.Entries[0].Weight, "peso ausente");
                T.Eq(1, d.Entries[1].Weight, "peso invalido");
            });
        }
    }
}
