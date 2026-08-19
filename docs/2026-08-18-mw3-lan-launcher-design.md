# MW3 LAN Server — Diseño

**Fecha:** 2026-08-18
**Estado:** Aprobado, listo para plan de implementación

## 1. Problema

La instalación es **TeknoMW3 2.7.0.1** sobre `iw5mp_server.exe`. Para jugar una
partida LAN hoy hay que editar a mano tres formatos distintos de archivo
(`.cfg`, `.dspl`, `.dsr` de 649 líneas), acordarse de la IP de la máquina y
escribir comandos en una consola. El juego está descontinuado y no hay soporte.

El estado actual está roto en dos puntos concretos:

- `admin/server.cfg` declara `seta sv_maprotation "mio"`, pero **no existe
  `admin/mio.dspl`**.
- `start_server.bat` contiene marcadores literales `xxxxx` en tres puertos y una
  IP fija `192.168.1.30` que ya no corresponde a ninguna interfaz de la máquina.

**Objetivo:** una aplicación de escritorio que permita elegir cualquiera de los
16 modos de juego y cualquiera de los 34 mapas instalados, ajustar las reglas,
y levantar el servidor LAN — sin abrir jamás un archivo de texto.

## 2. Alcance

**Dentro:** selección de modo y mapas, editor de rotación, editor completo de
reglas del modo, configuración del servidor (nombre, slots, contraseñas, red),
mensajes automáticos en partida, consola del servidor en vivo, perfiles
guardables.

**Fuera:** cualquier cosa relacionada con la protección anticopia o la
activación del juego. Modo campaña (`iw5sp.exe`). Servidores expuestos a
Internet — el objetivo es LAN (`dedicated 1`). Sistema de estadísticas o
rankings persistentes.

## 3. Datos del juego (verificados en disco)

### 3.1 Modos de juego — 16

Cada uno tiene su receta `.dsr` en `admin/`:

| Receta `.dsr` | `gametype` | Nombre |
|---|---|---|
| `TDM_default` | `war` | Duelo por equipos |
| `FFA_default` | `dm` | Todos contra todos |
| `SD_default` | `sd` | Buscar y destruir |
| `SAB_default` | `sab` | Sabotaje |
| `DOM_default` | `dom` | Dominación |
| `HQ_default` | `koth` | Cuartel general |
| `CTF_default` | `ctf` | Captura la bandera |
| `DEM_default` | `dd` | Demolición |
| `TDEF_default` | `tdef` | Defensor de equipo |
| `KC_default` | `conf` | Baja confirmada |
| `DZ_default` | `grnd` | Zona de caída |
| `TJ_default` | `tjugg` | Juggernaut por equipos |
| `JUG_default` | `jugg` | Juggernaut |
| `GG_default` | `gun` | Guerra de armas |
| `INF_default` | `infect` | Infectados |
| `OIC_default` | `oic` | Una en la recámara |

Variantes adicionales presentes: `FFA_sniper`, `iSniper_default`, `1.dsr`
(`koth`).

### 3.2 Mapas — 34

Detectados como `zone/**/mp_*.ff` (excluyendo `*_load.ff`):

`mp_aground_ss` `mp_alpha` `mp_bootleg` `mp_bravo` `mp_burn_ss` `mp_carbon`
`mp_cement` `mp_courtyard_ss` `mp_crosswalk_ss` `mp_dome` `mp_exchange`
`mp_hardhat` `mp_hillside_ss` `mp_interchange` `mp_italy` `mp_lambeth`
`mp_meteora` `mp_mogadishu` `mp_morningwood` `mp_nola` `mp_overwatch`
`mp_paris` `mp_park` `mp_plaza2` `mp_qadeem` `mp_radar` `mp_restrepo_ss`
`mp_roughneck` `mp_seatown` `mp_shipbreaker` `mp_six_ss` `mp_terminal_cls`
`mp_underground` `mp_village`

**La lista no se codifica en el programa.** Se descubre escaneando `zone/` en
cada arranque. Añadir mapas nuevos a `zone/` los hace aparecer en la interfaz
sin cambios de código.

`mapimages/` contiene 20 miniaturas `.gif` nombradas por el nombre comercial
del mapa (`arkaden.gif` → `mp_plaza2`). La correspondencia
nombre-interno ↔ nombre-comercial vive en una tabla de datos; los mapas sin
miniatura reciben una tarjeta genérica con el nombre. Un mapa sin miniatura
**nunca** se oculta de la interfaz.

