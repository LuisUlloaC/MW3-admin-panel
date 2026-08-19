using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace Mw3AdminPanel.Core
{
    /// <summary>
    /// JSON con el serializador que ya trae .NET Framework, para no depender
    /// de ningun paquete externo.
    /// </summary>
    public static class Json
    {
        static JavaScriptSerializer Ser()
        {
            var s = new JavaScriptSerializer();
            s.MaxJsonLength = 64 * 1024 * 1024;
            return s;
        }

        public static string Write(object value)
        {
            return Indent(Ser().Serialize(value));
        }

        public static T Read<T>(string json)
        {
            return Ser().Deserialize<T>(json);
        }

        public static T ReadFile<T>(string path) where T : class
        {
            if (!File.Exists(path)) return null;
            string text = File.ReadAllText(path, Encoding.UTF8);
            if (text.Trim().Length == 0) return null;
            return Read<T>(text);
        }

        /// <summary>
        /// Lee un JSON de disco y, si no esta, de la copia incrustada en el
        /// ejecutable. El archivo de disco manda: asi se puede corregir un
        /// nombre sin recompilar, y a la vez el .exe suelto funciona solo.
        /// </summary>
        public static T ReadFileOrEmbedded<T>(string path, string resourceName) where T : class
        {
            try
            {
                T fromDisk = ReadFile<T>(path);
                if (fromDisk != null) return fromDisk;
            }
            catch { /* si el archivo de disco esta corrupto probamos con el incrustado */ }

            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (s == null) return null;
                    using (var reader = new StreamReader(s, Encoding.UTF8))
                    {
                        string text = reader.ReadToEnd();
                        if (text.Trim().Length == 0) return null;
                        return Read<T>(text);
                    }
                }
            }
            catch { return null; }
        }

        public static void WriteFile(string path, object value)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, Write(value), new UTF8Encoding(false));
        }

        /// <summary>
        /// JavaScriptSerializer escribe todo en una sola linea. Esto lo separa
        /// para que los archivos de configuracion se puedan leer y editar a mano.
        /// </summary>
        static string Indent(string json)
        {
            var sb = new StringBuilder();
            int depth = 0;
            bool inString = false, escaped = false;

            foreach (char c in json)
            {
                if (inString)
                {
                    sb.Append(c);
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }

                switch (c)
                {
                    case '"':
                        inString = true;
                        sb.Append(c);
                        break;
                    case '{':
                    case '[':
                        depth++;
                        sb.Append(c).Append('\n').Append(' ', depth * 2);
                        break;
                    case '}':
                    case ']':
                        depth--;
                        sb.Append('\n').Append(' ', depth * 2).Append(c);
                        break;
                    case ',':
                        sb.Append(c).Append('\n').Append(' ', depth * 2);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
