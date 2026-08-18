using System;
using System.Collections.Generic;
using System.IO;

namespace Mw3AdminPanel.Core
{
    public class GameMessage
    {
        public string Text = "";
        public int IntervalSeconds = 60;

        public GameMessage() { }
        public GameMessage(string text, int seconds) { Text = text; IntervalSeconds = seconds; }
    }

    /// <summary>
    /// Mensajes automaticos en partida (CODMW3Massages.ini, leido por
    /// InfinityScript). Formato:
    ///
    ///   [UrKo]
    ///   1=^1Bienvenidos al server|60
    ///
    /// Este es el unico archivo original que la aplicacion escribe en su sitio,
    /// porque InfinityScript lo lee de la raiz del juego. Antes de la primera
    /// escritura se guarda una copia .bak si todavia no existe.
    /// </summary>
    public class MessagesFile
    {
        public string Section = "Server";
        public readonly List<GameMessage> Messages = new List<GameMessage>();

        public static MessagesFile Read(string path)
        {
            var m = new MessagesFile();
            if (!File.Exists(path)) return m;

            foreach (string raw in TextFile.Read(path).Lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    m.Section = line.Substring(1, line.Length - 2);
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq < 0) continue;

                string value = line.Substring(eq + 1);
                int bar = value.LastIndexOf('|');

                int seconds = 60;
                string text = value;
                if (bar >= 0)
                {
                    text = value.Substring(0, bar);
                    int parsed;
                    if (int.TryParse(value.Substring(bar + 1).Trim(), out parsed) && parsed > 0)
                        seconds = parsed;
                }

                m.Messages.Add(new GameMessage(text, seconds));
            }
            return m;
        }

        public void Write(string path)
        {
            BackupOnce(path);

            var lines = new List<string>();
            lines.Add("[" + Section + "]");
            for (int i = 0; i < Messages.Count; i++)
            {
                GameMessage g = Messages[i];
                if (string.IsNullOrEmpty(g.Text)) continue;
                lines.Add((i + 1) + "=" + g.Text + "|" + g.IntervalSeconds);
            }

            var tf = new TextFile();
            tf.Lines = lines.ToArray();
            tf.Ending = LineEnding.CrLf;
            tf.TrailingNewline = true;
            tf.Write(path);
        }

        public static void BackupOnce(string path)
        {
            if (!File.Exists(path)) return;
            string bak = path + ".bak";
            if (File.Exists(bak)) return;
            try { File.Copy(path, bak); } catch { }
        }
    }
}
