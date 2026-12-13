# Nawigacje i połączenie z PC

## Wymagania wobec nawigacji

- **Windows CE 5.0 lub 6.0**. Tak działa większość tanich nawigacji z lat 2010-2020: Modecom, Lark, NavRoad, Goclever, Navitel serii E, Peiying. Garmin i TomTom mają własne systemy i nie zadziałają.
- **.NET Compact Framework 3.5**. W wielu nawigacjach jest fabrycznie, np. dla AutoMapy.
- **Tryb USB „ActiveSync”**, a nie tylko „pamięć masowa”. Tylko w nim nawigacja łączy się z grą. Czasem przełącza się go w ustawieniach USB albo w ustawieniach programu nawigacji.
- **Ekran 480x272.** Przy innej rozdzielczości interfejs trzeba by przeskalować.
- Im szybszy procesor, tym płynniej. Na MStar MSB2531 (800 MHz) jest ok. 12-20 klatek na sekundę.

## Przetestowane

| Urządzenie | Stan | Uwagi |
|---|---|---|
| Modecom FreeWAY SX2 | działa, ok. 15-20 kl./s | ActiveSync działa, aplikacja na karcie SD (`\SDMMC\etsnavi`) |
| Lark FreeBird 50.9 | działa, 7-14 kl./s | serwer RAPI w ROM-ie pada po 0,3 s, więc pierwsze wgranie przez pamięć USB, a kolejne przez agenta. Folder `\ResidentFlash\ETSNAVI` |

## ActiveSync na Windows 10 i 11

Na nowszych Windowsach ActiveSync nazywa się Windows Mobile Device Center (WMDC).

1. Zainstaluj WMDC 6.1 jako administrator: najpierw `drvupdate-amd64.exe`, potem `WMDC.exe`. To pakiety Microsoftu, dostępne w archiwach internetowych.
2. W ETSNavi otwórz **Ustawienia**, a w kreatorze krok **Połączenie z nawigacją**, i kliknij *Popraw ustawienia*. Program prosi o uprawnienia administratora i:
   - uruchamia usługi `RapiMgr` i `WcesComm` we własnym procesie jako konto systemowe, bo bez tego WMDC na Windows 10 i 11 często w ogóle nie łączy;
   - wydłuża czas na odpowiedź urządzenia (`WaitV2TimeoutSeconds = 30`) i włącza tryb gościa (`GuestOnly = 1`), bo bez tego część nawigacji, np. Lark, rozłącza się po kilku sekundach.
3. Podłącz nawigację w trybie ActiveSync. W Menedżerze urządzeń powinna pojawić się pozycja **Urządzenia przenośne Microsoft, Microsoft USB Sync**.

Nawigacja łączy się z PC przez sieć, którą tworzy ActiveSync. Komputer ma w niej nazwę `ppp_peer` i adres 192.168.55.100. Zapora Windows nie przeszkadza, bo połączenia przychodzą przez lokalny proces WMDC.

## Wgrywanie

Na stronie **Nawigacja** wybierasz sposób:

- **Kabel, przez ActiveSync**: pierwsze wgranie na nawigacje z działającym ActiveSync, np. Modecom.
- **Pamięć USB**: gdy ActiveSync w nawigacji nie działa, np. w Larku. Wolne, komplet plików wgrywa się kilka minut, ale działa zawsze.
- **Kabel, przez agenta**: od drugiego razu. Razem z aplikacją wgrywa się `ceagent.exe`, mały program, który sam startuje z systemem nawigacji, łączy się z PC i wykonuje polecenia: pliki, procesy, rejestr. Zastępuje ActiveSync, więc działa także tam, gdzie producent go zepsuł. Gdy agenta jeszcze nie ma, program sam przełączy się na ActiveSync.

Agentem można też sterować z wiersza poleceń, gdy działa ETSNavi albo `bin\ce.exe hub`:

```powershell
bin\ce.exe devices
bin\ce.exe ls '\'
bin\ce.exe push plik.txt '\SDMMC\plik.txt'
bin\ce.exe ps
bin\ce.exe kill etsnavi.exe
bin\ce.exe reg 'HKLM\Init' 1
```

## Przycisk „Nawigacja” w menu urządzenia

Nawigacje mają w ustawieniach **ścieżkę programu nawigacji**. Ustaw ją na `etsnavi\etsnavi.exe`, na karcie SD albo w pamięci wewnętrznej, tam gdzie wgrano program.

Modecom FreeWAY SX2 trzyma tę ścieżkę w rejestrze: klucz `HKCU\OEM\ShellEx\GPS`, wartość `path` (fabrycznie `ResidentFlash\AutoMapa EU\AutoMapa EU.exe`). Zmiana przez agenta:

```powershell
bin\ce.exe regset 'HKCU\OEM\ShellEx\GPS' path sz 'SDMMC\etsnavi\etsnavi.exe'
```

Żeby przywrócić AutoMapę, wpisz tą samą komendą fabryczną ścieżkę.

## Diagnostyka

W `bin\device\diag` są narzędzia, które uruchamia się na nawigacji, np. z pamięci USB przez ścieżkę nawigacji:

- `cediag.exe` zapisuje `cediag.txt`: wersję systemu i .NET CF, procesy oraz ważne klucze rejestru (ActiveSync, autostart).
- `cemon.exe` przez 90 s zapisuje, które procesy startują i kończą się, np. czy pada `rapisrv.exe`.
- `nettest2.exe` sprawdza, czy nawigacja połączy się z PC po TCP. Na PC uruchom wtedy `scripts\dev\nettest_server.ps1`.

## Zrzuty ekranu nawigacji

Przycisk *Zrzut ekranu nawigacji* na stronie **Nawigacja** zapisuje to, co jest akurat na ekranie urządzenia, jako plik PNG w folderze `screenshots`. Działa przez agenta, więc ETSNavi musi być uruchomiona na nawigacji.
