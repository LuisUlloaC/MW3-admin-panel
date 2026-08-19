using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class ServerStatusTests
    {
        public static void All()
        {
            T.Section("ServerConsole -- sin ventana enlazada");

            T.Run("una consola recien creada no esta enlazada", () =>
            {
                var c = new ServerConsole();
                T.False(c.IsAttached, "no hay ventana");
            });

            T.Run("sin ventana, leer da vacio y escribir no revienta", () =>
            {
                var c = new ServerConsole();
                T.Eq("", c.ReadAll(), "lectura vacia");
                c.Send("status");             // no debe lanzar
                c.Detach();                   // tampoco
            });

            T.Run("enlazar con null deja la consola suelta", () =>
            {
                var c = new ServerConsole();
                c.Attach(null);
                T.False(c.IsAttached, "sigue sin enlazar");
            });

            T.Section("ServerStatus -- parseo de la salida de status");

            T.Run("saca el mapa actual", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.OnePlayer);
                T.Eq("mp_dome", s.CurrentMap, "mapa actual");
            });

            T.Run("una tabla vacia da cero jugadores y no revienta", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.Empty);
                T.Eq(0, s.Players.Count, "sin jugadores");
                T.Eq("mp_dome", s.CurrentMap, "el mapa se lee igual");
            });

            T.Run("una tabla vacia (Empty) SI trajo la linea de guiones", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.Empty);
                T.True(s.HasTable, "servidor vacio, pero con tabla");
            });

            T.Run("una respuesta sin tabla (servidor cargando mapa) no la marca como tabla", () =>
            {
                ServerStatus s = ServerStatus.Parse("]status\r\nmap: mp_dome\r\n");
                T.False(s.HasTable, "no llego la linea de guiones");
            });

            T.Run("lee un jugador de la captura real (qport negativo pegado)", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.OnePlayer);
                T.Eq(1, s.Players.Count, "un jugador");

                PlayerInfo p = s.Players[0];
                T.Eq(0, p.Num, "plaza");
                T.Eq(0, p.Score, "puntuacion");
                T.Eq(15, p.Ping, "ping");
                T.Eq("0110000134567432", p.Guid, "guid");
                T.Eq("Juan", p.Name, "nombre");
                T.Eq("192.168.1.91:32864", p.Address, "direccion sin el idx ni el qport pegado");
            });

            T.Run("un nombre con espacios se lee entero (qport positivo pegado)", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.NameWithSpace);
                T.Eq(1, s.Players.Count, "un jugador");

                PlayerInfo p = s.Players[0];
                T.Eq("Juan Perez", p.Name, "nombre completo con espacio");
                T.Eq(0, p.Num, "plaza");
                T.Eq(0, p.Score, "puntuacion");
                T.Eq(15, p.Ping, "ping");
                T.Eq("192.168.1.91:32568", p.Address, "direccion");
            });

            T.Run("un nombre recortado a 15 caracteres se lee tal cual llega", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.NameTruncated);
                T.Eq(1, s.Players.Count, "un jugador");

                PlayerInfo p = s.Players[0];
                T.Eq("Juan Perez Gome", p.Name, "nombre recortado por el servidor");
                T.Eq(16, p.Ping, "ping");
                T.Eq("192.168.1.91:31588", p.Address, "direccion");
            });

            T.Run("solo lee la respuesta del ultimo status", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.TwoStatusBlocks);
                T.Eq("mp_dome", s.CurrentMap, "el mapa del ultimo sondeo");
                T.Eq(1, s.Players.Count, "el primer bloque estaba vacio, solo cuenta el ultimo");
                T.Eq("Juan", s.Players[0].Name, "el jugador del ultimo sondeo");
            });

            T.Run("texto que no es una respuesta de status no revienta", () =>
            {
                ServerStatus a = ServerStatus.Parse("");
                T.Eq(0, a.Players.Count, "cadena vacia");
                T.Eq("", a.CurrentMap, "sin mapa");

                ServerStatus b = ServerStatus.Parse("Loading fastfile mp_dome\r\nSpawn server complete.\r\n");
                T.Eq(0, b.Players.Count, "salida normal del arranque");

                ServerStatus c = ServerStatus.Parse("]status\r\nmap: mp_dome\r\n");
                T.Eq("mp_dome", c.CurrentMap, "respuesta cortada a medias");
                T.Eq(0, c.Players.Count, "sin tabla todavia");
            });
        }
    }
}
