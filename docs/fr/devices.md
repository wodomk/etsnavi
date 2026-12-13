# Appareils de navigation et connexion au PC

## Ce dont l'appareil a besoin

- **Windows CE 5.0 ou 6.0**. La plupart des GPS bon marché des années 2010-2020 l'utilisent : Modecom, Lark, NavRoad, Goclever, Navitel série E, Peiying. Garmin et TomTom utilisent leurs propres systèmes et ne fonctionneront pas.
- **.NET Compact Framework 3.5**. Beaucoup d'appareils l'ont d'origine, par exemple pour AutoMapa.
- **Un mode USB « ActiveSync »**, pas seulement « stockage de masse ». La connexion au jeu ne fonctionne que dans ce mode. Il se règle parfois dans les paramètres USB ou dans ceux du logiciel de navigation.
- **Un écran 480x272.** D'autres résolutions nécessiteraient une mise à l'échelle de l'interface.
- Plus le processeur est rapide, plus c'est fluide. Sur un MStar MSB2531 (800 MHz), on atteint environ 12-20 images par seconde.

## Appareils testés

| Appareil | État | Remarques |
|---|---|---|
| Modecom FreeWAY SX2 | fonctionne, environ 15-20 fps | ActiveSync fonctionne, programme sur la carte SD (`\SDMMC\etsnavi`) |
| Lark FreeBird 50.9 | fonctionne, 7-14 fps | le serveur RAPI de sa ROM plante au bout de 0,3 s : la première installation passe donc par le stockage USB et les suivantes par l'agent. Dossier `\ResidentFlash\ETSNAVI` |

## ActiveSync sous Windows 10 et 11

Sur les versions récentes de Windows, ActiveSync s'appelle Windows Mobile Device Center (WMDC).

1. Installez WMDC 6.1 en tant qu'administrateur : d'abord `drvupdate-amd64.exe`, puis `WMDC.exe`. Ce sont des paquets Microsoft, disponibles dans les archives du web.
2. Dans ETSNavi, ouvrez **Réglages**, puis dans l'assistant l'étape **Connexion à l'appareil**, et cliquez sur *Corriger les réglages*. Le programme demande les droits administrateur et :
   - lance les services `RapiMgr` et `WcesComm` dans leur propre processus sous le compte système, car sans cela WMDC ne se connecte souvent pas du tout sous Windows 10 et 11 ;
   - laisse plus de temps à l'appareil pour répondre (`WaitV2TimeoutSeconds = 30`) et active le mode invité (`GuestOnly = 1`), car sans cela certains appareils, comme le Lark, se déconnectent au bout de quelques secondes.
3. Branchez l'appareil en mode ActiveSync. Le Gestionnaire de périphériques doit afficher **Microsoft Portable Devices, Microsoft USB Sync**.

L'appareil communique avec le PC par le réseau que crée ActiveSync. Le PC s'y appelle `ppp_peer`, avec l'adresse 192.168.55.100. Le pare-feu Windows ne gêne pas, car les connexions arrivent par le processus local de WMDC.

## Copie sur l'appareil

Sur la page **Navigation**, vous choisissez le mode de connexion :

- **Câble, via ActiveSync** : la première installation sur un appareil où ActiveSync fonctionne, comme le Modecom.
- **Stockage USB** : quand ActiveSync ne fonctionne pas sur l'appareil, comme sur le Lark. Lent (un jeu complet de fichiers prend quelques minutes), mais ça marche toujours.
- **Câble, via l'agent** : à partir de la deuxième fois. `ceagent.exe` est installé avec le programme. C'est un petit programme qui démarre avec le système de l'appareil, se connecte au PC et exécute des commandes : fichiers, processus, registre. Il remplace ActiveSync et fonctionne donc même là où le fabricant l'a cassé. S'il n'y a pas encore d'agent, le programme passe automatiquement par ActiveSync.

Vous pouvez aussi piloter l'agent en ligne de commande pendant qu'ETSNavi ou `bin\ce.exe hub` est lancé :

```powershell
bin\ce.exe devices
bin\ce.exe ls '\'
bin\ce.exe push file.txt '\SDMMC\file.txt'
bin\ce.exe ps
bin\ce.exe kill etsnavi.exe
bin\ce.exe reg 'HKLM\Init' 1
```

## Le bouton « Navigation » du menu de l'appareil

Les appareils de navigation ont dans leurs paramètres un **chemin du programme de navigation**. Réglez-le sur `etsnavi\etsnavi.exe`, sur la carte SD ou dans la mémoire interne, là où le programme a été copié.

Le Modecom FreeWAY SX2 enregistre ce chemin dans le registre : clé `HKCU\OEM\ShellEx\GPS`, valeur `path` (valeur d'usine `ResidentFlash\AutoMapa EU\AutoMapa EU.exe`). Pour la modifier via l'agent :

```powershell
bin\ce.exe regset 'HKCU\OEM\ShellEx\GPS' path sz 'SDMMC\etsnavi\etsnavi.exe'
```

Pour revenir à AutoMapa, lancez la même commande avec le chemin d'usine.

## Diagnostic

`bin\device\diag` contient des outils à lancer sur l'appareil, par exemple depuis le stockage USB via le chemin de navigation :

- `cediag.exe` écrit `cediag.txt` : versions du système et de .NET CF, processus et clés de registre importantes (ActiveSync, démarrage automatique).
- `cemon.exe` enregistre pendant 90 s les processus qui démarrent et s'arrêtent, par exemple pour voir si `rapisrv.exe` plante.
- `nettest2.exe` vérifie si l'appareil peut joindre le PC en TCP. Lancez en même temps `scripts\dev\nettest_server.ps1` sur le PC.

## Captures de l'appareil

Le bouton *Capture de l'appareil* de la page **Navigation** enregistre ce qui est affiché à l'écran de l'appareil en fichier PNG dans le dossier `screenshots`. Il passe par l'agent, ETSNavi doit donc être lancé sur l'appareil.
