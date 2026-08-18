using System;
using System.Collections.Generic;
using System.IO;

namespace Mw3AdminPanel.Tests
{
    /// <summary>Corredor de pruebas minimo. Sin dependencias externas.</summary>
    public static class T
    {
        static readonly List<string> Failures = new List<string>();
        static int _count;
        static int _skipped;

        public static void Section(string title)
        {
            Console.WriteLine();
            Console.WriteLine("== " + title + " ==");
        }

        public static void Run(string name, Action body)
        {
            _count++;
            try
            {
                body();
                Console.WriteLine("  ok    " + name);
            }
            catch (SkipException sx)
            {
                _count--;
                _skipped++;
                Console.WriteLine("  skip  " + name + "  (" + sx.Message + ")");
            }
            catch (Exception ex)
            {
                Console.WriteLine("  FALLO " + name);
                Console.WriteLine("        " + ex.Message);
                Failures.Add(name);
            }
        }

        public class SkipException : Exception
        {
            public SkipException(string why) : base(why) { }
        }

        public static void Skip(string why) { throw new SkipException(why); }

        public static void Eq(object expected, object actual, string what)
        {
            string e = expected == null ? "<null>" : expected.ToString();
            string a = actual == null ? "<null>" : actual.ToString();
            if (e != a)
                throw new Exception(what + ": esperado [" + e + "] pero fue [" + a + "]");
        }

        public static void True(bool cond, string what)
        {
            if (!cond) throw new Exception(what + ": se esperaba verdadero");
        }

        public static void False(bool cond, string what)
        {
            if (cond) throw new Exception(what + ": se esperaba falso");
        }

        public static void Throws(Action body, string what)
        {
            try { body(); }
            catch (Exception) { return; }
            throw new Exception(what + ": se esperaba una excepcion y no hubo ninguna");
        }

        public static void BytesEq(byte[] expected, byte[] actual, string what)
        {
            if (expected.Length != actual.Length)
                throw new Exception(what + ": longitud esperada " + expected.Length +
                                    " pero fue " + actual.Length);
            for (int i = 0; i < expected.Length; i++)
                if (expected[i] != actual[i])
                    throw new Exception(what + ": primer byte distinto en la posicion " + i +
                                        " (esperado " + expected[i] + ", fue " + actual[i] + ")");
        }

        public static int Report()
        {
            Console.WriteLine();
            Console.WriteLine("-----------------------------------------");
            Console.WriteLine(_count + " pruebas   " + Failures.Count + " fallos   " +
                              _skipped + " omitidas");
            if (Failures.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Fallaron:");
                foreach (string f in Failures) Console.WriteLine("  - " + f);
            }
            Console.WriteLine("-----------------------------------------");
            return Failures.Count == 0 ? 0 : 1;
        }
    }

    /// <summary>Rutas al juego real, para las pruebas que leen archivos de verdad.</summary>
    public static class TestPaths
    {
        public static readonly string GameRoot = @"D:\Games\Call of Duty Modern Warfare 3";

        public static string Admin { get { return Path.Combine(GameRoot, "admin"); } }

        public static bool GameAvailable
        {
            get
            {
                return Directory.Exists(Admin) &&
                       File.Exists(Path.Combine(GameRoot, "iw5mp_server.exe"));
            }
        }

        public static void RequireGame()
        {
            if (!GameAvailable) T.Skip("no se encontro el juego en " + GameRoot);
        }

        static string _temp;
        public static string Temp
        {
            get
            {
                if (_temp == null)
                {
                    _temp = Path.Combine(Path.GetTempPath(), "mw3admin_tests");
                    Directory.CreateDirectory(_temp);
                }
                return _temp;
            }
        }
    }
}
