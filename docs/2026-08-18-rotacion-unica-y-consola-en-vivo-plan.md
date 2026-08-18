# Rotación única y consola en vivo — Plan de implementación

> **Para agentes:** SUB-SKILL OBLIGATORIA: usar `superpowers:subagent-driven-development`
> (recomendado) o `superpowers:executing-plans` para ejecutar este plan tarea a
> tarea. Los pasos usan casillas (`- [ ]`) para seguimiento.

**Objetivo:** que la rotación de mapas sea una sola cosa compartida por las
pestañas Jugar y Rotación, y que la pestaña Estado muestre el servidor en vivo
—mapa, modo, jugadores— con botones para pasar de mapa, reiniciar y expulsar.

**Arquitectura:** `Profile.Rotation` pasa a ser el único modelo, con operaciones
propias probadas sin interfaz. El control del servidor se hace contra los dos
controles `Edit` de su ventana nativa (`WM_GETTEXT` para leer, `WM_CHAR` para
escribir), separando el transporte Win32 —fino, sin decisiones— del parser de
`status`, que es puro y se prueba con texto capturado del servidor real.

**Stack:** C# 4 sobre .NET Framework 4.0, WinForms, compilado con el `csc.exe`
que trae Windows (`build.bat`). Sin dependencias externas. Corredor de pruebas
propio (`src/Tests/TestRunner.cs`, clase `T`).

**Especificación:** `docs/2026-08-18-rotacion-unica-y-consola-en-vivo-design.md`

## Restricciones globales

- **C# 4 / .NET Framework 4.0.** Nada de interpolación de cadenas (`$"..."`),
  `nameof`, miembros con cuerpo de expresión, ni `async`/`await`. Usar
  `string.Join(sep, array.ToArray())`, no la sobrecarga con `IEnumerable`.
- **Compilar siempre con `build.bat`** (llama a
  `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`). Si `MW3AdminPanel.exe`
  está abierto la compilación falla con `CS0016`: cerrar el panel antes.
- **Comentarios y textos de interfaz en español sin tildes en el código**
  (el resto del repositorio es así; los `.md` sí llevan tildes).
- **Nunca escribir dentro de la carpeta del juego** salvo `admin/lan_*` y
  `CODMW3Massages.ini`, según la sección 4.1 del diseño original.
- **Las pruebas se ejecutan con `bin\MW3AdminPanel.Tests.exe`** y deben terminar
  en `0 fallos`. Cada clase de pruebas nueva se registra en `src/Tests/Main.cs`.
- **Un servidor de pruebas a la vez.** Antes de lanzar uno, comprobar que no hay
  otro `iw5mp_server.exe` vivo: dos servidores se pisan el puerto y escriben en
  el mismo `scripts/games_mp.log`.

---

## Mapa de archivos

| Archivo | Estado | Responsabilidad |
|---|---|---|
| `src/Core/ServerStatus.cs` | nuevo | Parsear la salida de `status`: mapa actual y jugadores. Puro, sin Win32 |
| `src/Core/ServerConsole.cs` | nuevo | Leer y escribir en la ventana del servidor. Transporte, sin lógica |
| `src/Core/Profile.cs` | modificar | Operaciones de rotación (añadir, quitar, consultar, cambiar el modo a todas) |
| `src/Core/ServerRunner.cs` | modificar | Exponer un `ServerConsole` enlazado al proceso lanzado |
| `src/Ui/ServerLauncher.cs` | modificar | Avisar si ya hay otro `iw5mp_server.exe` en marcha |
| `src/Ui/PlayTab.cs` | modificar | Dejar de destruir la rotación; marcar y desmarcar operan sobre ella |
| `src/Ui/MapTile.cs` | modificar | Pintar el modo real de la entrada y el `xN` de las repetidas |
| `src/Ui/ConsoleTab.cs` | modificar | Vista en vivo: cabecera, tabla de jugadores y botones de control |
| `src/Ui/MainForm.cs` | modificar | Avisar a la pestaña Estado de si está a la vista; salto a Rotación |
| `src/Tests/ServerStatusTests.cs` | nuevo | Pruebas del parser, con texto capturado del servidor real |
| `src/Tests/RotationOpsTests.cs` | nuevo | Pruebas de las operaciones de rotación |
| `src/Tests/Main.cs` | modificar | Registrar las dos clases de pruebas nuevas |

---

## Tarea 1: Capturar la salida real de `status` con jugadores dentro

Esta tarea no escribe código de producción: produce el texto contra el que se
escribe el parser. La sección 9 de la especificación la marca como el primer
riesgo, porque la cabecera de `status` está medida pero **una fila con jugador
dentro no**. Escribir el parser contra una fila inventada es exactamente el error
que este plan evita.

**Archivos:**
- Crear: `src/Tests/StatusFixtures.cs`

**Interfaces:**
- Produce: `Mw3AdminPanel.Tests.StatusFixtures.Empty` y
  `Mw3AdminPanel.Tests.StatusFixtures.TwoPlayers`, dos constantes `const string`
  con la salida literal del servidor. La tarea 2 las consume.

- [ ] **Paso 1: Comprobar que no hay ningún servidor en marcha**

```powershell
Get-Process -Name iw5mp_server -ErrorAction SilentlyContinue
```

Esperado: sin salida. Si hay alguno, detenerlo antes (es de una sesión anterior).

- [ ] **Paso 2: Levantar un servidor de pruebas en puertos apartados**

```powershell
$root = "D:\Games\Call of Duty Modern Warfare 3"
$a = '+set dedicated 1 +set net_ip 192.168.1.91 +set net_port 27035 ' +
     '+set net_queryPort 27034 +set net_authPort 8767 +set net_masterServerPort 27026 ' +
     '+set sv_config "lan_juegazo.cfg" +start_map_rotate'
Start-Process -FilePath "$root\iw5mp_server.exe" -ArgumentList $a -WorkingDirectory $root
```

Esperado: se abre la ventana `Call of Duty®: Modern Warfare® 3 Dedicated Server`
y, tras unos 20 s, termina en `Spawn server (..., ...) complete.`

- [ ] **Paso 3: Pedir a dos personas que entren**

En la consola del juego de cada una: `connect 192.168.1.91:27035`.
Con una sola persona vale, pero dos dan una segunda fila y detectan errores de
columnas que una sola no ve. Si alguien puede poner un nombre con espacio o con
código de color (`^1Juan Perez`), mejor: es el caso que rompe los parsers.

- [ ] **Paso 4: Ejecutar `status` y volcar el buffer de la consola**

Guardar este script como `captura.ps1` en el directorio temporal y ejecutarlo:

```powershell
Add-Type @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public class Cap {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Auto)] public static extern int SendMessage(IntPtr h, int m, int w, StringBuilder l);
  [DllImport("user32.dll")] public static extern int SendMessage(IntPtr h, int m, int w, int l);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, int w, int l);
  public static IntPtr Child(IntPtr p, int id) { IntPtr f = IntPtr.Zero;
    EnumChildWindows(p, (h,l) => { if (GetDlgCtrlID(h)==id) { f=h; return false; } return true; }, IntPtr.Zero);
    return f; }
  public static string GetText(IntPtr h) { int n = SendMessage(h, 0x000E, 0, 0);
    if (n <= 0) return ""; var sb = new StringBuilder(n+2); SendMessage(h, 0x000D, sb.Capacity, sb);
    return sb.ToString(); }
  public static void Type(IntPtr i, string c) {
    foreach (char ch in c) PostMessage(i, 0x0102, (int)ch, 0);
    PostMessage(i, 0x0102, 13, 0); }
}
'@
$p = Get-Process -Name iw5mp_server
$p.Refresh()
$out = [Cap]::Child($p.MainWindowHandle, 100)
$in  = [Cap]::Child($p.MainWindowHandle, 101)
[Cap]::Type($in, "status")
Start-Sleep -Seconds 2
[Cap]::GetText($out) | Out-File -FilePath "$env:TEMP\status_capturado.txt" -Encoding utf8
Get-Content "$env:TEMP\status_capturado.txt" -Tail 20
```

Esperado: las últimas líneas muestran `]status`, `map: mp_...`, la cabecera de
columnas, la línea de guiones, y **una fila por jugador conectado**.

- [ ] **Paso 5: Repetir con el servidor vacío**

Pedir a todos que salgan y volver a ejecutar el script. Guardar esa segunda
salida: es el caso "tabla sin filas", que el parser tiene que resolver
devolviendo lista vacía y no reventando.

- [ ] **Paso 6: Escribir el archivo de fixtures con el texto literal**

Copiar los dos volcados **tal cual**, sin recortar espacios ni realinear nada:
el ancho de las columnas es justo lo que el parser va a deducir.

```csharp
namespace Mw3AdminPanel.Tests
{
    /// <summary>
    /// Salida literal de `status` capturada del iw5mp_server.exe real
    /// (TeknoMW3 2.7.0.1) el 2026-08-18. No realinear ni "limpiar": el ancho
    /// exacto de las columnas es lo que el parser deduce de la linea de
    /// guiones. Si algun dia cambia la compilacion, se recaptura.
    /// </summary>
    public static class StatusFixtures
    {
        public const string Empty =
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n";

        // PEGAR AQUI el volcado del paso 4, una linea por cadena, terminadas
        // en \r\n, respetando cada espacio.
        public const string TwoPlayers =
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n";
    }
}
```

