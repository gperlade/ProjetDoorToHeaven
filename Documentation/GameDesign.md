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
- La grille suit le relief : chaque case prend la hauteur du sol.
- Une case est accessible si la pente est douce, et bloquée si elle est trop raide (seuil réglable dans Unity).
- Le relief n'apporte aucun bonus pour l'instant (ni hauteur, ni couverture).

## Environnement

- Terrain plat avec un peu de relief.
- Types d'environnement : forêt et désert.
- Pas de bâtiments sur les cartes forêt et désert.
- Obstacles : arbres et rochers, qui bloquent leur case.
- **Prototype : une seule carte, la forêt.**

## Personnages

- Escouade de 4 soldats.
- Apparence : capsules de couleur, en attendant les modèles.

## Sélection

- Clic gauche sur un soldat, ou **Tab** pour passer au soldat suivant.
- Le soldat sélectionné est signalé par un cercle lumineux au sol.
- Un soldat sans point d'action peut être sélectionné. Il ne peut plus agir, sauf pour les compétences ou actions qui ne coûtent pas de point d'action.

## Tour de jeu

- 2 points d'action par personnage.
- Fin de tour : bouton « Fin de tour » ou touche **Entrée**.
- Pas de fin de tour automatique.
- Nouveau tour : comme il n'y a pas encore d'ennemis, les points d'action se rechargent et le compteur de tours avance.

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
- Animation : glissement fluide de case en case, à une vitesse réglable.

## Actions possibles (prototype)

- Le déplacement seulement. Pas d'attente, de tir ni de vigilance.

## Interface

- Informations affichées : nom du soldat sélectionné, ses points d'action restants, numéro du tour, bouton « Fin de tour ».
- Langue : français.

## À définir

- Univers et narration.
- Combat, couvertures, ennemis, progression, base : étapes ultérieures.
