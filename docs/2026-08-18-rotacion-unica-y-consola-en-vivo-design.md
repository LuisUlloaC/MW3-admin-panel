# Rotación única y consola en vivo — Diseño

**Fecha:** 2026-08-18
**Estado:** Aprobado, listo para plan de implementación
**Antecede:** `2026-08-18-mw3-lan-launcher-design.md` (corrige su sección 5)

## 1. Problema

Dos cosas, una rota y otra que falta.

**La rotación se borra sola.** `PlayTab.ApplyToProfile()` empieza con
`p.Rotation.Clear()` y reconstruye la lista con los mapas marcados en la rejilla,
todos con el único modo activo en ese momento. Como ese método se llama al pulsar
**INICIAR SERVIDOR LAN**, cualquier rotación montada en la pestaña Rotación —con
varios modos, con pesos, con orden— se destruye justo antes de arrancar. En la
dirección contraria pasa lo simétrico: `LoadFromProfile()` colapsa la rotación a
"el modo de la primera entrada más el conjunto de mapas", y pierde los modos de
las demás entradas y todos los pesos.

El resultado, en palabras del usuario: *"en la pestaña de rotación permite
configurar la rotación, pero la pantalla donde está el botón no carga la rotación,
solo permite levantar un mapa marcado"*. Las dos pestañas tienen modelos
distintos de la misma cosa y la de Jugar gana siempre.

**No hay forma de ver ni de tocar el servidor en marcha.** Una vez arrancado, el
panel solo sabe si el proceso vive. No muestra en qué mapa está, quién está
jugando, ni permite pasar de mapa sin ir a la ventana del servidor a escribir a
mano.

## 2. Alcance

**Dentro:** unificar la rotación entre las pestañas Jugar y Rotación; leer la
consola del servidor y escribirle comandos; mostrar mapa actual, modo y lista de
jugadores; botones de siguiente mapa, reiniciar mapa y expulsar jugador; aviso al
levantar un segundo servidor.

**Fuera:** administrar un servidor que no haya lanzado este panel (por ejemplo,
uno arrancado a mano antes de abrir la aplicación, o el de otra máquina).
Estadísticas persistentes entre partidas. Chat desde el panel. Cambiar reglas en
caliente sin reiniciar el mapa.

## 3. Hallazgos medidos (2026-08-18)

Todo lo de esta sección está comprobado contra `iw5mp_server.exe` real de esta
instalación, no supuesto.

### 3.1 La ventana del servidor es un canal de control completo

La ventana nativa `Call of Duty®: Modern Warfare® 3 Dedicated Server` tiene tres
controles hijos, y dos son `Edit` estándar de Windows:

| Control | Id | Qué es |
|---|---|---|
| `Static` | 1 | El logotipo de la cabecera |
| `Edit` | **100** | El buffer de salida: todo lo que ha escrito el servidor |
| `Edit` | **101** | La línea de comandos donde se teclea |

Al ser controles estándar, se manejan entre procesos sin inyectar nada:

- **Leer la salida:** `WM_GETTEXTLENGTH` + `WM_GETTEXT` sobre el control 100
  devuelve el buffer entero. Medido: 1 702 caracteres en un arranque limpio.
- **Escribir un comando:** `WM_CHAR` con cada carácter, y un `WM_CHAR` final con
  `13`, sobre el control 101.

  `WM_SETTEXT` **no sirve**: pone el texto en la caja pero la consola mantiene su
  propio buffer de tecleo y solo ejecutó `s` de un `status` enviado así. Hay que
  simular las pulsaciones una a una.

### 3.2 Comandos verificados

| Comando | Respuesta medida |
|---|---|
| `status` | `map: mp_dome` y la tabla `num score ping guid name lastmsg address qport rate` |
| `map_rotate` | Relee el `.dspl` en caliente (`Succeeded reading from lan_juegazo.dspl`, `Loaded 1 map entries`) y respawnea |
| `map_restart` | `Spawning server on map mp_dome and gametype sab` sobre el mismo mapa |
| `kick <nombre>` | Con un nombre inexistente: `Player "nadie_existe" is not on the server.` |

Que `kick` conteste con un mensaje legible es tan importante como que funcione:
el resultado de cada acción se puede confirmar leyendo el buffer, en vez de
suponer que salió bien.

### 3.3 Lo que el documento anterior daba por imposible

La sección 5 del diseño original concluyó, tras tres pruebas, que el servidor «no
emite nada y no responde a nada», y por eso se borró el módulo `RconClient` y se
descartó la consola integrada. Las pruebas eran correctas; la conclusión, más
amplia de lo que sostenían:

| Se probó | Conclusión de entonces | Lo que se sabe ahora |
|---|---|---|
| `stdout`/`stderr` redirigidos | No emite nada | Cierto. Pero sí escribe en su propio control `Edit`, que se puede leer |
| `rcon` por UDP | No responde | Cierto, y sigue siendo cierto |
| `getstatus`/`getinfo` por UDP | No responde | Cierto: este build no habla el protocolo de Quake ni el de Steam |

