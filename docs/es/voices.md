# Voces

La voz es un conjunto de grabaciones (palabras, números, instrucciones) que el navegador combina en indicaciones habladas. Las grabaciones no vienen incluidas en el programa porque pertenecen a los fabricantes de navegadores. Las añades desde tus propios archivos, a partir de una de dos fuentes.

Lo más fácil es hacerlo en el programa: la página **Voz**, botones *Añadir una voz de AutoMapa* y *Añadir voces de TomTom*. *Reproducir* reproduce una muestra y *Usar* selecciona la voz.

## AutoMapa (recomendado, p. ej. "Kinga")

Necesitas un archivo `.voice`, por ejemplo `Kinga (pl).voice`. Está en la tarjeta SD de un navegador con AutoMapa (carpeta `AutoMapa\Voices`) o en AutoMapa para PC.

El programa lo descomprime en `data\voices\kinga`. Las grabaciones llevan el nombre de su frase (`witam.wav`, `skrec_w_prawo.wav`, `150.wav`), y ETSNavi construye con ellas las indicaciones igual que AutoMapa: "A ciento cincuenta metros, gire a la derecha", "En la rotonda, tome la tercera salida", "Reduzca la velocidad", "Ha salido de la ruta".

Desde la línea de comandos:

```powershell
.\prepare-data.ps1 -SkipMap -AutomapaVoice 'D:\AutoMapa\Voices\Kinga (pl).voice' -VoiceName kinga
```

## TomTom

Necesitas una carpeta con archivos `.vif` y `.chk` (un paquete de voces de TomTom). Cada voz va a `data\voices\dataNN`. Las grabaciones de TomTom tienen números en lugar de nombres. Su significado figura en la [tabla de muestras de TomTom](../dev/tomtom-voice-samples.md).

```powershell
.\prepare-data.ps1 -SkipMap -TomTomVoices 'C:\voices\TomTom'
```

## Copiar al dispositivo

En la página **Navegador** activa el interruptor *Voz* y haz clic en *Copiar al dispositivo*. En el dispositivo, las grabaciones están en `etsnavi\voice\`. El navegador reproduce cada indicación como un único sonido unido. El volumen y el silencio están en el menú del dispositivo.

El idioma de las indicaciones es el de las grabaciones, no el del programa. Una voz polaca habla en polaco aunque el programa esté en español.