### 3.3 Formatos de archivo

**`.dspl` — lista de rotación.** Una entrada por línea:

```
mapa,receta,peso
mp_dome,TDM_default,1
*,CTF_default,4
```

La entrada `*` significa "cualquier mapa".

**`.dsr` — receta del modo.** Una opción por línea, con el rango válido
documentado en el propio comentario:

```
gameOpt <clave> "<valor>"  // [ <valores válidos> ]
```

Formas del comentario de esquema, y el control que le corresponde:

| Comentario | Control |
|---|---|
| `// [ 0, 1 ]` | casilla de verificación |
| `// [ 0-30 ]` | deslizador / campo numérico con rango |
| `// [ 5, 0-10 ]` | numérico con rango, valor por defecto 5 |
| `// [ a, b, c ]` (3+ valores) | desplegable |

Grupos de claves en un `.dsr` típico: `defaultClasses` (420 líneas),
`commonOption` (176), `gunData` (22, la escalera de armas de Guerra de armas),
y datos propios del modo (`sdData`, `demData`, `sabData`, `oicData`,
`juggData`, `hqData`, `grndData`, `tjuggData`, `tdefData`, `infectData`).

Dentro de `commonOption`: 18 reglas de juego, 50 `weaponRestricted`,
44 `perkRestricted`, 41 `killstreakRestricted`, 20 `attachmentRestricted`,
3 `killstreakClassRestricted`.

**`server.cfg`** — líneas `seta <cvar> "<valor>"`.

**`CODMW3Massages.ini`** — mensajes automáticos en partida (InfinityScript),
formato `<n>=<texto con códigos de color ^1..^7>|<segundos>` bajo una sección
`[<nombre>]`.

### 3.4 Codificación y finales de línea (medido, no supuesto)

Todos los archivos son **ASCII puro** (ningún byte > 127) y **sin BOM**. Los
finales de línea **están mezclados dentro del mismo formato**:

| Archivo | Finales de línea |
|---|---|
| 16 de los 19 `.dsr` | `LF` |
| `FFA_sniper.dsr`, `GG_default.dsr`, `OIC_default.dsr` | `CRLF` |
| los 4 `.dspl` | `CRLF` |
| `server.cfg` | `CRLF`, **sin salto de línea final** |
| `CODMW3Massages.ini` | `CRLF` |

La presencia de salto de línea final también varía: `ale.dspl` y
`ale 222.dspl` no lo tienen; los demás sí.

**Consecuencia de diseño:** la regla no puede ser "escribir siempre LF" ni
"siempre CRLF". Cada archivo debe **detectar sus propios finales de línea y su
salto final al leerse, y reproducirlos al escribirse**. .NET escribe `CRLF` por
defecto, lo que corrompería las 649 líneas de 16 de las 19 recetas.

Toda lectura y escritura usa **Latin-1 (`Encoding.GetEncoding(28591)`)**, que
mapea los 256 valores de byte uno a uno y por tanto garantiza ida y vuelta
byte-perfecta para cualquier contenido.

## 4. Arquitectura

### 4.1 Principio rector

**Los archivos originales del juego son de solo lectura.** Se usan como
plantilla; nunca se sobrescriben. Los `.dsr` de 649 líneas no tienen copia de
seguridad y no se pueden regenerar.

El código de la aplicación vive **fuera de la carpeta del juego**, en su propio
repositorio. Lo único que la aplicación escribe dentro del juego son archivos
con el prefijo `lan_` en `admin/`. Borrar `admin/lan_*` devuelve la instalación
a su estado actual exacto.

### 4.2 Disposición en disco

Dos ubicaciones independientes.

**Repositorio — `C:\git\MW3-admin-panel\`:**

```
MW3-admin-panel\
├─ build.bat                 <- compila app y pruebas con csc.exe
├─ docs\                     <- esta especificación y el plan
├─ src\
│   ├─ Core\                 <- los 8 módulos de lógica
│   ├─ Ui\                   <- las 5 pestañas + tema
│   └─ Tests\                <- corredor de pruebas y casos
├─ data\
│   ├─ maps.json             <- nombre interno -> nombre comercial + miniatura
│   └─ presets.json          <- definición de los presets de reglas
└─ bin\                      <- salida de compilación (ignorada por git)
    ├─ MW3AdminPanel.exe
    ├─ MW3AdminPanel.Tests.exe
    ├─ settings.json         <- ruta del juego (autodetectada)
    └─ profiles.json         <- perfiles del usuario
