# Robolivier Studio

Pilotez les yeux, la tête et les bras d’un robot ESP32 depuis Windows, par USB ou Bluetooth. L’éditeur de scénarios permet de synchroniser les mouvements et les 24 expressions animées.

## Téléchargements

[Release v1.0.0](https://github.com/azhago/robolivier/releases/tag/v1.0.0) · [Guide illustré à télécharger](https://github.com/azhago/robolivier/releases/download/v1.0.0/Guide-Robolivier-Studio.html)

| Fichier | Utilisation |
| --- | --- |
| [Robolivier Studio pour Windows x64](https://github.com/azhago/robolivier/releases/download/v1.0.0/Robolivier-Studio-win-x64.exe) | Exécutable autonome pour Windows 10 version 2004 ou plus récent. Double-cliquez pour démarrer. |
| [Firmware ESP32 classique · 4 Mo](https://github.com/azhago/robolivier/releases/download/v1.0.0/Robolivier-ESP32-4MB.factory.bin) | Image complète à écrire à l’adresse `0x0` par USB. |
| [Licence OliEyes](https://github.com/azhago/robolivier/releases/download/v1.0.0/OliEyes-LICENSE.txt) | À conserver avec les fichiers distribués. |

**Pour essayer sans robot**, ouvrez **Galerie**, choisissez une expression puis ouvrez **Scénarios → Ouvrir l’éditeur de graphe → Simuler**. Le [guide HTML](docs/index.html) est aussi disponible avec ses captures dans le dossier `docs`.

![Les 24 expressions animées de Robolivier](Galerie.gif)

## Composants

| Quantité | Composant | Caractéristiques du montage |
| --- | --- | --- |
| 1 | Carte ESP32 classique | Format D1 Mini ESP32, flash 4 Mo, Bluetooth classique SPP et port USB série. La carte testée utilise un CH9102. |
| 1 | Écran OLED I²C | SH1106, 128 × 64 pixels, adresse `0x3C`, module compatible 3,3 V |
| 1 | Servomoteur de tête | Positionnel 180° |
| 1 | Servomoteur des bras | Rotation continue 360°, neutre à 1 500 µs |
| 1 | Alimentation régulée des servos | 5 V si les deux modèles acceptent 5 V. Dimensionner pour la somme de leurs courants de blocage. |
| 1 jeu | Raccordement | Câble USB de données, fils, connecteurs et coupure d’alimentation des servos |

Pour le fonctionnement sans PC branché en USB, prévoyez aussi une alimentation adaptée à la carte ESP32. Les références exactes des servos et leur courant de blocage sont à relever sur leurs fiches techniques.

## Branchement

Câbler hors tension. Repérer les marquages **IO** sur la carte, en particulier les deux rangées de broches du modèle D1 Mini.

| Composant | Fil ou borne | Raccordement |
| --- | --- | --- |
| OLED | VCC / GND | 3V3 / GND de la carte pour le module 3,3 V |
| OLED | SDA | GPIO21 |
| OLED | SCL | GPIO22 |
| Tête | Signal | GPIO25 |
| Bras | Signal | GPIO26 |
| Deux servos | Alimentation positive | + de l’alimentation régulée des servos |
| Deux servos | Masse | − de cette alimentation, relié aussi au GND de l’ESP32 |

**Masse commune obligatoire.** Garder les servos hors du rail 3V3. Avec la carte alimentée par USB, garder le positif de l’alimentation externe sur les servos. Vérifier la polarité sur les connecteurs. STOP dépend de la liaison et relâche les servos. Soutenir la tête si elle risque de tomber.

## Flasher l’ESP32 par USB

1. Télécharger le fichier `Robolivier-ESP32-4MB.factory.bin`. Sauvegarder le contenu à conserver sur la carte. L’image complète remplace le programme et peut effacer les associations Bluetooth.
2. Couper l’alimentation des servos. Fermer Robolivier et tout moniteur série. Brancher la carte au PC avec le câble de données.
3. Dans **Gestionnaire de périphériques → Ports (COM et LPT)**, identifier le port USB en débranchant puis rebranchant la carte. Ici, c’est **COM4**. Les ports Bluetooth servent au pilotage.
4. Installer [uv](https://docs.astral.sh/uv/getting-started/installation/) si nécessaire. Ouvrir PowerShell dans le dossier du fichier téléchargé et adapter `COM4` dans les deux commandes.

```powershell
uvx --from esptool==4.8.1 esptool --chip esp32 --port COM4 flash_id
uvx --from esptool==4.8.1 esptool --chip esp32 --port COM4 write_flash 0x0 .\Robolivier-ESP32-4MB.factory.bin
```

La première commande permet de vérifier la puce et la taille de flash avant d’exécuter la seconde. Utiliser cette image sur un **ESP32 classique de 4 Mo**. En cas de blocage sur `Connecting`, maintenir BOOT, appuyer brièvement sur EN/RST puis relâcher BOOT dès la détection. Attendre la vérification de l’écriture et le redémarrage. [Référence esptool 4](https://docs.espressif.com/projects/esptool/en/release-v4/esp32/esptool/basic-commands.html)

5. Vérifier que les yeux s’animent. Dans **Pilotage**, cliquer sur **Actualiser**, sélectionner le port USB et cliquer sur **Connexion**. Attendre **Connecté**. Le protocole utilise `115200` bauds et la réponse `ROBOLIVIER2` à `HELLO`.
6. Tester une expression. Couper les alimentations avant de raccorder les servos puis faire les premiers essais sans charge mécanique.

## Bluetooth sans câble

1. Alimenter le robot et associer **Robolivier** dans les paramètres Bluetooth de Windows. Saisir `1234` si un PIN est demandé. Le PC doit prendre en charge le Bluetooth classique SPP.
2. Dans les paramètres Bluetooth avancés de Windows, repérer le port série **sortant** associé à Robolivier. Sur le PC de test, le port sortant était COM5 et le port entrant COM6. Les numéros varient.
3. Dans Studio, cliquer sur **Bluetooth** ou **Actualiser**, choisir le port sortant et cliquer sur **Connexion**. Le logo Bluetooth apparaît brièvement sur l’OLED à l’ouverture de la liaison. Utiliser une seule liaison à la fois.
4. En cas d’échec, déconnecter les autres clients du robot, vérifier le port sortant et le pilote de la radio Windows. Sur le PC testé, l’association a réussi avec l’adaptateur Intel après un échec avec le Realtek.

Le programme vérifie l’identité au démarrage de la liaison. Après une coupure, se reconnecter manuellement. La liaison ne comporte pas d’authentification applicative. Réserver les essais à un environnement maîtrisé.

## Studio OliEyes

* **Galerie** présente les 24 boucles. Cliquer sur une vignette lance un aperçu de six secondes sur le PC. **Pilotage** permet de choisir une expression puis de l’envoyer. Le dessin vient du même moteur C++ sur le PC et le robot, à une cadence cible de 25 images/s. La tête et les bras sont indiqués en chiffres, sans retour de position physique.
* **Scénarios** propose six déclencheurs Windows. Saisir un nom puis cliquer sur Créer ou Dupliquer pour ajouter des séquences manuelles. Les anciens profils sont repris avec une étape par déclencheur. Les nouveaux profils contiennent des exemples à plusieurs étapes.
* Choisir une étape sur la frise puis régler expression, durée, rotation, vitesse et impulsion. Les flèches déplacent l’étape. La durée en millisecondes peut être saisie au clavier. Une durée nulle maintient la dernière pose. Chaque étape redémarre son animation et coupe l’impulsion précédente. Laisser assez de temps à la tête pour tourner (environ 18 ms par degré au minimum). Les temporisations dépendent aussi de Windows et de la liaison.
* **Aperçu PC** suspend les déclencheurs pendant la simulation. Utiliser **Quitter l’aperçu** pour une pose fixe. **Jouer sur le robot** transmet les étapes depuis Windows. Garder la connexion pendant la séquence. Une nouvelle commande interrompt la précédente. Enregistrer pour conserver les modifications.
* **Personnalités** propose six profils modifiables. Chacun pondère six animations de repos. Avec les scénarios actifs, le profil revient après une séquence terminée, hors sommeil. Appliquer suspend les scénarios et joue le profil seul. Le bouton d’autonomie envoie les poids et la période puis déconnecte le PC. Le robot choisit alors ses expressions avec une variation d’intervalle jusqu’à 40 %, sans actionner les servos. Le choix reste en RAM jusqu’à une nouvelle commande ou un redémarrage. Les événements Windows nécessitent le PC.

Les formes de base proviennent de [OliEyes, exemple SSD1306](https://github.com/Oliray-ka/OliEyes/blob/665408c4b4f7f88bb09f3bb7d1d11fbbe822883d/examples/SSD1306_i12C.ino), copyright 2026 Oliray, licence MIT dans src/OliEyes-LICENSE.txt. Les mouvements et le rendu des effets sont adaptés dans src/Animation.h.

## Automatisations

Cocher **Scénarios actifs** après connexion pour jouer Bienvenue. Garder la fenêtre ouverte ou réduite. Après cinq minutes sans clavier ni souris le robot s’endort, puis sourit au retour. Le rappel de pause arrive après 50 minutes hors veille. Les réglages sont enregistrés à la fermeture ou par le bouton Enregistrer dans le profil local Robolivier\profil.json sous LocalAppData.

Chaque règle possède une expression, un angle, une vitesse signée, une durée moteur, une durée d’affichage et un délai minimum avant répétition. La dernière commande remplace la précédente. Une durée d’affichage nulle conserve la pose jusqu’à la commande suivante. **Jouer sur le robot** nécessite une connexion. STOP suspend aussi les automatismes.

### Outlook et Teams

Depuis les sources, suivre la section Recompiler pour générer le dossier dist avec son manifeste. Pour donner une identité Windows à l’application, fermer l’exécutable et enregistrer le dossier dist à son emplacement définitif. Cette installation locale non signée nécessite un poste autorisant le mode développeur. Depuis Windows PowerShell dans le dossier du projet, si ce mode est autorisé et déjà actif, exécuter

~~~powershell
Add-AppxPackage -Register (Resolve-Path .\dist\AppxManifest.xml).Path
~~~

Lancer Robolivier depuis Démarrer. Dans Réglages, cliquer sur **Autoriser les notifications Windows** à chaque lancement et accepter la demande de Windows. Activer les scénarios. Le MSIX non signé sert à la validation du paquet et ne s’installe pas directement par double-clic.

Le programme examine toutes les deux secondes les nouvelles notifications Windows par nom d’application. Le premier relevé ignore l’historique. Aucun corps de message n’est analysé ni envoyé au robot. Adapter les noms dans Réglages, séparés par un point-virgule. Les alertes absentes du centre de notifications, trop brèves ou reçues pendant l’inactivité peuvent être manquées. Tester avec une vraie notification après activation. Aucun accès direct aux comptes Microsoft.

## Recompiler

Installer le SDK .NET 8 et PlatformIO Core. Après tout changement de moteur graphique, exécuter preview.cmd avec Visual Studio 2022 Build Tools C++ x64 pour régénérer pc/eyes.bin avant la compilation Windows. L’option --gallery de l’exécutable exporte Galerie.gif dans le dossier courant. Depuis PowerShell à la racine du projet

~~~powershell
dotnet publish pc -c Release -r win-x64 --self-contained true -o dist -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
.\package.ps1
(Start-Process .\dist\Robolivier.exe -ArgumentList '--test' -PassThru -Wait -WindowStyle Hidden).ExitCode
pio run
~~~

Le code de sortie 0 confirme les tests de format de commande, bornage, filtres et sérialisation. La compilation PlatformIO produit le firmware applicatif dans .pio et ne régénère pas l’image fusionnée à la racine. Utiliser la commande de transfert PlatformIO après modification.