- [ ] **Paso 7: Comprobar que compila y detener el servidor de pruebas**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
Get-Process -Name iw5mp_server -ErrorAction SilentlyContinue | Stop-Process -Force
```

Esperado: `COMPILACION OK` y ningún servidor vivo.

- [ ] **Paso 8: Commit**

```bash
git add src/Tests/StatusFixtures.cs
git commit -m "test: salida real de status capturada del servidor"
```

---

## Tarea 2: `ServerStatus` — parsear el mapa actual y los jugadores

**Archivos:**
- Crear: `src/Core/ServerStatus.cs`
- Crear: `src/Tests/ServerStatusTests.cs`
- Modificar: `src/Tests/Main.cs` (registrar la clase de pruebas)

**Interfaces:**
- Consume: `StatusFixtures.Empty` y `StatusFixtures.TwoPlayers` (tarea 1).
- Produce:
  - `Mw3AdminPanel.Core.PlayerInfo` con campos públicos
    `int Num`, `int Score`, `int Ping`, `string Guid`, `string Name`, `string Address`.
  - `Mw3AdminPanel.Core.ServerStatus` con `string CurrentMap`,
    `List<PlayerInfo> Players` y `static ServerStatus Parse(string consoleText)`.
    Nunca lanza excepción y nunca devuelve `null`.

**Cómo se parsea, exactamente.** Del buffer se toma lo que hay **tras el último**
`]status`, para no leer la respuesta de un sondeo anterior. De ahí:

1. La línea que empieza por `map: ` da `CurrentMap`.
2. La línea de guiones (solo `-` y espacios) declara el ancho de las cuatro
   primeras columnas: `num`, `score`, `ping`, `guid`.
3. Cada línea siguiente, hasta una vacía o una que empiece por `]`, es un
   jugador. `num`, `score`, `ping` y `guid` se recortan por esas columnas.
4. **El resto de la línea se parte por la derecha**, no por la izquierda: los
   cuatro últimos campos son `rate`, `qport`, `address` y `lastmsg`, y **todo lo
   que queda delante es el nombre**. Así un nombre con espacios —`^1Juan Perez`—
   no descoloca nada, que es justo lo que rompería partir por la izquierda.

- [ ] **Paso 1: Escribir las pruebas que fallan**

Crear `src/Tests/ServerStatusTests.cs`:

```csharp
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class ServerStatusTests
    {
        public static void All()
        {
            T.Section("ServerStatus -- parseo de la salida de status");

            T.Run("saca el mapa actual", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.TwoPlayers);
                T.Eq("mp_dome", s.CurrentMap, "mapa actual");
            });

            T.Run("una tabla vacia da cero jugadores y no revienta", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.Empty);
                T.Eq(0, s.Players.Count, "sin jugadores");
                T.Eq("mp_dome", s.CurrentMap, "el mapa se lee igual");
            });

            T.Run("lee los jugadores de la captura real", () =>
            {
                ServerStatus s = ServerStatus.Parse(StatusFixtures.TwoPlayers);
                T.True(s.Players.Count >= 1, "al menos un jugador");

                PlayerInfo p = s.Players[0];
                T.True(p.Num >= 0, "numero de plaza");
                T.True(p.Name.Length > 0, "el nombre no esta vacio");
                T.True(p.Guid.Length > 0, "el guid no esta vacio");
                T.True(p.Address.Contains("."), "la direccion parece una IP: " + p.Address);
            });

            T.Run("un nombre con espacios se lee entero", () =>
            {
                string texto =
                    "]status\r\n" +
                    "map: mp_dome\r\n" +
                    "num score ping guid                             name            lastmsg address               qport rate\r\n" +
                    "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
                    "  0    12   48 0110000134567432                 ^1Juan Perez         50 192.168.1.44:27015    27015 25000\r\n";

                ServerStatus s = ServerStatus.Parse(texto);
                T.Eq(1, s.Players.Count, "un jugador");
                T.Eq("^1Juan Perez", s.Players[0].Name, "nombre completo con espacio");
                T.Eq(0, s.Players[0].Num, "plaza");
                T.Eq(12, s.Players[0].Score, "puntuacion");
                T.Eq(48, s.Players[0].Ping, "ping");
                T.Eq("192.168.1.44:27015", s.Players[0].Address, "direccion");
            });

            T.Run("solo lee la respuesta del ultimo status", () =>
            {
                string texto =
                    "]status\r\n" +
                    "map: mp_carbon\r\n" +
                    "num score ping guid                             name            lastmsg address               qport rate\r\n" +
                    "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
                    "  0    99   10 0110000199999999                 Viejo                 50 192.168.1.9:27015     27015 25000\r\n" +
                    "]status\r\n" +
                    "map: mp_dome\r\n" +
                    "num score ping guid                             name            lastmsg address               qport rate\r\n" +
                    "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
                    "  1     5   30 0110000111111111                 Nuevo                 50 192.168.1.8:27015     27015 25000\r\n";

                ServerStatus s = ServerStatus.Parse(texto);
                T.Eq("mp_dome", s.CurrentMap, "el mapa del ultimo sondeo");
                T.Eq(1, s.Players.Count, "solo los jugadores del ultimo sondeo");
                T.Eq("Nuevo", s.Players[0].Name, "el jugador del ultimo sondeo");
            });

            T.Run("texto que no es una respuesta de status no revienta", () =>
            {
                ServerStatus a = ServerStatus.Parse("");
                T.Eq(0, a.Players.Count, "cadena vacia");
                T.Eq("", a.CurrentMap, "sin mapa");

                ServerStatus b = ServerStatus.Parse("Loading fastfile mp_dome\r\nSpawn server complete.\r\n");
                T.Eq(0, b.Players.Count, "salida normal del arranque");

                ServerStatus c = ServerStatus.Parse("]status\r\nmap: mp_dome\r\n");
                T.Eq("mp_dome", c.CurrentMap, "respuesta cortada a medias");
                T.Eq(0, c.Players.Count, "sin tabla todavia");
            });
        }
    }
}
```

Registrar la clase en `src/Tests/Main.cs`, tras `NetworkInfoTests.All();`:

```csharp
            NetworkInfoTests.All();
            ServerStatusTests.All();
```

- [ ] **Paso 2: Ejecutar y comprobar que falla**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
```

Esperado: FALLA la compilación con `error CS0246: no se encontro el tipo
'ServerStatus'`. Es el fallo correcto: el tipo aún no existe.

- [ ] **Paso 3: Escribir el parser**

Crear `src/Core/ServerStatus.cs`:

```csharp
using System;
using System.Collections.Generic;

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
    /// Es un parser puro: entra texto, sale un objeto. Nada de Win32 aqui, para
    /// poder probarlo con capturas reales sin abrir ninguna ventana (ver
    /// StatusFixtures).
    ///
    /// Formato medido sobre el servidor real:
    ///
    ///   ]status
    ///   map: mp_dome
    ///   num score ping guid                             name            lastmsg address               qport rate
    ///   --- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----
    ///
    /// Las cuatro primeras columnas se recortan por el ancho que declara la
    /// linea de guiones. El resto de la fila se parte POR LA DERECHA (rate,
    /// qport, address, lastmsg) y lo que sobra por delante es el nombre: asi un
    /// nombre con espacios no descoloca las columnas siguientes.
    /// </summary>
    public class ServerStatus
    {
        public string CurrentMap = "";
        public readonly List<PlayerInfo> Players = new List<PlayerInfo>();

        public static ServerStatus Parse(string consoleText)
        {
            var result = new ServerStatus();
            if (string.IsNullOrEmpty(consoleText)) return result;

            // Solo la respuesta del ultimo sondeo.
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
            if (cols.Count < 4) return result;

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
            if (p.Num < 0) return null;                 // sin plaza no es una fila de jugador
            p.Score = Number(Slice(line, cols[1]), 0);
            p.Ping = Number(Slice(line, cols[2]), 0);
            p.Guid = Slice(line, cols[3]);

            int restStart = cols[3][0] + cols[3][1];
            string rest = restStart < line.Length ? line.Substring(restStart) : "";

            string[] tail = rest.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tail.Length >= 4)
            {
                p.Address = tail[tail.Length - 3];
                var name = new List<string>();
                for (int i = 0; i < tail.Length - 4; i++) name.Add(tail[i]);
                p.Name = string.Join(" ", name.ToArray());
            }
            else
            {
                p.Name = rest.Trim();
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
```

- [ ] **Paso 4: Ejecutar las pruebas**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: la sección `ServerStatus -- parseo de la salida de status` con todas en
`ok`, y el total en `0 fallos`.

Si la prueba "lee los jugadores de la captura real" falla, **el fixture manda**:
corregir el parser, nunca el fixture. El fixture es lo único que se midió.

- [ ] **Paso 5: Commit**

```bash
git add src/Core/ServerStatus.cs src/Tests/ServerStatusTests.cs src/Tests/Main.cs
git commit -m "feat: parser de la salida de status del servidor"
```

---

## Tarea 3: `ServerConsole` — leer y escribir en la ventana del servidor

**Archivos:**
- Crear: `src/Core/ServerConsole.cs`
- Modificar: `src/Core/ServerRunner.cs` (exponer y enlazar la consola)

**Interfaces:**
- Consume: `ServerStatus` (tarea 2) no lo usa directamente; el parseo lo hace
  quien llama.
