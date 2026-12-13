# ETSNavi

**English** | [Polski](README.pl.md) | [Deutsch](README.de.md) | [Español](README.es.md) | [Français](README.fr.md) | [Русский](README.ru.md)

**A real car navigation for Euro Truck Simulator 2**, running on an old Windows CE GPS unit (Modecom, Lark and similar) standing next to your steering wheel.

The device keeps a vector map of the ETS2 Europe map in its memory and gets the position, speed and job destination from the game over a USB cable, just as it would from GPS satellites. It plans the route, guides you by voice, shows lanes, speed limits and the in-game time, and its menu can switch the truck's lights, wipers or parking brake.

| | |
|---|---|
| ![Start screen](docs/img/en/device_start.png) | ![Driving with a manoeuvre](docs/img/en/device_drive.png) |

![ETSNavi on the PC](docs/img/en/drive.png)

## Features

- **The ETS2 map on the device**: roads, cities, companies and points of interest built from your own game files. Tilted 3D view, zoom that follows your speed, top-down view before each manoeuvre.
- **Route to the job destination** (special transport included), or to a destination chosen in the device menu: country, city, company.
- **Voice guidance**: "In one hundred and fifty metres, turn right", roundabouts with the exit number, speed warnings, leaving the route.
- **Lane assist**, speed limits, road names from the in-game signs, game clock and arrival time in game time.
- **Truck controls** on the device screen (lights, hazard lights, engine, wipers, brakes and more), using the keys from your game profile.
- **Runs on weak hardware**: 480x272 screen, .NET Compact Framework 3.5, and drawing quality adapts automatically on slower devices.
- **Own agent instead of ActiveSync/RAPI**: updates over the cable even on devices whose maker broke ActiveSync.
- **Six languages**: Polish, English, German, Spanish, French and Russian, on the PC and on the device.

## From a real drive

Screenshots taken on the device during a job to Kraków in ETS2 (interface in Polish).

| | |
|---|---|
| ![Motorway: cargo and pay on the top bar](docs/img/game/highway.png) | ![Junction near Katowice: delivery deadline](docs/img/game/deadline.png) |
| ![Fuel station and parking ahead, fuel range](docs/img/game/range.png) | ![Exit in Kraków with lane hint](docs/img/game/exit.png) |

## How it works

```
ETS2 --SCS SDK plugin--> ETSNavi.exe (PC) --TCP over USB (ActiveSync)--> etsnavi.exe (WinCE device)
                          |- EtsServer: telemetry, voice, keys             |- europe.bin map on the card
                          |- route planning (Node, truckermudgeon/maps)    |- drawing, menu, sound
                          '- agent hub (updates without ActiveSync)        '- ceagent.exe (RAPI replacement)
```

Only the position, the route and the prompts travel over the cable (a few KB/s). The device draws the picture itself.

## Requirements

- Windows 10 or 11 and Euro Truck Simulator 2 from Steam
- **A navigation device with Windows CE 5 or 6** and **.NET Compact Framework 3.5**, with an "ActiveSync" USB mode. Tested: Modecom FreeWAY SX2, Lark FreeBird 50.9 ([devices](docs/en/devices.md))
- About 12 GB of RAM and 2 GB of disk space to build the map from the game once

Node.js, Git, the game plugin and route planning are installed by the setup wizard.

## Installation

1. Download `ETSNavi-<version>.zip` from [Releases](../../releases) and unpack it, for example to `C:\ETSNavi`.
2. Run **ETSNavi.cmd**. On the first start the setup wizard opens:

   ![Setup wizard](docs/img/en/wizard.png)

   It asks for your language, then checks the game and the telemetry plugin, ActiveSync (Windows Mobile Device Center), Node.js and Git, route planning, the map from your game, the voice and the device program, one step at a time. For every missing step it explains what it is for and where to get it, and does what it can with a single button. At the end it creates shortcuts on the desktop and in the Start menu.
3. On the **Navigation** page connect the device (USB cable in ActiveSync mode, or as a drive), choose *First time? Select everything* and click *Copy to the device*.
4. On the device, set the navigation program path to `etsnavi\etsnavi.exe` ([devices](docs/en/devices.md)).
5. Start ETS2 and drive. Without the game you can try everything with *Test without the game*.

**Voice**: the recordings are not included, because they belong to navigation makers. On the *Voice* page you can add a voice from your own AutoMapa (a `.voice` file, e.g. "Kinga") or TomTom ([voices](docs/en/voices.md)).

![Voice](docs/img/en/voice.png)

### From source

```powershell
git clone https://github.com/wodomk/etsnavi.git
cd etsnavi
.\setup.ps1          # route planning and the SDK plugin; with a connected device it also copies the .NET CF libraries
.\build.ps1          # bin\
bin\ETSNavi.exe
```

Details: [building](docs/en/building.md).

## Documentation

- [Devices](docs/en/devices.md): supported navigation units, ActiveSync on Windows 10/11, the agent, the "Navigation" button
- [Voices](docs/en/voices.md): adding and choosing a voice
- [Building](docs/en/building.md): project layout, building, developer tools
- [Map format](docs/dev/map-format.md) and [protocol](docs/dev/protocol.md) for developers

## License

GPL-3.0. The project uses code from [truckermudgeon/maps](https://github.com/truckermudgeon/maps), which is GPL-3.0 as well. Other components: [THIRD_PARTY.md](THIRD_PARTY.md).

A fan project, not affiliated with SCS Software. Euro Truck Simulator 2 is a trademark of SCS Software. The map data is built locally from your copy of the game and is never distributed.
