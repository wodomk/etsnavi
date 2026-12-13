# ETSNavi

[English](README.md) | [Polski](README.pl.md) | [Deutsch](README.de.md) | **Español** | [Français](README.fr.md) | [Русский](README.ru.md)

**Un navegador de coche de verdad para Euro Truck Simulator 2**, que funciona en un viejo GPS con Windows CE (Modecom, Lark y similares) colocado junto a tu volante.

El dispositivo guarda en su memoria un mapa vectorial de la Europa de ETS2 y recibe del juego la posición, la velocidad y el destino del encargo por un cable USB, igual que los recibiría de los satélites GPS. Calcula la ruta, te guía por voz, muestra los carriles, los límites de velocidad y la hora del juego, y desde su menú puedes encender las luces del camión, los limpiaparabrisas o el freno de estacionamiento.

| | |
|---|---|
| ![Pantalla de inicio](docs/img/es/device_start.png) | ![Conducción con maniobra](docs/img/es/device_drive.png) |

![ETSNavi en el PC](docs/img/es/drive.png)

## Características

- **El mapa de ETS2 en el dispositivo**: carreteras, ciudades, empresas y puntos de interés generados a partir de los archivos de tu propio juego. Vista 3D inclinada, zoom que se adapta a la velocidad y vista cenital antes de cada maniobra.
- **Ruta al destino del encargo** (transportes especiales incluidos), o a un destino elegido en el menú del dispositivo: país, ciudad, empresa.
- **Guía por voz**: "A ciento cincuenta metros, gire a la derecha", rotondas con el número de salida, avisos de velocidad, salida de la ruta.
- **Asistente de carril**, límites de velocidad, nombres de carreteras tomados de las señales del juego, reloj del juego y hora de llegada en tiempo de juego.
- **Controles del camión** en la pantalla del dispositivo (luces, luces de emergencia, motor, limpiaparabrisas, frenos y más), con las teclas de tu perfil del juego.
- **Funciona en hardware modesto**: pantalla de 480x272, .NET Compact Framework 3.5, y la calidad del dibujado se ajusta sola en los dispositivos más lentos.
- **Agente propio en lugar de ActiveSync/RAPI**: actualiza por cable incluso en dispositivos cuyo fabricante estropeó ActiveSync.
- **Seis idiomas**: polaco, inglés, alemán, español, francés y ruso, en el PC y en el dispositivo.

## De un viaje real

Capturas del navegador durante un encargo a Cracovia en ETS2 (interfaz en polaco).

| | |
|---|---|
| ![Autopista: carga y pago en la barra superior](docs/img/game/highway.png) | ![Enlace cerca de Katowice: plazo de entrega](docs/img/game/deadline.png) |
| ![Gasolinera y aparcamiento por delante, autonomía](docs/img/game/range.png) | ![Salida en Cracovia con indicación de carril](docs/img/game/exit.png) |

## Cómo funciona

```
ETS2 --SCS SDK plugin--> ETSNavi.exe (PC) --TCP over USB (ActiveSync)--> etsnavi.exe (WinCE device)
                          |- EtsServer: telemetry, voice, keys             |- europe.bin map on the card
                          |- route planning (Node, truckermudgeon/maps)    |- drawing, menu, sound
                          '- agent hub (updates without ActiveSync)        '- ceagent.exe (RAPI replacement)
```

Por el cable solo viajan la posición, la ruta y las indicaciones (unos pocos KB/s). El dispositivo dibuja la imagen por sí mismo.

## Requisitos

- Windows 10 u 11 y Euro Truck Simulator 2 de Steam
- **Un navegador con Windows CE 5 o 6** y **.NET Compact Framework 3.5**, con un modo USB "ActiveSync". Probados: Modecom FreeWAY SX2, Lark FreeBird 50.9 ([dispositivos](docs/es/devices.md))
- Unos 12 GB de RAM y 2 GB de espacio en disco para generar el mapa a partir del juego una sola vez

Node.js, Git, el plugin del juego y el cálculo de rutas los instala el asistente de configuración.

## Instalación

1. Descarga `ETSNavi-<version>.zip` desde [Releases](../../releases) y descomprímelo, por ejemplo en `C:\ETSNavi`.
2. Ejecuta **ETSNavi.cmd**. En el primer inicio se abre el asistente de configuración:

   ![Asistente de configuración](docs/img/es/wizard.png)

   Te pregunta el idioma y luego comprueba, paso a paso, el juego y el plugin de telemetría, ActiveSync (Windows Mobile Device Center), Node.js y Git, el cálculo de rutas, el mapa de tu juego, la voz y el programa para el dispositivo. Para cada paso que falta te explica para qué sirve y dónde conseguirlo, y hace lo que puede con un solo botón. Al final crea accesos directos en el escritorio y en el menú Inicio.
3. En la página **Navegador** conecta el dispositivo (cable USB en modo ActiveSync, o como unidad), elige *¿Primera vez? Selecciona todo* y haz clic en *Copiar al dispositivo*.
4. En el dispositivo, configura la ruta del programa de navegación como `etsnavi\etsnavi.exe` ([dispositivos](docs/es/devices.md)).
5. Inicia ETS2 y conduce. Sin el juego puedes probarlo todo con *Probar sin el juego*.

**Voz**: las grabaciones no vienen incluidas, porque pertenecen a los fabricantes de navegadores. En la página *Voz* puedes añadir una voz de tu propio AutoMapa (un archivo `.voice`, p. ej. "Kinga") o de TomTom ([voces](docs/es/voices.md)).

![Voz](docs/img/es/voice.png)

### Desde el código fuente

```powershell
git clone https://github.com/wodomk/etsnavi.git
cd etsnavi
.\setup.ps1          # cálculo de rutas y plugin del SDK; con un dispositivo conectado también copia las bibliotecas de .NET CF
.\build.ps1          # bin\
bin\ETSNavi.exe
```

Detalles: [compilación](docs/en/building.md) (en inglés).

## Documentación

- [Dispositivos](docs/es/devices.md): navegadores compatibles, ActiveSync en Windows 10/11, el agente, el botón "Navegación"
- [Voces](docs/es/voices.md): añadir y elegir una voz
- [Compilación](docs/en/building.md) (en inglés): estructura del proyecto, compilación, herramientas para desarrolladores
- [Formato del mapa](docs/dev/map-format.md) y [protocolo](docs/dev/protocol.md) para desarrolladores (en inglés)

## Licencia

GPL-3.0. El proyecto usa código de [truckermudgeon/maps](https://github.com/truckermudgeon/maps), que también es GPL-3.0. Otros componentes: [THIRD_PARTY.md](THIRD_PARTY.md).

Proyecto de fans, sin relación con SCS Software. Euro Truck Simulator 2 es una marca registrada de SCS Software. Los datos del mapa se generan localmente a partir de tu copia del juego y nunca se distribuyen.
