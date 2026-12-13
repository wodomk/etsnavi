# ETSNavi

[English](README.md) | [Polski](README.pl.md) | [Deutsch](README.de.md) | [Español](README.es.md) | **Français** | [Русский](README.ru.md)

**Une vraie navigation automobile pour Euro Truck Simulator 2**, qui tourne sur un vieux GPS sous Windows CE (Modecom, Lark et autres) posé à côté de votre volant.

L'appareil garde en mémoire une carte vectorielle de l'Europe d'ETS2 et reçoit du jeu la position, la vitesse et la destination de la livraison par un câble USB, exactement comme il les recevrait des satellites GPS. Il calcule l'itinéraire, vous guide à la voix, affiche les voies, les limitations de vitesse et l'heure du jeu, et son menu permet d'actionner les feux, les essuie-glaces ou le frein de stationnement du camion.

| | |
|---|---|
| ![Écran de démarrage](docs/img/fr/device_start.png) | ![Conduite avec manœuvre](docs/img/fr/device_drive.png) |

![ETSNavi sur le PC](docs/img/fr/drive.png)

## Fonctionnalités

- **La carte d'ETS2 sur l'appareil** : routes, villes, entreprises et points d'intérêt, générés à partir de vos propres fichiers du jeu. Vue 3D inclinée, zoom qui suit votre vitesse, vue du dessus avant chaque manœuvre.
- **Itinéraire vers la destination de la livraison** (convois exceptionnels compris), ou vers une destination choisie dans le menu de l'appareil : pays, ville, entreprise.
- **Guidage vocal** : « Dans cent cinquante mètres, tournez à droite », ronds-points avec le numéro de sortie, alertes de vitesse, sortie de l'itinéraire.
- **Assistant de voie**, limitations de vitesse, noms de routes tirés des panneaux du jeu, horloge du jeu et heure d'arrivée en temps de jeu.
- **Commandes du camion** sur l'écran de l'appareil (feux, warnings, moteur, essuie-glaces, freins et plus encore), avec les touches de votre profil de jeu.
- **Fonctionne sur du matériel modeste** : écran 480x272, .NET Compact Framework 3.5, et la qualité du rendu s'adapte automatiquement sur les appareils plus lents.
- **Son propre agent au lieu d'ActiveSync/RAPI** : mises à jour par le câble même sur les appareils dont le fabricant a cassé ActiveSync.
- **Six langues** : polonais, anglais, allemand, espagnol, français et russe, sur le PC comme sur l'appareil.

## D'un vrai trajet

Captures de l'appareil pendant une livraison vers Cracovie dans ETS2 (interface en polonais).

| | |
|---|---|
| ![Autoroute : chargement et rémunération dans la barre du haut](docs/img/game/highway.png) | ![Échangeur près de Katowice : délai de livraison](docs/img/game/deadline.png) |
| ![Station-service et parking devant, autonomie](docs/img/game/range.png) | ![Sortie à Cracovie avec indication de voie](docs/img/game/exit.png) |

## Fonctionnement

```
ETS2 --plugin SCS SDK--> ETSNavi.exe (PC) --TCP via USB (ActiveSync)------> etsnavi.exe (appareil WinCE)
                          |- EtsServer : télémétrie, voix, touches            |- carte europe.bin sur la carte SD
                          |- calcul d'itinéraire (Node, truckermudgeon/maps)  |- dessin, menu, son
                          '- hub d'agents (mises à jour sans ActiveSync)      '- ceagent.exe (remplace RAPI)
```

Seuls la position, l'itinéraire et les annonces passent par le câble (quelques Ko/s). L'appareil dessine l'image lui-même.

## Configuration requise

- Windows 10 ou 11 et Euro Truck Simulator 2 sur Steam
- **Un appareil de navigation sous Windows CE 5 ou 6** avec **.NET Compact Framework 3.5** et un mode USB « ActiveSync ». Testés : Modecom FreeWAY SX2, Lark FreeBird 50.9 ([appareils](docs/fr/devices.md))
- Environ 12 Go de RAM et 2 Go d'espace disque pour générer une fois la carte à partir du jeu

Node.js, Git, le plugin du jeu et le calcul d'itinéraire sont installés par l'assistant de configuration.

## Installation

1. Téléchargez `ETSNavi-<version>.zip` depuis les [Releases](../../releases) et décompressez-le, par exemple dans `C:\ETSNavi`.
2. Lancez **ETSNavi.cmd**. Au premier démarrage, l'assistant de configuration s'ouvre :

   ![Assistant de configuration](docs/img/fr/wizard.png)

   Il vous demande votre langue, puis vérifie une étape après l'autre le jeu et le plugin de télémétrie, ActiveSync (Windows Mobile Device Center), Node.js et Git, le calcul d'itinéraire, la carte issue de votre jeu, la voix et le programme pour l'appareil. Pour chaque étape manquante, il explique à quoi elle sert et où se procurer ce qu'il faut, et fait ce qu'il peut en un seul clic. À la fin, il crée des raccourcis sur le bureau et dans le menu Démarrer.
3. Sur la page **Navigation**, branchez l'appareil (câble USB en mode ActiveSync, ou comme lecteur), choisissez *Première fois ? Cochez tout* et cliquez sur *Copier sur l'appareil*.
4. Sur l'appareil, réglez le chemin du programme de navigation sur `etsnavi\etsnavi.exe` ([appareils](docs/fr/devices.md)).
5. Lancez ETS2 et roulez. Sans le jeu, vous pouvez tout essayer avec *Tester sans le jeu*.

**Voix** : les enregistrements ne sont pas fournis, car ils appartiennent aux fabricants de GPS. Sur la page *Voix*, vous pouvez ajouter une voix issue de votre propre AutoMapa (un fichier `.voice`, par ex. « Kinga ») ou de TomTom ([voix](docs/fr/voices.md)).

![Voix](docs/img/fr/voice.png)

### Depuis les sources

```powershell
git clone https://github.com/wodomk/etsnavi.git
cd etsnavi
.\setup.ps1          # calcul d'itinéraire et plugin SDK ; avec un appareil connecté, copie aussi les bibliothèques .NET CF
.\build.ps1          # bin\
bin\ETSNavi.exe
```

Détails : [compilation](docs/en/building.md) (en anglais).

## Documentation

- [Appareils](docs/fr/devices.md) : appareils de navigation pris en charge, ActiveSync sous Windows 10/11, l'agent, le bouton « Navigation »
- [Voix](docs/fr/voices.md) : ajouter et choisir une voix
- [Compilation](docs/en/building.md) (en anglais) : organisation du projet, compilation, outils de développement
- [Format de la carte](docs/dev/map-format.md) et [protocole](docs/dev/protocol.md) pour les développeurs (en anglais)

## Licence

GPL-3.0. Le projet utilise du code de [truckermudgeon/maps](https://github.com/truckermudgeon/maps), également sous GPL-3.0. Autres composants : [THIRD_PARTY.md](THIRD_PARTY.md).

Projet de fan, sans lien avec SCS Software. Euro Truck Simulator 2 est une marque de SCS Software. Les données de la carte sont générées localement à partir de votre copie du jeu et ne sont jamais distribuées.
