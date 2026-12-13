# Navigation devices and the PC connection

## What the device needs

- **Windows CE 5.0 or 6.0**. Most cheap navigation units from 2010-2020 run it: Modecom, Lark, NavRoad, Goclever, Navitel E series, Peiying. Garmin and TomTom use their own systems and will not work.
- **.NET Compact Framework 3.5**. Many units have it from the factory, for example for AutoMapa.
- **An "ActiveSync" USB mode**, not only "mass storage". The connection to the game works only in this mode. Sometimes it is switched in the USB settings or in the settings of the navigation software.
- **A 480x272 screen.** Other resolutions would need the interface to be scaled.
- The faster the processor, the smoother it runs. On a MStar MSB2531 (800 MHz) it reaches about 12-20 frames per second.

## Tested

| Device | Status | Notes |
|---|---|---|
| Modecom FreeWAY SX2 | works, about 15-20 fps | ActiveSync works, program on the SD card (`\SDMMC\etsnavi`) |
| Lark FreeBird 50.9 | works, 7-14 fps | the RAPI server in its ROM crashes after 0.3 s, so the first install goes through USB storage and later ones through the agent. Folder `\ResidentFlash\ETSNAVI` |

## ActiveSync on Windows 10 and 11

On newer Windows versions ActiveSync is called Windows Mobile Device Center (WMDC).

1. Install WMDC 6.1 as administrator: first `drvupdate-amd64.exe`, then `WMDC.exe`. These are Microsoft packages, available in web archives.
2. In ETSNavi open **Settings**, then in the wizard the step **Connection to the device**, and click *Fix the settings*. The program asks for administrator rights and:
   - runs the `RapiMgr` and `WcesComm` services in their own process under the system account, because without it WMDC on Windows 10 and 11 often does not connect at all;
   - gives the device more time to answer (`WaitV2TimeoutSeconds = 30`) and turns on guest mode (`GuestOnly = 1`), because without it some devices, such as the Lark, disconnect after a few seconds.
3. Connect the device in ActiveSync mode. Device Manager should show **Microsoft Portable Devices, Microsoft USB Sync**.

The device talks to the PC over the network that ActiveSync creates. The PC is called `ppp_peer` there, with the address 192.168.55.100. The Windows firewall does not get in the way, because the connections arrive through the local WMDC process.

## Copying to the device

On the **Navigation** page you choose how:

- **Cable, via ActiveSync**: the first install on a device with working ActiveSync, such as the Modecom.
- **USB storage**: when ActiveSync does not work on the device, as on the Lark. Slow, a full set of files takes a few minutes, but it always works.
- **Cable, via agent**: from the second time on. `ceagent.exe` is installed together with the program. It is a small program that starts with the device's system, connects to the PC and carries out commands: files, processes, registry. It replaces ActiveSync, so it works even where the maker broke it. If there is no agent yet, the program switches to ActiveSync by itself.

You can also control the agent from the command line while ETSNavi or `bin\ce.exe hub` is running:

```powershell
bin\ce.exe devices
bin\ce.exe ls '\'
bin\ce.exe push file.txt '\SDMMC\file.txt'
bin\ce.exe ps
bin\ce.exe kill etsnavi.exe
bin\ce.exe reg 'HKLM\Init' 1
```

## The "Navigation" button in the device menu

Navigation devices have a **navigation program path** in their settings. Set it to `etsnavi\etsnavi.exe`, on the SD card or in the internal memory, wherever the program was copied.

The Modecom FreeWAY SX2 keeps this path in the registry: key `HKCU\OEM\ShellEx\GPS`, value `path` (factory value `ResidentFlash\AutoMapa EU\AutoMapa EU.exe`). To change it through the agent:

```powershell
bin\ce.exe regset 'HKCU\OEM\ShellEx\GPS' path sz 'SDMMC\etsnavi\etsnavi.exe'
```

To bring AutoMapa back, run the same command with the factory path.

## Diagnostics

`bin\device\diag` holds tools you run on the device, for example from USB storage through the navigation path:

- `cediag.exe` writes `cediag.txt`: system and .NET CF versions, processes and important registry keys (ActiveSync, autostart).
- `cemon.exe` records for 90 s which processes start and stop, for example whether `rapisrv.exe` crashes.
- `nettest2.exe` checks whether the device can reach the PC over TCP. Run `scripts\dev\nettest_server.ps1` on the PC at the same time.

## Device screenshots

The *Device screenshot* button on the **Navigation** page saves whatever is on the device screen as a PNG file in the `screenshots` folder. It works through the agent, so ETSNavi must be running on the device.
