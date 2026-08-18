using System;
using System.IO;
using System.Text;

namespace Mw3AdminPanel.Core
{
    public enum LineEnding { Lf, CrLf }

    /// <summary>
    /// Texto plano que recuerda como estaba formateado el archivo original.
    ///
    /// Existe por una razon concreta: en esta instalacion, 16 de los 19 .dsr
    /// usan LF y 3 usan CRLF, y algunos .dspl no terminan en salto de linea.
    /// .NET escribe CRLF por defecto, asi que escribir sin cuidado cambiaria
    /// las 649 lineas de 16 recetas. Aqui se detecta el formato al leer y se
    /// reproduce identico al escribir.
    ///
    /// Se usa Latin-1 porque mapea los 256 valores de byte uno a uno, lo que
    /// garantiza ida y vuelta byte-perfecta para cualquier contenido.
    /// </summary>
    public class TextFile
    {
        public static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        public string[] Lines = new string[0];
        public LineEnding Ending = LineEnding.CrLf;
        public bool TrailingNewline = true;

        public string Separator
        {
            get { return Ending == LineEnding.CrLf ? "\r\n" : "\n"; }
        }

        public static TextFile FromBytes(byte[] raw)
        {
            string content = Latin1.GetString(raw);
            var tf = new TextFile();
            tf.Ending = content.IndexOf("\r\n", StringComparison.Ordinal) >= 0
                ? LineEnding.CrLf
                : LineEnding.Lf;
            tf.TrailingNewline = content.Length > 0 && content[content.Length - 1] == '\n';

            string body = content;
            string sep = tf.Separator;
            if (tf.TrailingNewline)
                body = body.Substring(0, body.Length - sep.Length);

            tf.Lines = body.Length == 0
                ? new string[0]
                : body.Split(new[] { sep }, StringSplitOptions.None);
            return tf;
        }

        public static TextFile Read(string path)
        {
            return FromBytes(File.ReadAllBytes(path));
        }

        public byte[] ToBytes()
        {
            string content = string.Join(Separator, Lines);
            if (TrailingNewline) content += Separator;
            return Latin1.GetBytes(content);
        }

        public void Write(string path)
        {
            File.WriteAllBytes(path, ToBytes());
        }
    }
}
