# Voices

The voice is a set of recordings (words, numbers, instructions) that the navigation combines into spoken prompts. The recordings are not included in the program because they belong to navigation makers. You add them from your own files, from one of two sources.

The easiest way is in the program: the **Voice** page, buttons *Add an AutoMapa voice* and *Add TomTom voices*. *Play* plays a sample and *Use* selects the voice.

## AutoMapa (recommended, e.g. "Kinga")

You need a `.voice` file, for example `Kinga (pl).voice`. It is on the SD card of a navigation device with AutoMapa (folder `AutoMapa\Voices`) or in AutoMapa for PC.

The program unpacks it to `data\voices\kinga`. The recordings are named after their phrases (`witam.wav`, `skrec_w_prawo.wav`, `150.wav`), and ETSNavi builds prompts from them the way AutoMapa does: "In one hundred and fifty metres, turn right", "At the roundabout take the third exit", "Slow down", "You have left the route".

From the command line:

```powershell
.\prepare-data.ps1 -SkipMap -AutomapaVoice 'D:\AutoMapa\Voices\Kinga (pl).voice' -VoiceName kinga
```

## TomTom

You need a folder with `.vif` and `.chk` files (a TomTom voice pack). Each voice goes to `data\voices\dataNN`. TomTom recordings have numbers instead of names. Their meaning is listed in the [TomTom sample table](../dev/tomtom-voice-samples.md).

```powershell
.\prepare-data.ps1 -SkipMap -TomTomVoices 'C:\voices\TomTom'
```

## Copying to the device

On the **Navigation** page turn on the *Voice* switch and click *Copy to the device*. On the device the recordings are in `etsnavi\voice\`. The navigation plays each prompt as one joined sound. Volume and mute are in the device menu.

The language of the prompts is the language of the recordings, not of the program. A Polish voice speaks Polish even when the program is in English.