- Produce:
  - `Mw3AdminPanel.Core.ServerConsole` con
    `void Attach(System.Diagnostics.Process p)`, `void Detach()`,
    `bool IsAttached { get; }`, `void Send(string command)`, `string ReadAll()`.
    Ningún método lanza excepción: si la ventana no está, `Send` no hace nada y
    `ReadAll` devuelve `""`.
  - `ServerRunner.Console` (propiedad de solo lectura, tipo `ServerConsole`),
    enlazada en `Start()` y soltada en `Stop()`. Las tareas 8 y 9 la consumen.

**Datos medidos que el código necesita** (sección 3.1 de la especificación):
control de salida `id = 100`, control de entrada `id = 101`,
`WM_GETTEXTLENGTH = 0x000E`, `WM_GETTEXT = 0x000D`, `WM_CHAR = 0x0102`,
Enter = carácter `13`. `WM_SETTEXT` **no funciona** para escribir comandos.

- [ ] **Paso 1: Escribir la prueba que se puede probar sin ventana**

Añadir al final de `src/Tests/ServerStatusTests.cs`, dentro de `All()`:

```csharp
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
```

El transporte real no se prueba automáticamente: necesitaría un servidor vivo y
una ventana. Por eso la clase es fina y sin decisiones — toda la lógica que
puede equivocarse está en `ServerStatus`, que sí se prueba. La comprobación de
que el transporte funciona es la verificación manual de la tarea 9.

- [ ] **Paso 2: Ejecutar y comprobar que falla**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
```

Esperado: `error CS0246: no se encontro el tipo 'ServerConsole'`.

- [ ] **Paso 3: Escribir la clase**

Crear `src/Core/ServerConsole.cs`:

```csharp
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Mw3AdminPanel.Core
{
    /// <summary>
    /// Habla con la ventana nativa de iw5mp_server.exe.
    ///
    /// MEDIDO el 2026-08-18: la ventana tiene dos controles Edit estandar de
    /// Windows, el 100 con todo lo que ha escrito el servidor y el 101 con la
    /// linea de comandos. Al ser estandar se manejan entre procesos sin
    /// inyectar nada:
    ///
    ///   leer     WM_GETTEXTLENGTH + WM_GETTEXT sobre el 100
    ///   escribir WM_CHAR por cada caracter, y un WM_CHAR 13 final, sobre el 101
    ///
    /// WM_SETTEXT NO sirve para escribir: deja el texto en la caja pero la
    /// consola lleva su propio buffer de tecleo y solo ejecuto la primera letra.
    /// Hay que simular las pulsaciones una a una.
    ///
    /// Esta clase es solo transporte, a proposito: no interpreta nada. Lo que
    /// se lee lo entiende ServerStatus, que es puro y si tiene pruebas.
    /// </summary>
    public class ServerConsole
    {
        const int OutputControlId = 100;
        const int InputControlId = 101;
        const int WM_GETTEXT = 0x000D;
        const int WM_GETTEXTLENGTH = 0x000E;
        const int WM_CHAR = 0x0102;
        const int Enter = 13;

        delegate bool EnumProc(IntPtr handle, IntPtr param);

        [DllImport("user32.dll")]
        static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr param);
        [DllImport("user32.dll")]
        static extern int GetDlgCtrlID(IntPtr handle);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern int SendMessage(IntPtr handle, int msg, int wparam, StringBuilder lparam);
        [DllImport("user32.dll")]
        static extern int SendMessage(IntPtr handle, int msg, int wparam, int lparam);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr handle, int msg, int wparam, int lparam);

        Process _proc;

        public void Attach(Process proc) { _proc = proc; }

        public void Detach() { _proc = null; }

        public bool IsAttached
        {
            get { return Window() != IntPtr.Zero; }
        }

        /// <summary>Todo lo que el servidor ha escrito en su consola.</summary>
        public string ReadAll()
        {
            IntPtr output = Control(OutputControlId);
            if (output == IntPtr.Zero) return "";
            try
            {
                int len = SendMessage(output, WM_GETTEXTLENGTH, 0, 0);
                if (len <= 0) return "";
                var sb = new StringBuilder(len + 2);
                SendMessage(output, WM_GETTEXT, sb.Capacity, sb);
                return sb.ToString();
            }
            catch { return ""; }
        }

        /// <summary>Teclea un comando en la linea de comandos y pulsa Enter.</summary>
        public void Send(string command)
        {
            if (string.IsNullOrEmpty(command)) return;
            IntPtr input = Control(InputControlId);
            if (input == IntPtr.Zero) return;
            try
            {
                foreach (char c in command) PostMessage(input, WM_CHAR, (int)c, 0);
                PostMessage(input, WM_CHAR, Enter, 0);
            }
            catch { }
        }

        IntPtr Window()
        {
            try
            {
                if (_proc == null || _proc.HasExited) return IntPtr.Zero;
                _proc.Refresh();
                return _proc.MainWindowHandle;
            }
            catch { return IntPtr.Zero; }
        }

        /// <summary>
        /// Se resuelve en cada llamada en vez de cachearse: es barato y evita
        /// quedarse con un handle muerto si el servidor se reinicia.
        /// </summary>
        IntPtr Control(int id)
        {
            IntPtr parent = Window();
            if (parent == IntPtr.Zero) return IntPtr.Zero;

            IntPtr found = IntPtr.Zero;
            try
            {
                EnumChildWindows(parent, delegate(IntPtr h, IntPtr p)
                {
                    if (GetDlgCtrlID(h) != id) return true;
                    found = h;
                    return false;
                }, IntPtr.Zero);
            }
            catch { return IntPtr.Zero; }
            return found;
        }
    }
}
```

- [ ] **Paso 4: Enlazar la consola desde `ServerRunner`**

En `src/Core/ServerRunner.cs`, añadir el campo junto a `_proc`:

```csharp
        Process _proc;
        readonly object _lock = new object();

        /// <summary>La consola de la ventana del servidor, enlazada mientras corre.</summary>
        public readonly ServerConsole Console = new ServerConsole();
```

En `Start()`, justo después de `lock (_lock) { _proc = proc; }`:

```csharp
            lock (_lock) { _proc = proc; }
            Console.Attach(proc);
            StartedAt = DateTime.Now;
```

En `Stop()`, después del `catch { }` del `Kill`:

```csharp
            catch { }
            Console.Detach();
            Say("Servidor detenido.");
```

Corregir además el comentario de cabecera de la clase, que hoy afirma que no se
puede controlar el servidor. Sustituir el párrafo final por:

```csharp
    /// Por eso no se intenta capturar su salida estandar: se lanza con la
    /// ventana visible. Lo que si funciona es hablar con esa ventana, y de eso
    /// se encarga ServerConsole.
```

- [ ] **Paso 5: Ejecutar las pruebas**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: `COMPILACION OK`, sección `ServerConsole -- sin ventana enlazada` en
`ok`, total en `0 fallos`.

- [ ] **Paso 6: Commit**

```bash
git add src/Core/ServerConsole.cs src/Core/ServerRunner.cs src/Tests/ServerStatusTests.cs
git commit -m "feat: canal de control contra la ventana del servidor"
```

---

## Tarea 4: Avisar si ya hay otro servidor en marcha

Sección 7 de la especificación. Comprobado en la práctica: dos servidores se
pisan el puerto —el segundo se mueve solo del 27017 al 27018 sin avisar— y ambos
escriben en el mismo `scripts/games_mp.log`, con lo que la vista en vivo no
sabría de cuál está hablando.

**Archivos:**
- Modificar: `src/Ui/ServerLauncher.cs`

**Interfaces:**
- Consume: `ServerRunner.IsRunning` (ya existe).
- Produce: nada que consuman otras tareas.

- [ ] **Paso 1: Añadir la comprobación**

En `src/Ui/ServerLauncher.cs`, dentro de `Launch`, justo antes de
`if (!CheckPort(state, owner)) return;`:

```csharp
            if (!CheckNoOtherServer(state, owner)) return;

            if (!CheckPort(state, owner)) return;
```

Y el método nuevo, junto a `CheckPort`:

```csharp
        /// <summary>
        /// Dos servidores a la vez no se llevan bien: pelean por el puerto (el
        /// segundo se mueve solo sin decirlo) y los dos escriben en el mismo
        /// scripts/games_mp.log, asi que la vista en vivo no sabria de cual
        /// habla. Mejor pararlo antes.
        /// </summary>
        static bool CheckNoOtherServer(AppState state, Control owner)
        {
            Process[] others;
            try { others = Process.GetProcessesByName("iw5mp_server"); }
            catch { return true; }

            if (others.Length == 0) return true;

            DialogResult r = MessageBox.Show(owner,
                "Ya hay " + others.Length + " servidor(es) de MW3 en marcha.\n\n" +
                "Dos servidores a la vez se pisan el puerto y se mezclan en el " +
                "registro de partidas.\n\n" +
                "Quieres cerrarlos antes de arrancar este?\n" +
                "(Si eliges No, se arranca igualmente.)",
                "Ya hay un servidor abierto", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);

            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.No) return true;

            foreach (Process p in others)
            {
                try { p.Kill(); p.WaitForExit(4000); }
                catch { }
            }
            return true;
        }
```

Añadir el `using` que falta al principio del archivo:

```csharp
using System;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using Mw3AdminPanel.Core;
```

- [ ] **Paso 2: Compilar**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
```

Esperado: `COMPILACION OK`.

