# ETSNavi na tablecie z Androidem

Port programu z nawigacji WinCE (`src/device/etsnavi`) na Androida 4.4+ (API 19), np. Lenovo Tab 2 A7-10F.
Ta sama mapa (`europe.bin`), lektor i protokół; strona PC (EtsServer, symulator) bez zmian.

## Z ETSNavi.exe (zwykły sposób)

1. Na tablecie włącz debugowanie USB, podłącz kabel i zezwól na debugowanie z tego komputera.
2. W ETSNavi na PC: **Nawigacja > Tablet Android**, „Pierwszy raz? Zaznacz wszystko”, **Wgraj na nawigację**.
   Program instaluje aplikację (`bin\android\etsnavi.apk`), wgrywa mapę i lektora do `/sdcard/etsnavi` i ją uruchamia.
3. Gdy wybrany jest „Tablet Android”, ETSNavi uruchamia w tle przekaźnik USB (`bin\AdbRelay.exe`), więc wystarczy
   kabel. „Zrzut ekranu nawigacji” robi zrzut tabletu (`screenshots\`).

Wymaga `adb` (Android Studio albo samo SDK platform-tools).

## Połączenie (na tablecie: Menu > Ustawienia > Połączenie)

- **Kabel USB**: Android 4.4 nie ma `adb reverse`, więc aplikacja nasłuchuje na `127.0.0.1:47001` tabletu, a przekaźnik
  (`src/tools/adbrelay`) robi `adb forward tcp:47002 tcp:47001` i łączy to z serwerem ETSNavi na PC (`127.0.0.1:47001`).
  Bez ETSNavi.exe: `AdbRelay.cmd` (np. `AdbRelay.cmd --server 127.0.0.1:47011` dla `Simulator.exe --port 47011`).
- **Wi-Fi**: wpisz adres IP komputera (`192.168.1.10` albo `192.168.1.10:47011`). Zapora Windows musi wpuszczać port 47001.

## Budowanie

```powershell
.\build.ps1 -Android          # z katalogu projektu: PC + aplikacja na tablet -> bin\android\etsnavi.apk
```

Potrzebne jest Android Studio: z niego `build.ps1` bierze JDK (`C:\Program Files\Android\Android Studio\jbr`)
i SDK (`%LOCALAPPDATA%\Android\Sdk`). Przy innych ścieżkach ustaw `JAVA_HOME` i `ANDROID_HOME` albo wpisz
`sdk.dir=...` do `src\android\local.properties` (tego pliku nie ma w gicie). Pierwszy build pobiera Gradle
i biblioteki, więc trwa dłużej i wymaga internetu.

Bez `-Android` budowana jest tylko część PC i WinCE. Wgrywanie na tablet używa wtedy APK zbudowanego wcześniej,
a gdy go nie ma, ETSNavi zgłasza brak pliku. W paczce z wydania APK jest już gotowy.

Albo Android Studio (File > Open > `src/android`). Kreator nowego projektu w Android Studio nie pozwala wybrać API 19,
ale Gradle nadal to buduje: `minSdk = 19` jest ustawione ręcznie. `deploy.ps1` wgrywa przez adb bez ETSNavi.exe.

## Jak to jest zbudowane

- `MapGL`: mapa na GPU (OpenGL ES 2, MSAA 4x). Geometria dróg powstaje raz na kafelek, w metrach; obrót, zoom
  i pochylenie 3D liczy shader (ta sama projekcja co `Proj` z WinCE). Na Tab 2 A7-10F ok. 60 fps.
- `NavView`: panele jazdy, napisy, POI, ciężarówka i menu na zwykłym View z akceleracją sprzętową, nad mapą.
  Wszystko wektorowe (`Icons`), bez `gfx/*.bmp`. Tłumaczenia: `lang/device` + `assets/android`.
- Kamera: zoom zależny od prędkości i odległości do manewru (płynnie, w skali logarytmicznej), przed skrętem
  łagodne przejście 3D -> widok z góry. Po wyznaczeniu nowej trasy podgląd całej trasy przez ok. 6 s
  (dotknięcie mapy lub Wstecz pomija); przy bardzo długiej trasie w podglądzie tylko trasa.
- Wstecz: w menu krok wstecz, na mapie pytanie o zamknięcie. Pełny ekran (immersive), ekran nie gaśnie.
- Głośność: przyciski tabletu (systemowa) i Ustawienia > Głośność (aplikacji).
