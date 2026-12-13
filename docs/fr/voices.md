# Voix

La voix est un ensemble d'enregistrements (mots, nombres, instructions) que la navigation combine en annonces parlées. Les enregistrements ne sont pas fournis avec le programme, car ils appartiennent aux fabricants de GPS. Vous les ajoutez depuis vos propres fichiers, à partir de l'une des deux sources ci-dessous.

Le plus simple est de passer par le programme : page **Voix**, boutons *Ajouter une voix AutoMapa* et *Ajouter des voix TomTom*. *Écouter* joue un extrait et *Utiliser* sélectionne la voix.

## AutoMapa (recommandé, par ex. « Kinga »)

Il vous faut un fichier `.voice`, par exemple `Kinga (pl).voice`. Il se trouve sur la carte SD d'un appareil de navigation équipé d'AutoMapa (dossier `AutoMapa\Voices`) ou dans AutoMapa pour PC.

Le programme le décompresse dans `data\voices\kinga`. Les enregistrements portent le nom de leur phrase (`witam.wav`, `skrec_w_prawo.wav`, `150.wav`), et ETSNavi en compose des annonces comme le fait AutoMapa : « Dans cent cinquante mètres, tournez à droite », « Au rond-point, prenez la troisième sortie », « Ralentissez », « Vous avez quitté l'itinéraire ».

En ligne de commande :

```powershell
.\prepare-data.ps1 -SkipMap -AutomapaVoice 'D:\AutoMapa\Voices\Kinga (pl).voice' -VoiceName kinga
```

## TomTom

Il vous faut un dossier contenant des fichiers `.vif` et `.chk` (un pack de voix TomTom). Chaque voix est placée dans `data\voices\dataNN`. Les enregistrements TomTom ont des numéros au lieu de noms. Leur signification figure dans le [tableau des extraits TomTom](../dev/tomtom-voice-samples.md) (en anglais).

```powershell
.\prepare-data.ps1 -SkipMap -TomTomVoices 'C:\voices\TomTom'
```

## Copie sur l'appareil

Sur la page **Navigation**, activez l'option *Voix* et cliquez sur *Copier sur l'appareil*. Sur l'appareil, les enregistrements se trouvent dans `etsnavi\voice\`. La navigation joue chaque annonce comme un seul son assemblé. Le volume et la coupure du son se règlent dans le menu de l'appareil.

La langue des annonces est celle des enregistrements, pas celle du programme. Une voix polonaise parle polonais même quand le programme est en français.