El servidor **sí** responde por UDP, pero a un protocolo propio de TeknoGods: un
paquete de 8 bytes `"LOOP"` + marca de tiempo al puerto `net_masterServerPort`,
que devuelve 516 bytes con nombre, mapa y modo. Es lo que usa la lista de
servidores del juego, y es lo que se documentó al arreglar la visibilidad LAN
(ver `NetworkInfo.LanScanFirstPort`).

**Decisión: el canal de control es la ventana, no la red.** El protocolo `LOOP`
serviría para consultar, pero no para mandar, y la ventana da las dos cosas con
un solo mecanismo. No se reintroduce `RconClient`.

## 4. Rotación única

### 4.1 Principio

`Profile.Rotation` es el **único** modelo de la rotación. Ninguna pestaña guarda
una idea paralela de "qué mapas hay elegidos"; las dos leen y escriben esa lista.
La rejilla de Jugar pasa de ser un editor con su propio estado a ser una **vista**
de la rotación que además sabe añadir y quitar entradas.

### 4.2 Comportamiento en la pestaña Jugar

| Acción | Efecto sobre `Profile.Rotation` |
|---|---|
| Marcar un mapa | Añade `mapa · modo activo · peso 1` **al final** |
| Desmarcar un mapa | Quita **todas** las entradas de ese mapa, sea cual sea su modo |
| Elegir otro modo | **No toca la rotación.** Solo cambia con qué modo entrarán los mapas que se marquen a partir de ahora |
| Botón *Poner este modo a toda la rotación* | Reescribe el modo de todas las entradas al modo activo, conservando orden y pesos |
| Los cuatro ajustes rápidos | Como hoy: van a `RuleOverrides` del modo activo |

`ApplyToProfile()` desaparece como volcado masivo: los cambios se aplican en el
momento de marcar, no al arrancar. Al pulsar INICIAR, la rotación ya es la buena.

Al cargar un perfil, el modo activo se toma de la primera entrada de la rotación
—como hoy—, pero eso ya solo decide qué modo aparece resaltado y con qué modo
entrarán los mapas nuevos. No reescribe nada.

### 4.3 Qué se ve

Cada tarjeta de mapa marcada lleva la etiqueta del modo con el que está en la
rotación (`TDM`, `SD`, `JUG`…), no la del modo activo. Así una rotación mixta se
lee de un vistazo en la rejilla, y queda claro por qué marcar un mapa nuevo con
otro modo no cambia los demás.

Un mapa puede aparecer varias veces en la rotación (es legítimo: `mp_dome` en TDM
y otra vez en SD). En ese caso la tarjeta muestra la primera etiqueta y un `×2`.
Desmarcarla quita las dos entradas, que es lo que espera quien marca y desmarca.

Debajo de la rejilla, la rotación en solo lectura —orden, mapa, modo, peso— y un
botón **Editar rotación →** que lleva a la pestaña Rotación.

### 4.4 Sincronización

Las dos pestañas se recargan al recibir `ProfileChanged`. `RotationTab` ya está
suscrita; `PlayTab` hay que suscribirla. Cada una se protege con su bandera
`_loading` para no reentrar cuando el evento lo disparó ella misma.

### 4.5 Casos límite

| Caso | Qué pasa |
|---|---|
| Rotación vacía | Igual que hoy: el botón avisa de que falta al menos un mapa |
| La rotación tiene un mapa que ya no está en `zone/` | La tarjeta no existe; la entrada se conserva y la validación la marca como error, como hoy |
| Entrada comodín `*` | No tiene tarjeta. Se ve en la lista de abajo y solo se edita en la pestaña Rotación |
| Cambiar de perfil | `ProfileChanged` recarga las dos pestañas desde el perfil nuevo |

## 5. `ServerConsole` — módulo nuevo en Core

Una clase con una sola responsabilidad: hablar con la ventana del servidor.

```
Attach(Process)      enlaza con la ventana y sus dos controles
IsAttached           si la ventana sigue existiendo
Send(string cmd)     teclea el comando y pulsa Enter
ReadAll()            el buffer de salida completo
ReadSince(int mark)  lo escrito a partir de una posición
```

La resolución de los controles hijos se hace en cada llamada, no se cachea: es
una llamada barata y evita manejar handles muertos si el servidor se reinicia.

Aparte, y **separado a propósito**, un parser puro sin nada de Win32:

```
ServerStatus.Parse(string salidaDeStatus) -> ServerStatus
    CurrentMap   string
    Players      List<PlayerInfo>   (Num, Score, Ping, Guid, Name, Address)
```

Esta división es lo que hace la funcionalidad probable: el transporte Win32 es
fino y sin decisiones, y toda la lógica que puede equivocarse vive en el parser,
que se prueba con texto capturado del servidor real sin abrir ninguna ventana.

### 5.1 Cómo se parsea `status`

La salida trae una línea de guiones que declara el ancho exacto de cada columna:

```
num score ping guid                             name            lastmsg address               qport rate
--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----
```