```

**Instalación del juego — `D:\Games\Call of Duty Modern Warfare 3\`:**

```
Call of Duty Modern Warfare 3\
└─ admin\
    ├─ lan_<perfil>.dspl     <- GENERADO
    ├─ lan_<perfil>.dsr      <- GENERADO
    ├─ lan_<perfil>.cfg      <- GENERADO
    └─ (19 .dsr + 4 .dspl originales — INTACTOS)
```

**Localización del juego.** La aplicación guarda la ruta de la instalación en
`settings.json`, junto al ejecutable. En el primer arranque la autodetecta
comprobando rutas candidatas (empezando por
`D:\Games\Call of Duty Modern Warfare 3`); una ruta es válida si contiene
`iw5mp_server.exe` y una carpeta `admin`. Si ninguna candidata sirve, se pide
al usuario que la seleccione con un diálogo de carpeta. La ruta es editable
después desde la pestaña Servidor.

### 4.3 Módulos

| Módulo | Responsabilidad | Depende de |
|---|---|---|
| `TextFile` | Leer/escribir texto preservando finales de línea y salto final | — |
| `GameData` | Escanear `zone/` y `admin/`; exponer mapas y modos reales | disco |
| `DsrFile` | Leer/escribir `.dsr` preservando orden, comentarios y esquema | — |
| `DsplFile` | Leer/escribir `.dspl` | — |
| `Profile` | Modelo del perfil; serialización JSON | — |
| `ConfigWriter` | Perfil → `lan_*.dsr` + `lan_*.dspl` + `lan_*.cfg` | `DsrFile`, `DsplFile`, `Profile` |
| `NetworkInfo` | Enumerar interfaces; clasificar aptas/no aptas para LAN; probar puertos | SO |
| `ServerRunner` | Lanzar/detener `iw5mp_server.exe`; leer y escribir su ventana nativa | `ConfigWriter`, `NetworkInfo` |
| `MessagesFile` | Leer/escribir `CODMW3Massages.ini` | — |

La capa de interfaz (5 pestañas) solo presenta y delega. Ningún módulo de
lógica conoce a la interfaz, y por eso todos se pueden probar sin abrir ventana.

**Contrato crítico de `DsrFile`:** al escribir, se conserva el archivo original
línea por línea — orden, comentarios de esquema y espaciado — y **solo** cambia
el texto entre comillas de las claves modificadas. Esto es verificable: generar
un `.dsr` sin cambios debe producir un archivo byte a byte idéntico al original.

## 5. Interfaz — 5 pestañas

### Pestaña 1 — Jugar
Rejilla de los 16 modos y rejilla de los 34 mapas con miniatura y selección
múltiple. Cuatro ajustes rápidos visibles: límite de tiempo, límite de puntos,
killstreaks sí/no, hardcore sí/no. Botón principal **Iniciar servidor LAN**.
En la cabecera: selector de perfil con *Cargar*, *Guardar*, *Guardar como*,
*Eliminar*.

### Pestaña 2 — Rotación
Lista ordenada de entradas `mapa · modo · peso`, con reordenar y eliminar.
Botón **Rellenar con todo** (los 34 mapas con el modo elegido). Soporte para
`*` como "cualquier mapa". Botón **Importar** que lee los `.dspl` existentes
(`default.dspl`, `ale.dspl`, `ale 2.dspl`, `ale 222.dspl`).

### Pestaña 3 — Reglas
Controles **generados a partir del esquema incrustado en el `.dsr`**, sin listas
codificadas en el programa. Sub-pestañas: *Juego*, *Armas*, *Perks*,
*Killstreaks*, *Accesorios*, *Del modo* (esta última solo muestra el grupo
`<modo>Data` correspondiente; en Guerra de armas presenta la escalera de 20
armas como 20 desplegables ordenados).

Botón **Restaurar original** (relee el `.dsr` de fábrica). Presets de un clic:
`Normal`, `Hardcore`, `Solo francotiradores`, `Cuchillo`, `Sin killstreaks`.
Cada preset es un conjunto de pares clave/valor declarado en `mw3lan/presets.json`,
no en código.

### Pestaña 4 — Servidor
Nombre del servidor con paleta de códigos de color `^0`–`^7` y vista previa
renderizada. Slots (1–18), contraseña de servidor, slots privados y su
contraseña, contraseña rcon, chat de voz (0/1/2), votaciones, chat de muertos,
inactividad, tiempo de expulsión.

**Sección de red:** desplegable con las interfaces detectadas, mostrando IP y
nombre. Se marcan como **no aptas para LAN** las direcciones de bucle local,
las `169.254.*` (APIPA — indican que no se obtuvo dirección) y los adaptadores
caídos. Los adaptadores virtuales y de VPN (Hamachi, Radmin, ZeroTier,
OpenVPN...) se **anotan como virtuales pero se consideran aptos**: son
precisamente la vía habitual para jugar "LAN" entre casas distintas, y
descartarlos sería un error. Puertos editables con sus valores por defecto
(ver sección 7).

**Sección de mensajes:** editor de `CODMW3Massages.ini` — texto con paleta de
color e intervalo en segundos por mensaje.

`CODMW3Massages.ini` es la **única excepción** al principio de la sección 4.1:
vive en la raíz del juego y hay que escribirlo en su sitio para que
InfinityScript lo lea. Antes de la primera escritura, la aplicación crea
`CODMW3Massages.ini.bak` si no existe todavía.

### Pestaña 5 — Estado

**Esta pestaña cambió respecto al diseño original, por lo que se midió.** Se
planteaba como una consola integrada con la salida del servidor en vivo y un
campo para escribir comandos. Tres pruebas contra el servidor real lo
descartaron:

| Prueba | Resultado |
|---|---|
| Capturar `stdout`/`stderr` redirigidos, 20 s | **0 líneas.** El ejecutable no escribe nada por ahí |
| `rcon <pass> status` por UDP a 27015, 27014, 27016 y 28960 | **Sin respuesta** en todos |
| `getstatus` y `getinfo` (consulta sin contraseña) en los mismos puertos | **Sin respuesta** en todos |
| Lanzar sin ocultar la ventana | **Abre su propia ventana nativa**, `Call of Duty®: Modern Warfare® 3 Dedicated Server`, con consola y línea de comandos |

> **Corregido el 2026-08-18.** Las tres medidas de esta tabla siguen siendo
> ciertas, pero la conclusión que se sacó de ellas —«no se puede controlar el
> servidor»— era demasiado amplia. El servidor no habla ni rcon ni el protocolo
> de Quake ni el de Steam, pero su ventana tiene dos controles `Edit` estándar
> que se leen con `WM_GETTEXT` y se escriben con `WM_CHAR`. Por ahí funcionan
> `status`, `map_rotate`, `map_restart` y `kick`. Ver
> `2026-08-18-rotacion-unica-y-consola-en-vivo-design.md`, sección 3.

Una consola integrada habría sido una caja vacía y muda. Así que el servidor se
lanza **con su ventana visible**, que es además el flujo que describen las
instrucciones originales de esta compilación (*"introduzca en la LÍNEA DE
COMANDOS: start_map_rotate"*), y la pestaña muestra lo que sí aporta valor:

- **La línea que deben escribir los demás jugadores** — `connect <ip>:<puerto>`
  — en grande y con botón de copiar. Es el motivo principal de esta pestaña.
- Estado, tiempo en marcha, perfil activo y plazas.
- Botón **Abrir la consola del servidor**, que trae al frente la ventana nativa
  donde se escriben los comandos.
- Botón **Detener servidor**.
- Registro de la propia aplicación: qué se generó y con qué línea de comandos se
  lanzó.

El módulo `RconClient` llegó a escribirse y se eliminó al comprobarse que esta
compilación no responde: no se deja código muerto.

## 6. Secuencia de arranque

```
1. Validar    Hay al menos un mapa en la rotación.
              Cada mapa tiene su .ff en zone/.
              La IP elegida es apta para LAN.
              El puerto está libre.
