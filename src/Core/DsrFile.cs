using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Mw3AdminPanel.Core
{
    public enum OptionKind { Toggle, Range, Choice, Text }

    public class DsrOption
    {
        public string Key;                              // "commonOption.timeLimit"
        public string Group;                            // "commonOption"
        public string Name;                             // "timeLimit"
        public string Value;
        public OptionKind Kind;
        public List<string> Choices = new List<string>();
        public double Min;
        public double Max;
        public int LineIndex;

        public override string ToString() { return Key + " = " + Value; }
    }

    /// <summary>
    /// Una receta de servidor dedicado (.dsr).
    ///
    /// El formato documenta sus propios valores validos en el comentario de
    /// cada linea, asi que la interfaz de Reglas se puede generar leyendo el
    /// archivo, sin listas codificadas en el programa:
    ///
    ///   gameOpt commonOption.friendlyFire "0"    // [ 0, 1 ]
    ///   gameOpt commonOption.timeLimit "10.0000" // [ 0-30 ]
    ///   gameOpt commonOption.maxHealth "100"     // [ 30, 50, 100, 200 ]
    ///
    /// Al escribir solo cambia el texto entre las comillas de las claves
    /// modificadas. Todo lo demas -- orden, comentarios, espaciado y finales
    /// de linea -- se conserva byte a byte.
    /// </summary>
    public class DsrFile
    {
        static readonly Regex LineRx = new Regex(
            "^gameOpt\\s+(?<key>\\S+)\\s+\"(?<val>[^\"]*)\"(?<rest>.*)$",
            RegexOptions.Compiled);

        static readonly Regex SchemaRx = new Regex(
            "//\\s*\\[(?<body>[^\\]]*)\\]",
            RegexOptions.Compiled);

        static readonly Regex RangeRx = new Regex(
            "^(?<lo>\\d+(?:\\.\\d+)?)-(?<hi>\\d+(?:\\.\\d+)?)$",
            RegexOptions.Compiled);

        TextFile _file;
        readonly List<DsrOption> _options = new List<DsrOption>();
        readonly Dictionary<string, DsrOption> _byKey =
            new Dictionary<string, DsrOption>(StringComparer.Ordinal);

        public IList<DsrOption> Options { get { return _options; } }

        public string GameType { get { return Get("gametype"); } }

        public static DsrFile Read(string path)
        {
            var d = new DsrFile();
            d._file = TextFile.Read(path);

            for (int i = 0; i < d._file.Lines.Length; i++)
            {
                Match m = LineRx.Match(d._file.Lines[i]);
                if (!m.Success) continue;

                var o = new DsrOption();
                o.Key = m.Groups["key"].Value;
                o.Value = m.Groups["val"].Value;
                o.LineIndex = i;

                int dot = o.Key.IndexOf('.');
                o.Group = dot < 0 ? "" : o.Key.Substring(0, dot);
                o.Name = dot < 0 ? o.Key : o.Key.Substring(dot + 1);

                ParseSchema(o, m.Groups["rest"].Value);

                d._options.Add(o);
                d._byKey[o.Key] = o;
            }
            return d;
        }

        static void ParseSchema(DsrOption o, string rest)
        {
            Match s = SchemaRx.Match(rest);
            if (!s.Success) { o.Kind = OptionKind.Text; return; }

            var tokens = new List<string>();
            foreach (string t in s.Groups["body"].Value.Split(','))
            {
                string v = t.Trim();
                if (v.Length > 0) tokens.Add(v);
            }

            // Un rango gana sobre cualquier otra lectura: "5, 0-10" es un
            // numerico de 0 a 10 cuyo valor de fabrica es 5.
            foreach (string t in tokens)
            {
                Match r = RangeRx.Match(t);
                if (!r.Success) continue;
                o.Kind = OptionKind.Range;
                o.Min = double.Parse(r.Groups["lo"].Value, CultureInfo.InvariantCulture);
                o.Max = double.Parse(r.Groups["hi"].Value, CultureInfo.InvariantCulture);
                return;
            }

            if (tokens.Count == 2 && tokens.Contains("0") && tokens.Contains("1"))
            {
                o.Kind = OptionKind.Toggle;
                return;
            }

            o.Kind = OptionKind.Choice;
            o.Choices = tokens;
        }

        public bool Has(string key) { return _byKey.ContainsKey(key); }

        public string Get(string key)
        {
            DsrOption o;
            return _byKey.TryGetValue(key, out o) ? o.Value : null;
        }

        public DsrOption Option(string key)
        {
            DsrOption o;
            return _byKey.TryGetValue(key, out o) ? o : null;
        }

        /// <summary>
        /// Cambia el valor de una clave alterando unicamente el texto entre
        /// las comillas de su linea.
        /// </summary>
        public void Set(string key, string value)
        {
            DsrOption o;
            if (!_byKey.TryGetValue(key, out o))
                throw new ArgumentException("clave desconocida en el .dsr: " + key);

            if (o.Value == value) return;

            string line = _file.Lines[o.LineIndex];
            int q1 = line.IndexOf('"');
            int q2 = line.IndexOf('"', q1 + 1);
            _file.Lines[o.LineIndex] =
                line.Substring(0, q1 + 1) + value + line.Substring(q2);
            o.Value = value;
        }

        public IEnumerable<DsrOption> InGroup(string group)
        {
            foreach (DsrOption o in _options)
                if (o.Group == group) yield return o;
        }

        public byte[] ToBytes() { return _file.ToBytes(); }

        public void Write(string path) { _file.Write(path); }
    }
}
