# Architecture technique — Project Door to Heaven

## Environnement

- Unity 6000.7.1f1, Universal Render Pipeline (URP 17.7).
- C#, Visual Studio Code.
- Contrôles : nouvel Input System uniquement. L'ancienne API `UnityEngine.Input` ne fonctionne pas dans ce projet.
- Git et GitHub.

## Principes

- Architecture modulaire, avec une séparation entre la logique de jeu, l'interface et la présentation.
- Scripts spécialisés, chacun avec une responsabilité claire.
- ScriptableObjects pour les données réglables (soldats, armes, ennemis) quand ils apportent un vrai avantage.
- Code et noms (classes, méthodes, variables) en anglais.

## Organisation des dossiers

| Dossier | Contenu |
|---|---|
| `Assets/Art/` | Modèles, textures et animations : `Characters`, `Environments`, `Weapons`, `Effects` |
| `Assets/Audio/` | Sons et musiques |
| `Assets/Materials/` | Matériaux |
| `Assets/Prefabs/` | Objets préconfigurés réutilisables |
| `Assets/Scenes/` | Scènes : `MainMenu`, `CombatTest` |
| `Assets/Scripts/Core/` | Systèmes centraux (gestion des tours, initialisation) |
| `Assets/Scripts/Grid/` | Grille tactique, cases, recherche de chemin |
| `Assets/Scripts/Units/` | Soldats : sélection, déplacement, points d'action |
| `Assets/Scripts/Combat/` | Tir, dégâts, couvertures (étape ultérieure) |
| `Assets/Scripts/AI/` | Intelligence artificielle ennemie (étape ultérieure) |
| `Assets/Scripts/UI/` | Scripts de l'interface |
| `Assets/Data/` | ScriptableObjects de données : `Soldiers`, `Weapons`, `Enemies` |
| `Assets/Data/Maps/` | Plans de cartes en texte (hauteurs et objets) |
| `Assets/Editor/` | Outils d'éditeur, exclus du jeu final (construction des scènes) |
| `Assets/UI/` | Ressources visuelles de l'interface |
| `Assets/Settings/` | Réglages URP (profils PC et Mobile) |
| `Documentation/` | Documents du projet (hors Unity) |

## Systèmes

Chaque système sera décrit ici une fois son architecture validée par le Game Director.

### Plans de cartes et construction des scènes

Une carte est décrite par un fichier texte dans `Assets/Data/Maps/`, en deux sections de même taille (une ligne = une rangée de cases, la première ligne = le nord) :

- `[HEIGHTS]` : `0` à `3` = niveau de la case (1 m par niveau) ; `>` `<` `^` `v` = rampe, la flèche indique le sens de la montée (est, ouest, nord, sud). Une rampe relie un niveau N, derrière elle, au niveau N+1, devant elle.
- `[OBJECTS]` : `T` = arbre, `R` = rocher, `.` = rien. Pas d'objet sur une rampe.
- Les lignes commençant par `#` sont des commentaires.

L'outil `Assets/Editor/CombatTestSceneBuilder.cs` (menu *Door to Heaven > Build Combat Test Scene*, ou Unity en mode batch) lit et vérifie le plan, puis construit la scène : sol plat (terrain Unity), colonnes de blocs, rampes et obstacles. Il refuse d'écraser une scène existante.

Calques utilisés par la grille : **Ground** (sol, blocs, rampes) et **Obstacle** (arbres, rochers).

### Grille tactique (étape 2, à venir)

- Une case = 1 m × 1 m. La grille lit la hauteur de chaque case en lançant un rayon vers le sol.
- Règle de marche : passage autorisé entre deux cases voisines si l'écart de hauteur est de 0,6 m ou moins. Ce sont les **passages** qui sont bloqués par une falaise, pas les cases.
- Une case occupée par un obstacle (calque Obstacle) est bloquée.

## Décisions techniques

Validées par le Game Director le 2026-12-21.

| Sujet | Décision | Raison |
|---|---|---|
| Recherche de chemin | Algorithme propre à la grille : parcours en largeur (BFS), sans NavMesh | Sans diagonale et avec des cases de même coût, il donne le chemin exact case par case. Le même calcul fournit la zone à 1 point (bleue) et la zone à 2 points (jaune) |
| Caméra | Script maison, sans Cinemachine | Besoins simples (déplacement, zoom, rotation par paliers de 90°, limites de carte) et aucune dépendance. Cinemachine pourra servir plus tard pour les plans cinématiques |
| Interface | uGUI (`com.unity.ugui`, déjà installé) | Système d'interface classique de Unity, bien documenté pour un débutant |
| Rechargement du code au lancement du mode Play | Réactivé (Edit > Project Settings > Editor > Enter Play Mode Settings) | Le lancement est un peu plus lent, mais les variables `static` sont remises à zéro à chaque test, ce qui évite des bugs déroutants |
| Relief | Blocs et rampes posés sur un terrain Unity plat, construits depuis un plan texte | Le terrain Unity adoucit les bords et ne permet pas de falaises nettes. Le plan texte permet au Game Director de dessiner les cartes |
| Profil de rendu Mobile | Conservé pour l'instant, retrait prévu plus tard | Aucun impact sur le prototype, qui utilise le profil PC |

## Décisions techniques à prendre

- Installation du Test Framework pour les tests automatiques.
