# Navegadores y conexión con el PC

## Qué necesita el dispositivo

- **Windows CE 5.0 o 6.0**. La mayoría de los navegadores baratos de 2010-2020 lo usan: Modecom, Lark, NavRoad, Goclever, Navitel serie E, Peiying. Garmin y TomTom usan sus propios sistemas y no funcionarán.
- **.NET Compact Framework 3.5**. Muchos dispositivos lo traen de fábrica, por ejemplo para AutoMapa.
- **Un modo USB "ActiveSync"**, no solo "almacenamiento masivo". La conexión con el juego solo funciona en este modo. A veces se cambia en los ajustes USB o en los ajustes del software de navegación.
- **Una pantalla de 480x272.** Otras resoluciones requerirían escalar la interfaz.
- Cuanto más rápido sea el procesador, más fluido irá. En un MStar MSB2531 (800 MHz) alcanza unos 12-20 fotogramas por segundo.

## Probados

| Dispositivo | Estado | Notas |
|---|---|---|
| Modecom FreeWAY SX2 | funciona, unos 15-20 fps | ActiveSync funciona, programa en la tarjeta SD (`\SDMMC\etsnavi`) |
| Lark FreeBird 50.9 | funciona, 7-14 fps | el servidor RAPI de su ROM se cuelga a los 0,3 s, así que la primera instalación se hace por almacenamiento USB y las siguientes mediante el agente. Carpeta `\ResidentFlash\ETSNAVI` |

## ActiveSync en Windows 10 y 11

En las versiones más recientes de Windows, ActiveSync se llama Windows Mobile Device Center (WMDC).

1. Instala WMDC 6.1 como administrador: primero `drvupdate-amd64.exe` y después `WMDC.exe`. Son paquetes de Microsoft, disponibles en archivos web.
2. En ETSNavi abre **Ajustes**, luego en el asistente el paso **Conexión con el dispositivo**, y haz clic en *Corregir la configuración*. El programa pide permisos de administrador y:
   - ejecuta los servicios `RapiMgr` y `WcesComm` en su propio proceso con la cuenta del sistema, porque sin ello WMDC en Windows 10 y 11 a menudo ni siquiera se conecta;
   - da al dispositivo más tiempo para responder (`WaitV2TimeoutSeconds = 30`) y activa el modo invitado (`GuestOnly = 1`), porque sin ello algunos dispositivos, como el Lark, se desconectan al cabo de unos segundos.
3. Conecta el dispositivo en modo ActiveSync. El Administrador de dispositivos debería mostrar **Microsoft Portable Devices, Microsoft USB Sync**.

El dispositivo se comunica con el PC a través de la red que crea ActiveSync. Allí el PC se llama `ppp_peer`, con la dirección 192.168.55.100. El firewall de Windows no molesta, porque las conexiones llegan a través del proceso local de WMDC.

## Copiar al dispositivo

En la página **Navegador** eliges cómo:

- **Cable, mediante ActiveSync**: la primera instalación en un dispositivo con ActiveSync funcional, como el Modecom.
- **Almacenamiento USB**: cuando ActiveSync no funciona en el dispositivo, como en el Lark. Es lento, un juego completo de archivos tarda unos minutos, pero siempre funciona.
- **Cable, mediante el agente**: a partir de la segunda vez. `ceagent.exe` se instala junto con el programa. Es un pequeño programa que arranca con el sistema del dispositivo, se conecta al PC y ejecuta órdenes: archivos, procesos, registro. Sustituye a ActiveSync, así que funciona incluso donde el fabricante lo estropeó. Si aún no hay agente, el programa pasa a ActiveSync por sí solo.

También puedes controlar el agente desde la línea de comandos mientras ETSNavi o `bin\ce.exe hub` están en marcha:

```powershell
bin\ce.exe devices
bin\ce.exe ls '\'
bin\ce.exe push file.txt '\SDMMC\file.txt'
bin\ce.exe ps
bin\ce.exe kill etsnavi.exe
bin\ce.exe reg 'HKLM\Init' 1
```

## El botón "Navegación" del menú del dispositivo

Los navegadores tienen en sus ajustes una **ruta del programa de navegación**. Configúrala como `etsnavi\etsnavi.exe`, en la tarjeta SD o en la memoria interna, allí donde se haya copiado el programa.

El Modecom FreeWAY SX2 guarda esta ruta en el registro: clave `HKCU\OEM\ShellEx\GPS`, valor `path` (valor de fábrica `ResidentFlash\AutoMapa EU\AutoMapa EU.exe`). Para cambiarla mediante el agente:

```powershell
bin\ce.exe regset 'HKCU\OEM\ShellEx\GPS' path sz 'SDMMC\etsnavi\etsnavi.exe'
```

Para volver a AutoMapa, ejecuta la misma orden con la ruta de fábrica.

## Diagnóstico

`bin\device\diag` contiene herramientas que se ejecutan en el dispositivo, por ejemplo desde el almacenamiento USB a través de la ruta de navegación:

- `cediag.exe` escribe `cediag.txt`: versiones del sistema y de .NET CF, procesos y claves importantes del registro (ActiveSync, inicio automático).
- `cemon.exe` registra durante 90 s qué procesos se inician y se detienen, por ejemplo si `rapisrv.exe` se cuelga.
- `nettest2.exe` comprueba si el dispositivo puede llegar al PC por TCP. Ejecuta `scripts\dev\nettest_server.ps1` en el PC al mismo tiempo.

## Capturas del navegador

El botón *Captura del navegador* de la página **Navegador** guarda lo que muestra la pantalla del dispositivo como archivo PNG en la carpeta `screenshots`. Funciona mediante el agente, así que ETSNavi debe estar en marcha en el navegador.
