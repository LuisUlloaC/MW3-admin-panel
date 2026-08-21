using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class RotationOpsTests
    {
        /// <summary>Rotacion mixta: dos modos, pesos distintos, un repetido.</summary>
        static Profile Mixta()
        {
            var p = new Profile();
            p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));
            p.Rotation.Add(new DsplEntry("mp_carbon", "TDM_default", 3));
            p.Rotation.Add(new DsplEntry("mp_seatown", "SD_default", 2));
            p.Rotation.Add(new DsplEntry("mp_dome", "SD_default", 1));
            return p;
        }

        public static void All()
        {
            T.Section("Profile -- operaciones de rotacion");

            T.Run("ContainsMap distingue lo que esta de lo que no", () =>
            {
                Profile p = Mixta();
                T.True(p.ContainsMap("mp_dome"), "mp_dome esta");
                T.False(p.ContainsMap("mp_paris"), "mp_paris no esta");
            });

            T.Run("CountOfMap cuenta las repeticiones", () =>
            {
                Profile p = Mixta();
                T.Eq(2, p.CountOfMap("mp_dome"), "mp_dome esta dos veces");
                T.Eq(1, p.CountOfMap("mp_carbon"), "mp_carbon una vez");
                T.Eq(0, p.CountOfMap("mp_paris"), "mp_paris ninguna");
            });

            T.Run("RecipeOfMap da la receta de la primera entrada", () =>
            {
                Profile p = Mixta();
                T.Eq("TDM_default", p.RecipeOfMap("mp_dome"), "la primera de mp_dome");
                T.Eq("SD_default", p.RecipeOfMap("mp_seatown"), "la de mp_seatown");
                T.Eq(null, p.RecipeOfMap("mp_paris"), "un mapa ausente da null");
            });

            T.Run("AddMap anade al final y no toca las demas", () =>
            {
                Profile p = Mixta();
                p.AddMap("mp_paris", "FFA_default");

                T.Eq(5, p.Rotation.Count, "una entrada mas");
                T.Eq("mp_paris", p.Rotation[4].Map, "va al final");
                T.Eq("FFA_default", p.Rotation[4].Recipe, "con la receta pedida");
                T.Eq(1, p.Rotation[4].Weight, "peso 1");

                T.Eq("mp_dome", p.Rotation[0].Map, "la primera sigue igual");
                T.Eq(3, p.Rotation[1].Weight, "los pesos existentes no se tocan");
                T.Eq("SD_default", p.Rotation[2].Recipe, "los modos existentes no se tocan");
            });

            T.Run("AddMap repetido con la misma receta no duplica", () =>
            {
                Profile p = Mixta();
                p.AddMap("mp_carbon", "TDM_default");
                T.Eq(4, p.Rotation.Count, "sigue habiendo cuatro");
            });

            T.Run("AddMap del mismo mapa con otra receta si anade", () =>
            {
                Profile p = Mixta();
                p.AddMap("mp_carbon", "FFA_default");
                T.Eq(5, p.Rotation.Count, "es una entrada distinta");
                T.Eq(2, p.CountOfMap("mp_carbon"), "mp_carbon ahora dos veces");
            });

            T.Run("RemoveMap quita todas las entradas de ese mapa", () =>
            {
                Profile p = Mixta();
                int quitadas = p.RemoveMap("mp_dome");

                T.Eq(2, quitadas, "quito las dos");
                T.Eq(2, p.Rotation.Count, "quedan dos");
                T.False(p.ContainsMap("mp_dome"), "mp_dome ya no esta");
                T.Eq("mp_carbon", p.Rotation[0].Map, "el orden de las demas se conserva");
                T.Eq("mp_seatown", p.Rotation[1].Map, "el orden de las demas se conserva");
                T.Eq(3, p.Rotation[0].Weight, "y sus pesos");
            });

            T.Run("RemoveMap de algo que no esta no hace nada", () =>
            {
                Profile p = Mixta();
                T.Eq(0, p.RemoveMap("mp_paris"), "no quito nada");
                T.Eq(4, p.Rotation.Count, "la rotacion sigue entera");
            });

            T.Run("SetRecipeForAll cambia el modo conservando orden y pesos", () =>
            {
                Profile p = Mixta();
                p.SetRecipeForAll("DOM_default");

                T.Eq(4, p.Rotation.Count, "mismas entradas");
                foreach (DsplEntry e in p.Rotation)
                    T.Eq("DOM_default", e.Recipe, "todas con el modo nuevo");

                T.Eq("mp_dome", p.Rotation[0].Map, "orden intacto");
                T.Eq("mp_carbon", p.Rotation[1].Map, "orden intacto");
                T.Eq(3, p.Rotation[1].Weight, "pesos intactos");
                T.Eq(2, p.Rotation[2].Weight, "pesos intactos");
            });

            T.Run("los nombres de mapa no distinguen mayusculas", () =>
            {
                Profile p = Mixta();
                T.True(p.ContainsMap("MP_DOME"), "encuentra en mayusculas");
                T.Eq(2, p.RemoveMap("MP_Dome"), "y tambien borra");
            });

            T.Run("ContainsMap(mapa, receta) distingue el mismo mapa con dos recetas", () =>
            {
                Profile p = Mixta();
                T.True(p.ContainsMap("mp_dome", "TDM_default"), "mp_dome esta con TDM");
                T.True(p.ContainsMap("mp_dome", "SD_default"), "mp_dome tambien esta con SD");
                T.False(p.ContainsMap("mp_dome", "FFA_default"), "mp_dome no esta con FFA");
                T.False(p.ContainsMap("mp_paris", "TDM_default"), "mp_paris no esta con ninguna receta");
            });

            T.Run("RemoveMap(mapa, receta) quita solo las de esa receta y deja las otras", () =>
            {
                Profile p = Mixta();
                p.RemoveMap("mp_dome", "TDM_default");

                T.False(p.ContainsMap("mp_dome", "TDM_default"), "la de TDM ya no esta");
                T.True(p.ContainsMap("mp_dome", "SD_default"), "la de SD sigue");
                T.Eq(3, p.Rotation.Count, "solo quito una entrada");
            });

            T.Run("RemoveMap(mapa, receta) de algo que no esta no hace nada", () =>
            {
                Profile p = Mixta();
                p.RemoveMap("mp_dome", "FFA_default");
                T.Eq(4, p.Rotation.Count, "la rotacion sigue entera");

                p.RemoveMap("mp_paris", "TDM_default");
                T.Eq(4, p.Rotation.Count, "sigue entera, el mapa ni siquiera existia");
            });

            T.Run("caso del usuario: marcar el mismo mapa en dos modos no borra el anterior", () =>
            {
                var p = new Profile();
                p.AddMap("mp_dome", "FFA_default");
                p.AddMap("mp_dome", "JUG_default");

                T.True(p.ContainsMap("mp_dome", "FFA_default"), "sigue el de FFA");
                T.True(p.ContainsMap("mp_dome", "JUG_default"), "y esta el de JUG");
                T.Eq(2, p.CountOfMap("mp_dome"), "dos entradas para mp_dome");

                p.RemoveMap("mp_dome", "FFA_default");

                T.False(p.ContainsMap("mp_dome", "FFA_default"), "el de FFA ya no esta");
                T.True(p.ContainsMap("mp_dome", "JUG_default"), "el de JUG sigue intacto");
                T.Eq(1, p.CountOfMap("mp_dome"), "solo queda una entrada");
            });

            T.Run("\"*\" se comporta como un mapa mas en ContainsMap/AddMap/RemoveMap por receta", () =>
            {
                var p = new Profile();
                p.AddMap("*", "TDEF_default");
                p.AddMap("*", "CTF_default");

                T.True(p.ContainsMap("*", "TDEF_default"), "el comodin esta con TDEF");
                T.True(p.ContainsMap("*", "CTF_default"), "y con CTF");
                T.Eq(2, p.CountOfMap("*"), "dos entradas para el comodin");

                p.RemoveMap("*", "TDEF_default");

                T.False(p.ContainsMap("*", "TDEF_default"), "el de TDEF ya no esta");
                T.True(p.ContainsMap("*", "CTF_default"), "el de CTF sigue");
            });

            T.Section("Rotacion -- la mixta sobrevive al arranque");

            T.Run("una rotacion de dos modos con pesos llega entera al .dspl", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("rot_mixta"));

                var p = new Profile();
                p.Name = "mixta";
                p.BindIp = "192.168.1.1";
                p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));
                p.Rotation.Add(new DsplEntry("mp_carbon", "DOM_default", 3));
                p.Rotation.Add(new DsplEntry("mp_dome", "DOM_default", 2));

                GeneratedFiles gen = ConfigWriter.Generate(g, p);
                string[] lines = System.IO.File.ReadAllLines(gen.DsplPath);

                T.Eq(3, lines.Length, "tres entradas en el .dspl");
                T.Eq("mp_dome,TDM_default,1", lines[0], "primera entrada");
                T.Eq("mp_carbon,DOM_default,3", lines[1], "segunda entrada, con su peso");
                T.Eq("mp_dome,DOM_default,2", lines[2], "el mapa repetido con otro modo");
            });
        }
    }
}
