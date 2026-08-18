using System.IO;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class TextFileTests
    {
        public static void All()
        {
            T.Section("TextFile -- finales de linea");

            T.Run("detecta LF", () =>
            {
                TextFile tf = TextFile.FromBytes(TextFile.Latin1.GetBytes("a\nb\n"));
                T.Eq(LineEnding.Lf, tf.Ending, "final de linea");
                T.Eq(2, tf.Lines.Length, "numero de lineas");
                T.True(tf.TrailingNewline, "salto final");
            });

            T.Run("detecta CRLF", () =>
            {
                TextFile tf = TextFile.FromBytes(TextFile.Latin1.GetBytes("a\r\nb\r\n"));
                T.Eq(LineEnding.CrLf, tf.Ending, "final de linea");
                T.Eq(2, tf.Lines.Length, "numero de lineas");
                T.True(tf.TrailingNewline, "salto final");
            });

            T.Run("conserva la ausencia de salto final", () =>
            {
                TextFile tf = TextFile.FromBytes(TextFile.Latin1.GetBytes("a\r\nb"));
                T.False(tf.TrailingNewline, "salto final");
                T.Eq(2, tf.Lines.Length, "numero de lineas");
                T.BytesEq(TextFile.Latin1.GetBytes("a\r\nb"), tf.ToBytes(), "ida y vuelta");
            });

            T.Run("archivo vacio", () =>
            {
                TextFile tf = TextFile.FromBytes(new byte[0]);
                T.Eq(0, tf.Lines.Length, "numero de lineas");
                T.Eq(0, tf.ToBytes().Length, "bytes de salida");
            });

            T.Run("solo un salto de linea", () =>
            {
                byte[] raw = TextFile.Latin1.GetBytes("\n");
                TextFile tf = TextFile.FromBytes(raw);
                T.BytesEq(raw, tf.ToBytes(), "ida y vuelta");
            });

            T.Run("reproduce los 256 valores de byte", () =>
            {
                var raw = new byte[256];
                for (int i = 0; i < 256; i++) raw[i] = (byte)i;
                TextFile tf = TextFile.FromBytes(raw);
                T.BytesEq(raw, tf.ToBytes(), "ida y vuelta");
            });

            T.Section("TextFile -- ida y vuelta sobre los archivos reales del juego");

            T.Run("todos los archivos de admin/ vuelven identicos byte a byte", () =>
            {
                TestPaths.RequireGame();
                string[] files = Directory.GetFiles(TestPaths.Admin);
                int checkedCount = 0;
                foreach (string f in files)
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".dsr" && ext != ".dspl" && ext != ".cfg") continue;
                    byte[] original = File.ReadAllBytes(f);
                    byte[] again = TextFile.FromBytes(original).ToBytes();
                    T.BytesEq(original, again, Path.GetFileName(f));
                    checkedCount++;
                }
                T.True(checkedCount >= 24, "se revisaron al menos 24 archivos (fueron " + checkedCount + ")");
            });
        }
    }
}