2. Generar    admin/lan_<perfil>.dsr
              admin/lan_<perfil>.dspl
              admin/lan_<perfil>.cfg
3. Lanzar     iw5mp_server.exe +set dedicated 1
                +set net_ip <ip> +set net_port <puerto>
                +set sv_config "lan_<perfil>.cfg"
                +start_map_rotate
4. Vigilar    Leer y escribir los controles `Edit` de la ventana nativa del
              servidor -> pestaña Estado.
5. Informar   Mostrar "connect <ip>:<puerto>".
```

## 7. Puertos

Valores por defecto que la aplicación propone, todos editables:

| Ajuste | Por defecto | Origen |
|---|---|---|
| `net_port` | 27015 | puerto de juego al que se conectan los clientes |
| `net_queryPort` | 27014 | documentado en `admin/server.cfg` |
| `net_authPort` | 8766 | documentado en `admin/server.cfg` |
| `net_masterServerPort` | 27016 | documentado en `admin/server.cfg` |

**RESUELTO empíricamente (2026-08-18).** Se levantó el servidor real y se
comprobó con `netstat -ano -p UDP` qué proceso posee cada puerto:

```
UDP 0.0.0.0:27015          PID 25492  <- iw5mp_server
UDP 192.168.251.66:27014   PID 25492  <- iw5mp_server
```

`net_port` es el puerto de conexión, y el valor por defecto 27015 funciona.
El `+set net_port 129` de `admin/server.cfg` era, en efecto, basura.
`net_queryPort` se enlaza solo a la IP concreta, no a `0.0.0.0`.

## 8. Manejo de errores

| Situación | Comportamiento |
|---|---|
| Puerto ocupado | Detectado antes de lanzar. Ofrece terminar el proceso que lo ocupa o elegir otro puerto. |
| IP no apta para LAN | El desplegable marca las `169.254.*`, el bucle local y los adaptadores caídos; advierte si se selecciona una. |
| Mapa inexistente en `zone/` | No se puede añadir a la rotación. Al importar un `.dspl`, las entradas inválidas se listan y se omiten. |
| Regla de firewall ausente | Se detecta y se ofrece crearla; requiere elevación, que se solicita explícitamente. |
| `iw5mp_server.exe` ausente | Error claro al arrancar la aplicación, con la ruta esperada. |
| El servidor termina inesperadamente | La consola conserva la salida; el estado vuelve a "detenido" sin cerrar la aplicación. |
| `admin/` sin permiso de escritura | Error claro antes de generar; no se lanza nada a medias. |

## 9. Verificación

Pruebas sobre la lógica, ejecutables sin abrir ventana:

- **`TextFile` — finales de línea:** detecta `LF` y `CRLF` correctamente,
  preserva la presencia o ausencia de salto de línea final, y reproduce
  cualquier byte 0–255 sin alterarlo.
- **`DsrFile` — fidelidad:** leer los 19 `.dsr` y reescribirlos sin cambios debe
  producir archivos byte a byte idénticos a los originales. Esta es la prueba
  que protege la instalación, y la que detecta cualquier regresión de finales
  de línea (sección 3.4).
- **`DsrFile` — cambio mínimo:** modificar una clave produce exactamente una
  línea distinta respecto al original.
- **`DsrFile` — esquema:** las cuatro formas de comentario de la sección 3.3 se
  clasifican en el tipo de control correcto.
- **`DsplFile`:** ida y vuelta de los `.dspl` existentes, incluida la entrada `*`.
- **`GameData`:** detecta 34 mapas y 16 modos en esta instalación; excluye
  `*_load.ff`.
- **`ConfigWriter`:** un perfil conocido genera los tres archivos esperados, y
  ninguna ruta de escritura apunta fuera de `admin/lan_*` o `mw3lan/`.
- **`NetworkInfo`:** clasifica `169.254.*` y el bucle local como no aptas, y
  `192.168.*` como apta; un adaptador virtual activo sigue siendo apto.

Verificación manual, con el juego: levantar un servidor de cada uno de los 16
modos y confirmar que arranca y que un cliente entra.

## 10. Riesgos

- ~~Puerto de conexión sin confirmar~~ — **cerrado**: es `net_port`, 27015
  (sección 7).
- ~~Comportamiento con `stdout` redirigido~~ — **cerrado**: no emite nada por
  ahí, pero sí a su propia ventana, que se lee y se escribe. La consola en vivo
  existe desde el 2026-08-18.
- **Nombres comerciales de los mapas menos comunes.** Los de `data/maps.json`
  para el contenido descargable y los mapas de Spec-Ops son de memoria, no
  verificados contra el juego. Es puramente cosmético y se corrige editando ese
  archivo, sin recompilar.
- **Modos sin soporte en ciertos mapas.** Algunos mapas de Spec-Ops
  (`*_ss`) pueden carecer de puntos de aparición para modos por objetivos. La
  aplicación no puede saberlo por adelantado; se documenta y, si aparecen fallos
  reproducibles, se añade una lista de exclusiones en datos.
