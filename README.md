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
| **Jugar** | Modo + mapas + los cuatro ajustes de siempre. El 90% de las veces solo necesitas esta. |
| **Rotación** | Mezclar modos y mapas con pesos. Importa tus `.dspl` antiguos. |
| **Reglas** | Las 176 opciones del modo: armas, perks, killstreaks, accesorios. Con presets. |
| **Servidor** | Nombre con colores, plazas, contraseñas, red y mensajes automáticos. |
| **Estado** | La dirección para repartir, y acceso a la consola del servidor. |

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

## La consola del servidor

`iw5mp_server.exe` abre **su propia ventana** con consola y línea de comandos.
Ahí se escriben `map_rotate`, `status`, `map mp_dome`, etc. El botón *Abrir la
consola del servidor* de la pestaña Estado la trae al frente.

No hay consola integrada porque se comprobó que esta compilación no emite nada
por su salida estándar ni responde a rcon. Ver la sección 5 del documento de
diseño.

## Compilar

```
build.bat
```

Genera `bin\MW3AdminPanel.exe` y `bin\MW3AdminPanel.Tests.exe`.

## Pruebas

```
bin\MW3AdminPanel.Tests.exe
```

61 pruebas. Se ejecutan contra los archivos reales del juego; si no encuentra la
instalación, las que dependen de ella se marcan como omitidas en vez de fallar.

## Cambiar cosas sin recompilar

| Archivo | Qué cambia |
|---|---|
| `data\maps.json` | Nombres comerciales y miniaturas de los mapas |
| `data\presets.json` | Los presets de reglas. Puedes añadir los tuyos |
| `bin\settings.json` | Ruta de la instalación del juego |

## Documentación

`docs\2026-08-18-mw3-lan-launcher-design.md` — diseño completo, formatos de
archivo descifrados y las mediciones sobre el servidor real.
