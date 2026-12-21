# Game Design — Project Door to Heaven

## Vision

Jeu tactique 3D au tour par tour, inspiré de XCOM, dans un univers de science-fiction « Stargate ».
Direction artistique réaliste, immersive et cinématographique.
Le jeu ne sera pas commercialisé.

Le joueur commande une escouade de soldats en mission. Il doit utiliser intelligemment les déplacements, les couvertures, les armes, les compétences et l'environnement pour remporter les affrontements.

À terme : gestion d'escouade, progression, équipement, gestion de la base, missions et narration.

## Plateforme

- Windows uniquement.
- Clavier et souris. Pas de manette.

## Caméra

| Action | Commande | Comportement |
|---|---|---|
| Déplacer | Z Q S D, ou clic molette | La caméra ne peut pas sortir de la carte |
| Zoomer / dézoomer | Molette | Distances minimale et maximale réglables dans Unity |
| Tourner | A / E | Par paliers de 90°, avec une transition douce (comme XCOM) |

- Pas de défilement quand la souris touche le bord de l'écran (ajout possible plus tard).
- Sélectionner un soldat recentre la caméra sur lui.

## Grille tactique

- Cases carrées de 1 m × 1 m.
- Carte de 30 × 30 cases.
- Grille invisible en jeu. Seules les cases utiles (cases accessibles, par exemple) sont affichées.
- Chaque case a un **niveau de hauteur** : 0 (sol) à 3. Un niveau mesure 1 m.
- **Règle de marche** : on passe d'une case à sa voisine si leur écart de hauteur est de 0,6 m ou moins (sol plat ou rampe). Au-delà, c'est une falaise : le passage est bloqué, mais les deux cases restent occupables.
- Une seule surface praticable par case : on ne passe pas sous un plateau.
- Le relief n'apporte aucun bonus pour l'instant (ni hauteur, ni couverture). Le terrain est conçu pour les couvertures, qui seront ajoutées avec la phase combat.

## Environnement

- Relief en **blocs**, comme XCOM : plateaux aux bords nets et falaises verticales.
- Un bloc de 1 m de haut servira de demi-couverture, un bloc de 2 m ou plus de couverture complète.
- On change de niveau uniquement par des **rampes** d'une case, qui montent d'un niveau. Grimper et sauter : plus tard.
- Types d'environnement : forêt et désert.
- Pas de bâtiments sur les cartes forêt et désert.
- Obstacles : arbres et rochers, qui bloquent leur case (au sol comme sur les plateaux).

## Carte du prototype : ForestTest

- Plan dans `Assets/Data/Maps/ForestTest.txt`.
- Départ de l'escouade : coin sud-ouest.
- Crête ouest (1 à 2 m), plateau central avec piton rocheux (point clé), forteresse nord-est à trois étages (future position ennemie), deux bosquets et une dizaine de blocs isolés servant d'abris.

## Personnages

- Escouade de 4 soldats.
- Apparence : capsules de couleur, en attendant les modèles.
- Noms et couleurs provisoires : **Alpha** (bleu), **Bravo** (vert), **Charlie** (orange), **Delta** (violet).
- Positions de départ définies dans le plan de carte (chiffres 1 à 4). Dans ForestTest : coin sud-ouest, en carré espacé.
- Un soldat occupe sa case : deux soldats ne peuvent pas être sur la même case.

## Sélection

- Clic gauche sur un soldat, ou **Tab** pour passer au soldat suivant (ordre 1 → 2 → 3 → 4).
- Clic dans le vide : la sélection est gardée.
- Au lancement, le soldat 1 est sélectionné.
- Le soldat sélectionné est signalé par un cercle lumineux cyan au sol, qui pulse doucement. Le cercle devient gris quand le soldat n'a plus de point d'action.
- La caméra se recentre sur le soldat sélectionné.
- Un soldat sans point d'action peut être sélectionné. Il ne peut plus agir, sauf pour les compétences ou actions qui ne coûtent pas de point d'action.

## Tour de jeu

- 2 points d'action par personnage.
- Fin de tour : bouton « Fin de tour » ou touche **Entrée**.
- Pas de fin de tour automatique.
- Nouveau tour : comme il n'y a pas encore d'ennemis, les points d'action se rechargent et le compteur de tours avance.
- La fin de tour est refusée pendant qu'un soldat se déplace (le bouton est grisé).

## Déplacements

- Un mouvement permet de parcourir 7 cases. Cette valeur pourra changer avec les compétences ou l'évolution du personnage.
- Tout déplacement coûte 1 point d'action, même si la distance maximale n'est pas parcourue.
- 2 mouvements possibles par tour.
- Pas de déplacement en diagonale.
- Impossible de traverser une case occupée par un autre personnage.
- Cases accessibles :
  - **bleu** pour les cases atteignables avec 1 point (distance de base) ;
  - **jaune** pour les cases atteignables avec 2 points (distance de base × 2).
- Aperçu du trajet : au survol d'une case, une ligne montre le chemin avant de valider.
- Validation : clic droit sur la case de destination.
- Animation : glissement fluide de case en case, à une vitesse réglable (4 m/s par défaut).
- Pendant le déplacement d'un soldat, aucun autre ordre de déplacement n'est accepté.
- Coût : une case bleue coûte 1 point, une case jaune coûte 2 points (sprint).
- Zone affichée selon les points restants : 2 points = bleu et jaune ; 1 point = bleu seulement ; 0 point = aucune zone.
- Les points ne sont dépensés que si le déplacement a bien commencé.

## Actions possibles (prototype)

- Le déplacement seulement. Pas d'attente, de tir ni de vigilance.

## Interface

- Informations affichées : nom du soldat sélectionné, ses points d'action restants, numéro du tour, bouton « Fin de tour ».
- Disposition : « TOUR N » en haut au centre ; nom du soldat (dans sa couleur) et « Points d'action : X/2 » en bas à gauche ; bouton « FIN DE TOUR (Entrée) » en bas à droite.
- L'interface s'adapte à la taille de l'écran (référence 1920 × 1080).
- Un clic ou un coup de molette sur l'interface n'agit pas sur le jeu situé derrière.
- Prototype : police par défaut de Unity et panneaux unis semi-transparents ; un style soigné viendra plus tard.
- Langue : français.

## À définir

- Univers et narration.
- Combat, couvertures, ennemis, progression, base : étapes ultérieures.
