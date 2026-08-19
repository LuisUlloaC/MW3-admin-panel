# MW3 Admin Panel

Panel para montar servidores LAN de **Call of Duty: Modern Warfare 3**
(compilación TeknoMW3 2.7.0.1 sobre `iw5mp_server.exe`).

Elige modo y mapas, ajusta las reglas, pulsa un botón y reparte la dirección.
Sin tocar un solo archivo de texto.

## Usar

Doble clic en `bin\MW3AdminPanel.exe`.

No hace falta instalar nada: se compila con el `csc.exe` que ya trae Windows y
solo usa .NET Framework, presente en cualquier Windows 7/10/11.

1. **Jugar** — elige un modo, marca los mapas, pulsa **INICIAR SERVIDOR LAN**.
2. Salta solo a **Estado**, donde aparece en grande la línea que deben escribir
   tus amigos en la consola del juego: `connect 192.168.1.91:27015`.
3. Ellos abren la consola del juego y la escriben. Ya está.

## Las cinco pestañas

| Pestaña | Para qué |
|---|---|
| **Jugar** | Modo + mapas + los cuatro ajustes de siempre. Marcar un mapa lo añade a la rotación; desmarcarlo lo quita. |
| **Rotación** | Mezclar modos y mapas con pesos. Importa tus `.dspl` antiguos. |
| **Reglas** | Las 176 opciones del modo: armas, perks, killstreaks, accesorios. Con presets. |
| **Servidor** | Nombre con colores, plazas, contraseñas, red y mensajes automáticos. |
| **Estado** | El servidor en vivo: mapa actual, cuántos están jugando de cuántas plazas, y botones para pasar de mapa, reiniciar o expulsar a alguien. |

## Perfiles

Guarda configuraciones con nombre ("Noche de S&D", "Infectados caos", "Gun Game
rápido") y cámbialas desde el desplegable de arriba. Se guardan en
`bin\profiles.json`.

## Tus archivos originales no se tocan

La aplicación **nunca escribe** en tus `.dsr`, `.dspl` ni `server.cfg`
originales: solo los lee como plantilla. Todo lo que genera lleva el prefijo
`lan_` dentro de `admin\`.

Borra `admin\lan_*` y tu instalación queda exactamente como estaba.

La única excepción es `CODMW3Massages.ini` (los mensajes en partida), que tiene
que estar en la raíz para que InfinityScript lo lea. Antes de escribirlo por
primera vez se guarda una copia en `CODMW3Massages.ini.bak`.

Hay una prueba automática que lee las 19 recetas y las reescribe comparando
**byte a byte** que no cambió nada. Es la prueba que protege la instalación.

## El servidor en vivo

La pestaña **Estado** habla con la ventana del servidor: sondea `status` cada
cinco segundos mientras la tienes abierta y te muestra el mapa en curso y la
lista de jugadores. Desde ahí puedes pasar al siguiente mapa de la rotación,
reiniciar el actual y expulsar a alguien.

Para cualquier otro comando (`map mp_dome`, `say`, ...) sigue estando el botón
*Abrir la consola del servidor*, que trae al frente su ventana nativa.

## Compilar

```
build.bat
```

Genera `bin\MW3AdminPanel.exe` y `bin\MW3AdminPanel.Tests.exe`.

## El icono

`assets\icono.ico` — «MW3» en el ámbar del tema (`#D69A2E`) sobre el fondo
oscuro (`#141518`), en ocho resoluciones de 16 a 256 píxeles. `build.bat` lo
incrusta en el `.exe` con `-win32icon`, y la ventana lo saca del propio
ejecutable, así que el icono del Explorador, el de la barra de tareas y el de
la barra de título son siempre el mismo archivo.

No es un binario caído del cielo: lo genera `assets\generar-icono.ps1`, que
toma los colores directamente del tema. Si cambias `Theme.Accent`, ejecuta el
script y el icono te sigue:

```
powershell -ExecutionPolicy Bypass -File assets\generar-icono.ps1
```

Por debajo de 32 píxeles el icono se dibuja sin borde y con las letras más
grandes: con borde, «MW3» se vuelve ilegible justo en los tamaños que más se
ven. Está comentado en el script.

## Pruebas

```
bin\MW3AdminPanel.Tests.exe
```

110 pruebas. Se ejecutan contra los archivos reales del juego; si no encuentra la
instalación, las que dependen de ella se marcan como omitidas en vez de fallar.

## Publicar una versión

Hay un flujo de trabajo de GitHub Actions en `.github\workflows\release.yml` que
se dispara al subir una **etiqueta que empiece por `v`**:

```
git tag v1.0.0
git push origin v1.0.0
```

Eso compila en un runner de Windows, ejecuta la suite entera y —solo si no hay
ningún fallo— crea una release en GitHub con `MW3AdminPanel.exe` colgado como
descarga. Si alguna prueba está en rojo, la release **no** se publica.

Se sube el `.exe` suelto a propósito: lleva `maps.json` y `presets.json`
incrustados, así que quien lo descargue no necesita nada más. Si además quiere
editar esos archivos, los encontrará en `data\` en el repositorio.

Tres cosas que conviene saber:

- El runner **no tiene el juego instalado**, así que las pruebas que leen sus
  archivos se omiten allí. Lo que se exige para publicar es que no haya ningún
  fallo, no que se ejecuten todas.
- La compilación usa el `csc.exe` que viene con Windows
  (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), no el SDK de
  .NET. El flujo comprueba que ese compilador exista antes de nada y falla con
  un mensaje claro si algún día el runner deja de traerlo. Esa comprobación
  cubre el compilador, no las DLLs que `build.bat` referencia: si faltara
  alguna de ésas, el fallo saldría en el paso de compilar, con el mensaje
  genérico de `csc.exe`.
- **Una etiqueta se publica una sola vez.** Si necesitas rehacer una versión ya
  subida, no basta con borrar la release en la web: hay que borrar también la
  etiqueta remota (`git push --delete origin v1.0.0`) antes de volver a
  subirla. Es a propósito — así una release publicada no se pisa sin querer.

La primera vez conviene estrenarlo con una etiqueta desechable (`v0.0.1-test`)
y borrarla después. Lo único que no se puede comprobar sin ejecutarlo de verdad
es que el runner traiga el compilador de .NET Framework; si no lo trajera, el
primer paso lo dice claramente y no llega a compilar ni a publicar nada.

## Cambiar cosas sin recompilar

| Archivo | Qué cambia |
|---|---|
| `data\maps.json` | Nombres comerciales y miniaturas de los mapas |
| `data\presets.json` | Los presets de reglas. Puedes añadir los tuyos |
| `bin\settings.json` | Ruta de la instalación del juego |

`maps.json` y `presets.json` llevan además una copia incrustada dentro del
propio `.exe`. Por eso puedes pasarle `MW3AdminPanel.exe` suelto a un amigo,
sin la carpeta `data\` al lado, y funciona igual: si el archivo no está en
disco, usa la copia incrustada en silencio.

Si el archivo sí está en disco y tiene contenido válido, gana él sobre la
copia incrustada — así corriges el nombre de un mapa o añades un preset sin
recompilar nada. Pero si el archivo está en disco vacío o mal escrito, la
aplicación **no** cae a la copia incrustada: los mapas aparecen con su nombre
interno (`mp_dome` en vez del nombre comercial) y los presets se quedan sin
ninguno. Es a propósito — una edición rota tiene que notarse, no pasar
desapercibida como si siguiera aplicada.

## Documentación

`docs\2026-08-18-mw3-lan-launcher-design.md` — diseño completo, formatos de
archivo descifrados y las mediciones sobre el servidor real.
