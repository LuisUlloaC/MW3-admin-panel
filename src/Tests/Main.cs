using System;

namespace Mw3AdminPanel.Tests
{
    static class TestMain
    {
        static int Main()
        {
            Console.WriteLine("MW3 Admin Panel -- pruebas");
            Console.WriteLine("Juego: " + TestPaths.GameRoot +
                              (TestPaths.GameAvailable ? "  [encontrado]" : "  [NO ENCONTRADO]"));

            TextFileTests.All();
            DsrFileTests.All();
            DsplFileTests.All();

            return T.Report();
        }
    }
}
