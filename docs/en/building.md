# Building and project layout

You do not need Visual Studio. Everything is compiled with the C# compilers that come with Windows (.NET Framework 4.x and 3.5).

```powershell
.\setup.ps1          # once: third_party\ (route planning, SDK plugin), ref\cf35 (from the device), Node packages
.\prepare-data.ps1   # data\ from your game
.\build.ps1          # bin\
```

`build.ps1 -NoDevice` builds only the PC part, for when you do not have `ref\cf35` yet.

## Layout

```
build.ps1, setup.ps1, prepare-data.ps1
lang/
  app/             texts of the PC program, server, simulator and agent hub (pl, en, de, es, fr, ru)
  device/          texts of the device program
src/
  common/          Lang.cs: translations, shared by the PC and the device
  pc/app/          ETSNavi.exe: window (Drive, Navigation, Voice, Settings), setup wizard, tray
  pc/server/       EtsServer.exe: telemetry (SCS SDK), routes, voice, keys, destination picker
  pc/common/       TCP server shared with the simulator
  pc/simulator/    Simulator.exe: drives a simulated route without the game
  device/etsnavi/  etsnavi.exe: the device program (.NET CF 3.5)
  device/ceagent/  ceagent.exe: the agent, a replacement for ActiveSync/RAPI
  device/diag/     diagnostic tools for the device
  tools/ce/        ce.exe: agent hub and commands
  tools/cetool/    cetool.exe: RAPI (ActiveSync) from the command line
  tools/mkmap/     GeoJSON and parser data to europe.bin
  tools/gfx/       MakeGfx.exe: graphics (signs, manoeuvres, lanes, POI icons)
  tools/mappreview/ MapPreview.exe: europe.bin preview as PNG
  tools/voice/     unpacking AutoMapa and TomTom voices
patches/           changes to truckermudgeon/maps (router, CityHash 1.0, game coordinates)
scripts/           icon, release package, developer tools
docs/
```

Folders created locally and ignored by git: `bin\`, `third_party\`, `ref\`, `data\`.

## Translations

Every text the user sees has a key in `lang/app/<code>.txt` or `lang/device/<code>.txt` (format `key=text`, `{0}` is an inserted value, `\n` a new line). A new text is added to all six files. Missing keys fall back to English, then Polish. Details: [protocol](../dev/protocol.md).

## Release package

```powershell
.\scripts\make-release.ps1      # dist\ETSNavi-<version>.zip: the program and the scripts the wizard uses
```

## Quick device update while developing

```powershell
.\scripts\dev\deploy-dev.ps1          # builds etsnavi.exe and replaces it on the device through the agent
```

## .NET CF 3.5 libraries (`ref\cf35`)

The device program is compiled with the C# 3.5 compiler from Windows, but against the .NET Compact Framework reference libraries: `mscorlib`, `System`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms`, `System.Core`. We do not distribute them. `setup.ps1` copies them from the device through ActiveSync (`\Windows\GAC_<name>_v3_5_0_0_cneutral_1.dll`). You only need to do it once, from any device with .NET CF 3.5 and working ActiveSync.

.NET CF limits to keep in mind when writing device code: there is no `File.ReadAllBytes`, `Environment.Exit`, `Graphics.DrawArc`, gradients or transparency (bitmap transparency comes from `ImageAttributes.SetColorKey`), and the Tahoma font lacks some Unicode characters.

## Map from the game

`prepare-data.ps1` runs, in order, the game file parser (truckermudgeon/maps with our changes), the road graph and roundabout generators, the road generator to GeoJSON in game coordinates (`ETSNAVI_RAW_COORDS=1`) and `src\tools\mkmap`. Output format: [map format](../dev/map-format.md). After a game update (new DLC or map) just run it again and copy the map to the device.

The device map is in game world metres, while the game measures distance and time its own way, at a scale of about 1:19. That is why the distance and time to the destination come from the game telemetry.
