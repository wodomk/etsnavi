# Budowanie i struktura projektu

Visual Studio nie jest potrzebne. Wszystko kompilują kompilatory C# wbudowane w Windows (.NET Framework 4.x i 3.5).

```powershell
.\setup.ps1          # jednorazowo: third_party\ (wyznaczanie tras, wtyczka SDK), ref\cf35 (z nawigacji), paczki Node
.\prepare-data.ps1   # data\ z Twojej gry
.\build.ps1          # bin\
```

`build.ps1 -NoDevice` buduje tylko część na PC, gdy nie masz jeszcze `ref\cf35`.

## Struktura

```
build.ps1, setup.ps1, prepare-data.ps1
lang/
  app/             teksty programu na PC, serwera, symulatora i węzła agentów (pl, en, de, es, fr, ru)
  device/          teksty aplikacji na nawigacji
src/
  common/          Lang.cs: tłumaczenia, wspólne dla PC i nawigacji
  pc/app/          ETSNavi.exe: okno (Jazda, Nawigacja, Lektor, Ustawienia), kreator instalacji, zasobnik
  pc/server/       EtsServer.exe: telemetria (SCS SDK), trasy, lektor, klawisze, wybór celu
  pc/common/       serwer TCP wspólny z symulatorem
  pc/simulator/    Simulator.exe: jazda po sztucznej trasie bez gry
  device/etsnavi/  etsnavi.exe: aplikacja na nawigację (.NET CF 3.5)
  device/ceagent/  ceagent.exe: agent, zamiennik ActiveSync/RAPI
  device/diag/     narzędzia diagnostyczne na nawigację
  tools/ce/        ce.exe: węzeł agentów i polecenia
  tools/cetool/    cetool.exe: RAPI (ActiveSync) z wiersza poleceń
  tools/mkmap/     GeoJSON i dane parsera do europe.bin
  tools/gfx/       MakeGfx.exe: grafiki (znaki, manewry, pasy, ikony POI)
  tools/mappreview/ MapPreview.exe: podgląd europe.bin jako PNG
  tools/voice/     rozpakowywanie głosów AutoMapa i TomTom
patches/           poprawki do truckermudgeon/maps (router, CityHash 1.0, współrzędne gry)
scripts/           ikona, paczka do pobrania, narzędzia deweloperskie
docs/
```

Katalogi tworzone lokalnie i pomijane przez git: `bin\`, `third_party\`, `ref\`, `data\`.

## Tłumaczenia

Każdy tekst widoczny dla użytkownika ma klucz w `lang/app/<kod>.txt` albo `lang/device/<kod>.txt` (format `klucz=tekst`, `{0}` to wstawiana wartość, `\n` nowa linia). Nowy tekst dodaje się we wszystkich sześciu plikach. Brakujące klucze program bierze z angielskiego, a potem z polskiego. Szczegóły: [protokół](../dev/protocol.md).

## Paczka do pobrania

```powershell
.\scripts\make-release.ps1      # dist\ETSNavi-<wersja>.zip: program i skrypty, których używa kreator
```

## Szybka zmiana aplikacji na nawigacji

```powershell
.\scripts\dev\deploy-dev.ps1          # buduje etsnavi.exe i podmienia na nawigacji przez agenta
```

## Biblioteki .NET CF 3.5 (`ref\cf35`)

Aplikację na nawigację kompiluje kompilator C# 3.5 z Windows, ale z bibliotekami referencyjnymi .NET Compact Framework: `mscorlib`, `System`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms`, `System.Core`. Nie rozpowszechniamy ich. `setup.ps1` kopiuje je z nawigacji przez ActiveSync (`\Windows\GAC_<nazwa>_v3_5_0_0_cneutral_1.dll`). Wystarczy zrobić to raz, z dowolnej nawigacji z .NET CF 3.5 i działającym ActiveSync.

Ograniczenia .NET CF przy pisaniu kodu na nawigację: nie ma `File.ReadAllBytes`, `Environment.Exit`, `Graphics.DrawArc`, gradientów ani przezroczystości (przezroczystość bitmap daje `ImageAttributes.SetColorKey`), a części znaków Unicode brakuje w czcionce Tahoma.

## Mapa z gry

`prepare-data.ps1` uruchamia po kolei parser plików gry (truckermudgeon/maps z naszymi poprawkami), generator grafu dróg i rond, generator dróg do GeoJSON we współrzędnych gry (`ETSNAVI_RAW_COORDS=1`) i `src\tools\mkmap`. Format wyniku: [format mapy](../dev/map-format.md). Po aktualizacji gry (nowe DLC albo mapa) wystarczy uruchomić go ponownie i wgrać mapę.

Mapa na nawigacji jest w metrach świata gry, a gra liczy odległości i czas po swojemu, w skali ok. 1:19. Dlatego dystans i czas do celu pokazujemy z telemetrii gry.
