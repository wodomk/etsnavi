# Navigationsgeräte und die Verbindung zum PC

## Was das Gerät braucht

- **Windows CE 5.0 oder 6.0**. Darauf laufen die meisten günstigen Navigationsgeräte aus den Jahren 2010-2020: Modecom, Lark, NavRoad, Goclever, Navitel E-Serie, Peiying. Garmin und TomTom verwenden eigene Systeme und funktionieren nicht.
- **.NET Compact Framework 3.5**. Viele Geräte haben es ab Werk, zum Beispiel für AutoMapa.
- **Einen USB-Modus „ActiveSync“**, nicht nur „Massenspeicher“. Die Verbindung zum Spiel funktioniert nur in diesem Modus. Manchmal wird er in den USB-Einstellungen oder in den Einstellungen der Navigationssoftware umgeschaltet.
- **Einen 480x272-Bildschirm.** Für andere Auflösungen müsste die Oberfläche skaliert werden.
- Je schneller der Prozessor, desto flüssiger läuft es. Auf einem MStar MSB2531 (800 MHz) werden etwa 12-20 Bilder pro Sekunde erreicht.

## Getestet

| Gerät | Status | Hinweise |
|---|---|---|
| Modecom FreeWAY SX2 | funktioniert, etwa 15-20 fps | ActiveSync funktioniert, Programm auf der SD-Karte (`\SDMMC\etsnavi`) |
| Lark FreeBird 50.9 | funktioniert, 7-14 fps | der RAPI-Server im ROM stürzt nach 0,3 s ab, daher erfolgt die Erstinstallation über USB-Speicher und alle weiteren über den Agent. Ordner `\ResidentFlash\ETSNAVI` |

## ActiveSync unter Windows 10 und 11

Unter neueren Windows-Versionen heißt ActiveSync Windows Mobile Device Center (WMDC).

1. Installieren Sie WMDC 6.1 als Administrator: zuerst `drvupdate-amd64.exe`, dann `WMDC.exe`. Das sind Pakete von Microsoft, die in Webarchiven erhältlich sind.
2. Öffnen Sie in ETSNavi die Seite **Einstellungen**, dann im Assistenten den Schritt **Verbindung zum Gerät**, und klicken Sie auf *Einstellungen korrigieren*. Das Programm fragt nach Administratorrechten und:
   - führt die Dienste `RapiMgr` und `WcesComm` in einem eigenen Prozess unter dem Systemkonto aus, da WMDC unter Windows 10 und 11 ohne diese Änderung oft überhaupt keine Verbindung herstellt;
   - gibt dem Gerät mehr Zeit für die Antwort (`WaitV2TimeoutSeconds = 30`) und schaltet den Gastmodus ein (`GuestOnly = 1`), da sich manche Geräte wie das Lark sonst nach wenigen Sekunden trennen.
3. Verbinden Sie das Gerät im ActiveSync-Modus. Im Geräte-Manager sollte **Microsoft Portable Devices, Microsoft USB Sync** erscheinen.

Das Gerät kommuniziert mit dem PC über das Netzwerk, das ActiveSync einrichtet. Der PC heißt dort `ppp_peer` und hat die Adresse 192.168.55.100. Die Windows-Firewall stört nicht, da die Verbindungen über den lokalen WMDC-Prozess ankommen.

## Auf das Gerät kopieren

Auf der Seite **Navi** wählen Sie die Verbindungsart:

- **Kabel, über ActiveSync**: die Erstinstallation auf einem Gerät mit funktionierendem ActiveSync, etwa dem Modecom.
- **USB-Speicher**: wenn ActiveSync auf dem Gerät nicht funktioniert, wie beim Lark. Langsam, ein vollständiger Satz Dateien dauert einige Minuten, aber es funktioniert immer.
- **Kabel, über Agent**: ab dem zweiten Mal. `ceagent.exe` wird zusammen mit dem Programm installiert. Es ist ein kleines Programm, das mit dem System des Geräts startet, sich mit dem PC verbindet und Befehle ausführt: Dateien, Prozesse, Registrierung. Es ersetzt ActiveSync und funktioniert daher auch dort, wo der Hersteller ActiveSync kaputt gemacht hat. Ist noch kein Agent vorhanden, wechselt das Programm von selbst zu ActiveSync.

Solange ETSNavi oder `bin\ce.exe hub` läuft, können Sie den Agent auch über die Kommandozeile steuern:

```powershell
bin\ce.exe devices
bin\ce.exe ls '\'
bin\ce.exe push file.txt '\SDMMC\file.txt'
bin\ce.exe ps
bin\ce.exe kill etsnavi.exe
bin\ce.exe reg 'HKLM\Init' 1
```

## Die Taste „Navigation“ im Gerätemenü

Navigationsgeräte haben in ihren Einstellungen einen **Pfad zum Navigationsprogramm**. Stellen Sie ihn auf `etsnavi\etsnavi.exe` ein, auf der SD-Karte oder im internen Speicher, je nachdem, wohin das Programm kopiert wurde.

Das Modecom FreeWAY SX2 speichert diesen Pfad in der Registrierung: Schlüssel `HKCU\OEM\ShellEx\GPS`, Wert `path` (Werkseinstellung `ResidentFlash\AutoMapa EU\AutoMapa EU.exe`). So ändern Sie ihn über den Agent:

```powershell
bin\ce.exe regset 'HKCU\OEM\ShellEx\GPS' path sz 'SDMMC\etsnavi\etsnavi.exe'
```

Um AutoMapa zurückzuholen, führen Sie denselben Befehl mit dem Werkspfad aus.

## Diagnose

In `bin\device\diag` liegen Werkzeuge, die Sie auf dem Gerät ausführen, zum Beispiel vom USB-Speicher aus über den Navigationspfad:

- `cediag.exe` schreibt `cediag.txt`: System- und .NET-CF-Version, Prozesse und wichtige Registrierungsschlüssel (ActiveSync, Autostart).
- `cemon.exe` zeichnet 90 s lang auf, welche Prozesse starten und enden, zum Beispiel ob `rapisrv.exe` abstürzt.
- `nettest2.exe` prüft, ob das Gerät den PC über TCP erreicht. Starten Sie gleichzeitig `scripts\dev\nettest_server.ps1` auf dem PC.

## Screenshots vom Navi

Die Schaltfläche *Screenshot vom Navi* auf der Seite **Navi** speichert den aktuellen Bildschirm des Geräts als PNG-Datei im Ordner `screenshots`. Das funktioniert über den Agent, daher muss ETSNavi auf dem Navi laufen.
