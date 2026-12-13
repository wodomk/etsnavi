# ETSNavi

[English](README.md) | **Polski** | [Deutsch](README.de.md) | [Español](README.es.md) | [Français](README.fr.md) | [Русский](README.ru.md)

**Prawdziwa nawigacja samochodowa do Euro Truck Simulator 2** na starym GPS-ie z Windows CE (Modecom, Lark i podobne), postawionym przy kierownicy.

Nawigacja ma w pamięci wektorową mapę Europy z ETS2, a pozycję, prędkość i cel zlecenia dostaje z gry po kablu USB, tak jak od satelitów GPS. Wyznacza trasę, prowadzi głosem, pokazuje pasy ruchu, ograniczenia prędkości i godzinę w grze, a z jej menu włączysz w ciężarówce światła, wycieraczki czy hamulec postojowy.

| | |
|---|---|
| ![Ekran startowy](docs/img/pl/device_start.png) | ![Jazda z manewrem](docs/img/pl/device_drive.png) |

![ETSNavi na PC](docs/img/pl/drive.png)

## Co potrafi

- **Mapa ETS2 na nawigacji**: drogi, miasta, firmy i punkty POI zbudowane z plików Twojej gry. Widok pochylony 3D, przybliżenie zależne od prędkości i widok z góry przed każdym manewrem.
- **Trasa do celu zlecenia** (także transport specjalny) albo do celu wybranego w menu nawigacji: kraj, miasto, firma.
- **Lektor**: „Za sto pięćdziesiąt metrów skręć w prawo”, ronda z numerem zjazdu, ostrzeżenie o prędkości, zjazd z trasy.
- **Asystent pasa ruchu**, ograniczenia prędkości, nazwy dróg z oznakowania w grze, zegar gry i czas dojazdu w czasie gry.
- **Sterowanie ciężarówką** z ekranu nawigacji (światła, awaryjne, silnik, wycieraczki, hamulce i więcej) klawiszami z Twojego profilu gry.
- **Działa na słabym sprzęcie**: ekran 480x272, .NET Compact Framework 3.5, a na wolniejszych urządzeniach jakość rysowania dopasowuje się sama.
- **Własny agent zamiast ActiveSync/RAPI**: aktualizacje po kablu także na nawigacjach, w których producent zepsuł ActiveSync.
- **Sześć języków**: polski, angielski, niemiecki, hiszpański, francuski i rosyjski, na PC i na nawigacji.

## Z prawdziwej jazdy

Zrzuty z nawigacji w trakcie zlecenia do Krakowa w ETS2.

| | |
|---|---|
| ![Autostrada: ładunek i zarobek na górnym pasku](docs/img/game/highway.png) | ![Węzeł pod Katowicami: termin dostawy](docs/img/game/deadline.png) |
| ![Stacja paliw i parking przed nami, zasięg](docs/img/game/range.png) | ![Zjazd w Krakowie z podpowiedzią pasa](docs/img/game/exit.png) |

## Jak to działa

```
ETS2 --wtyczka SCS SDK--> ETSNavi.exe (PC) --TCP po USB (ActiveSync)--> etsnavi.exe (nawigacja WinCE)
                           |- EtsServer: telemetria, lektor, klawisze       |- mapa europe.bin na karcie
                           |- wyznaczanie tras (Node, truckermudgeon/maps)  |- rysowanie, menu, dźwięk
                           '- węzeł agentów (wgrywanie bez ActiveSync)      '- ceagent.exe (zamiennik RAPI)
```

Kablem płynie tylko pozycja, trasa i komunikaty (kilka KB/s). Obraz rysuje sama nawigacja.

## Czego potrzebujesz

- Windows 10 lub 11 i Euro Truck Simulator 2 ze Steama
- **Nawigację z Windows CE 5 lub 6** i **.NET Compact Framework 3.5**, z trybem USB „ActiveSync”. Przetestowane: Modecom FreeWAY SX2, Lark FreeBird 50.9 ([urządzenia](docs/pl/devices.md))
- około 12 GB RAM i 2 GB miejsca na jednorazowe zbudowanie mapy z gry

Node.js, Git, wtyczkę do gry i wyznaczanie tras instaluje kreator.

## Instalacja

1. Pobierz `ETSNavi-<wersja>.zip` z [Releases](../../releases) i rozpakuj, np. do `C:\ETSNavi`.
2. Uruchom **ETSNavi.cmd**. Przy pierwszym starcie otworzy się kreator instalacji:

   ![Kreator instalacji](docs/img/pl/wizard.png)

   Najpierw pyta o język, potem po kolei sprawdza grę i wtyczkę telemetrii, ActiveSync (Windows Mobile Device Center), Node.js i Git, wyznaczanie tras, mapę z Twojej gry, lektora i program na nawigację. Przy każdym brakującym kroku tłumaczy, do czego on służy i skąd go wziąć, a co się da, robi sam jednym przyciskiem. Na koniec tworzy skróty na pulpicie i w menu Start.
3. Na stronie **Nawigacja** podłącz urządzenie (kabel USB w trybie ActiveSync albo jako dysk), wybierz *Pierwszy raz? Zaznacz wszystko* i kliknij *Wgraj na nawigację*.
4. W nawigacji ustaw ścieżkę programu nawigacji na `etsnavi\etsnavi.exe` ([urządzenia](docs/pl/devices.md)).
5. Uruchom ETS2 i jedź. Bez gry wszystko sprawdzisz przyciskiem *Test bez gry*.

**Lektor**: nagrań nie ma w programie, bo należą do producentów nawigacji. Na stronie *Lektor* dodasz głos z własnej AutoMapy (plik `.voice`, np. „Kinga”) albo TomToma ([lektor](docs/pl/voices.md)).

![Lektor](docs/img/pl/voice.png)

### Ze źródeł

```powershell
git clone https://github.com/wodomk/etsnavi.git
cd etsnavi
.\setup.ps1          # wyznaczanie tras i wtyczka SDK; z podłączoną nawigacją kopiuje też biblioteki .NET CF
.\build.ps1          # bin\
bin\ETSNavi.exe
```

Szczegóły: [budowanie](docs/pl/building.md).

## Dokumentacja

- [Urządzenia](docs/pl/devices.md): obsługiwane nawigacje, ActiveSync na Windows 10/11, agent, przycisk „Nawigacja”
- [Lektor](docs/pl/voices.md): dodawanie i wybór głosu
- [Budowanie](docs/pl/building.md): struktura projektu, budowanie, narzędzia deweloperskie
- [Format mapy](docs/dev/map-format.md) i [protokół](docs/dev/protocol.md) dla programistów (po angielsku)

## Licencja

GPL-3.0. Projekt korzysta z kodu [truckermudgeon/maps](https://github.com/truckermudgeon/maps), też na licencji GPL-3.0. Pozostałe składniki: [THIRD_PARTY.md](THIRD_PARTY.md).

Projekt fanowski, niezwiązany z SCS Software. Euro Truck Simulator 2 jest znakiem towarowym SCS Software. Dane mapy powstają lokalnie z Twojej kopii gry i nigdy nie są rozpowszechniane.
