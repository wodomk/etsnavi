# ETSNavi

[English](README.md) | [Polski](README.pl.md) | **Deutsch** | [Español](README.es.md) | [Français](README.fr.md) | [Русский](README.ru.md)

**Ein echtes Autonavi für Euro Truck Simulator 2**, das auf einem alten Windows-CE-Navigationsgerät (Modecom, Lark und ähnliche) neben Ihrem Lenkrad läuft.

Das Gerät hat eine Vektorkarte der ETS2-Europakarte im Speicher und bekommt Position, Geschwindigkeit und Auftragsziel über ein USB-Kabel aus dem Spiel, genau so, wie es sie sonst von GPS-Satelliten bekäme. Es plant die Route, führt Sie per Sprachansage, zeigt Fahrspuren, Tempolimits und die Spielzeit an, und über sein Menü lassen sich Licht, Scheibenwischer oder Feststellbremse des Lkw schalten.

| | |
|---|---|
| ![Startbildschirm](docs/img/de/device_start.png) | ![Fahrt mit Manöver](docs/img/de/device_drive.png) |

![ETSNavi auf dem PC](docs/img/de/drive.png)

## Funktionen

- **Die ETS2-Karte auf dem Gerät**: Straßen, Städte, Firmen und Sehenswürdigkeiten, erstellt aus Ihren eigenen Spieldateien. Geneigte 3D-Ansicht, Zoom passend zur Geschwindigkeit, Draufsicht vor jedem Manöver.
- **Route zum Auftragsziel** (auch bei Sondertransporten) oder zu einem im Gerätemenü gewählten Ziel: Land, Stadt, Firma.
- **Sprachführung**: „In einhundertfünfzig Metern rechts abbiegen“, Kreisverkehre mit Nummer der Ausfahrt, Warnungen bei zu hoher Geschwindigkeit, Verlassen der Route.
- **Spurassistent**, Tempolimits, Straßennamen von den Schildern im Spiel, Spieluhr und Ankunftszeit in Spielzeit.
- **Lkw-Steuerung** auf dem Bildschirm des Geräts (Licht, Warnblinker, Motor, Scheibenwischer, Bremsen und mehr) mit den Tasten aus Ihrem Spielprofil.
- **Läuft auf schwacher Hardware**: 480x272-Bildschirm, .NET Compact Framework 3.5, und auf langsameren Geräten passt sich die Darstellungsqualität automatisch an.
- **Eigener Agent statt ActiveSync/RAPI**: Updates per Kabel auch auf Geräten, bei denen der Hersteller ActiveSync kaputt gemacht hat.
- **Sechs Sprachen**: Polnisch, Englisch, Deutsch, Spanisch, Französisch und Russisch, auf dem PC und auf dem Gerät.

## Aus einer echten Fahrt

Screenshots vom Navi während eines Auftrags nach Krakau in ETS2 (Oberfläche auf Polnisch).

| | |
|---|---|
| ![Autobahn: Ladung und Lohn in der oberen Leiste](docs/img/game/highway.png) | ![Kreuz bei Katowice: Lieferfrist](docs/img/game/deadline.png) |
| ![Tankstelle und Parkplatz voraus, Reichweite](docs/img/game/range.png) | ![Ausfahrt in Krakau mit Spurhinweis](docs/img/game/exit.png) |

## So funktioniert es

```
ETS2 --SCS SDK plugin--> ETSNavi.exe (PC) --TCP over USB (ActiveSync)--> etsnavi.exe (WinCE device)
                          |- EtsServer: telemetry, voice, keys             |- europe.bin map on the card
                          |- route planning (Node, truckermudgeon/maps)    |- drawing, menu, sound
                          '- agent hub (updates without ActiveSync)        '- ceagent.exe (RAPI replacement)
```

Über das Kabel gehen nur Position, Route und Ansagen (wenige KB/s). Das Bild zeichnet das Gerät selbst.

## Voraussetzungen