- [ ] **Paso 3: Comprobación manual**

Abrir el panel, arrancar un servidor, y **sin detenerlo** pulsar INICIAR otra vez.
Esperado: sale el aviso con el número de servidores; "Sí" cierra el anterior y
arranca el nuevo; "Cancelar" no arranca nada.

- [ ] **Paso 4: Commit**

```bash
git add src/Ui/ServerLauncher.cs
git commit -m "feat: aviso al levantar un segundo servidor"
```

---

## Tarea 5: Operaciones de rotación en `Profile`

Aquí vive el arreglo del bug. La interfaz de la tarea 6 solo llamará a estos
métodos, que se prueban sin abrir ninguna ventana.

**Archivos:**
- Modificar: `src/Core/Profile.cs`
- Crear: `src/Tests/RotationOpsTests.cs`
- Modificar: `src/Tests/Main.cs`

**Interfaces:**
- Produce, en `Mw3AdminPanel.Core.Profile`:
  - `bool ContainsMap(string map)`
  - `int CountOfMap(string map)`
  - `string RecipeOfMap(string map)` — la receta de la **primera** entrada de ese
    mapa, o `null` si no está
  - `void AddMap(string map, string recipe)` — añade `mapa · receta · peso 1`
    al final; si el mapa ya está con esa misma receta, no hace nada
  - `int RemoveMap(string map)` — quita **todas** las entradas de ese mapa y
    devuelve cuántas quitó
  - `void SetRecipeForAll(string recipe)` — cambia la receta de todas las
    entradas conservando orden y pesos

  Las tareas 6 y 7 consumen estos seis métodos.

- [ ] **Paso 1: Escribir las pruebas que fallan**

Crear `src/Tests/RotationOpsTests.cs`:

```csharp
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class RotationOpsTests
    {
        /// <summary>Rotacion mixta: dos modos, pesos distintos, un repetido.</summary>
        static Profile Mixta()
        {
            var p = new Profile();
            p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));
            p.Rotation.Add(new DsplEntry("mp_carbon", "TDM_default", 3));
            p.Rotation.Add(new DsplEntry("mp_seatown", "SD_default", 2));
            p.Rotation.Add(new DsplEntry("mp_dome", "SD_default", 1));
            return p;
        }

        public static void All()
        {
            T.Section("Profile -- operaciones de rotacion");

            T.Run("ContainsMap distingue lo que esta de lo que no", () =>
            {
                Profile p = Mixta();
                T.True(p.ContainsMap("mp_dome"), "mp_dome esta");
                T.False(p.ContainsMap("mp_paris"), "mp_paris no esta");
            });

            T.Run("CountOfMap cuenta las repeticiones", () =>
            {
                Profile p = Mixta();
                T.Eq(2, p.CountOfMap("mp_dome"), "mp_dome esta dos veces");
                T.Eq(1, p.CountOfMap("mp_carbon"), "mp_carbon una vez");
                T.Eq(0, p.CountOfMap("mp_paris"), "mp_paris ninguna");
            });

            T.Run("RecipeOfMap da la receta de la primera entrada", () =>
            {
                Profile p = Mixta();
                T.Eq("TDM_default", p.RecipeOfMap("mp_dome"), "la primera de mp_dome");
                T.Eq("SD_default", p.RecipeOfMap("mp_seatown"), "la de mp_seatown");
                T.Eq(null, p.RecipeOfMap("mp_paris"), "un mapa ausente da null");
            });

            T.Run("AddMap anade al final y no toca las demas", () =>
            {
                Profile p = Mixta();
                p.AddMap("mp_paris", "FFA_default");

                T.Eq(5, p.Rotation.Count, "una entrada mas");
                T.Eq("mp_paris", p.Rotation[4].Map, "va al final");
                T.Eq("FFA_default", p.Rotation[4].Recipe, "con la receta pedida");
                T.Eq(1, p.Rotation[4].Weight, "peso 1");

                T.Eq("mp_dome", p.Rotation[0].Map, "la primera sigue igual");
                T.Eq(3, p.Rotation[1].Weight, "los pesos existentes no se tocan");
                T.Eq("SD_default", p.Rotation[2].Recipe, "los modos existentes no se tocan");
            });

            T.Run("AddMap repetido con la misma receta no duplica", () =>
            {
                Profile p = Mixta();
                p.AddMap("mp_carbon", "TDM_default");
                T.Eq(4, p.Rotation.Count, "sigue habiendo cuatro");
            });

            T.Run("AddMap del mismo mapa con otra receta si anade", () =>
            {
                Profile p = Mixta();
                p.AddMap("mp_carbon", "FFA_default");
                T.Eq(5, p.Rotation.Count, "es una entrada distinta");
                T.Eq(2, p.CountOfMap("mp_carbon"), "mp_carbon ahora dos veces");
            });

            T.Run("RemoveMap quita todas las entradas de ese mapa", () =>
            {
                Profile p = Mixta();
                int quitadas = p.RemoveMap("mp_dome");

                T.Eq(2, quitadas, "quito las dos");
                T.Eq(2, p.Rotation.Count, "quedan dos");
                T.False(p.ContainsMap("mp_dome"), "mp_dome ya no esta");
                T.Eq("mp_carbon", p.Rotation[0].Map, "el orden de las demas se conserva");
                T.Eq("mp_seatown", p.Rotation[1].Map, "el orden de las demas se conserva");
                T.Eq(3, p.Rotation[0].Weight, "y sus pesos");
            });

            T.Run("RemoveMap de algo que no esta no hace nada", () =>
            {
                Profile p = Mixta();
                T.Eq(0, p.RemoveMap("mp_paris"), "no quito nada");
                T.Eq(4, p.Rotation.Count, "la rotacion sigue entera");
            });

            T.Run("SetRecipeForAll cambia el modo conservando orden y pesos", () =>
            {
                Profile p = Mixta();
                p.SetRecipeForAll("DOM_default");

                T.Eq(4, p.Rotation.Count, "mismas entradas");
                foreach (DsplEntry e in p.Rotation)
                    T.Eq("DOM_default", e.Recipe, "todas con el modo nuevo");

                T.Eq("mp_dome", p.Rotation[0].Map, "orden intacto");
                T.Eq("mp_carbon", p.Rotation[1].Map, "orden intacto");
                T.Eq(3, p.Rotation[1].Weight, "pesos intactos");
                T.Eq(2, p.Rotation[2].Weight, "pesos intactos");
            });

            T.Run("los nombres de mapa no distinguen mayusculas", () =>
            {
                Profile p = Mixta();
                T.True(p.ContainsMap("MP_DOME"), "encuentra en mayusculas");
                T.Eq(2, p.RemoveMap("MP_Dome"), "y tambien borra");
            });
        }
    }
}
```

Registrar en `src/Tests/Main.cs`:

```csharp
            ServerStatusTests.All();
            RotationOpsTests.All();
```

