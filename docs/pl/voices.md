# Lektor

Lektor to nagrania głosu, z których nawigacja składa komunikaty: słowa, liczby i polecenia. Nagrań nie ma w programie, bo należą do producentów nawigacji. Dodajesz je z własnych plików, z jednego z dwóch źródeł.

Najprościej zrobić to w programie: strona **Lektor**, przyciski *Dodaj głos z AutoMapy* i *Dodaj głosy TomTom*. Przycisk *Odsłuchaj* odtwarza próbkę, a *Używaj* wybiera głos.

## AutoMapa (zalecane, np. „Kinga”)

Potrzebny jest plik `.voice`, np. `Kinga (pl).voice`. Znajdziesz go na karcie SD nawigacji z AutoMapą (folder `AutoMapa\Voices`) albo w AutoMapie na PC.

Program rozpakowuje go do `data\voices\kinga`. Nagrania mają nazwy fraz (`witam.wav`, `skrec_w_prawo.wav`, `150.wav`), a ETSNavi układa z nich komunikaty jak AutoMapa: „Za sto pięćdziesiąt metrów skręć w prawo”, „Na rondzie zjedź trzecim zjazdem”, „Zwolnij”, „Jesteś poza trasą”.

Z wiersza poleceń:

```powershell
.\prepare-data.ps1 -SkipMap -AutomapaVoice 'D:\AutoMapa\Voices\Kinga (pl).voice' -VoiceName kinga
```

## TomTom

Potrzebny jest folder z plikami `.vif` i `.chk` (paczka głosów TomTom). Każdy głos trafia do `data\voices\dataNN`. Nagrania TomToma mają numery zamiast nazw. Ich znaczenie opisuje [tabela nagrań TomTom](../dev/tomtom-voice-samples.md).

```powershell
.\prepare-data.ps1 -SkipMap -TomTomVoices 'C:\glosy\TomTom'
```

## Wgranie na nawigację

Na stronie **Nawigacja** włącz przełącznik *Lektor* i kliknij *Wgraj na nawigację*. Na urządzeniu nagrania leżą w `etsnavi\voice\`. Nawigacja odtwarza komunikat jako jeden połączony dźwięk. Głośność i wyciszenie ustawisz w menu nawigacji.

Język lektora to język nagrań, a nie język programu. Polski głos mówi po polsku także wtedy, gdy program jest po angielsku.
