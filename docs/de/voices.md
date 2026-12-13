# Stimmen

Die Stimme ist ein Satz von Aufnahmen (Wörter, Zahlen, Anweisungen), aus denen das Navi gesprochene Ansagen zusammensetzt. Die Aufnahmen sind nicht im Programm enthalten, da sie den Navi-Herstellern gehören. Sie fügen sie aus Ihren eigenen Dateien hinzu, aus einer von zwei Quellen.

Am einfachsten geht das im Programm: Seite **Stimme**, Schaltflächen *AutoMapa-Stimme hinzufügen* und *TomTom-Stimmen hinzufügen*. *Abspielen* spielt eine Hörprobe ab, *Verwenden* wählt die Stimme aus.

## AutoMapa (empfohlen, z. B. „Kinga“)

Sie benötigen eine `.voice`-Datei, zum Beispiel `Kinga (pl).voice`. Sie befindet sich auf der SD-Karte eines Navigationsgeräts mit AutoMapa (Ordner `AutoMapa\Voices`) oder in AutoMapa für PC.

Das Programm entpackt sie nach `data\voices\kinga`. Die Aufnahmen sind nach ihren Phrasen benannt (`witam.wav`, `skrec_w_prawo.wav`, `150.wav`), und ETSNavi setzt daraus Ansagen so zusammen wie AutoMapa: „In einhundertfünfzig Metern rechts abbiegen“, „Im Kreisverkehr die dritte Ausfahrt nehmen“, „Langsamer fahren“, „Sie haben die Route verlassen“.

Über die Kommandozeile:

```powershell
.\prepare-data.ps1 -SkipMap -AutomapaVoice 'D:\AutoMapa\Voices\Kinga (pl).voice' -VoiceName kinga
```

## TomTom

Sie benötigen einen Ordner mit `.vif`- und `.chk`-Dateien (ein TomTom-Stimmenpaket). Jede Stimme landet in `data\voices\dataNN`. TomTom-Aufnahmen haben Nummern statt Namen. Ihre Bedeutung steht in der [Tabelle der TomTom-Aufnahmen](../dev/tomtom-voice-samples.md) (Englisch).

```powershell
.\prepare-data.ps1 -SkipMap -TomTomVoices 'C:\voices\TomTom'
```

## Auf das Gerät kopieren

Schalten Sie auf der Seite **Navi** den Schalter *Stimme* ein und klicken Sie auf *Auf das Gerät kopieren*. Auf dem Gerät liegen die Aufnahmen in `etsnavi\voice\`. Das Navi spielt jede Ansage als einen zusammengesetzten Klang ab. Lautstärke und Stummschaltung finden Sie im Gerätemenü.

Die Sprache der Ansagen ist die Sprache der Aufnahmen, nicht die des Programms. Eine polnische Stimme spricht Polnisch, auch wenn das Programm auf Deutsch eingestellt ist.