- [ ] **Paso 2: Ejecutar y comprobar que falla**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
```

Esperado: `error CS1061: 'Profile' no contiene una definicion para 'ContainsMap'`.

- [ ] **Paso 3: Implementar los seis métodos**

En `src/Core/Profile.cs`, dentro de `class Profile`, tras el método
`OverridesFor` (o al final de la clase):

```csharp
        // ---------- operaciones de rotacion ----------
        //
        // La rotacion del perfil es el UNICO modelo: las pestanas Jugar y
        // Rotacion son dos vistas de esta misma lista. Antes, Jugar la borraba
        // entera y la reconstruia con un solo modo al arrancar, y por eso se
        // perdia lo montado en Rotacion.

        public bool ContainsMap(string map)
        {
            return CountOfMap(map) > 0;
        }

        public int CountOfMap(string map)
        {
            int n = 0;
            foreach (DsplEntry e in Rotation)
                if (string.Equals(e.Map, map, StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        /// <summary>La receta de la primera entrada de ese mapa, o null.</summary>
        public string RecipeOfMap(string map)
        {
            foreach (DsplEntry e in Rotation)
                if (string.Equals(e.Map, map, StringComparison.OrdinalIgnoreCase)) return e.Recipe;
            return null;
        }

        /// <summary>
        /// Anade el mapa al final con peso 1. Si ya esta con esa misma receta no
        /// hace nada; con otra receta si anade, porque un mapa repetido con dos
        /// modos es una rotacion legitima.
        /// </summary>
        public void AddMap(string map, string recipe)
        {
            if (string.IsNullOrEmpty(map) || string.IsNullOrEmpty(recipe)) return;

            foreach (DsplEntry e in Rotation)
            {
                if (string.Equals(e.Map, map, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(e.Recipe, recipe, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            Rotation.Add(new DsplEntry(map, recipe, 1));
        }

        /// <summary>Quita todas las entradas de ese mapa. Devuelve cuantas quito.</summary>
        public int RemoveMap(string map)
        {
            int removed = 0;
            for (int i = Rotation.Count - 1; i >= 0; i--)
            {
                if (!string.Equals(Rotation[i].Map, map, StringComparison.OrdinalIgnoreCase)) continue;
                Rotation.RemoveAt(i);
                removed++;
            }
            return removed;
        }

        /// <summary>Pone la misma receta a todas las entradas, sin tocar orden ni pesos.</summary>
        public void SetRecipeForAll(string recipe)
        {
            if (string.IsNullOrEmpty(recipe)) return;
            foreach (DsplEntry e in Rotation) e.Recipe = recipe;
        }
```

Verificado al escribir el plan: `src/Core/Profile.cs` ya tiene `using System;`
(línea 1), que es lo que necesita `StringComparison`, y `DsplEntry.Recipe`
(`src/Core/DsplFile.cs:9`) es un campo público asignable, que es lo que necesita
`SetRecipeForAll`. No hay que tocar nada de eso.

- [ ] **Paso 4: Ejecutar las pruebas**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: sección `Profile -- operaciones de rotacion` entera en `ok`,
total en `0 fallos`.

- [ ] **Paso 5: Commit**

```bash
git add src/Core/Profile.cs src/Tests/RotationOpsTests.cs src/Tests/Main.cs
git commit -m "feat: operaciones de rotacion sobre el perfil"
```

---

## Tarea 6: `PlayTab` deja de destruir la rotación

El bug que motivó todo el plan. Al terminar esta tarea, montar una rotación en la
pestaña Rotación y pulsar INICIAR en Jugar ya no la pierde.

**Archivos:**
- Modificar: `src/Ui/PlayTab.cs`
- Modificar: `src/Ui/MainForm.cs` (salto a la pestaña Rotación)

**Interfaces:**
- Consume: `Profile.AddMap`, `RemoveMap`, `ContainsMap`, `RecipeOfMap`,
  `SetRecipeForAll` (tarea 5).
- Produce: `PlayTab.EditRotationRequested` (evento `Action`), que `MainForm`
  usa para saltar a la pestaña Rotación. La tarea 7 lo consume para el botón.

- [ ] **Paso 1: Escribir la prueba de no regresión**

Añadir al final de `All()` en `src/Tests/RotationOpsTests.cs`:

```csharp
            T.Section("Rotacion -- la mixta sobrevive al arranque");

            T.Run("una rotacion de dos modos con pesos llega entera al .dspl", () =>
            {
                TestPaths.RequireGame();
                GameData g = GameData.Load(GameDataTests.MakeFakeGame("rot_mixta"));

                var p = new Profile();
                p.Name = "mixta";
                p.BindIp = "192.168.1.1";
                p.Rotation.Add(new DsplEntry("mp_dome", "TDM_default", 1));
                p.Rotation.Add(new DsplEntry("mp_carbon", "DOM_default", 3));
                p.Rotation.Add(new DsplEntry("mp_dome", "DOM_default", 2));

                GeneratedFiles gen = ConfigWriter.Generate(g, p);
                string[] lines = System.IO.File.ReadAllLines(gen.DsplPath);

                T.Eq(3, lines.Length, "tres entradas en el .dspl");
                T.Eq("mp_dome,TDM_default,1", lines[0], "primera entrada");
                T.Eq("mp_carbon,DOM_default,3", lines[1], "segunda entrada, con su peso");
                T.Eq("mp_dome,DOM_default,2", lines[2], "el mapa repetido con otro modo");
            });
```

Verificado al escribir el plan: `GameDataTests.MakeFakeGame`
(`src/Tests/GameDataTests.cs:24-34`) copia las recetas `TDM_default`,
`DOM_default` y `GG_default`, y crea los mapas `mp_dome`, `mp_carbon` y
`mp_village`. La prueba de arriba usa `mp_dome`, `mp_carbon`, `TDM_default` y
`DOM_default`, que están todos.

- [ ] **Paso 2: Ejecutar y ver el estado de partida**

```powershell
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: **pasa**. `ConfigWriter` ya respeta la rotación; quien la destruye es
la interfaz. Esta prueba fija ese contrato para que nadie lo rompa luego.

- [ ] **Paso 3: Quitar el borrado de `ApplyToProfile`**

En `src/Ui/PlayTab.cs`, sustituir el método `ApplyToProfile()` entero por:

```csharp
        /// <summary>
        /// Vuelca al perfil SOLO los cuatro ajustes rapidos. La rotacion ya esta
        /// puesta al dia: se modifica al marcar y desmarcar mapas, no aqui.
        ///
        /// Antes este metodo hacia p.Rotation.Clear() y la reconstruia con el
        /// modo activo, y por eso arrancar desde esta pestana borraba la
        /// rotacion montada en la pestana Rotacion.
        /// </summary>
        public void ApplyToProfile()
        {
            if (_mode == null) return;
            Profile p = _state.Current;

            Dictionary<string, string> ov = p.OverridesFor(_mode.Recipe);
            if (_timeLimit.Enabled && _timeLimit.SelectedItem != null)
                Put(ov, "commonOption.timeLimit", (string)_timeLimit.SelectedItem);
            if (_scoreLimit.Enabled && _scoreLimit.SelectedItem != null)
                Put(ov, "commonOption.scoreLimit", (string)_scoreLimit.SelectedItem);
            Put(ov, "commonOption.allowKillstreaks", _killstreaks.Checked ? "1" : "0");
            Put(ov, "commonOption.hardcoreModeOn", _hardcore.Checked ? "1" : "0");
        }
```

- [ ] **Paso 4: Hacer que marcar y desmarcar operen sobre la rotación**

En `Build()`, sustituir el enganche de las tarjetas:

```csharp
            foreach (MapInfo m in _state.Game.Maps)
            {
                var tile = new MapTile(m);
                tile.Toggled += OnMapToggled;
                _tiles.Add(tile);
                _mapFlow.Controls.Add(tile);
            }
```

Y añadir el manejador, junto a `SetAllMaps`:

```csharp
        void OnMapToggled(MapTile tile)
        {
            if (_loading) return;

            Profile p = _state.Current;
            if (tile.Selected)
            {
                if (_mode == null) { tile.Selected = false; return; }
                p.AddMap(tile.Map.Id, _mode.Recipe);
            }
            else
            {
                p.RemoveMap(tile.Map.Id);
            }

            RefreshTiles();
            UpdateSummary();
            _state.RaiseProfileChanged();
        }
```

Sustituir `SetAllMaps` para que también pase por el modelo:

```csharp
        void SetAllMaps(bool on)
        {
            if (_mode == null) return;
            Profile p = _state.Current;

            if (on)
            {
                foreach (MapTile t in _tiles) p.AddMap(t.Map.Id, _mode.Recipe);
            }
            else
            {
                foreach (MapTile t in _tiles) p.RemoveMap(t.Map.Id);
            }

            RefreshTiles();
            UpdateSummary();
            _state.RaiseProfileChanged();
        }
```

Añadir el método que pinta el estado de las tarjetas desde el perfil:

```csharp
        /// <summary>Las tarjetas son una vista de la rotacion, no su dueno.</summary>
        void RefreshTiles()
        {
            bool was = _loading;
            _loading = true;

            Profile p = _state.Current;
            foreach (MapTile t in _tiles)
            {
                t.Selected = p.ContainsMap(t.Map.Id);
                t.RotationRecipe = p.RecipeOfMap(t.Map.Id);
                t.RotationCount = p.CountOfMap(t.Map.Id);
            }

            _loading = was;
        }
```

`RotationRecipe` y `RotationCount` los añade la tarea 7. **Para que esta tarea
compile por sí sola**, añadir ya las dos propiedades a `src/Ui/MapTile.cs`, junto
a `Selected`, sin usarlas todavía al pintar:

```csharp
        /// <summary>Receta con la que este mapa esta en la rotacion, o null.</summary>
        public string RotationRecipe { get; set; }

        /// <summary>Cuantas veces aparece en la rotacion.</summary>
        public int RotationCount { get; set; }
```

- [ ] **Paso 5: Sustituir `LoadFromProfile` para que no colapse nada**

```csharp
        void LoadFromProfile()
        {
            _loading = true;

            Profile p = _state.Current;

            // El modo activo solo decide que modo sale resaltado y con cual
            // entraran los mapas que se marquen a partir de ahora. No reescribe
            // la rotacion.
            string recipe = p.Rotation.Count > 0 ? p.Rotation[0].Recipe : "TDM_default";
            ModeInfo mode = _state.Game.FindMode(recipe) ??
                            (_state.Game.Modes.Count > 0 ? _state.Game.Modes[0] : null);

            SelectMode(mode);
            RefreshTiles();

            _loading = false;
            UpdateSummary();
            UpdateStartButton();
        }
```

- [ ] **Paso 6: Suscribirse a `ProfileChanged` y añadir el evento de edición**

En el constructor de `PlayTab`, junto a las otras suscripciones:

```csharp
            _state.ProfileSwitched += LoadFromProfile;
            _state.ProfileChanged += OnProfileChanged;
            _state.ServerStateChanged += UpdateStartButton;
```

Y los miembros nuevos:

```csharp
        /// <summary>Pide saltar a la pestana Rotacion. Lo atiende MainForm.</summary>
        public event Action EditRotationRequested;

        void OnProfileChanged()
        {
            // Puede venir de la pestana Rotacion. Si el evento lo disparo esta
            // misma pestana, _loading corta la reentrada.
            if (_loading) return;
            RefreshTiles();
            UpdateSummary();
        }

        void RaiseEditRotation()
        {
            Action h = EditRotationRequested;
            if (h != null) h();
        }
```

- [ ] **Paso 7: Botón "Poner este modo a toda la rotación"**

En `Build()`, en el `mapHeader`, tras el botón `none`:

```csharp
            Button applyMode = Theme.Btn("Poner este modo a todos");
            applyMode.Width = 190;
            applyMode.Location = new Point(264, 0);
            applyMode.Click += (s, e) => ApplyModeToWholeRotation();
            mapHeader.Controls.Add(applyMode);
```

Y el método, junto a `SetAllMaps`:

```csharp
        void ApplyModeToWholeRotation()
        {
            if (_mode == null) return;
            Profile p = _state.Current;
            if (p.Rotation.Count == 0) return;

            p.SetRecipeForAll(_mode.Recipe);
            RefreshTiles();
            UpdateSummary();
            _state.RaiseProfileChanged();
        }
```

- [ ] **Paso 8: Que el resumen cuente la rotación, no las tarjetas**

Sustituir `UpdateSummary`:

```csharp
        void UpdateSummary()
        {
            if (_loading) return;

            Profile p = _state.Current;
            int entries = p.Rotation.Count;

            var modes = new List<string>();
            foreach (DsplEntry e in p.Rotation)
                if (!modes.Contains(e.Recipe)) modes.Add(e.Recipe);

            string modeName = _mode != null ? _mode.DisplayName : "(ninguno)";
            string text = modeName + "  ·  " + entries +
                          (entries == 1 ? " entrada en rotacion" : " entradas en rotacion");
            if (modes.Count > 1) text += "  ·  " + modes.Count + " modos distintos";
            if (entries == 0) text += "   — marca al menos un mapa";

            _summary.Text = text;
            _summary.ForeColor = entries == 0 ? Theme.Danger : Theme.Muted;
        }
```

- [ ] **Paso 9: Atender el salto a Rotación desde `MainForm`**

En `src/Ui/MainForm.cs`, en `BuildTabs()`, tras `_tabs.AddTab("Estado", _console);`:

```csharp
            _play.EditRotationRequested += () => _tabs.SelectedIndex = 1;
```

- [ ] **Paso 10: Ejecutar las pruebas y compilar**

```powershell
Get-Process -Name MW3AdminPanel -ErrorAction SilentlyContinue | Stop-Process -Force
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: `COMPILACION OK` y `0 fallos`.

- [ ] **Paso 11: Comprobación manual — es el bug original**

1. Abrir el panel, ir a **Rotación** y montar tres entradas con **dos modos
   distintos** y pesos distintos.
2. Ir a **Jugar**. Esperado: las tres tarjetas salen marcadas y el resumen dice
   `3 entradas en rotacion · 2 modos distintos`.
3. Pulsar **INICIAR SERVIDOR LAN**.
4. Volver a **Rotación**. **Esperado: las tres entradas siguen ahí, con sus modos
   y sus pesos.** Antes de esta tarea se habrían quedado en tres entradas del
   mismo modo y peso 1.
5. Abrir `D:\Games\Call of Duty Modern Warfare 3\admin\lan_<perfil>.dspl` y
   comprobar que tiene las tres líneas con sus dos modos.
6. En **Jugar**, pulsar un modo distinto en la columna de la izquierda.
   **Esperado: la rotación no cambia** —ni las tarjetas marcadas, ni el resumen—
   porque elegir modo solo decide con cuál entrarán los mapas que se marquen a
   partir de ahora. Es el requisito «cambiar de modo no modifica ninguna entrada
   existente» de la sección 8 de la especificación, que no se puede probar
   automáticamente por vivir en la interfaz.
7. Pulsar **Poner este modo a todos**. Esperado: ahora sí, las tres entradas
   pasan al modo elegido, conservando su orden y sus pesos.

- [ ] **Paso 12: Commit**

```bash
git add src/Ui/PlayTab.cs src/Ui/MapTile.cs src/Ui/MainForm.cs src/Tests/RotationOpsTests.cs
git commit -m "fix: la pestana Jugar ya no borra la rotacion al arrancar"
```

---

## Tarea 7: La rejilla enseña el modo real y la rotación en solo lectura

**Archivos:**
- Modificar: `src/Ui/MapTile.cs` (pintar el modo y el `xN`)
- Modificar: `src/Ui/PlayTab.cs` (lista de rotación bajo la rejilla)

**Interfaces:**
- Consume: `MapTile.RotationRecipe`, `MapTile.RotationCount` (tarea 6),
  `PlayTab.EditRotationRequested` (tarea 6).
- Produce: nada que consuman otras tareas.

- [ ] **Paso 1: Pintar la etiqueta del modo en la tarjeta**

En `src/Ui/MapTile.cs`, dentro de `OnPaint`, justo antes de la línea que dibuja
el borde (`Color border = ...`):

```csharp
            // Etiqueta con el modo REAL de la entrada, no con el modo activo de
            // la pestana: asi una rotacion mixta se lee de un vistazo.
            if (_selected && !string.IsNullOrEmpty(RotationRecipe))
            {
                string tag = ShortRecipe(RotationRecipe);
                if (RotationCount > 1) tag += " x" + RotationCount;

                SizeF size = g.MeasureString(tag, Theme.Bold);
                var box = new Rectangle(4, 4, (int)size.Width + 10, (int)size.Height + 4);

                using (var bg = new SolidBrush(Color.FromArgb(220, 18, 19, 22)))
                    g.FillRectangle(bg, box);
                using (var pen = new Pen(Theme.Accent))
                    g.DrawRectangle(pen, box);
                using (var fg = new SolidBrush(Theme.Accent))
                    g.DrawString(tag, Theme.Bold, fg, box.X + 5, box.Y + 2);
            }
```

Y el ayudante, al final de la clase `MapTile`:

```csharp
        /// <summary>"TDM_default" -> "TDM". Lo que cabe en la esquina.</summary>
        static string ShortRecipe(string recipe)
        {
            int i = recipe.IndexOf('_');
            return i > 0 ? recipe.Substring(0, i) : recipe;
        }
```

Como `RotationRecipe` y `RotationCount` se pintan, sus asignaciones deben
repintar. Sustituir las dos propiedades automáticas por versiones con campo:

```csharp
        string _rotationRecipe;
        int _rotationCount;

        /// <summary>Receta con la que este mapa esta en la rotacion, o null.</summary>
        public string RotationRecipe
        {
            get { return _rotationRecipe; }
            set { if (_rotationRecipe != value) { _rotationRecipe = value; Invalidate(); } }
        }

        /// <summary>Cuantas veces aparece en la rotacion.</summary>
        public int RotationCount
        {
            get { return _rotationCount; }
            set { if (_rotationCount != value) { _rotationCount = value; Invalidate(); } }
        }
```

- [ ] **Paso 2: Lista de rotación en solo lectura bajo la rejilla**

En `src/Ui/PlayTab.cs`, añadir el campo junto a `_summary`:

```csharp
        Label _summary;
        Label _rotationList;
        Button _editRotation;
```

En `Build()`, dentro de la `card` de la zona inferior, tras añadir `_summary`:

```csharp
            _rotationList = Theme.Sub("");
            _rotationList.Location = new Point(14, 84);
            _rotationList.MaximumSize = new Size(620, 0);
            _rotationList.Font = Theme.Mono;
            card.Controls.Add(_rotationList);

            _editRotation = Theme.Btn("Editar rotacion ->");
            _editRotation.Width = 150;
            _editRotation.Click += (s, e) => RaiseEditRotation();
            card.Controls.Add(_editRotation);
```

En el manejador `card.Resize` que ya existe, colocar también el botón:

```csharp
            card.Resize += (s, e) =>
            {
                _startButton.Location = new Point(card.Width - _startButton.Width - 14, 24);
                _editRotation.Location = new Point(card.Width - _editRotation.Width - 14, 68);
            };
```

Subir la altura del panel inferior para que quepa la lista. En `Build()`,
`bottom.Height = 122;` pasa a:

```csharp
            bottom.Height = 150;
```

- [ ] **Paso 3: Rellenar la lista al final de `UpdateSummary`**

Añadir al final del método `UpdateSummary()` de la tarea 6:

```csharp
            _rotationList.Text = RotationOneLiner(p);
        }

        /// <summary>La rotacion en una linea: "1 Dome TDM x1  ·  2 Carbon SD x3".</summary>
        static string RotationOneLiner(Profile p)
        {
            if (p.Rotation.Count == 0) return "";

            var parts = new List<string>();
            int shown = 0;
            foreach (DsplEntry e in p.Rotation)
            {
                if (shown == 6) { parts.Add("y " + (p.Rotation.Count - 6) + " mas"); break; }
                int cut = e.Recipe.IndexOf('_');
                string mode = cut > 0 ? e.Recipe.Substring(0, cut) : e.Recipe;
                parts.Add((shown + 1) + ". " + e.Map + " " + mode + " x" + e.Weight);
                shown++;
            }
            return string.Join("   ", parts.ToArray());
        }
```

- [ ] **Paso 4: Compilar y ejecutar las pruebas**

```powershell
Get-Process -Name MW3AdminPanel -ErrorAction SilentlyContinue | Stop-Process -Force
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: `COMPILACION OK` y `0 fallos`.

- [ ] **Paso 5: Comprobación manual**

Abrir el panel con una rotación mixta ya montada. Esperado: cada tarjeta marcada
lleva su etiqueta de modo (`TDM`, `SD`…), la que está dos veces lleva `x2`, la
línea de abajo resume la rotación en orden, y **Editar rotación →** salta a la
pestaña Rotación.

- [ ] **Paso 6: Commit**

```bash
git add src/Ui/MapTile.cs src/Ui/PlayTab.cs
git commit -m "feat: la rejilla muestra el modo real de cada entrada"
```

---

## Tarea 8: Pestaña Estado — sondeo y cabecera en vivo

**Archivos:**
- Modificar: `src/Ui/ConsoleTab.cs`
- Modificar: `src/Ui/MainForm.cs` (avisar de si la pestaña está a la vista)

**Interfaces:**
- Consume: `ServerRunner.Console` (tarea 3), `ServerStatus.Parse` (tarea 2).
- Produce: `ConsoleTab.SetTabVisible(bool visible)`, que `MainForm` llama al
  cambiar de pestaña. La tarea 9 consume el campo `_status` con el último
  `ServerStatus` leído y el método `RefreshNow()`.

**Por qué dos temporizadores.** Leer justo después de mandar `status` obligaría a
bloquear la interfaz medio segundo cada cinco: se manda en un tick y se lee en
otro. Nada de esperas activas.

- [ ] **Paso 1: Campos nuevos**

En `src/Ui/ConsoleTab.cs`, junto a los campos existentes:

```csharp
        Label _mapLine;
        Timer _poll;        // manda `status` cada 5 s
        Timer _read;        // lee la respuesta 700 ms despues, una sola vez
        ServerStatus _status = new ServerStatus();
        bool _tabVisible;
```

- [ ] **Paso 2: La línea de mapa actual en la cabecera**

En `Build()`, tras añadir `_uptime` a `head`:

```csharp
            _mapLine = Theme.Lbl("");
            _mapLine.Font = Theme.Head;
            _mapLine.ForeColor = Theme.Fg;
            _mapLine.Location = new Point(16, 128);
            head.Controls.Add(_mapLine);
```

Y subir la altura de la cabecera para que quepa:

```csharp
            head.Height = 162;
```

- [ ] **Paso 3: Montar los dos temporizadores**

En el constructor, tras el `_tick` que ya existe:

```csharp
            _poll = new Timer();
            _poll.Interval = 5000;
            _poll.Tick += (s, e) => PollStatus();

            _read = new Timer();
            _read.Interval = 700;
            _read.Tick += (s, e) => ReadStatus();
```

- [ ] **Paso 4: Los métodos de sondeo**

```csharp
        /// <summary>
        /// Manda `status` a la consola del servidor. La respuesta se recoge en
        /// el tick siguiente: leer aqui mismo obligaria a bloquear la interfaz
        /// esperando a que el servidor conteste.
        /// </summary>
        void PollStatus()
        {
            if (!_state.Runner.IsRunning) { StopPolling(); return; }
            if (!_state.Runner.Console.IsAttached) return;

            _state.Runner.Console.Send("status");
            _read.Stop();
            _read.Start();
        }

        void ReadStatus()
        {
            _read.Stop();
            if (!_state.Runner.IsRunning) return;

            string text = _state.Runner.Console.ReadAll();
            if (text.Length == 0) return;

            _status = ServerStatus.Parse(text);
            UpdateLiveView();
        }

        /// <summary>Sondea ya, sin esperar al ciclo. Se usa tras cada comando.</summary>
        public void RefreshNow()
        {
            PollStatus();
        }

        void StartPolling()
        {
            if (!_tabVisible || !_state.Runner.IsRunning) return;
            _poll.Start();
            PollStatus();
        }

        void StopPolling()
        {
            _poll.Stop();
            _read.Stop();
        }

        /// <summary>
        /// Solo se sondea con la pestana a la vista: cada sondeo deja dos lineas
        /// en la consola del servidor, y llenarla durante una partida entera sin
        /// que nadie mire no tiene sentido.
        /// </summary>
        public void SetTabVisible(bool visible)
        {
            _tabVisible = visible;
            if (visible) StartPolling();
            else StopPolling();
        }

        void UpdateLiveView()
        {
            if (!_state.Runner.IsRunning)
            {
                _mapLine.Text = "";
                return;
            }

            string map = _status.CurrentMap.Length > 0 ? _status.CurrentMap : "(cargando)";
            _mapLine.Text = "Mapa: " + map + "   ·   " +
                            _status.Players.Count + " de " + _state.Current.MaxClients + " jugando";
        }
```

- [ ] **Paso 5: Arrancar y parar el sondeo con el servidor**

Al final del método `UpdateState()`, antes de `LayoutHead();`:

```csharp
            if (running) StartPolling();
            else { StopPolling(); _status = new ServerStatus(); }

            UpdateLiveView();
            UpdateUptime();
            LayoutHead();
```

- [ ] **Paso 6: Avisar desde `MainForm` de qué pestaña se ve**

En `src/Ui/MainForm.cs`, en `BuildTabs()`, tras la línea de
`_play.EditRotationRequested`:

```csharp
            // La pestana Estado es la unica que sondea el servidor: que lo haga
            // solo cuando se la esta mirando.
            _tabs.SelectedChanged += i => _console.SetTabVisible(i == 4);
            _console.SetTabVisible(_tabs.SelectedIndex == 4);
```

- [ ] **Paso 7: Quitar el aviso que ya no es cierto**

En `Build()` de `ConsoleTab`, el `Label hint` dice que esta compilación no admite
consola remota. Sustituir su texto por:

```csharp
            Label hint = Theme.Sub("Los comandos se mandan a la ventana del servidor desde aqui. " +
                                   "Para cualquier otro (map mp_dome, say...) abre su consola.");
```

- [ ] **Paso 8: Compilar y comprobar**

```powershell
Get-Process -Name MW3AdminPanel -ErrorAction SilentlyContinue | Stop-Process -Force
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: `COMPILACION OK` y `0 fallos`.

- [ ] **Paso 9: Comprobación manual**

Arrancar un servidor desde el panel y quedarse en la pestaña **Estado**.
Esperado: a los pocos segundos aparece `Mapa: mp_... · 0 de 18 jugando`, y en la
ventana del servidor se ven los `]status` del sondeo. Cambiar a otra pestaña:
los `]status` dejan de aparecer. Volver a Estado: se reanudan.

- [ ] **Paso 10: Commit**

```bash
git add src/Ui/ConsoleTab.cs src/Ui/MainForm.cs
git commit -m "feat: la pestana Estado sondea el servidor y muestra el mapa activo"
```

---

## Tarea 9: Pestaña Estado — tabla de jugadores y botones de control

**Archivos:**
- Modificar: `src/Ui/ConsoleTab.cs`

**Interfaces:**
- Consume: `_status` y `RefreshNow()` (tarea 8), `ServerRunner.Console.Send`
  (tarea 3), `PlayerInfo` (tarea 2).
- Produce: nada que consuman otras tareas.

**Comandos medidos:** `map_rotate` (siguiente mapa, relee el `.dspl` en caliente),
`map_restart` (reinicia el mapa actual), `kick <nombre>` (contesta
`Player "x" is not on the server.` si el nombre no está).

- [ ] **Paso 1: Campos y tabla**

En `src/Ui/ConsoleTab.cs`, junto a los campos:

```csharp
        DataGridView _players;
        Button _nextMap;
        Button _restartMap;
```

En `Build()`, dentro del panel `actions`, tras el botón `_stop`:

```csharp
            _nextMap = Theme.Btn("Siguiente mapa");
            _nextMap.Location = new Point(412, 12);
            _nextMap.Width = 150;
            _nextMap.Height = 32;
            _nextMap.Click += (s, e) => SendCommand("map_rotate", "Pasando al siguiente mapa...");
            actions.Controls.Add(_nextMap);

            _restartMap = Theme.Btn("Reiniciar mapa");
            _restartMap.Location = new Point(572, 12);
            _restartMap.Width = 150;
            _restartMap.Height = 32;
            _restartMap.Click += (s, e) => SendCommand("map_restart", "Reiniciando el mapa...");
            actions.Controls.Add(_restartMap);
```

Mover el `Label hint` para que no se solape: su `Location` pasa a
`new Point(734, 22)` y su `MaximumSize` a `new Size(380, 0)`.

- [ ] **Paso 2: La tabla, encima del registro**

En `Build()`, en el panel `center`, antes de añadir `_log`:

```csharp
            var playersPanel = new Panel();
            playersPanel.Dock = DockStyle.Top;
            playersPanel.Height = 190;
            playersPanel.BackColor = Theme.Bg;

            Label playersTitle = Theme.Sub("Jugadores conectados");
            playersTitle.Dock = DockStyle.Top;
            playersTitle.Height = 20;

            _players = new DataGridView();
            _players.Dock = DockStyle.Fill;
            Theme.StyleGrid(_players);
            _players.AutoGenerateColumns = false;
            _players.AllowUserToAddRows = false;
            _players.AllowUserToDeleteRows = false;
            _players.ReadOnly = true;

            var nameCol = new DataGridViewTextBoxColumn();
            nameCol.Name = "nombre";
            nameCol.HeaderText = "Jugador";
            nameCol.Width = 320;
            _players.Columns.Add(nameCol);

            var scoreCol = new DataGridViewTextBoxColumn();
            scoreCol.Name = "puntos";
            scoreCol.HeaderText = "Puntos";
            scoreCol.Width = 90;
            _players.Columns.Add(scoreCol);

            var pingCol = new DataGridViewTextBoxColumn();
            pingCol.Name = "ping";
            pingCol.HeaderText = "Ping";
            pingCol.Width = 80;
            _players.Columns.Add(pingCol);

            var kickCol = new DataGridViewButtonColumn();
            kickCol.Name = "expulsar";
            kickCol.HeaderText = "";
            kickCol.Text = "Expulsar";
            kickCol.UseColumnTextForButtonValue = true;
            kickCol.Width = 110;
            _players.Columns.Add(kickCol);

            _players.CellClick += OnPlayerCellClick;

            playersPanel.Controls.Add(_players);
            playersPanel.Controls.Add(playersTitle);

            center.Controls.Add(_log);
            center.Controls.Add(playersPanel);
            center.Controls.Add(logTitle);
```

Ojo al orden de `center.Controls.Add`: en WinForms el último añadido con
`Dock = Top` queda arriba del todo. Comprobar visualmente que el título del
registro queda encima del registro y la tabla encima de todo.

- [ ] **Paso 3: Rellenar la tabla y mandar comandos**

```csharp
        /// <summary>
        /// Manda un comando a la consola del servidor y refresca enseguida, para
        /// que la vista no se quede una rueda entera con datos viejos.
        /// </summary>
        void SendCommand(string command, string aviso)
        {
            if (!_state.Runner.IsRunning) return;
            if (!_state.Runner.Console.IsAttached)
            {
                Append("No se encontro la ventana del servidor.");
                return;
            }

            _echoFrom = _state.Runner.Console.ReadAll().Length;
            _state.Runner.Console.Send(command);
            Append(aviso + "  (" + command + ")");
            RefreshNow();
        }

        void OnPlayerCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_players.Columns[e.ColumnIndex].Name != "expulsar") return;
            if (e.RowIndex >= _status.Players.Count) return;

            PlayerInfo p = _status.Players[e.RowIndex];
            string shown = Theme.Strip(p.Name);

            DialogResult r = MessageBox.Show(this,
                "Expulsar a " + shown + " del servidor?",
                "Expulsar jugador", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;

            SendCommand("kick " + p.Name, "Expulsando a " + shown);
        }

        void FillPlayers()
        {
            _players.Rows.Clear();
            foreach (PlayerInfo p in _status.Players)
                _players.Rows.Add(Theme.Strip(p.Name), p.Score, p.Ping, "Expulsar");
        }
```

- [ ] **Paso 4: Mostrar lo que contesta el servidor**

Sección 5.2 de la especificación: *«un comando contesta con error → el texto de
respuesta se muestra tal cual al usuario»*. Sin esto, un `kick` que falla por el
nombre parecería haber funcionado.

Añadir el campo, junto a los demás de `ConsoleTab`:

```csharp
        int _echoFrom = -1;     // desde donde volcar la respuesta del ultimo comando
```

Y en `ReadStatus()` (tarea 8), justo después de comprobar que el texto no está
vacío y **antes** de parsearlo:

```csharp
            string text = _state.Runner.Console.ReadAll();
            if (text.Length == 0) return;

            EchoCommandReply(text);

            _status = ServerStatus.Parse(text);
            UpdateLiveView();
        }

        /// <summary>
        /// Vuelca al registro lo que el servidor escribio desde que se le mando
        /// el ultimo comando, saltandose el eco del propio comando y la tabla de
        /// `status`, que ya se ve en la rejilla.
        /// </summary>
        void EchoCommandReply(string text)
        {
            if (_echoFrom < 0 || _echoFrom >= text.Length) { _echoFrom = -1; return; }

            string nuevo = text.Substring(_echoFrom);
            _echoFrom = -1;

            foreach (string raw in nuevo.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("]")) continue;              // el eco del comando
                if (line.StartsWith("map:")) continue;           // cabecera de status
                if (line.StartsWith("num score ping")) continue; // cabecera de status
                if (line.StartsWith("---")) continue;            // separadores
                Append("servidor: " + line);
            }
        }
```

- [ ] **Paso 5: Llamar a `FillPlayers` al actualizar la vista**

Al final de `UpdateLiveView()` (tarea 8):

```csharp
            _mapLine.Text = "Mapa: " + map + "   ·   " +
                            _status.Players.Count + " de " + _state.Current.MaxClients + " jugando";
            FillPlayers();
```

Y en `UpdateState()`, habilitar los botones solo con el servidor en marcha, junto
a `_stop.Enabled = running;`:

```csharp
            _stop.Enabled = running;
            _nextMap.Enabled = running;
            _restartMap.Enabled = running;
            _players.Enabled = running;
```

- [ ] **Paso 6: Compilar y ejecutar las pruebas**

```powershell
Get-Process -Name MW3AdminPanel -ErrorAction SilentlyContinue | Stop-Process -Force
cmd /c "C:\git\MW3-admin-panel\build.bat"
C:\git\MW3-admin-panel\bin\MW3AdminPanel.Tests.exe
```

Esperado: `COMPILACION OK` y `0 fallos`.

- [ ] **Paso 7: Comprobación manual completa — es la que valida el transporte**

Con una rotación de al menos dos mapas y una persona conectada:

1. Pestaña **Estado**: la tabla lista al jugador con su puntuación y su ping.
2. **Siguiente mapa**: el servidor cambia al siguiente de la rotación y la línea
   `Mapa:` se actualiza en el siguiente sondeo.
3. **Reiniciar mapa**: la partida vuelve a empezar en el mismo mapa.
4. **Expulsar**: pide confirmación con el nombre y el jugador sale del servidor.
5. Si el nombre lleva códigos de color y `kick` falla, mirar la ventana del
   servidor: si contesta `Player "..." is not on the server.`, cambiar el comando
   a `clientkick ` + `p.Num` en `OnPlayerCellClick` — el número de plaza ya está
   en `PlayerInfo.Num` justo para esto (riesgo 2 de la especificación).

- [ ] **Paso 8: Commit**

```bash
git add src/Ui/ConsoleTab.cs
git commit -m "feat: lista de jugadores y control del servidor en vivo"
```

---

## Tarea 10: Poner la documentación al día

**Archivos:**
- Modificar: `docs/2026-08-18-mw3-lan-launcher-design.md` (secciones 5 y 10)
- Modificar: `README.md`

**Interfaces:** ninguna.

El documento de diseño original afirma dos cosas que ya no son ciertas y que
costaron trabajo descubrir. Dejarlas ahí haría que el siguiente que lo lea
repita el mismo error.

- [ ] **Paso 1: Corregir la sección 5 del diseño original**

En `docs/2026-08-18-mw3-lan-launcher-design.md`, tras la tabla de las tres
pruebas de la pestaña 5, añadir:

```markdown
> **Corregido el 2026-08-18.** Las tres medidas de esta tabla siguen siendo
> ciertas, pero la conclusión que se sacó de ellas —«no se puede controlar el
> servidor»— era demasiado amplia. El servidor no habla ni rcon ni el protocolo
> de Quake ni el de Steam, pero su ventana tiene dos controles `Edit` estándar
> que se leen con `WM_GETTEXT` y se escriben con `WM_CHAR`. Por ahí funcionan
> `status`, `map_rotate`, `map_restart` y `kick`. Ver
> `2026-08-18-rotacion-unica-y-consola-en-vivo-design.md`, sección 3.
```

- [ ] **Paso 2: Cerrar el riesgo en la sección 10**

Sustituir la línea del riesgo de `stdout` por:

```markdown
- ~~Comportamiento con `stdout` redirigido~~ — **cerrado**: no emite nada por
  ahí, pero sí a su propia ventana, que se lee y se escribe. La consola en vivo
  existe desde el 2026-08-18.
```

- [ ] **Paso 3: Actualizar el README**

En `README.md`, sustituir la fila de la tabla de pestañas correspondiente a
**Estado**, y la sección final «La consola del servidor», por:

```markdown
| **Estado** | El servidor en vivo: mapa y modo actuales, quién está jugando, y botones para pasar de mapa, reiniciar o expulsar. |
```

```markdown
## El servidor en vivo

La pestaña **Estado** habla con la ventana del servidor: sondea `status` cada
cinco segundos mientras la tienes abierta y te muestra el mapa en curso y la
lista de jugadores. Desde ahí puedes pasar al siguiente mapa de la rotación,
reiniciar el actual y expulsar a alguien.

Para cualquier otro comando (`map mp_dome`, `say`, ...) sigue estando el botón
*Abrir la consola del servidor*, que trae al frente su ventana nativa.
```

Y en la sección de las cinco pestañas, actualizar la fila de **Jugar**:

```markdown
| **Jugar** | Modo + mapas + los cuatro ajustes de siempre. Marcar un mapa lo añade a la rotación; desmarcarlo lo quita. |
```

- [ ] **Paso 4: Commit**

```bash
git add docs/2026-08-18-mw3-lan-launcher-design.md README.md
git commit -m "docs: consola en vivo y rotacion unica"
```

---

## Repaso final antes de dar por cerrado

- [ ] `bin\MW3AdminPanel.Tests.exe` termina en `0 fallos`.
- [ ] Montar una rotación mixta en Rotación, arrancar desde Jugar, y comprobar
      que sigue entera. Es el bug que originó el plan.
- [ ] Con un jugador conectado: la tabla lo lista, los tres botones funcionan.
- [ ] Cambiar de pestaña detiene el sondeo (no salen más `]status` en la ventana
      del servidor).
- [ ] Intentar arrancar un segundo servidor saca el aviso.
- [ ] `admin/` no tiene archivos generados de más: `admin\lan_*` son solo los del
      perfil en uso más las recetas generadas.
