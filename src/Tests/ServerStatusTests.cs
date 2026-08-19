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
        }
    }
}
