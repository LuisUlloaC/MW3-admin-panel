using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Mw3AdminPanel.Core
{
    /// <summary>Un jugador conectado, tal y como lo lista el comando `status`.</summary>
    public class PlayerInfo
    {
        public int Num;
        public int Score;
        public int Ping;
        public string Guid = "";
        public string Name = "";
        public string Address = "";
    }

    /// <summary>
    /// Lo que el servidor contesta a `status`: el mapa en curso y quien esta
    /// dentro.
    ///
    /// Es un parser puro: entra texto, sale un objeto. Nada de Win32 aqui,
    /// para poder probarlo con capturas reales sin abrir ninguna ventana
    /// (ver StatusFixtures, que documenta lo medido).
    ///
    /// Formato medido sobre el servidor real:
    ///
    ///   ]status
    ///   map: mp_dome
    ///   num score ping guid                             name            lastmsg address               qport rate
    ///   --- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----
    ///
    /// La linea de guiones declara el ancho de las NUEVE columnas y se lee en
    /// tiempo de ejecucion, sin escribir las posiciones a mano: si el
    /// servidor cambia, el parser lo sigue. num, score, ping, guid, name y
    /// lastmsg se cortan por esa posicion, son estables. guid viene alineado
    /// a la derecha en su hueco, de ahi el recorte de espacios.
    ///
    /// De address en adelante NO se corta por posicion: esa columna se
    /// desborda cuando el servidor mete "(idx: N)" detras de la IP, y el
    /// qport que sigue queda pegado sin separador (medido con qport
    /// negativo, "(idx: 0)-16943", y positivo, "(idx: 0)22752"). Por eso se
    /// busca el patron IP:puerto en el resto de la linea en vez de trocear.
    /// PlayerInfo no guarda qport ni rate, asi que el desborde no afecta al
    /// resultado.
    /// </summary>
    public class ServerStatus
    {
        public string CurrentMap = "";
        public readonly List<PlayerInfo> Players = new List<PlayerInfo>();

        /// <summary>
        /// Si el texto traia la linea de guiones de la tabla de `status`.
        /// Cuando el servidor esta cargando mapa (o la lectura llega antes de
        /// que conteste), la respuesta no trae tabla: aqui queda en falso
        /// para que el que llama sepa distinguirlo de un servidor vacio
        /// (que SI trae tabla, solo que sin filas).
        /// </summary>
        public bool HasTable;

        static readonly Regex AddressPattern =
            new Regex(@"\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}:\d+", RegexOptions.Compiled);

        public static ServerStatus Parse(string consoleText)
        {
            var result = new ServerStatus();
            if (string.IsNullOrEmpty(consoleText)) return result;

            // Solo la respuesta del ultimo sondeo: no leer una tabla vieja
            // que quedo antes en el mismo buffer.
            int last = consoleText.LastIndexOf("]status", StringComparison.Ordinal);
            string text = last >= 0 ? consoleText.Substring(last) : consoleText;

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            int dashRow = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (result.CurrentMap.Length == 0 && line.StartsWith("map:", StringComparison.Ordinal))
                    result.CurrentMap = line.Substring(4).Trim();
                if (IsDashRow(line)) { dashRow = i; break; }
            }
            if (dashRow < 0) return result;

            List<int[]> cols = Columns(lines[dashRow]);
            if (cols.Count < 6) return result;   // num, score, ping, guid, name, lastmsg

            result.HasTable = true;
            for (int i = dashRow + 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Trim().Length == 0) break;
                if (line.StartsWith("]", StringComparison.Ordinal)) break;

                PlayerInfo p = ParseRow(line, cols);
                if (p != null) result.Players.Add(p);
            }
            return result;
        }

        static bool IsDashRow(string line)
        {
            bool sawDash = false;
            foreach (char c in line)
            {
                if (c == '-') sawDash = true;
                else if (c != ' ') return false;
            }
            return sawDash;
        }

        /// <summary>Cada tramo de guiones seguidos es una columna: {inicio, largo}.</summary>
        static List<int[]> Columns(string dashes)
        {
            var cols = new List<int[]>();
            int start = -1;
            for (int i = 0; i <= dashes.Length; i++)
            {
                bool dash = i < dashes.Length && dashes[i] == '-';
                if (dash && start < 0) start = i;
                else if (!dash && start >= 0) { cols.Add(new int[] { start, i - start }); start = -1; }
            }
            return cols;
        }

        static PlayerInfo ParseRow(string line, List<int[]> cols)
        {
            var p = new PlayerInfo();
            p.Num = Number(Slice(line, cols[0]), -1);
            if (p.Num < 0) return null;                  // sin plaza no es una fila de jugador
            p.Score = Number(Slice(line, cols[1]), 0);
            p.Ping = Number(Slice(line, cols[2]), 0);
            p.Guid = Slice(line, cols[3]);
            p.Name = Slice(line, cols[4]);

            // A partir de aqui (address, qport, rate) las columnas se
            // desbordan y ya no son de fiar: se busca el patron IP:puerto
            // en el resto de la linea, empezando donde declara la columna
            // "address" (o justo tras "lastmsg" si el encabezado no llego a
            // declarar tantas columnas).
            int addressStart = cols.Count >= 7 ? cols[6][0] : cols[5][0] + cols[5][1];
            if (addressStart < line.Length)
            {
                Match m = AddressPattern.Match(line, addressStart);
                if (m.Success) p.Address = m.Value;
            }
            return p;
        }

        static string Slice(string line, int[] col)
        {
            int start = col[0];
            if (start >= line.Length) return "";
            int len = Math.Min(col[1], line.Length - start);
            return line.Substring(start, len).Trim();
        }

        static int Number(string s, int fallback)
        {
            int n;
            return int.TryParse(s, out n) ? n : fallback;
        }
    }
}