- Windows 10 oder 11 und Euro Truck Simulator 2 von Steam
- **Ein Navigationsgerät mit Windows CE 5 oder 6** und **.NET Compact Framework 3.5** mit einem USB-Modus „ActiveSync“. Getestet: Modecom FreeWAY SX2, Lark FreeBird 50.9 ([Geräte](docs/de/devices.md))
- Etwa 12 GB RAM und 2 GB Speicherplatz, um die Karte einmalig aus dem Spiel zu erstellen

Node.js, Git, das Spiel-Plugin und die Routenplanung installiert der Einrichtungsassistent.

## Installation

1. Laden Sie `ETSNavi-<version>.zip` unter [Releases](../../releases) herunter und entpacken Sie es, zum Beispiel nach `C:\ETSNavi`.
2. Starten Sie **ETSNavi.cmd**. Beim ersten Start öffnet sich der Einrichtungsassistent:

   ![Einrichtungsassistent](docs/img/de/wizard.png)

   Er fragt nach Ihrer Sprache und prüft dann Schritt für Schritt das Spiel und das Telemetrie-Plugin, ActiveSync (Windows Mobile Device Center), Node.js und Git, die Routenplanung, die Karte aus Ihrem Spiel, die Stimme und das Programm für das Gerät. Zu jedem fehlenden Schritt erklärt er, wozu er dient und woher Sie ihn bekommen, und erledigt mit einer einzigen Schaltfläche, was er kann. Zum Schluss legt er Verknüpfungen auf dem Desktop und im Startmenü an.
3. Verbinden Sie auf der Seite **Navi** das Gerät (USB-Kabel im ActiveSync-Modus oder als Laufwerk), wählen Sie *Zum ersten Mal? Alles auswählen* und klicken Sie auf *Auf das Gerät kopieren*.
4. Stellen Sie auf dem Gerät den Pfad des Navigationsprogramms auf `etsnavi\etsnavi.exe` ein ([Geräte](docs/de/devices.md)).
5. Starten Sie ETS2 und fahren Sie los. Ohne Spiel können Sie alles mit *Ohne Spiel testen* ausprobieren.

**Stimme**: Die Aufnahmen sind nicht enthalten, da sie den Navi-Herstellern gehören. Auf der Seite *Stimme* können Sie eine Stimme aus Ihrem eigenen AutoMapa (eine `.voice`-Datei, z. B. „Kinga“) oder TomTom hinzufügen ([Stimmen](docs/de/voices.md)).

![Stimme](docs/img/de/voice.png)

### Aus dem Quellcode

```powershell
git clone https://github.com/wodomk/etsnavi.git
cd etsnavi
.\setup.ps1          # Routenplanung und SDK-Plugin; bei verbundenem Gerät werden auch die .NET-CF-Bibliotheken kopiert
.\build.ps1          # bin\
bin\ETSNavi.exe
```

Details: [Erstellen](docs/en/building.md) (Englisch).

## Dokumentation

- [Geräte](docs/de/devices.md): unterstützte Navigationsgeräte, ActiveSync unter Windows 10/11, der Agent, die Taste „Navigation“
- [Stimmen](docs/de/voices.md): Stimme hinzufügen und auswählen
- [Erstellen](docs/en/building.md) (Englisch): Projektaufbau, Erstellen, Entwicklerwerkzeuge
- [Kartenformat](docs/dev/map-format.md) und [Protokoll](docs/dev/protocol.md) für Entwickler (Englisch)

## Lizenz

GPL-3.0. Das Projekt verwendet Code aus [truckermudgeon/maps](https://github.com/truckermudgeon/maps), das ebenfalls unter GPL-3.0 steht. Weitere Komponenten: [THIRD_PARTY.md](THIRD_PARTY.md).

Ein Fanprojekt ohne Verbindung zu SCS Software. Euro Truck Simulator 2 ist eine Marke von SCS Software. Die Kartendaten werden lokal aus Ihrer Kopie des Spiels erstellt und niemals weitergegeben.
