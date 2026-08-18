using System.Collections.Generic;

namespace Mw3AdminPanel.Core
{
    /// <summary>Una entrada de rotacion: mapa, receta y peso.</summary>
    public class DsplEntry
    {
        public string Map = "*";        // "mp_dome", o "*" para cualquier mapa
        public string Recipe = "";      // "TDM_default"
        public int Weight = 1;

        public DsplEntry() { }

        public DsplEntry(string map, string recipe, int weight)
        {
            Map = map;
            Recipe = recipe;
            Weight = weight;
        }

        public bool IsAnyMap { get { return Map == "*"; } }

        public override string ToString()
        {
            return Map + "," + Recipe + "," + Weight;
        }
    }

    /// <summary>
    /// Lista de rotacion (.dspl). Una entrada por linea:
    ///
    ///   mp_dome,TDM_default,1
    ///   *,CTF_default,4
    /// </summary>
    public class DsplFile
    {
        public readonly List<DsplEntry> Entries = new List<DsplEntry>();
        public LineEnding Ending = LineEnding.CrLf;
        public bool TrailingNewline = true;

        public static DsplFile Read(string path)
        {
            TextFile tf = TextFile.Read(path);
            var d = new DsplFile();
            d.Ending = tf.Ending;
            d.TrailingNewline = tf.TrailingNewline;

            foreach (string raw in tf.Lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                string[] p = line.Split(',');
                if (p.Length < 2) continue;   // descarta basura tipo "start_map_rotate"

                int w;
                if (p.Length < 3 || !int.TryParse(p[2].Trim(), out w) || w < 1) w = 1;

                d.Entries.Add(new DsplEntry(p[0].Trim(), p[1].Trim(), w));
            }
            return d;
        }

        public void Write(string path)
        {
            var lines = new List<string>();
            foreach (DsplEntry e in Entries) lines.Add(e.ToString());

            var tf = new TextFile();
            tf.Lines = lines.ToArray();
            tf.Ending = Ending;
            tf.TrailingNewline = TrailingNewline;
            tf.Write(path);
        }
    }
}