El parser **deduce las columnas de esa línea de guiones**, no parte por espacios.
Es la diferencia entre funcionar y no funcionar con nombres que llevan espacios o
códigos de color `^1`, que son lo normal en este juego.

Del buffer se toma solo lo que hay tras el **último** `]status`, para no leer la
respuesta de un sondeo anterior.

### 5.2 Errores

| Situación | Qué hace |
|---|---|
| La ventana ya no existe (servidor caído) | `IsAttached` da falso; la pestaña vuelve a "detenido" y para el sondeo |
| `status` no devuelve tabla (el servidor está cargando mapa) | El parser devuelve la lista vacía y el mapa que ya conocía; no se borra la vista |
| Un comando contesta con error | El texto de respuesta se muestra tal cual al usuario; no se traduce ni se interpreta |

## 6. Pestaña Estado en vivo

Se amplía `ConsoleTab` (la pestaña Estado actual), que ya tiene la dirección de
conexión y los botones de detener y traer la ventana al frente.

**Cabecera:** nombre del servidor, **mapa y modo actuales**, tiempo en marcha,
plazas ocupadas, y la línea `connect <ip>:<puerto>` que ya está.

**Tabla de jugadores:** nombre (con sus colores ya interpretados), puntuación y
ping, y un botón **Expulsar** por fila.

**Botones de partida:** **Siguiente mapa** (`map_rotate`) y **Reiniciar mapa**
(`map_restart`).

**Refresco:** manda `status` cada 5 segundos, y **solo mientras la pestaña Estado
está visible**. Cada sondeo deja dos líneas en la consola del servidor; sondear en
segundo plano durante una partida entera la llenaría de ruido sin que nadie mire.
Tras ejecutar cualquier comando se refresca de inmediato, sin esperar al ciclo.

**Confirmaciones:** expulsar pide confirmación con el nombre del jugador dentro.
Siguiente mapa y reiniciar no la piden: son reversibles y se usan a menudo.

## 7. Guardarraíl del segundo servidor

Hoy nada impide levantar un segundo `iw5mp_server.exe` encima del primero.
Comprobado: los dos pelean por `net_port`, el segundo se mueve solo del 27017 al
27018 sin decir nada, y **ambos escriben en el mismo `scripts/games_mp.log`**.
Con una vista en vivo eso sería directamente engañoso, porque no habría forma de
saber de qué servidor es la lista de jugadores que se está mirando.

Antes de lanzar, si ya hay un proceso `iw5mp_server.exe` en marcha, se avisa y se
ofrece detener el anterior o cancelar.

## 8. Verificación

Pruebas sin abrir ventana, ejecutables con el corredor de siempre:

- **`ServerStatus.Parse`** con salida real capturada del servidor: sin jugadores,
  con un jugador, y con varios. Nombres con espacios y con códigos de color.
  Extrae el mapa actual correctamente.
- **`ServerStatus.Parse`** con basura y con salida a medias: no lanza excepción y
  devuelve lista vacía.
- **Rotación — marcar:** marcar un mapa añade una entrada y **no toca** las
  existentes de otros modos.
- **Rotación — desmarcar:** quita todas las entradas de ese mapa y deja intactas
  las demás.
- **Rotación — cambiar de modo:** no modifica ninguna entrada existente.
- **Rotación — poner el modo a todas:** cambia el modo de todas conservando orden
  y pesos.
- **Rotación — ida y vuelta:** una rotación mixta de tres modos con pesos
  sobrevive a `LoadFromProfile()` seguido de arrancar, byte a byte en el `.dspl`
  generado. Es la prueba que fija el bug que motivó todo esto.

Verificación manual, con el juego: montar una rotación de tres mapas con dos
modos, arrancar, y comprobar en la pestaña Estado el mapa activo, la lista con un
jugador conectado, y que los tres botones hacen lo suyo.

## 9. Riesgos

- **La forma exacta de una fila de `status` con jugador conectado no está
  capturada todavía** — se midió la cabecera y la tabla vacía. La primera tarea
  del plan es capturarla con un jugador dentro y fijarla como fixture; el parser
  se escribe contra ese texto, no contra una suposición.
- **`kick` por nombre con códigos de color.** Si el nombre que imprime `status`
  no es el que acepta `kick`, hay que usar el número de plaza (`clientkick <num>`,
  a verificar en la misma medición). Por eso el parser guarda `Num` además del
  nombre: la alternativa ya está disponible sin rehacer nada.
- **Sondear con `status` ensucia la consola del servidor.** Mitigado sondeando
  solo con la pestaña a la vista. Si molesta, el intervalo se sube; no hay otra
  vía de lectura.
- **El panel solo controla el servidor que él lanzó.** Si se cierra el panel con
  el servidor en marcha y se vuelve a abrir, la vista en vivo queda sin enlazar.
  Reenlazar por nombre de proceso es posible y se deja fuera por ahora; el aviso
  de la sección 7 hace que la situación sea visible en vez de silenciosa.
