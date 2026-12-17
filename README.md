# Robolivier • Première utilisation

Application Windows et firmware ESP32 pour piloter un robot à écran OLED SSD1306 et deux servos via Bluetooth ou USB.

![Les 24 expressions animées de Robolivier](Galerie.gif)

Après clonage, suivre la section [Recompiler](#recompiler) pour générer l’exécutable Windows. Les images d’aperçu sont incluses dans `pc/eyes.bin`.

Ouvrir **dist\Robolivier.exe** sur Windows x64 (Windows 10 version 2004 ou plus récent). La galerie et les aperçus fonctionnent sans ESP32. Pour la connexion réelle, flasher le nouveau firmware ROBOLIVIER2. Les anciennes commandes ne permettent pas de jouer les 24 animations.

## Studio OliEyes

* **Galerie** présente les 24 boucles. Cliquer sur une vignette lance un aperçu de six secondes sur le PC. **Pilotage** permet de choisir une expression puis de l’envoyer. Le dessin vient du même moteur C++ sur le PC et le robot, à une cadence cible de 25 images/s. La tête et les bras sont indiqués en chiffres, sans retour de position physique.
* **Scénarios** propose six déclencheurs Windows. Saisir un nom puis cliquer sur Créer ou Dupliquer pour ajouter des séquences manuelles. Les anciens profils sont repris avec une étape par déclencheur. Les nouveaux profils contiennent des exemples à plusieurs étapes.
* Choisir une étape sur la frise puis régler expression, durée, rotation, vitesse et impulsion. Les flèches déplacent l’étape. La durée en millisecondes peut être saisie au clavier. Une durée nulle maintient la dernière pose. Chaque étape redémarre son animation et coupe l’impulsion précédente. Laisser assez de temps à la tête pour tourner (environ 18 ms par degré au minimum). Les temporisations dépendent aussi de Windows et de la liaison.
* **Aperçu PC** suspend les déclencheurs pendant la simulation. Utiliser **Quitter l’aperçu** pour une pose fixe. **Jouer sur le robot** transmet les étapes depuis Windows. Garder la connexion pendant la séquence. Une nouvelle commande interrompt la précédente. Enregistrer pour conserver les modifications.
* **Personnalités** propose six profils modifiables. Chacun pondère six animations de repos. Avec les scénarios actifs, le profil revient après une séquence terminée, hors sommeil. Appliquer suspend les scénarios et joue le profil seul. Le bouton d’autonomie envoie les poids et la période puis déconnecte le PC. Le robot choisit alors ses expressions avec une variation d’intervalle jusqu’à 40 %, sans actionner les servos. Le choix reste en RAM jusqu’à une nouvelle commande ou un redémarrage. Les événements Windows nécessitent le PC.

Les formes de base proviennent de [OliEyes, exemple SSD1306](https://github.com/Oliray-ka/OliEyes/blob/665408c4b4f7f88bb09f3bb7d1d11fbbe822883d/examples/SSD1306_i12C.ino), copyright 2026 Oliray, licence MIT dans src/OliEyes-LICENSE.txt. Les mouvements et le rendu des effets sont adaptés dans src/Animation.h.

## Avant de brancher les servos

Le binaire fourni suppose un ESP32-WROOM-32 classique avec flash 4 Mo. Vérifier la carte et les fils hors tension.

| Composant | Connexion prévue |
|---|---|
| SSD1306 I²C 128 × 64, adresse 0x3C | SDA GPIO21, SCL GPIO22, logique 3,3 V |
| Signal tête 180° | GPIO18 |
| Signal bras à rotation continue | GPIO19 |

Adapter les constantes en haut de src/main.cpp si nécessaire puis recompiler. Alimenter les servos avec une alimentation adaptée à leurs spécifications et au courant de blocage des deux moteurs, masse commune avec l’ESP32. Ne pas les alimenter depuis le 3,3 V de la carte. Prévoir une coupure physique de leur alimentation. Le bouton STOP dépend de la liaison et relâche les servos, la tête peut retomber.

## Premier transfert par USB

Le flash remplace le programme de la carte. Sauvegarder au préalable tout contenu à conserver. Débrancher l’alimentation des servos. Fermer tout moniteur série. Depuis le dossier du projet sur ce PC, remplacer COM5 par le port USB réel.

~~~powershell
.\.pioenv\Scripts\pio.exe run -t upload --upload-port COM5
~~~

Autre possibilité avec esptool 4 et l’image complète fournie, si le câblage correspond.

~~~powershell
esptool.py --chip esp32 --port COM5 write_flash 0x0 Robolivier-ESP32.bin
~~~

Vérifier que les yeux clignent. Pour essayer par USB, choisir ce port dans l’application et cliquer sur Connexion. Utiliser une seule liaison à la fois.

## Bluetooth sans câble

1. Alimenter la carte indépendamment du PC. Dans les paramètres Bluetooth de Windows, ajouter **Robolivier**.
2. Repérer le port COM **sortant** du service série Bluetooth dans les paramètres Bluetooth avancés. Le PC doit prendre en charge Bluetooth classique SPP.
3. Dans Pilotage, cliquer sur Actualiser, choisir ce port puis Connexion. Attendre « Connecté ». La connexion seule ne lance aucun mouvement. Le programme vérifie l’identité au démarrage de la liaison, sans surveillance permanente ni reconnexion automatique.
4. Essayer les servos sans charge mécanique. La tête démarre à 90°, plage logicielle initiale 60–120°. Dans Réglages, tester le neutre des bras à 1 500 µs. Ajuster par petits pas et retester jusqu’à immobilité. Si le servo continue à tourner, couper son alimentation. Essayer ensuite une impulsion courte à faible vitesse. La durée est limitée à 2 s par commande. Le sens dépend du montage.

La liaison ne comporte pas d’authentification applicative. Réserver les essais à un environnement maîtrisé.

## Automatisations

La tête pivote horizontalement. Les angles négatifs tournent vers la gauche du robot, les positifs vers sa droite. 0° correspond à la position de face (servo à 90°). Les boutons Gauche et Droite demandent 30° de rotation sans lancer les bras. Les limites du servo restent prioritaires. Si le montage inverse le mouvement, cocher **Inverser gauche et droite** dans Réglages. Ce choix vaut aussi pour les scénarios. Par défaut, le robot endormi regarde à 15° vers sa gauche.

Cocher **Scénarios actifs** après connexion pour jouer Bienvenue. Garder la fenêtre ouverte ou réduite. Après cinq minutes sans clavier ni souris le robot s’endort, puis sourit au retour. Le rappel de pause arrive après 50 minutes hors veille. Les réglages sont enregistrés à la fermeture ou par le bouton Enregistrer dans le profil local Robolivier\profil.json sous LocalAppData.

Chaque règle possède une expression, un angle, une vitesse signée, une durée moteur, une durée d’affichage et un délai minimum avant répétition. La dernière commande remplace la précédente. Une durée d’affichage nulle conserve la pose jusqu’à la commande suivante. **Jouer sur le robot** nécessite une connexion. STOP suspend aussi les automatismes.

### Outlook et Teams

Pour donner une identité Windows à l’application, fermer l’exécutable et enregistrer le dossier dist à son emplacement définitif. Cette installation locale non signée nécessite un poste autorisant le mode développeur. Depuis Windows PowerShell dans le dossier du projet, si ce mode est autorisé et déjà actif, exécuter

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
