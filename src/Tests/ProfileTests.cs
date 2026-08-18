using System.IO;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class ProfileTests
    {
        public static void All()
        {
            T.Section("Profile -- guardado y carga");

            T.Run("un perfil sobrevive a la ida y vuelta por JSON", () =>
            {
                var p = new Profile();
                p.Name = "Prueba";
                p.HostName = "^3Hola";
                p.MaxClients = 10;
                p.NetPort = 27100;
                p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 2));
                p.OverridesFor("TDM_default")["commonOption.friendlyFire"] = "1";

                Profile back = p.Clone();

                T.Eq("Prueba", back.Name, "nombre");
                T.Eq("^3Hola", back.HostName, "nombre del servidor");
                T.Eq(10, back.MaxClients, "plazas");
                T.Eq(27100, back.NetPort, "puerto");
                T.Eq(1, back.Rotation.Count, "entradas de rotacion");
                T.Eq("mp_dome", back.Rotation[0].Map, "mapa");
                T.Eq(2, back.Rotation[0].Weight, "peso");
                T.Eq("1", back.RuleOverrides["TDM_default"]["commonOption.friendlyFire"], "regla");
            });

            T.Run("el nombre de archivo se limpia de caracteres raros", () =>
            {
                var p = new Profile();
                p.Name = "Noche de Peña / 100% Caos!";
                T.Eq("noche_de_pe_a___100__caos", p.Slug, "slug");
            });

            T.Run("un nombre solo de simbolos no da un slug vacio", () =>
            {
                var p = new Profile();
                p.Name = "!!!";
                T.Eq("perfil", p.Slug, "slug de reserva");
            });

            T.Run("el almacen se guarda y se relee", () =>
            {
                string path = Path.Combine(TestPaths.Temp, "profiles_test.json");
                if (File.Exists(path)) File.Delete(path);

                var store = new ProfileStore();
                var p = Profile.Default();
                p.Name = "Uno";
                store.AddOrReplace(p);
                store.Save(path);

                ProfileStore back = ProfileStore.Load(path);
                T.True(back.Find("Uno") != null, "el perfil Uno existe tras releer");
            });

            T.Run("un archivo inexistente da un almacen con el perfil por defecto", () =>
            {
                string path = Path.Combine(TestPaths.Temp, "no_existe_nunca.json");
                if (File.Exists(path)) File.Delete(path);
                ProfileStore s = ProfileStore.Load(path);
                T.Eq(1, s.Profiles.Count, "hay un perfil");
            });

            T.Run("un archivo corrupto no rompe la aplicacion", () =>
            {
                string path = Path.Combine(TestPaths.Temp, "corrupto.json");
                File.WriteAllText(path, "{ esto no es json valido ][");
                ProfileStore s = ProfileStore.Load(path);
                T.True(s.Profiles.Count >= 1, "se recupera con el perfil por defecto");
            });

            T.Run("no se puede quedar sin ningun perfil", () =>
            {
                var s = new ProfileStore();
                s.Profiles.Clear();
                s.Profiles.Add(Profile.Default());
                s.Remove("Predeterminado");
                T.Eq(1, s.Profiles.Count, "siempre queda uno");
            });

            T.Section("Settings -- localizacion del juego");

            T.Run("autodetecta la instalacion", () =>
            {
                TestPaths.RequireGame();
                string found = Settings.AutoDetect();
                T.Eq(TestPaths.GameRoot, found, "ruta detectada");
            });

            T.Run("una ruta guardada invalida se sustituye por la autodetectada", () =>
            {
                TestPaths.RequireGame();
                string path = Path.Combine(TestPaths.Temp, "settings_malo.json");
                Json.WriteFile(path, new Settings { GameRoot = @"Z:\ruta\que\no\existe" });
                Settings s = Settings.Load(path);
                T.Eq(TestPaths.GameRoot, s.GameRoot, "ruta corregida");
            });
        }
    }
}
