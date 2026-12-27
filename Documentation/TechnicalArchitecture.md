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
| `Assets/Scripts/Campaign/` | Campagne : données sauvegardées, règles, session entre les scènes, lien avec la mission |
| `Assets/Data/Campaign/` | Réglages de campagne (`CampaignSettings`) |
| `Assets/Scripts/BaseManagement/` | Base : plan des étages, salles, vue 3D, étages, sélection, construction, horloge |
| `Assets/Data/Rooms/` | Fiches des salles (`RoomData`) |
| `Assets/Data/Skills/`, `Assets/Data/SkillTrees/` | Compétences (`SkillData`, passifs) et arbres de compétences des classes (`SkillTreeData`) |
| `Assets/Prefabs/Base/` | Pièces 3D de la base (roche, couloir, ascenseur, escalier, intérieurs des salles) |
| `Assets/Prefabs/Structures/`, `Assets/Materials/Structures/` | Objets de décor des sites (caisses, colonnes, braseros…) et matériaux des bâtiments, créés par `StructureAssetsBuilder` |
| `Assets/Art/Environments/Structures/` | Textures et modèles CC0 des bâtiments (Poly Haven, voir `CREDITS.md`) |
| `Assets/Materials/Environments/`, `Assets/Prefabs/Environment/` | Matériaux et formes simples des environnements (cactus, sapins, rochers), créés par `EnvironmentAssetsBuilder` ; porte et DHD des cartes |
| `Assets/Data/` | ScriptableObjects de données : `Soldiers`, `Weapons`, `Enemies` |
| `Assets/Data/Maps/` | Plans de cartes en texte (hauteurs et objets), environnement des cartes générées, kit des bâtiments (`StructureKit`) |
| `Assets/Editor/` | Outils d'éditeur, exclus du jeu final (construction des scènes) |
| `Assets/UI/` | Ressources visuelles de l'interface |
| `Assets/Settings/` | Réglages URP (profils PC et Mobile) |
| `Documentation/` | Documents du projet (hors Unity) |

## Systèmes

Chaque système sera décrit ici une fois son architecture validée par le Game Director.

### Plans de cartes et construction des scènes

Une carte est décrite par un fichier texte dans `Assets/Data/Maps/`, en deux sections de même taille (une ligne = une rangée de cases, la première ligne = le nord) :

- `[HEIGHTS]` : `0` à `3` = niveau de la case (1 m par niveau) ; `>` `<` `^` `v` = rampe, la flèche indique le sens de la montée (est, ouest, nord, sud). Une rampe relie un niveau N, derrière elle, au niveau N+1, devant elle.
- `[OBJECTS]` : `T` = arbre, `R` = rocher, `.` = rien, `1` à `9` = position de départ du soldat n° 1, 2… (chaque numéro une seule fois ; ordre de la touche Tab). Pas d'objet ni de soldat sur une rampe.
- Les lignes commençant par `#` sont des commentaires.

Depuis l'étape 40, `[OBJECTS]` accepte aussi `G` (centre de la porte des étoiles, tournée vers la zone d'arrivée) et `H` (DHD), et les plans des missions sont surtout produits par le générateur (voir « Livraison 40a »).

L'outil `Assets/Editor/CombatTestSceneBuilder.cs` (menu *Door to Heaven > Build Combat Test Scene*, ou Unity en mode batch) construit la scène de mission : caméra, grille, contrôles, IA et interface. Depuis l'étape 40, la carte (sol plat, colonnes de blocs, rampes, obstacles, porte), les soldats et les ennemis sont construits au lancement de la mission par `Maps/MissionMapBuilder` et `Maps/MapWorldBuilder`. L'outil refuse d'écraser une scène existante.

Calques : **Ground** (sol, blocs, rampes), **Obstacle** (arbres, rochers), **Unit** (soldats, pour le clic de sélection) et **Water** (eau et lave, étape 40c : infranchissables, mais n'arrêtent ni la vue ni les tirs).

### Grille tactique (`Assets/Scripts/Grid/`, namespace `DoorToHeaven.Grid`)

Coordonnées identiques au plan de carte : x de l'ouest vers l'est, z du sud vers le nord, case (0, 0) au coin sud-ouest.

| Script | Rôle |
|---|---|
| `GridPosition` | Adresse d'une case (x, z) et les 4 directions (pas de diagonale) |
| `GridCell` | Une case : hauteur de surface, présence de sol, présence d'obstacle, `IsWalkable` |
| `TacticalGrid` | Logique pure, sans dépendance à la scène : cases, règle de marche (`CanMoveBetween`), voisines atteignables (`GetReachableNeighbors`, sans allocation), conversions grille ↔ monde |
| `GridManager` | Composant de scène. Au démarrage (`Awake`), scanne la scène et construit la `TacticalGrid`, exposée par la propriété `Grid`. Menu contextuel « Scanner maintenant » hors du mode Play |
| `GridDebugVisualizer` | Gizmos dans la vue Scene : vert = praticable, rouge = obstacle, orange = passage bloqué (falaise) |

Scan, pour chaque case :
1. Un rayon descend au centre de la case et touche les calques sol (Ground). Le point touché donne la hauteur : 0 m au sol, 1 m par niveau, mi-hauteur sur une rampe.
2. Une boîte de 0,8 × 1,8 × 0,8 m posée sur la surface détecte les calques obstacles (Obstacle).
3. Une petite boîte au centre de la case détecte l'eau et la lave (Water, étape 40c).

Règle de marche : passage autorisé entre deux cases voisines praticables si l'écart de hauteur est de 0,6 m ou moins. Ce sont les **passages** qui sont bloqués par une falaise, pas les cases.

Résultat sur ForestTest : 875 cases praticables, 25 obstacles, 195 passages bloqués par une falaise (vérifié par calcul indépendant à partir du plan).

Limites : scan unique au démarrage (un obstacle détruit ne libère pas sa case) ; une seule surface par case ; une rampe est accessible par ses côtés.

### Caméra (`Assets/Scripts/Camera/CameraController.cs`, namespace `DoorToHeaven.CameraSystem`)

Structure : `CameraRig` (pivot = point visé au sol, porte le `CameraController`) → `Main Camera` (enfant, en recul et inclinée).
On déplace et on tourne le pivot ; la caméra le suit à distance.

| Fonction | Fonctionnement |
|---|---|
| Z Q S D | Déplacement relatif à l'orientation de la vue, plus rapide quand on dézoome |
| Clic molette maintenu | Glissement de la vue (« attraper le sol ») |
| Molette | Zoom par crans de 2,5 m, de 6 à 28 m (départ 16 m), avec transition douce |
| A / E | Rotation par paliers de 90° avec transition douce (option `invertRotation` pour inverser) |
| Inclinaison | 45° de près à 60° de loin, selon le zoom |
| Limites | Le pivot reste dans la grille (lue dans `GridManager`) |
| Relief | Le pivot suit en douceur la hauteur de la case survolée (lue dans la grille) |
| `FocusOn(position)` | Recentrage en douceur, prévu pour la sélection des soldats (étape 5) |

- Temps réel (`Time.unscaledDeltaTime`) : la caméra reste utilisable si le jeu est en pause.
- Sans `GridManager`, la caméra fonctionne sans limites ni suivi du relief (avertissement dans la Console).

Touches : carte d'actions **Camera** dans `Assets/InputSystem_Actions.inputactions` (actions du projet), lue par son nom via `InputSystem.actions`. Actions : `Move`, `RotateLeft`, `RotateRight`, `Zoom`, `Pan`, `PanDelta`.
Les touches sont repérées par leur **position physique** : le fichier indique W A S D / Q / E (noms QWERTY), ce qui correspond à Z Q S D / A / E sur un clavier AZERTY.

La molette et le début du glissement au clic molette sont ignorés quand la souris survole l'interface (`UiPointerGuard`).

Limites : pas de collision de la caméra (elle peut traverser un feuillage de très près).

### Occupation des cases

La grille ne connaît pas les soldats : elle définit le contrat `IGridOccupant` (« je peux occuper une case »), que `Unit` respecte.
`GridCell.Occupant` indique qui occupe la case ; `TacticalGrid.SetOccupant` refuse une case hors grille, non praticable ou déjà prise ; `ClearOccupant` ne libère la case que pour son propre occupant.

### Soldats et sélection (`Assets/Scripts/Units/`, namespace `DoorToHeaven.Units`)

| Script | Placé sur | Rôle |
|---|---|---|
| `Unit` | Chaque soldat | Nom, couleur (appliquée sans copie de matériau). Au `Start`, se pose au centre de sa case à la hauteur du relief et s'inscrit comme occupant |
| `UnitSelectionController` | `Squad` (parent des soldats) | Clic gauche (rayon sur le calque Unit) et Tab. Garde le soldat sélectionné et déclenche l'événement `SelectionChanged` |
| `SelectionIndicator` | `SelectionRing` | Anneau cyan au sol sous le soldat sélectionné : suit le soldat et pulse. Gris quand le soldat n'a plus de point d'action (couleur passée par un `MaterialPropertyBlock`, le matériau n'est pas modifié) |
| `Camera/SelectionCameraFocus` | `CameraRig` | Écoute `SelectionChanged` et appelle `CameraController.FocusOn` |

Principe : le contrôleur annonce la sélection par un événement ; l'affichage (anneau, caméra, plus tard l'interface) l'écoute. Le contrôleur ne connaît pas ces scripts.

Touches : carte d'actions **Tactical** (`Select` = clic gauche, `NextUnit` = Tab, `PointerPosition` = position de la souris, `MoveOrder` = clic droit, `EndTurn` = Entrée et Entrée du pavé numérique).

Un clic gauche sur l'interface ne sélectionne pas le soldat situé derrière (`UiPointerGuard`).

Limites : pas de surbrillance au survol ; soldats sans orientation.

### Déplacements et cases accessibles (étapes 6 et 7)

Recherche de chemin (`Assets/Scripts/Grid/`, logique pure, testée) :

| Script | Rôle |
|---|---|
| `GridPathfinder` | Parcours en largeur (BFS) depuis la case du soldat, jusqu'à `portée × actions` pas. Un pas suit la règle de marche (`CanMoveBetween`) et ne peut ni traverser ni atteindre une case occupée. Files et listes réutilisées : pas d'allocation inutile |
| `ReachableArea` | Résultat réutilisable : distance de chaque case, `IsReachable`, `GetActionCost` (1 = bleu jusqu'à la portée, 2 = jaune jusqu'au double), `TryGetPath` (départ et arrivée inclus, dans une liste fournie) |

Déplacement et affichage (`Assets/Scripts/Units/`) :

| Script | Placé sur | Rôle |
|---|---|---|
| `UnitMovement` | Chaque soldat | Portée (7 cases par action) et vitesse (4 m/s). Glisse de centre de case en centre de case (les rampes sont montées naturellement). À l'ordre, réserve la case d'arrivée et libère la case de départ. Événements `MovementStarted` / `MovementFinished` |
| `UnitMoveController` | `Squad` | Calcule la zone du soldat sélectionné (à la sélection et à la fin d'un déplacement), suit la case sous la souris, prépare l'aperçu, et au clic droit lance le déplacement. Aucun ordre pendant qu'un soldat bouge. Événements `AreaChanged` / `PreviewChanged` |
| `MovementRangeView` | `MovementRange` | Un seul maillage pour toutes les cases, en deux parties : bleu (1 action) et jaune (2 actions), semi-transparentes. Reconstruit seulement quand la zone change |
| `PathPreview` | `PathPreview` | Ligne du trajet (LineRenderer) et anneau blanc sur la case visée |

Case sous la souris : rayon depuis la caméra sur le calque Ground ; le point touché est repoussé de 1 cm à l'intérieur de la surface, pour qu'un clic sur le flanc d'une falaise désigne le plateau et non la case du pied.

Touches : `MoveOrder` (clic droit) dans la carte **Tactical**.

Depuis l'étape 8, la zone dépend des points d'action restants du soldat sélectionné (voir ci-dessous) ; l'aperçu et le clic droit sont ignorés quand la souris survole l'interface.

Limites : entre deux chemins de même longueur, le BFS n'est pas toujours le plus « naturel » (escalier plutôt que ligne droite) ; le carré coloré d'une rampe est plat, à mi-hauteur ; la caméra ne suit pas le soldat pendant son déplacement ; le soldat ne s'oriente pas.

### Points d'action, tours et interface (étape 8)

| Script | Placé sur | Rôle |
|---|---|---|
| `Units/ActionPoints` | — (logique pure, testée) | Maximum, points restants, `CanSpend`, `TrySpend` (jamais sous 0), `Refill` |
| `Units/UnitActionPoints` | Chaque soldat (dans le prefab) | Contient un `ActionPoints` (maximum réglable, 2 par défaut). Se recharge à chaque `TurnStarted`. Événement `Changed` |
| `Core/TurnManager` | `TurnManager` | Numéro du tour (à partir de 1), `EndTurn()`, événement `TurnStarted`. Ne connaît ni les soldats ni l'interface |
| `Core/ITurnEndBlocker` | — (contrat) | « Je peux bloquer la fin du tour ». `UnitMoveController` le respecte : fin de tour refusée pendant un déplacement |
| `Core/UiPointerGuard` | — (utilitaire) | « La souris est-elle sur l'interface ? » (`EventSystem.IsPointerOverGameObject`), consulté par la sélection, le déplacement et la caméra |
| `UI/TacticalHud` | Canvas `TacticalHud` | Affiche le tour, le nom (dans sa couleur) et les points du soldat sélectionné ; bouton « Fin de tour » et touche Entrée (action `EndTurn`). Textes mis à jour seulement sur événement ; bouton grisé si `CanEndTurn` est faux |

Déplacement : nombre d'actions de la zone = points restants, au plus 2. Au clic droit, `UnitMoveController` vérifie `CanSpend(coût)`, lance le déplacement, puis dépense le coût (1 = bleu, 2 = jaune).

Interface (uGUI) : texte `Text` classique avec la police intégrée `LegacyRuntime.ttf` (TextMeshPro plus tard) ; `CanvasScaler` en 1920 × 1080, compromis largeur/hauteur 0,5. L'`EventSystem` utilise `InputSystemUIInputModule` (le module classique ne fonctionne pas avec le nouvel Input System seul). Après un clic, le bouton est désélectionné : sinon la touche Entrée (« Submit » de l'interface) le déclencherait une seconde fois.

Limites : pas de tour ennemi ; style de l'interface provisoire ; pas d'indicateur de points au-dessus des soldats.

### Combat — livraison 9a : ennemis, points de vie, tour ennemi

| Script | Placé sur | Rôle |
|---|---|---|
| `Units/UnitTeam` et `Unit.Team` | Chaque personnage | Camp : `Player` ou `Enemy`. Les gardes sont des `Unit` (ils occupent leur case), sans déplacement ni points d'action |
| `Combat/HitPoints` | — (logique pure, testée) | Points de vie : `ApplyDamage` (jamais sous 0, renvoie les dégâts réellement subis), `IsDead` |
| `Combat/Health` | Chaque personnage | 5 points de vie par défaut. `TakeDamage`, événements `Damaged` et `Died` |
| `UI/HealthBar` | Chaque personnage | Un segment par point de vie (vert pour les soldats, rouge pour les ennemis), toujours face à la caméra, mis à jour sur `Damaged`. Matériau `M_HealthBar` (URP Unlit), couleur par `MaterialPropertyBlock` |
| `Core/TurnManager` | `TurnManager` | Phases `Player` puis `Enemy`. `EndTurn()` lance la phase ennemie (vide, 1 s, réglable), puis le tour suivant du joueur commence (`TurnStarted`, numéro + 1). Événement `PhaseChanged`. `CanEndTurn` est faux pendant la phase ennemie |

- `UnitMoveController` ne montre aucune zone et n'accepte aucun ordre pendant la phase ennemie.
- `TacticalHud` affiche le bandeau « TOUR ENNEMI » pendant la phase ennemie.
- Plan de carte : lettres `a` à `z` dans `[OBJECTS]` = départ d'un ennemi (« Garde A », « Garde B »…). Prefab `Assets/Prefabs/Units/Enemy_Placeholder` (même capsule que le soldat, teintée en rouge par `Unit`).
- L'outil de construction complète automatiquement un prefab existant auquel il manque des composants (`GetOrCreateCharacterPrefab`).

### Combat — livraison 9b : couverture, ligne de vue, visée

Données de couverture (`Assets/Scripts/Grid/`) :

| Script | Rôle |
|---|---|
| `CoverLevel` | `None`, `Partial`, `Full` (l'ordre permet de comparer : la meilleure couverture est la plus grande) |
| `CoverProvider` | Sur les prefabs d'obstacles : arbre = `Full`, rocher = `Partial`. Un obstacle sans ce composant compte comme `Full` |
| `GridCell.ObstacleCover` | Couverture de l'obstacle de la case, lue pendant le scan (`Physics.OverlapBoxNonAlloc`, tableau réutilisé). Le bilan du scan affiche le nombre de couvertures partielles et totales (ForestTest : 7 et 18) |

Logique de combat (`Assets/Scripts/Combat/`) :

| Script | Rôle |
|---|---|
| `CoverEvaluator` | Logique pure, testée. Pour chacun des 4 côtés de la cible : obstacle (couverture lue dans la grille) ou bloc plus haut que la cible (≥ 0,75 m = partielle, ≥ 1,75 m = totale). Un côté ne compte que si le tireur est dans le cône de 120° qui lui fait face (avancée × √3 ≥ écart latéral), et pas s'il se tient lui-même sur cette case. La meilleure couverture l'emporte |
| `HitChanceCalculator` | Logique pure, testée. Précision, −20 / −40 selon la couverture, +10 si le tireur est au moins 0,75 m plus haut, borné entre 5 et 95. Remplit la liste de `HitModifier` (libellé + valeur) pour le panneau |
| `LineOfSight` | Jusqu'à 9 rayons (`Physics.Linecast`) entre 3 points aux yeux du tireur (1,6 m ; centre, ±0,4 m) et 3 points sur la cible (1,0 m ; centre, ±0,4 m), sur les calques Ground et Obstacle. Visible si un rayon passe |
| `WeaponData` | ScriptableObject : nom, dégâts min/max, portée en cases. Fichier `Assets/Data/Weapons/Weapon_StandardRifle.asset` (3 à 5, portée 20). Menu *Create > Door to Heaven > Weapon* |
| `Combatant` | Sur chaque personnage : précision (70) et arme |
| `ShotPrediction` | Prévision d'un tir : tireur, cible, chance de toucher, détail, couverture, dégâts possibles |
| `TargetingController` | Sur `Squad`. Mode visée : cibles = ennemis en vie, à portée (distance entre centres de cases) et en ligne de vue. Clic sur une cible = choix ; reclic ou Entrée = tir confirmé (`ShotConfirmed`, résolu par `ShotController`) ; Échap, clic droit ou touche 1 = annulation. Annulé aussi au changement de soldat ou de phase. `CanStartAiming` : tour du joueur, au moins 1 point, une arme, personne en mouvement |

Mode tactique : `Units/TacticalModeState` (sur `Squad`) vaut `Move` ou `Aim`. `UnitMoveController` n'affiche sa zone qu'en mode `Move` ; `TacticalHud` ne termine le tour (Entrée ou bouton) qu'en mode `Move`. `ChangedThisFrame` évite qu'une même touche serve deux fois dans l'image où le mode change (Entrée qui confirme puis terminerait le tour, clic droit qui annule puis déplacerait).

Affichage (`Assets/Scripts/UI/`) : `TargetMarkersView` (cercles rouges sous les cibles, copiés depuis un modèle désactivé ; la cible choisie est agrandie et pulse) et `TargetingHud` (bouton « TIRER (1) », qui devient « ANNULER (Échap) » en mode visée, et panneau de visée en bas au centre).

Touches ajoutées à la carte **Tactical** : `AimMode` (1 et 1 du pavé numérique), `Cancel` (Échap), `Confirm` (Entrée et Entrée du pavé numérique).

Limites : la ligne de vue n'est pas testée automatiquement (elle dépend de la physique de la scène) ; la liste des ennemis est lue une fois au démarrage.

### Combat — livraison 9c : tir, élimination, fin de mission

Déroulement d'un tir : `TargetingController.ShotConfirmed` → `ShotController` (1 point d'action dépensé, tirage, dégâts) → `Health.TakeDamage` → si la cible meurt, `Health.Died` est écouté par `EliminationHandler` (sur le personnage) et `MissionController` (fin de mission) → `ShotController.ShotResolved` est écouté par l'affichage (trait, texte flottant).

| Script | Rôle |
|---|---|
| `Combat/RandomSource` | `IRandomSource` (tirage d'un entier) et `SystemRandomSource` (vrai hasard, graine possible). Permet de remplacer le hasard par des valeurs choisies dans les tests |
| `Combat/ShotResolver` | Logique pure, testée. Tirage de 0 à 99, touché si inférieur à la chance de toucher (70 % = 70 tirages sur 100, sans correction cachée), dégâts entre min et max compris. Renvoie un `ShotResult` (touché, dégâts, tirage) |
| `Combat/ShotController` | Sur `Squad`. Retire 1 point d'action au tireur (`ShotActionCost`, 2 tirs possibles par tour), résout le tir confirmé, l'écrit dans la console et annonce `ShotResolved(tireur, cible, résultat)` |
| `Combat/EliminationHandler` | Sur chaque personnage (prefabs). À la mort : `Unit.MarkEliminated()` (case libérée, plus sélectionnable ni visable), colliders désactivés, chute en 0,4 s puis disparition après 1,2 s |
| `Combat/MissionRules` | Logique pure, testée. `InProgress`, `Victory` (plus aucun ennemi), `Defeat` (plus aucun soldat, prioritaire) |
| `Combat/MissionController` | Objet « Mission ». Compte les personnages en vie de chaque camp (lus au démarrage). Dès que la mission est décidée : `TurnManager.EndMission()` (phase `MissionOver`, plus de fin de tour), puis `MissionEnded` après 1,5 s pour laisser voir la chute |
| `UI/ShotTracer` | Trait lumineux (LineRenderer, matériau `M_ShotTracer`) de l'arme du tireur jusqu'à la cible, ou à côté si raté ; 0,3 s |
| `UI/FloatingTextView` | Sur le Canvas. « −N » (rouge) ou « Raté » (gris) au-dessus de la cible, qui monte et s'efface en 1,4 s. Textes copiés depuis un modèle désactivé et réutilisés |
| `UI/MissionResultView` | Sur le Canvas. Voile sombre, « VICTOIRE » ou « DÉFAITE », raison et nombre de tours, bouton « RECOMMENCER » qui recharge la scène (elle doit être dans la liste de build) |

Autres changements : `ActionPoints.SpendAll` / `UnitActionPoints.SpendAll` (prévus pour de futures actions qui terminent le tour ; plus utilisés par le tir) ; `TurnPhase.MissionOver` et `TurnManager.EndMission()` ; `UnitSelectionController` saute les soldats éliminés (clic et Tab).

Limites : (les ennemis ne tiraient pas en 9c : levé par la livraison 10a) ; pas de son ni d'animation de tir ; la liste des personnages de la mission est lue une fois au démarrage.

### IA ennemie — livraison 10a : alerte collective et riposte sur place

Scripts dans `Assets/Scripts/AI/` (namespace `DoorToHeaven.AI`), sur l'objet « EnemyForces » :

| Script | Rôle |
|---|---|
| `EnemyAwareness` | Alerte collective, définitive. Vérifie après chaque déplacement de soldat (`UnitMovement.MovementFinished`) et au début de la phase ennemie si un garde voit un soldat (`TargetFinder`, 20 cases) ; écoute aussi `ShotController.ShotResolved` (garde pris pour cible). Message dans la console seulement. Expose les listes `Enemies` et `Soldiers` (lues au démarrage) |
| `EnemyTurnController` | Implémente `Core/IEnemyPhaseRunner` et s'inscrit auprès du `TurnManager`. Coroutine : pas d'alerte → attente d'1 s ; sinon chaque garde en jeu joue à son tour (caméra recentrée, pause 0,6 s, puis tirs tant qu'il a des points et une cible, pause 1,2 s après chaque tir). Rend la main avec `TurnManager.CompleteEnemyPhase()`. S'arrête dès que la phase n'est plus `Enemy` (mission terminée) |
| `EnemyDecisionMaker` | Logique pure, testée. `ChooseTarget` : meilleure chance de toucher, puis moins de points de vie, puis la première |

Changements dans le code existant :

- `Core/TurnManager` : `SetEnemyPhaseRunner` / `ClearEnemyPhaseRunner` ; avec une IA inscrite, `EndTurn` lui donne la main et le minuteur d'1 s n'est plus utilisé ; `CompleteEnemyPhase` devient public.
- `Combat/ShotController.Fire(ShotPrediction)` : tir commun au joueur (mode visée) et aux gardes ; trait, texte flottant, dégâts et élimination fonctionnent donc aussi pour les gardes.
- `Combat/TargetFinder` : « qui voit qui » (en jeu, à portée, ligne de vue), partagé par `TargetingController` et l'IA.
- `Units/Unit.Eliminated` (événement) ; `UnitSelectionController` passe au soldat suivant si le soldat sélectionné est éliminé.
- `Camera/SelectionCameraFocus` recentre aussi la caméra sur le soldat sélectionné au début de chaque tour du joueur.
- `Combatant.Configure(arme, précision)`, `WeaponData.Configure(...)`.
- Prefab du garde : `UnitActionPoints` (2 points, rechargés comme ceux des soldats), précision 55 (`GuardAim`), arme `Assets/Data/Weapons/Weapon_GuardRifle.asset` (1 à 2, portée 20), armure `Assets/Data/Armors/Armor_GuardLight.asset` (1 point ; `Armor_Guard`, 2 points, n'est plus portée). Valeurs changées le 2026-12-23 : précision 65 → 55, dégâts 1-3 → 1-2, armure 2 → 1.

Limites (10a) : pas d'annonce du tir à l'écran (10c) ; le joueur peut toujours déplacer la caméra ou changer de soldat pendant le tour ennemi.

### IA ennemie — livraison 10b : couvert puis tir, avancée

Répartition : `EnemyTurnController` fait tout ce qui dépend de la scène (lignes de vue, chemins, déplacement, tirs) ; `EnemyDecisionMaker` fait les choix (logique pure, testée).

Tour d'un garde (`EnemyTurnController.PlayEnemy`), action par action, au plus 4 étapes par sécurité :

1. Évaluation de sa case (`EvaluateCell`) et nombre de soldats qu'il peut viser (`TargetFinder`).
2. `EnemyDecisionMaker.DecideNextAction(points, soldats visés, menaces à découvert, couverture déjà cherchée)` → `Shoot`, `SeekCover`, `Advance` ou `EndTurn`.
3. `SeekCover` (`SearchCoverCell`) : zone atteignable avec les points restants (`GridPathfinder`, portée 7 par point). Les cases de la zone bleue sont évaluées d'abord (`ChooseCoveredCell`, coût 1) ; celles de la zone jaune ne le sont que si aucune case bleue n'est couverte et qu'il reste 2 points (`ChooseCoveredCell`, coût 2) ; sinon case bleue moins exposée (`ChooseBetterProtectedCell`) ; sinon rester et tirer. Même résultat que `ChooseCoverCell`, avec moins de lignes de vue calculées.
4. `Advance` : zone bleue seulement, puis `ChooseAdvanceCell` (case la plus proche du soldat le plus proche, pénalité de 3 m sans couverture).
5. Déplacement par `UnitMovement.StartMove` (comme les soldats), coût dépensé, caméra recentrée sur la destination ; on attend l'arrivée.

`CellOption` (calculée par `EvaluateCell`) : coût (1 ou 2 points), nombre de soldats qui verraient le garde sur la case (ligne de vue soldat → case, 20 cases) et, parmi eux, ceux face auxquels la case n'a aucune couverture (`CoverEvaluator`), couverture totale face à tous, meilleure chance de toucher depuis la case (ligne de vue case → soldat, portée de l'arme, `HitChanceCalculator`), distance au soldat le plus proche et couverture de son côté.

Hasard : `ChooseCoverCell` / `ChooseAdvanceCell` tirent équitablement parmi les cases presque aussi bonnes que la meilleure (`IRandomSource`, remplaçable dans les tests ; null = pas de hasard).

Prefab du garde : ajout de `UnitMovement` (7 cases par point, 4 m/s).

Mesure : chaque recherche (couverture ou avancée) écrit dans la console le nombre de cases évaluées, les zones examinées et sa durée en millisecondes (case « Log Search Timings » d'`EnemyTurnController`, cochée par défaut). La zone jaune (jusqu'à environ 400 cases) n'est évaluée qu'en dernier recours.

Limites : les soldats ne bloquent pas la vue (comme pour les tirs du joueur).

### IA ennemie — livraison 10c : annonce des tirs, réglages d'équilibrage

| Script | Rôle |
|---|---|
| `AI/EnemyBehaviorData` | ScriptableObject, fichier `Assets/Data/Enemies/EnemyBehavior_Guard.asset` (menu *Create > Door to Heaven > Enemy Behavior*). Précision des gardes, distances de repérage et de menace, seuils de décision, pauses du tour ennemi. Lu à chaque action : modifiable pendant le jeu. Le constructeur de scène ne l'écrase pas s'il existe déjà |
| `AI/EnemyDecisionSettings` (dans `EnemyDecisionMaker.cs`) | Seuils de décision passés aux fonctions de choix (`settings`, facultatif ; sans valeur : `EnemyDecisionSettings.Default`, les valeurs validées en 10b) |
| `UI/EnemyActionAnnouncer` | Sur le Canvas. Écoute `EnemyTurnController.ShotAnnounced` et affiche « Garde A tire sur Bravo (55 %) » dans un bandeau sous « TOUR ENNEMI » ; caché à la fin du tour ennemi |

Changements :

- `EnemyTurnController` : les pauses et la portée des menaces viennent du fichier de réglages ; nouvel événement `ShotAnnounced(tireur, cible, chance)` ; avant chaque tir, annonce puis pause `DelayAfterAnnouncement` (0,8 s). La précision du fichier remplace celle du prefab au début du tour de chaque garde. Sans fichier, valeurs par défaut et avertissement dans la console.
- `EnemyAwareness` : distance de repérage lue dans le même fichier.
- Les champs de réglage qui étaient sur `EnemyTurnController` et `EnemyAwareness` ont été déplacés dans le fichier (seule la case « Log Search Timings » reste sur `EnemyTurnController`).

### Vigilance — livraison 11a : activation, cône, tir de réaction

| Script | Rôle |
|---|---|
| `Combat/OverwatchRules` | Règles pures : ouverture du cône (90°), malus du tir de réaction (15), `IsInCone` (à plat, portée, demi-angle), `IsCellWatched` (cône + ligne de vue des pieds du soldat aux pieds d'un personnage sur la case) |
| `Combat/UnitOverwatch` | Sur chaque soldat. État de vigilance (`IsActive`, `Direction`, événement `Changed`). `Activate(direction)`, `End()`. Se termine au début du tour du joueur (`TurnStarted`) ou si le soldat est éliminé |
| `Combat/OverwatchController` | Sur `Squad`. Touche 2 / bouton : mode `TacticalMode.Overwatch`, le cône suit le point du sol visé par la souris ; `WatchedEnemies` recalculé quand la direction change de plus de 0,5°. Clic gauche : `SpendAll()` puis `Activate`. Échap, clic droit ou touche 2 : abandon. Annulé au changement de soldat ou de phase |
| `Combat/ReactionFireController` | Sur `Squad`. Abonné à `UnitMovement.CellReached` des gardes ; pendant la phase ennemie, si un soldat en vigilance surveille la case atteinte : `Pause()` du garde, tirs de réaction l'un après l'autre (`ShotPrediction.ComputeAt` sur la case atteinte, malus, `ShotController.Fire(prediction, false)` sans coût), puis `Resume()` ou `Interrupt()` si le garde est éliminé  Avant chaque tir de garde, `EnemyTurnController` attend `ReactBeforeShot(garde)` : même règle sur la case du garde, qui ne tire pas s'il est éliminé |
| `UI/OverwatchConeView` | Éventails au sol (maillage calculé case par case : un carré par case dont le centre est dans le cône, posé sur sa surface + `GroundOverlay.AreaHeight`, comme la zone de déplacement ; une première version en anneaux passait sous les plateaux). Aperçu vif pendant le choix (`M_OverwatchCone`), éventail pâle pour chaque soldat en vigilance (`M_OverwatchConeActive`). Recalculé seulement quand la direction ou l'état change |
| `UI/OverwatchHud` | Sur le Canvas. Bouton « VIGILANCE (2) » (2e de la ligne d'actions) (« ANNULER (Échap) » pendant le choix) et panneau d'aide en bas au centre (consignes, nombre de gardes visibles dans la zone) |

Changements :

- `UnitMovement` : chemin mémorisé case par case ; événement `CellReached(movement, case)` à chaque case atteinte ; `Pause()`, `Resume()`, `Interrupt()` (termine le déplacement sur place et prévient `MovementFinished`). `IsMoving` reste vrai pendant une pause : le tour ennemi attend donc la fin des tirs de réaction sans changement.
- `ShotPrediction.ComputeAt(grille, tireur, combattant, cible, case, malus)` : couverture et hauteur évaluées sur une case donnée (le garde arrêté en chemin a déjà réservé sa destination).
- `HitChanceCalculator.Calculate(..., reactionPenalty)` : malus « Tir de réaction » ajouté au détail, avant la limite 5–95 %.
- `ShotController.Fire(prediction, spendActionPoint = true)` : un tir de réaction ne dépense pas de point (ils ont été dépensés à l'activation).
- `EnemyTurnController.Configure(..., reactionFireController)` : référence facultative (recherchée si vide) vers `ReactionFireController`.
- `TargetMarkersView` : entoure aussi de rouge les gardes de `OverwatchController.WatchedEnemies` pendant le choix.
- Carte de touches « Tactical » : action `Overwatch` (touches 2 et 2 du pavé numérique).

Limites (11a) : présentation et réglages traités en 11b (voir ci-dessous).

### Vigilance — livraison 11b : présentation et réglages

| Script | Rôle |
|---|---|
| `Combat/OverwatchSettings` | ScriptableObject, fichier `Assets/Data/Soldiers/OverwatchSettings.asset` (menu *Create > Door to Heaven > Overwatch Settings*). Ouverture du cône (90°), malus du tir de réaction (15), pauses du tir de réaction (recentrage 0,4 s, annonce 0,8 s, après le tir 1 s). Lu à chaque calcul : modifiable pendant le jeu. Sans fichier : `OverwatchSettings.Default` (valeurs de `OverwatchRules`). Le constructeur de scène ne l'écrase pas s'il existe |
| `UI/OverwatchMarkersView` | Losange lumineux (`Mesh_OverwatchDiamond`, `M_OverwatchMarker`) qui flotte et tourne à 2,3 m au-dessus de chaque soldat en vigilance. Liste recalculée sur `UnitOverwatch.Changed` |

Changements :

- `ReactionFireController` : avant les tirs de réaction, caméra recentrée sur le garde ; pour chaque tir, événement `ReactionShotAnnounced(soldat, garde, chance)` puis pause d'annonce. Malus, angle et pauses lus dans `OverwatchSettings`.
- `EnemyActionAnnouncer` : écoute aussi `ReactionShotAnnounced` (« Bravo : tir de réaction sur Garde A (40 %) ») ; textes produits par `FormatEnemyShot` et `FormatReactionShot` (testés).
- `TacticalHud` : mention « VIGILANCE » en vert après le nom du soldat sélectionné tant que sa vigilance est active.
- `OverwatchRules.IsCellWatched` reçoit l'ouverture du cône ; `OverwatchController` (propriété `Settings`) et `OverwatchConeView` utilisent celle du fichier.
- `OverwatchConeView` : les cases du cône sans ligne de vue (même test `LineOfSight` que le déclenchement) vont dans une seconde partie du maillage, dessinée avec `M_OverwatchCone_NoSight` (choix) ou `M_OverwatchConeActive_NoSight` (vigilance active), en vert très sombre. Les lignes de vue sont gardées en mémoire par case tant que le soldat ne change pas de case (tableaux réutilisés, pas d'allocation quand la souris tourne).

### Couverture avancée — livraison 12a : coups critiques, se mettre à l'abri

| Script | Rôle |
|---|---|
| `Combat/UnitHunker` | Sur chaque soldat. État « à l'abri » (`IsActive`, événement `Changed`), `Activate()`, `End()`. Se termine au début du tour du joueur (`TurnStarted`) ou à l'élimination |
| `Combat/HunkerController` | Sur `Squad`. Touche 3 (action `HunkerDown`) ou bouton : si `CanHunker` (tour du joueur, mode déplacement, au moins 1 point, une couverture sur un côté de la case, personne en mouvement), `SpendAll()` puis `Activate()`. Action immédiate, sans mode tactique |
| `UI/HunkerHud` | Bouton « ABRI (3) » (3e de la ligne d'actions), grisé si `CanHunker` est faux |

Changements :

- `WeaponData` : `CriticalChance` (10) et `CriticalBonusDamage` (2). Les fichiers d'armes existants prennent ces valeurs par défaut (champs absents du fichier).
- `ShotResolver.Resolve(..., criticalChance, criticalBonusDamage, random)` : tirages dans l'ordre toucher, dégâts, critique (le dernier seulement si le tir touche et si la chance est positive) ; `ShotResult.IsCritical`. L'ancienne signature reste (sans critique).
- `HitChanceCalculator.Calculate(..., targetHunkered)` (devenu `targetHunkerBonus` en 12b) : −20 supplémentaires (`HunkerBonus`, ligne « À l'abri ») si la cible est à l'abri et couverte face au tireur.
- `CoverEvaluator.HasAnyCover(grille, case)` et `IsFlanked(grille, cible, tireur)`.
- `ShotPrediction` : `CriticalChance`, `CriticalBonusDamage`, `IsTargetFlanked`, `IsTargetHunkered` (lu sur `UnitHunker` de la cible) ; l'IA des gardes en tient compte automatiquement (même calcul).
- `ShotController.Fire` : passe la chance et le bonus de critique à `ShotResolver`.
- `TargetingHud` : « Pris de flanc » ou « À découvert » quand la cible n'a pas de couverture face au tireur ; ligne « Critique : 10 % (+2 dégâts) ». Panneau de visée agrandi (300 px).
- `FloatingTextView` : « CRITIQUE −6 » en orange. `ShotTracer` : trait 2,2 fois plus épais pour un critique.
- `TacticalHud` : mention « À L'ABRI » (bleu clair) après le nom du soldat.

### Couverture avancée — livraison 12b : aperçu tactique et réglages de l'abri

| Script | Rôle |
|---|---|
| `Combat/IUnitStatus` | Interface commune aux états d'un soldat (`IsActive`, `transform`, événement `StatusChanged`), mise en œuvre par `UnitOverwatch` et `UnitHunker` |
| `Combat/HunkerSettings` | ScriptableObject `Assets/Data/Soldiers/HunkerSettings.asset` : `DefenseBonus` (20). Branché sur `UnitHunker` dans le prefab du soldat ; sans fichier, valeur par défaut |
| `UI/UnitStatusMarkersView` | Classe de base abstraite : un marqueur (copie d'un modèle) qui flotte et tourne au-dessus de chaque soldat dont l'état est actif. Les classes filles disent seulement quels états suivre (`CollectStatuses`). Seule classe fille pour l'instant : `OverwatchMarkersView` |
| `UI/OverwatchMarkersView` | Réécrit comme classe fille : losange au-dessus des soldats en vigilance (comportement inchangé) |
| `UI/CoverPreviewView` | Écoute `UnitMoveController.PreviewChanged` ; sur la dernière case du chemin prévu, un bouclier (plein ou demi, `CoverEvaluator.GetSideCover`) sur chaque côté couvert. 4 boucliers créés une fois, réutilisés |

Changements :

- `HitChanceCalculator.Calculate(..., targetHunkerBonus)` : reçoit le malus (entier, 0 = pas d'abri) au lieu d'un oui/non ; `ShotPrediction` y passe `UnitHunker.DefenseBonus`.
- `CombatTestSceneBuilder` : crée `HunkerSettings`, les maillages `Mesh_CoverShieldFull` et `Mesh_CoverShieldHalf` (dossier `Assets/Art/Effects`), le matériau double face `M_CoverShield` et l'objet `CoverPreview`. Les fichiers existants sont gardés.

### Arsenal — livraison 13a : rechargement

| Script | Rôle |
|---|---|
| `Combat/UnitAmmo` | Sur chaque soldat et chaque garde. Munitions du chargeur (`Current`, `Max` = `WeaponData.MagazineSize`), `TrySpend()`, `Reload()`, événement `Changed`. Chargeur plein au départ. `UnitAmmo.HasAmmo(unit)` : vrai s'il reste une munition, ou si le personnage n'a pas de `UnitAmmo` (munitions illimitées) |
| `Combat/ReloadController` | Sur `Squad`. Touche 4 (action `Reload`) ou bouton : si `CanReload` (tour du joueur, mode déplacement, au moins 1 point, chargeur pas plein, personne en mouvement), dépense 1 point (`ReloadActionCost`) et recharge |
| `UI/ReloadHud` | Bouton « RECHARGER (4) » (4e de la ligne d'actions), grisé si `CanReload` est faux |

Changements :

- `WeaponData` : `MagazineSize` (4). Les fichiers d'armes existants prennent cette valeur par défaut.
- `ShotController.Fire` : refuse le tir si le chargeur est vide, sinon dépense 1 munition (tirs de réaction compris).
- `TargetingController.CanStartAiming` et `OverwatchController.CanStartOverwatch` exigent au moins une munition ; la touche 1 avec un chargeur vide écrit « Chargeur vide — rechargez (4) » dans la console. `ReactionFireController` ignore un soldat en vigilance sans munition.
- `EnemyDecisionMaker.ReloadIfMagazineEmpty` : nouvelle action `EnemyActionKind.Reload` à la place de `Shoot` quand le chargeur est vide ; `EnemyTurnController` l'exécute (1 point) et prévient avec `ReloadAnnounced`.
- `EnemyActionAnnouncer` : annonce « Garde A recharge » (`FormatReload`).
- `TacticalHud` : ligne « Munitions : 3/4 » (`FormatAmmo`), avec « VIDE — rechargez (4) » en rouge quand le chargeur est vide. Panneau du soldat agrandi (480 × 150).

### Arsenal — livraison 13b : grenades du joueur

| Script | Rôle |
|---|---|
| `Combat/GrenadeData` | ScriptableObject `Assets/Data/Weapons/Grenade.asset` : dégâts (3), rayon (1 = 3 × 3), portée (10), grenades par personnage (1). `Default` et `OrDefault()` sans fichier |
| `Combat/UnitGrenades` | Sur chaque soldat et chaque garde : grenades restantes (`Remaining`, `TrySpend()`, événement `Changed`) |
| `Combat/GrenadeRules` | Logique pure, testée : `IsInBlast`, `GetBlastCells` (carré, limité à la grille, quel que soit le niveau), `IsInThrowRange`, `CheckTarget` (`Valid`, `NoGround`, `OutOfRange`, `NotVisible` avec `LineOfSight`), `Describe` |
| `Combat/GrenadeThrower` | Sur `Squad`, utilisable aussi par l'IA (13c). `StartThrow` / `Throw` (coroutine) : 1 point (`ThrowActionCost`) et 1 grenade dépensés, `ThrowStarted` (vol), puis explosion : rochers détruits (`DestructibleCover.DestroyCover`) et cases relues (`GridManager.RescanCell`), 3 dégâts à chaque personnage en jeu de la zone (`Health.TakeDamage`), `Exploded(GrenadeExplosion)`. Bloque la fin du tour pendant le lancer (`ITurnEndBlocker`) |
| `Combat/GrenadeController` | Sur `Squad`. Touche 5 (action `Grenade`) ou bouton : mode `TacticalMode.Grenade`, la souris vise une case du sol ; aperçu (`BlastCells`, `PreviewUnits`, `PreviewCovers`, `TargetStatus`, événement `PreviewChanged`) ; clic gauche pour lancer, Échap / clic droit / touche 5 pour annuler |
| `Grid/DestructibleCover` | Sur le prefab du rocher : l'explosion peut le détruire (désactivé tout de suite, puis détruit) |
| `UI/GrenadeTargetView` | Carrés de la zone posés sur le sol de chaque case (`M_GrenadeBlast` orange, `M_GrenadeBlast_Invalid` gris), croix (`Mesh_GrenadeCoverMarker`) au-dessus des rochers détruits |
| `UI/GrenadeEffectView` | Grenade en vol (arc en parabole) puis éclair qui grossit et s'efface (`M_GrenadeProjectile`, `M_GrenadeFlash`) |
| `UI/GrenadeHud` | Bouton « GRENADE ×1 (5) » (5e de la ligne d'actions) (« ANNULER » pendant la visée) et panneau d'aide (touchés, tir ami, rochers détruits, raison d'un refus) |

Changements :

- `GridManager` : lecture d'une case extraite dans `ScanCell` ; `RescanCell(case)` (garde l'occupant), `CollectObstacles(case, liste)`, événement `CellChanged`.
- `TacticalModeState` : mode `Grenade` et propriété `Previous`. `UnitSelectionController` ignore le clic gauche en visée de grenade (et pendant l'image où le lancer est validé).
- `TargetMarkersView` : cercles sous les personnages qui seraient touchés (`GrenadeController.PreviewUnits`).
- `FloatingTextView` : « −3 » au-dessus de chaque victime (`GrenadeThrower.Exploded`).
- `EnemyAwareness` : toute explosion alerte tous les gardes.
- `CombatTestSceneBuilder` : fichier `Grenade.asset`, `UnitGrenades` sur les prefabs des soldats et des gardes, `DestructibleCover` sur le prefab du rocher, objets `GrenadeBlastArea` et `GrenadeEffect`, bouton et panneau.

### Arsenal — livraison 13c : grenades des gardes

- `EnemyDecisionMaker` : `GrenadeOption` (case, soldats et gardes dans la zone, meilleure chance au fusil sur un soldat de la zone) et `ChooseGrenadeTarget(options, minSoldiers, lowHitChance)` : jamais de garde dans la zone ; au moins `minSoldiers` soldats, ou 1 soldat touché au fusil à moins de `lowHitChance` % ; préfère le plus de soldats, puis le tir au fusil le plus difficile. Nouvelle action `EnemyActionKind.ThrowGrenade`.
- `EnemyTurnController` : quand l'action prévue est `Shoot`, `TryChooseGrenadeTarget` essaie les cases autour de chaque soldat (visibles et à portée, `GrenadeRules.CheckTarget`) ; si une case convient, le garde lance au lieu de tirer : tirs de réaction (`ReactBeforeShot`), annonce `GrenadeAnnounced`, caméra sur l'impact, puis `GrenadeThrower.Throw` (le même lanceur que les soldats). Le choix de la grenade passe avant le rechargement.
- `EnemyBehaviorData` : section « Grenade », `GrenadeMinSoldiers` (2) et `GrenadeLowHitChance` (40).
- `EnemyActionAnnouncer` : « Garde A lance une grenade (2 soldats visés) » (`FormatGrenade`).
- `CombatTestSceneBuilder` : le `GrenadeThrower` de `Squad` est donné à `EnemyTurnController`.

### Interface — ligne d'actions et couverture du soldat sélectionné

- `CombatTestSceneBuilder` : les 5 boutons d'action (160 × 64, texte 22, `ActionButtonFontSize`) sont alignés en bas au centre dans l'objet `ActionBar` (`HorizontalLayoutGroup` : un bouton caché, comme Recharger avec la lance Jaffa, ne laisse pas de trou et la rangée se recentre), dans l'ordre des touches 1 à 5 ; « FIN DE TOUR » reste en bas à droite ; les panneaux de visée, de vigilance et de grenade sont placés juste au-dessus de la ligne. `CreateUiButton` reçoit une taille de texte facultative.
- `TargetingHud`, `OverwatchHud`, `GrenadeHud` : la touche sous le nom du bouton est écrite en taille 16.
- `CoverPreviewView` : case montrée = destination de l'aperçu de déplacement, sinon case du soldat sélectionné (en jeu, immobile). Comparaison de cases à chaque image (`LateUpdate`), boucliers replacés seulement si la case change, ou si une case de la grille est relue (`GridManager.CellChanged`).

### Classes — livraison 14a : classes, armes et points de vie

- `Units/SoldierClassData` (ScriptableObject, menu Create > Door to Heaven > Soldier Class, fichiers dans `Assets/Data/Classes/`) : nom affiché, points de vie, arme. Les compétences s'y ajouteront en 14b et 14c.
- `Units/UnitClass` (sur chaque soldat, `[DefaultExecutionOrder(-100)]`) : dans `Awake`, applique les points de vie (`Health.SetMaxHealth`, sans effet sur un soldat déjà blessé) et l'arme (`Combatant.SetWeapon`) de la classe ; le fichier de la classe fait foi.
- `WeaponData` : particularités `InfiniteAmmo`, `AimModifier` (précision propre à l'arme), `CloseRangeBonus` jusqu'à `CloseRangeCells` cases (`GetCloseRangeBonus`) ; `ConfigureTraits` pour les outils d'éditeur.
- `HitChanceCalculator.Calculate` : paramètres facultatifs `weaponAimModifier` (affiché sous le nom de l'arme, ex. « Lance Jaffa −10 ») et `closeRangeBonus` (« Courte portée »). `ShotPrediction` les calcule pour chaque tir (distance à vol d'oiseau en cases) : le panneau de visée et les tirs de réaction en tiennent compte.
- `UnitAmmo.IsInfinite` : arme à munitions infinies, chargeur toujours plein, `TrySpend` ne décompte rien ; le rechargement n'est donc jamais proposé, et `ReloadHud` cache le bouton Recharger (`ReloadController.SelectedWeaponUsesAmmo`). `TacticalHud` : « Munitions : ∞ » et ligne du nom « ALPHA — SOLDAT » (`FormatClassName`).
- `CombatTestSceneBuilder` : crée les armes de classe (`Weapon_AssaultRifle`, `Weapon_JaffaStaff`, `Weapon_Sidearm`) et les 4 classes (`Class_Soldat`, `Class_Scientifique`, `Class_Jaffa`, `Class_Archeologue`) si elles n'existent pas ; ajoute `UnitClass` au prefab du soldat et donne sa classe à chaque soldat (Alpha, Bravo, Charlie, Delta). Le fusil standard passe à 2–4 dégâts. Les gardes ne changent pas.

### Classes — livraison 14b : compétences actives

- Dossier `Assets/Scripts/Skills/` (namespace `DoorToHeaven.Skills`) :
  - `SkillKind` (AssaultMove, Heal, Suppression, Coordination) et `SkillData` (ScriptableObject, menu Create > Door to Heaven > Skill, fichiers dans `Assets/Data/Skills/`) : nom, effet, coût, repos, utilisations par mission (0 = illimité), puissance, portée, description. `SoldierClassData.ActiveSkill` désigne la compétence de la classe.
  - `SkillRules` (logique pure, testée) : repos compté en tours du joueur (`IsOffCooldown`, `GetRestTurnsLeft` : utilisée au tour T avec un repos de N, disponible au tour T + N + 1), utilisations restantes, voisinage des Soins (8 cases + soi-même), éligibilité à la Coordination.
  - `UnitSkills` (sur chaque soldat) : dernier tour d'utilisation et utilisations dépensées ; `IsReady`, `UsesLeft`, `MarkUsed`.
  - `SkillController` (sur `Squad`, touche 6, action « Skill ») : `CanUseSkill`, `TryStartSkill`, `CancelSkill`, `Candidates`, événements `ChoiceStarted`, `ChoiceEnded`, `SkillUsed`. Assaut éclair : mode `AssaultMove` ; `UnitMoveController.AssaultMoveStarted` déclenche le paiement (point + repos), puis la visée `AimPurpose.AssaultShot` s'ouvre à l'arrivée. Suppression : visée `AimPurpose.Suppression`, effet à `TargetingController.SuppressionConfirmed`. Soins et Coordination : mode `SkillTarget`, clic gauche sur un allié de `Candidates`. Soins : `UnitMoveController.SetSkillMoveAllowed` permet un déplacement dans la zone bleue pendant le choix (événement `SkillMoveStarted`, 1 point), puis `CandidatesChanged` à l'arrivée. `IsChoosing` couvre aussi les visées de compétence : c'est le bouton de la compétence qui annule (`TargetingHud` ne passe à « ANNULER » que pour un tir normal).
- `TacticalMode` : nouveaux modes `AssaultMove` (zone bleue seulement, déplacement payé par la compétence) et `SkillTarget` (le clic gauche ne sélectionne pas, comme pour la grenade).
- `TargetingController` : `Purpose` (`AimPurpose` : Shot, AssaultShot, Suppression), `TryStartSkillAiming` (sans vérifier les points d'action), `SuppressionConfirmed`. `ShotController` ne fait pas payer le tir `AssaultShot`.
- `Combat/UnitSuppression` (sur les gardes, `IUnitStatus`) : malus posé par `Apply`, terminé au début du tour suivant du joueur ou à l'élimination ; `GetPenalty(shooter)` est ajouté par `ShotPrediction` à `HitChanceCalculator.Calculate` (paramètre `suppressionPenalty`, ligne « Sous suppression »).
- IA : `EnemyDecisionMaker.PreventMoveIfSuppressed` (depuis 14c : un garde sous suppression ne se déplace pas ; aller à couvert devient tirer, avancer devient finir son tour) ; `EnemyAwareness` est alertée quand un garde est mis sous suppression.
- `Health.Heal` et `Healed` (barre de vie mise à jour), `HitPoints.ApplyHealing`, `Health.IsWounded` ; `UnitActionPoints.Restore` / `ActionPoints.Restore`.
- Interface : `SkillHud` (bouton à la fin de `ActionBar`, 240 px, caché sans compétence ; panneau d'aide `SkillPanel`), `SkillTargetMarkersView` (cercles verts), `SuppressionMarkersView` (losange orange), `SuppressionFireView` (traits orange répétés du tireur — `UnitSuppression.Source` — vers le garde sous suppression, purement visuels), `TargetingHud` (titres et détail selon `Purpose`), `FloatingTextView.FormatSkillEffect` (« +3 PV », « +1 PA », « SUPPRESSION »).
- `CombatTestSceneBuilder` : crée les 4 compétences si elles n'existent pas et les donne aux classes qui n'en ont pas ; `UnitSkills` sur le prefab du soldat, `UnitSuppression` sur celui du garde ; `SkillController`, marqueurs, bouton et panneau dans la scène.

### Classes — livraison 14c : compétences passives et fenêtre de détail

- `Skills/PassiveKind` (Discipline, Gadgets, Symbiote, Observer) et `Skills/PassiveData` (ScriptableObject, menu Create > Door to Heaven > Passive, fichiers `Assets/Data/Skills/Passive_….asset`) : nom, effet, valeur, description. `SoldierClassData.Passive` désigne le passif de la classe.
- `Skills/PassiveRules` (logique pure, testée) : lit le passif via `UnitClass` et renvoie la valeur modifiée ou la valeur normale — `GetReactionPenalty` (lu par `ReactionFireController`), `GetOverwatchConeAngle` (lu par `ReactionFireController`, `OverwatchController.GetConeAngle` et `OverwatchConeView`), `GetStartingGrenades` (lu par `UnitGrenades.StartingCount`), `GetRegeneration`.
- `Skills/PassiveEffectsController` (sur `Squad`) : au `TurnStarted`, applique le Symbiote aux soldats en jeu (`ApplyRegeneration`) et lance `PassiveTriggered` ; `FloatingTextView` affiche « +N PV ».
- `UI/UnitDetailsHud` (action « UnitDetails », touche F1) : panneau `UnitDetailsPanel` au-dessus du panneau du soldat ; `FormatTitle`, `FormatDetails` ; fermé par F1, Échap (« Cancel ») ou un changement de sélection. Remplacé à la livraison 22.
- `Skills/SuppressionFireSettings` (fichier `Assets/Data/Skills/SuppressionFireSettings.asset`, valeurs par défaut via `Default`/`OrDefault`) : réglages de `SuppressionFireView`.
- `EnemyTurnController` : avant d'agir, `PreventMoveIfSuppressed` selon `UnitSuppression.GetPenalty`.
- `CombatTestSceneBuilder` : crée les 4 passifs et le fichier de réglages s'ils n'existent pas, donne leur passif aux classes qui n'en ont pas, ajoute `PassiveEffectsController` et la fenêtre de détail.

### Confort — livraison 15 : vitesse du jeu

- `Core/GameSpeedRules` (logique pure, testée) : vitesses proposées (1, 2, 4), `Sanitize`, `GetAnnouncementRealSeconds` (pause d'annonce divisée par la vitesse, au moins 0,4 s, jamais plus que la pause prévue) et `WaitAfterAnnouncement` (attente en temps réel), utilisée par `EnemyTurnController` et `ReactionFireController` après chaque annonce.
- `Core/GameSpeedController` (objet "GameSpeed") : `SetSpeed`, `CurrentSpeed`, `SpeedChanged` ; applique la vitesse à `Time.timeScale` (tout ce qui utilise `Time.deltaTime` et `WaitForSeconds` accélère). Dans `Awake` : vitesse de départ des options (étape 44) ; remis à 1 dans `OnDestroy`.
- `CameraController` : la caméra reste en temps réel (`Time.unscaledDeltaTime`), sauf les recentrages (`UpdateFocus`) qui suivent la vitesse (jamais plus lents que le temps réel).
- `UI/GameSpeedHud` : 3 boutons « ×1 », « ×2 », « ×4 » en haut à droite, couleur mise en évidence pour la vitesse en cours.

### Confort — livraison 16 : prévisualisation des lignes de vue

- `Combat/TargetFinder` : `CanSeeFrom` (ligne de vue et portée depuis une case quelconque ; `CanSee` l'utilise) et `FindVisibleTargetsFrom`.
- `UI/LineOfSightPreviewView` (objet "LineOfSightPreview") : suit `UnitMoveController.PreviewChanged` et `PreviewPath` (dernière case = destination), calcule les gardes visibles avec la portée de l'arme du soldat sélectionné et place un trait par garde (`LineRenderer` copiés depuis `SightLineTemplate`, réutilisés). Recalcul seulement si la case, le soldat ou le terrain (`GridManager.CellChanged`) change.
- `CombatTestSceneBuilder` : `CreateLineOfSightPreview` (matériau `M_SightLine`, blanc).

### Brouillard de guerre — livraison 17a : vision partagée et gardes cachés

- Dossier `Assets/Scripts/Vision/` (namespace `DoorToHeaven.Vision`) :
  - `VisionRules` (logique pure, testée) : distance de vue (20 cases), `GetVisionCell` (case du modèle : pendant un déplacement, la dernière case atteinte), `IsCellSeenByAny` (réutilise `TargetFinder.CanSeeFrom`).
  - `UnitVisibility` (sur le prefab du garde) : `IsVisible`, `SetVisible` (active ou désactive tous les `Renderer` enfants : corps, barre de vie), `VisibilityChanged` ; `IsVisibleToPlayer(Component)` vaut toujours vrai pour un personnage sans ce composant (les soldats).
  - `SquadVision` (sur `Squad`) : recalcule la visibilité des gardes sur `UnitMovement.CellReached` et `MovementFinished` (soldats et gardes), `Unit.Eliminated` et `GridManager.CellChanged`, plus un premier calcul au premier `LateUpdate` (après le placement des personnages). Un garde éliminé garde son état (sa chute reste visible). `Reveal` montre un garde qui se trahit ; `VisionChanged`.
- `EnemyTurnController` : `Reveal` avant un tir ou une grenade ; caméra, pause et annonce du rechargement seulement pour un garde visible.
- Filtrage des gardes cachés : `LineOfSightPreviewView`, `OverwatchController.WatchedEnemies`, `GrenadeController.PreviewUnits`, `UnitStatusMarkersView` (losanges), `SuppressionFireView`, `FloatingTextView` (dégâts de grenade).
- `CombatTestSceneBuilder` : `UnitVisibility` sur le prefab du garde, `SquadVision` sur `Squad`.

### Brouillard de guerre — livraison 17b : sol assombri et silhouettes

- `VisionRules.ComputeSeenCells` (testée) : remplit un tableau de cases vues (index `GetCellIndex` = x + z × largeur), en ne testant que les cases à portée de chaque soldat ; retourne vrai si le résultat a changé.
- `SquadVision` : garde le tableau des cases vues (`IsCellSeen`, événement `SeenCellsChanged`). Il n'est recalculé que si un soldat bouge ou est éliminé, ou si le terrain change ; quand seul un garde bouge, on relit simplement sa case. La visibilité d'un garde est la valeur de sa case. `VisionChanged` est aussi envoyé après le premier calcul.
- `UI/FogOverlayView` (objet "FogOfWar", matériau `M_FogOfWar`) : un maillage de carrés sombres sur les cases non vues, reconstruit sur `SeenCellsChanged`.
- `UI/EnemyGhostView` (objet "EnemyGhosts", modèle `GhostTemplate`, matériau `M_EnemyGhost`) : silhouette posée quand un garde déjà vu devient caché ; cachée quand il réapparaît, quand sa case est revue ou à l'élimination.

### Livraison 18 : phase de déploiement

- `TurnManager` : phase `TurnPhase.Deployment` (ajoutée en fin d'énumération), réglage `startWithDeployment` (`SetStartsWithDeployment`), `IsDeployment`, `StartMission` (passe au tour 1 sans `TurnStarted`). La phase de départ est lue dans le réglage tant qu'elle n'a pas changé : juste même pour un script initialisé avant le `TurnManager`. `EndTurn` est refusé dans l'image où la mission démarre (même touche Entrée). Pendant le déploiement, `IsPlayerTurn` est faux : toutes les actions de combat sont bloquées sans autre changement.
- Dossier `Assets/Scripts/Deployment/` (namespace `DoorToHeaven.Deployment`) : `DeploymentRules` (logique pure, testée : `GetPlacement` → Invalid, None, Move, Swap) et `DeploymentController` (sur `Squad`) : cases de la zone (`zoneCells`, en x, z), clics gauche et droit, Entrée, `TryPlaceSelected`, `StartMission`, `SoldierPlaced` ; recalcule `SquadVision` après chaque placement.
- `Unit.PlaceAt` (pose directe sur une case libre) et `Unit.SwapPlaces` (échange de deux personnages).
- `SquadVision` : aucun garde montré pendant le déploiement ; recalcul au changement de phase.
- Interface : `UI/DeploymentZoneView` (objet "DeploymentZone", matériau `M_DeploymentZone`), `UI/DeploymentHud` (bouton `StartMissionButton`, panneau `DeploymentHelpPanel` ; cache `EndTurnButton` et `ActionBar`), `TacticalHud` (« DÉPLOIEMENT » puis « TOUR 1 »).
- `MapLayout` : symbole `D` (`DeploymentCells`, qui comprend aussi les positions de départ des soldats) ; `CombatTestSceneBuilder` active le déploiement si la carte a une zone.

### Livraison 19 : liste des personnages

- `Unit.Portrait` (Sprite, vide pour l'instant) : portrait affiché dans la liste quand il sera fourni.
- `UI/SquadListTile` (sur le modèle de vignette) : `SetIdentity` (portrait, sinon initiale), `SetSelected` (composant `Outline`), `SetEliminated` (voile « ÉLIMINÉ », bouton désactivé).
- `UI/SquadListHud` : copie le modèle `SquadTileTemplate` pour chaque soldat de `UnitSelectionController.Units` au `Start` (colonne `SquadList`, `VerticalLayoutGroup`) ; clic → `Select` ; mises à jour sur `SelectionChanged` et `Unit.Eliminated` ; `FormatInitial` (testée).
- `CombatTestSceneBuilder` : `CreateSquadListTemplate` (créée avant l'écran de fin de mission, qui reste par-dessus).

### Livraison 20 : groupes d'ennemis

- `MapLayout` : section `[GROUPS]` (« 1 : a b »), `GetEnemyGroup` (un ennemi absent forme un groupe à lui seul : 1000 + rang de sa lettre). `CombatTestSceneBuilder` ajoute `AI/EnemyGroupMember` (numéro du groupe) à chaque garde.
- `AI/EnemyGroupMemory` (logique pure, testée) : dernière case connue de chaque soldat pour un groupe (`Remember`, `Forget`, `CopyKnownCells`).
- `AI/EnemyAwareness` : groupes (membres, alerte, mémoire). `CheckForVisibleSoldiers` alerte seulement le groupe du garde qui voit ; tir, suppression et grenade alertent le groupe des gardes visés ou touchés. `IsEnemyAlerted`, `GetGroupId`, `UpdateKnowledge` (retenir les soldats vus, oublier une case revue vide ou un soldat éliminé), `GetKnownSoldierCells`, événement `GroupAlerted`. `IsAlerted` reste vrai si au moins un groupe est alerté.
- `AI/EnemyTurnController` : ne fait jouer que les gardes alertés ; avant chaque décision, met à jour la mémoire du groupe ; dans `EvaluateCell`, le « soldat le plus proche » (avancée) est cherché parmi les dernières cases connues. Les menaces (soldats qui verraient la case) restent calculées avec les vraies positions.

### Livraison 21 : ciblage rapide

- `Combat/TargetingController` : après la recherche des cibles, calcule la chance de toucher de chacune (une deuxième `ShotPrediction`, sans allocation) et trie les deux listes de la meilleure à la moins bonne (`SortByHitChance`, tri par insertion stable). Nouvelles entrées : `TargetHitChances`, `SelectTarget(Unit)` (icônes), `SelectNextTarget()` (action facultative `NextTarget`, `<Keyboard>/z` = touche W en AZERTY), `GetNextTargetIndex`. Un choix par icône ou par W recentre la caméra entre le tireur et la cible ; un clic dans la scène ne la bouge pas.
- `CameraSystem/CameraController` : `FocusOn(position, direction)` recentre et oriente la vue vers la direction donnée, arrondie au pas de rotation des touches A et E (`GetClosestFacingYaw`, chemin le plus court).
- `UI/TargetIconsHud` et `UI/TargetIcon` : rangée `TargetIcons` au-dessus de la ligne d'actions, icônes copiées d'un modèle et réutilisées, mises à jour sur `AimStarted`, `AimEnded`, `TargetChanged`. Pas de pourcentage pour une visée sans taux de succès (`ShowsHitChance` : faux pour le tir de suppression). `CombatTestSceneBuilder.CreateTargetIconsTemplate` ; les panneaux d'aide (visée, vigilance, grenade, compétence) sont remontés au-dessus de cette rangée.

### Livraison 22 : fenêtre de détail du personnage

- `UI/UnitDetailsSheet` : fiche d'un personnage (données seules), remplie par `Read(unit, tour, malus normal du tir de réaction, distance de vue)` ; `AimBonusSource` (source, valeur, condition). `FinalAim` ne compte que les bonus permanents (arme, suppression) ; les bonus conditionnels (Discipline en tir de réaction, bonus à courte portée) sont seulement listés.
- `UI/UnitDetailsFormatter` (fonctions sans état, testées) : titre, colonne de gauche (état, caractéristiques), colonne de droite (armes, compétence, passif, effets), ligne « Bonus de visée ».
- `UI/UnitDetailsHud` réécrit : `ChooseUnitToShow` (cible en visée, garde sélectionné, soldat), `CanOpenDuring` (tour du joueur, déploiement). Fenêtre `UnitDetailsWindow` (voile plein écran et fenêtre centrée), créée juste avant l'écran de fin de mission. Tab (`SelectionChanged`) affiche la fiche du nouveau soldat.
- `Core/InputActionLock` : désactive les actions actives des cartes « Tactical » et « Camera », sauf `NextUnit`, `UnitDetails`, `CloseDetails` (nouvelle action, Échap) et `PointerPosition`, puis réactive exactement celles-là. Les scripts qui lisent les touches n'ont rien à vérifier.
- `Combat/EnemyInspectionController` (sur Squad) : clic gauche sur un garde visible en mode déplacement, `InspectedEnemy`, événement `InspectedEnemyChanged` ; effacé sur changement de sélection, de phase, élimination ou disparition dans le brouillard. `Combat/InspectedEnemyIndicator` : anneau rouge `InspectedEnemyRing` (matériau `M_InspectedEnemyRing`).

### Livraison 23 : armures

- `Combat/ArmorData` (fichiers `Assets/Data/Armors/Armor_*.asset`) : nom, points, description. `SoldierClassData.Armor` (Soldat, Jaffa) ; prefab des gardes : `UnitArmor` avec `Armor_Guard`.
- `Combat/ArmorRules` (logique pure, testée) : `Apply(armure, usure, dégâts, destructrice, ignore)` donne `ArmorHit` (dégâts aux PV, absorbés, armure et usure après). 3 dégâts classiques par point (`ClassicDamagePerArmorPoint`).
- `Combat/UnitArmor` : armure courante, usure, `RemainingFraction`, `Absorb`, événement `Changed` ; `UnitClass.Apply` y met l'armure de la classe.
- `Combat/DamageRules.ApplyDamage` : point d'entrée unique des dégâts (armure puis `Health`). Utilisé par `ShotController` (destructrice selon `WeaponData.DestroysArmor`, critique = ignore) et `GrenadeThrower` (toujours destructrice). `ShotResult.ArmorAbsorbed`, `HealthDamage`, `IsFullyAbsorbed` ; `GrenadeExplosion.HealthDamages`.
- `UI/ArmorBar` : un segment par point au-dessus de la barre de vie, créé dans l'Awake (caché avec le garde par le brouillard de guerre) ; un segment vidé est réduit à rien au lieu d'être désactivé. `FloatingTextView.FormatShotText`, `FormatDamageText` (« Absorbé »).
- IA : `TargetOption.CurrentArmor`, départage avant les points de vie.
- `Weapon_JaffaStaff.asset` : `destroysArmor: 1` ajouté (fichier existant conservé).

### Livraison 24 : réaction à l'alerte

- `AI/EnemyAlertReaction` (sur EnemyForces, `ITurnEndBlocker`) : écoute `EnemyAwareness.GroupAlerted` ; pendant le tour du joueur seulement (`GrantsAlertMove`), met le groupe en file et lance l'interruption. Attend la fin de l'action du joueur (déplacements, grenade, tirs de réaction, visée du tir de l'Assaut éclair), puis coupe les touches (`InputActionLock` sur « Tactical » et « Camera »), autorise les tirs de réaction hors tour, annonce (`ReactionAnnounced`), fait courir chaque garde (`EnemyTurnController.PlayAlertMove`), relance `CheckForVisibleSoldiers` (réactions en chaîne) et rend la main (`ReactionEnded`, resélection du soldat en mode déplacement).
- `EnemyTurnController.PlayAlertMove` : zone de `EnemyBehaviorData.AlertMoveCells` cases (4), évaluation des cases existante (`EvaluateCell`), choix `EnemyDecisionMaker.ChooseAlertCoverCell` (logique pure, testée), déplacement sans dépense de points.
- `EnemyAwareness.GetGroupMembers`. `ReactionFireController.SetOutOfTurnReactionsAllowed`.
- `UI/InterruptionBlocker` : écran invisible `InterruptionBlocker` qui capte les clics pendant l'interruption. `EnemyActionAnnouncer` : « ENNEMIS REPÉRÉS » (`AlertReactionText`), caché à la fin de la réaction.

### Livraison 25 : rendu des personnages

- `Assets/Art/Characters/` : modèles `Soldier/Soldier.fbx` et `Guard/Guard.fbx` (textures extraites dans leur dossier `Textures`), animations `Animations/{Idle,CoverIdle,Walk,Run,Shoot,Hit,Death}.fbx`, `Character.controller` (Animator Controller commun, créé par l'outil s'il n'existe pas).
- `Editor/CharacterModelSetup` : import humanoïde (avatar par fichier, animations partagées par reciblage), boucle sur Idle, CoverIdle, Walk et Run, racine figée dans la pose (position et rotation : c'est `UnitMovement` qui déplace). Marque `userData` pour ne régler chaque fichier qu'une fois ; extraction des textures intégrées (cartes `_Normal` déclarées en normal map). Création de l'Animator Controller : paramètre entier `MoveState` (`UnitMoveState` : Idle, CoverIdle, Walk, Run), déclencheurs `Shoot`, `Hit`, `Die` (depuis Any State ; Shoot et Hit reviennent à Idle). `AttachModel` pose le modèle (enfant `Model`, ramené à 1,80 m) dans les prefabs, retire le rendu de la capsule `Body` (son collider reste pour le clic), coupe la teinte (`Unit.SetBodyTint(false)`) et ajoute `UnitAnimator`. Fichier ou animation manquant : la capsule reste, avec un avertissement.
- `Units/UnitAnimator` (présentation) : écoute `UnitMovement` (marche ou course via `IsSprinting`), `ShotController.ShotResolved` (le tireur fait face à la cible), `Health.Damaged` et `Health.Died`. Oriente l'enfant `Model` (pas la racine). Logique pure testée : `GetMoveState`, `TryGetCoverDirection`.
- `UnitMovement.StartMove(path, sprint)` : course pour un déplacement à 2 points (joueur et gardes), l'Assaut éclair et la réaction à l'alerte.
- `EliminationHandler` : avec un modèle animé, attend la durée du clip `Death` au lieu de faire basculer la capsule.
- `Unit` : `tintBody` (vrai par défaut pour la capsule).

### Livraison 26 : socle de la campagne

- Scènes : `Scenes/MainMenu/MainMenu.unity` (index 0 de la liste de build : lancée au démarrage), `Scenes/Base/Base.unity`, puis CombatTest. Construites par `Editor/CampaignScenesBuilder` (`Unity.exe -batchmode -quit -projectPath . -executeMethod DoorToHeaven.EditorTools.CampaignScenesBuilder.Build`, après CombatTestSceneBuilder) ; une scène existante est gardée. Les outils d'interface du constructeur de combat (`CreateUiButton`, `CreateUiText`, `CreateUiPanel`, `StretchInParent`) sont partagés (`internal`).
- `Campaign/CampaignState` (sérialisable, JSON) : date de départ et jours écoulés, budget, soldats (`SoldierRecord` : id, nom, identifiant de classe = nom du fichier de classe, état, missions), compteurs, `MissionReport` de la dernière mission, heure de sauvegarde.
- `Campaign/CampaignSettings` (ScriptableObject `Data/Campaign/CampaignSettings.asset`) : budget et date de départ, soldats de départ, classes connues (`FindClass`), durée d'une mission, taille de l'équipe (positions de départ de la carte), noms des scènes, nombre d'emplacements.
- `Campaign/CampaignRules` (logique pure, testée) : `CreateNew`, `ChooseMissionSquad`, `ApplyMissionResult`, `FormatDate`, `FormatBudget`, `FormatMissionReport`.
- `Campaign/CampaignSaveSystem` : (remplacé à la livraison 36, voir plus bas) un fichier JSON par emplacement.
- `Campaign/CampaignSession` (statique) : partie en cours et mission en cours ; survit aux changements de scène. Hors campagne (CombatTest lancé seul), rien ne change. Depuis la livraison 36, elle décide aussi des sauvegardes.
- `Campaign/CampaignMissionBridge` (objet "Campaign" de CombatTest, `DefaultExecutionOrder(-1000)`) : avant les autres Awake, donne nom et classe des soldats envoyés aux soldats de la scène et désactive les positions en trop ; à `MissionEnded`, applique le bilan et sauvegarde ; `ReturnToBase`.
- `UI/MainMenuView`, `UI/BaseScreenView` (écran provisoire ; `FormatSquad` testé ; `FormatSoldierList` retiré à la livraison 30). `MissionResultView` : bouton `ReturnToBaseButton` en campagne, à la place de « Recommencer ». `Unit.SetDisplayName`.

### Livraison 27 : vue de la base

- `BaseManagement/BaseLayout` (logique pure, testée) : étage de 8 × 5 emplacements, couloir rangée 2, ascenseur colonne 3, escalier colonne 4 ; tailles des salles (`GetRoomSize`) ; `GetSlotKind`, `FindRoomAt`, `CanPlace` (préparé pour la construction), `CreateStartingRooms`. `BaseRoomRecord` (type, étage, coin) sauvegardé dans `CampaignState.rooms` avec `floorCount` ; `CampaignRules.EnsureBaseLayout` donne la base de départ aux nouvelles parties et aux sauvegardes de l'étape 26 (appelé par `CampaignSession.Begin`).
- `BaseManagement/RoomData` (ScriptableObject, `Data/Rooms/Room_<Type>.asset`) : nom, rôle, capacité, énergie, couleur, prefab d'intérieur. `CampaignSettings.Rooms` / `FindRoom`. `BaseRules` : énergie, capacité, textes (fiche, « Énergie : 13 / 14 », « Lits : 6 / 8 »).
- `BaseManagement/BaseView` : construit la base au lancement d'après la partie (un objet par étage, emplacement de 6 m, étages espacés de 8 m vers le bas), zone cliquable (`BoxCollider`) et `BaseRoomView` par salle, nom en `TextMesh` toujours visible avec ombre (`FaceCamera`). `ShowFloor`.
- `BaseManagement/BaseFloorController` : actions `FloorUp` / `FloorDown` (carte « Camera », Page précédente / suivante), `FloorChanged`, amène la caméra (`CameraController.SetFixedArea`). `BaseManagement/BaseRoomSelection` : clic (actions « Tactical » Select / PointerPosition), cadre de sélection, `SelectionChanged`.
- `CameraController` : mode zone fixe sans grille tactique (`SetFixedArea`, `ConfigureDistances`), réutilisé tel quel pour la base.
- `UI/BaseFloorHud`, `UI/RoomDetailsHud` ; `UI/BaseScreenView` : ligne énergie et lits, bouton `DialGateButton` « COMPOSER LA PORTE ».
- `Editor/BaseVisualsBuilder` : fiches de salles, matériaux `M_Base_*`, prefabs `Prefabs/Base` en formes simples (sans collider). La scène Base part d'une copie de SampleScene (lumière, post-traitement).

### Livraison 28 : construction de la base

- Données : `BaseManagement/BaseFacility` (sérialisable) regroupe étages, salles, emplacements creusés (`excavated`), couloirs construits (`corridors`) et chantiers (`BaseProject` : nature `Dig` / `Corridor` / `Room` / `Demolish`, type de salle, emplacement, heures totales et restantes, remboursement d'une démolition). Rangée dans `CampaignState.facility`, avec l'heure du jour (`hour`). `CampaignRules.EnsureBaseLayout` reprend les sauvegardes de l'étape 27 (`rooms` et `floorCount` à la racine, vidés ensuite) ou donne la base de départ. `BaseLayout.GetSlotKind(facility, …)` ajoute l'emplacement creusé (`BaseSlotKind.Excavated`) et les couloirs construits ; `IsCirculation`, `IsUnique`.
- Règles pures, testées : `BaseManagement/BaseConstruction` (`CheckDig`, `CheckCorridor`, `CheckRoom`, `CheckDemolish` rendent un `ConstructionCheck` : OK ou la raison ; `Start*` ajoutent le chantier et rendent le prix ; `Progress` fait avancer les chantiers, applique ceux qui sont finis et rend les remboursements des démolitions terminées ; `StartDemolish` (6 h ; la salle reste en place jusqu'à la fin), `GetRefund`, `GetPlannedEnergy` ; textes `FormatCheck`, `FormatDuration`). `ConstructionPrices` (creusement, couloir, remboursement, durée de démolition) vient de `CampaignSettings.ConstructionPrices` ; prix et durée des salles dans `RoomData` (`BuildCost`, `BuildDays`, `SetConstruction`).
- Campagne : `Campaign/CampaignConstruction` (`Try*` : vérifie, lance, retire le prix du budget ; `TryDemolish` lance le chantier de démolition). `CampaignRules.AdvanceHours` (date, chantiers, remboursements), utilisé par `ApplyMissionResult` (les chantiers avancent pendant la mission) ; `FormatTime`. `CampaignSession.Save`.
- `BaseManagement/BaseClock` : vitesses 0 / 1 / 6 / 24 heures par seconde (`SetSpeed`, `SpeedChanged`), avance heure par heure (`TimeAdvanced`), s'arrête et se met en pause à la fin d'un chantier (`ProjectsCompleted`), sauvegarde à chaque fin de chantier et à la fermeture.
- `BaseManagement/BaseConstructionController` : modes `None` (survol de la roche : symbole de pioche posé à plat sur la case, en formes plates, et validation du creusement), `Corridor`, `Room` (cadre vert ou rouge, texte d'aide). Emplacement visé par intersection de plans horizontaux (dessus de la roche, puis sol), sans collider. Clic droit (`MoveOrder`) ou Échap (`Cancel`) annule. Demande de validation par événement (`ConfirmationRequested`, `Confirm`, `CancelConfirmation`), démolition (`RequestDemolish`). Après chaque action : sauvegarde, `BaseView.Rebuild()`, `Changed`. `BaseRoomSelection.Suspended` pendant un placement ; la sélection est effacée avant une reconstruction (`BaseView.Rebuilding`).
- `BaseView` : `Rebuild()` (garde l'étage regardé), prefabs `Slot_Excavated` et `Slot_Site` (chantier, un par emplacement couvert ; une salle en démolition n'est pas affichée, seulement son chantier), texte des chantiers mis à jour (`RefreshProjectLabels`, `GetProjectName`). Les textes flottants passent par `CreateLabel` et le composant `BaseLabel` (texte + ombre).
- Interface : `UI/BuildMenuHud` (CONSTRUIRE / ANNULER, liste créée au lancement depuis un modèle de bouton : couloir + salles qui ont un prix), `UI/ConfirmDialogHud`, `UI/ClockHud`, `UI/ProjectsHud` (`FormatProjects`), `UI/RoomDetailsHud` (bouton DÉMOLIR). `BaseScreenView` se met à jour avec l'horloge et la construction, sauvegarde au départ en mission et au retour au menu.
- Éditeur : `BaseVisualsBuilder` ajoute les prix aux fiches de salles existantes (si leur prix est 0), les prefabs `Slot_Excavated` / `Slot_Site` et les matériaux `M_Base_PreviewValid` / `M_Base_PreviewInvalid`. `CampaignScenesBuilder.PlaceSceneInBuildSettings` retire d'abord l'ancienne entrée (sinon Unity gardait l'ancien identifiant de la scène Base régénérée).
- Compléments : `BaseConstruction.CheckRoom` accepte aussi un voisin de même type de salle (`TouchesSameRoomType` : salle construite ou chantier de salle). `BaseRules.GetDisabledRooms` (ordre `ShutdownOrder` : infirmerie, armurerie, caserne, commandement, porte ; types absents de la liste d'abord ; la dernière salle d'un type d'abord ; remplit une liste réutilisée), `GetActiveCapacity`, `HasActiveRoom`, `FormatShortage`. Rien n'est sauvegardé : l'état se recalcule à chaque reconstruction de la base (`BaseView`, matériau `M_Base_Disabled` appliqué à l'intérieur, nom gris « DÉSACTIVÉE », `BaseRoomView.IsDisabled`) et à chaque mise à jour de l'écran (`BaseScreenView` : lits actifs, ligne d'énergie, bouton « COMPOSER LA PORTE » bloqué sans salle de la porte active). `RoomDetailsHud` l'indique en tête de fiche.

### Livraison 29 : budget

- Règles pures, testées : `Campaign/CampaignFunding`. `FundingRules` (financement de base, confiance de départ, effets d'une victoire / défaite / mort, solde, nombre de bilans négatifs avant la défaite, accès aux fiches de salles) vient de `CampaignSettings.FundingRules` (gardé en cache, remis à zéro par `OnValidate`). `EnsureFunding` (nouvelle partie ou ancienne sauvegarde : confiance de départ, mois courant considéré comme déjà financé, pas de bilan rétroactif), `ProcessMonths` (un `FundingReport` par 1er du mois franchi, ajouté à `CampaignState.pendingReports`), `ApplyMonth` (financement = base × confiance / 100, entretien des salles construites regroupé par type, solde des soldats vivants, compteur de bilans négatifs, `campaignLost`), `RecordMission` (compteurs du mois, confiance bornée de 0 à 100), `GetNextFundingDate` ; textes `FormatFundingLine`, `FormatReportTitle`, `FormatReport`, `FormatCampaignLost`.
- `CampaignState` : `fundingInitialized`, `confidence`, `lastFundedMonthIndex`, compteurs du mois (`periodVictories`, `periodDefeats`, `periodDeaths`), `negativeReports`, `campaignLost`, `pendingReports`. `CampaignRules.AdvanceHours` et `ApplyMissionResult` reçoivent les `FundingRules` (paramètre facultatif ; `CampaignSession.CompleteMission` et `CampaignMissionBridge` les transmettent). `RoomData.Upkeep` (`SetUpkeep`), affiché dans la fiche de salle.
- `BaseClock` : `IsBlocked` (bilan non lu ou campagne perdue) ; à l'arrivée d'un bilan, pause, sauvegarde et événement `FundingReportReady`.
- `UI/FundingReportHud` : fenêtre plein écran (premier bilan en attente ; CONTINUER le retire, sauvegarde, montre le suivant ; campagne perdue : MENU PRINCIPAL termine la session). Affichée aussi au lancement de la scène (retour de mission, sauvegarde chargée). `BaseScreenView` : budget en rouge s'il est négatif, ligne confiance et prochain financement.
- Éditeur : `BaseVisualsBuilder` ajoute l'entretien aux fiches de salles existantes (s'il vaut 0) ; `CampaignScenesBuilder` crée `FundingReportPanel` et agrandit le panneau d'informations.

### Livraison 30 : personnel et recrutement

- Règles pures, testées : `Campaign/CampaignRecruitment` (`EnsureCandidates` : tirage des candidats quand le mois change, appelé à la création d'une partie, au lancement de la scène Base, à chaque mise à jour de l'écran et à l'ouverture de la fenêtre ; `CheckRecruit` / `TryRecruit` rendent un `RecruitCheck` ; `Progress` fait avancer les recrues en route ; `GetOccupiedBeds` (vivants + en route) ; `TryRename` / `CleanName` (20 caractères) ; `Dismiss` retire le soldat de la liste, les morts restent ; textes `FormatSoldier`, `FormatIncoming`, `FormatMemorial`, `FormatCandidate`, `FormatBeds`, `FormatRecruitmentInfo`, `FormatCheck`). `RecruitmentRules` vient de `CampaignSettings.RecruitmentRules` (prix, délai en jours, nombre de candidats, `recruitableClasses`). `Campaign/SoldierNames` : nationalité tirée au hasard parmi 13 pays, puis prénom et nom de ce pays (`SoldierIdentity`), sans doublon ; noms jaffa à un seul mot et dieu servi autrefois (`FormerGod`, sans nationalité) pour l'origine `SoldierOrigin.Jaffa` (nouveau champ `origin` de `SoldierClassData`, réglé sur `Class_Jaffa` par `CampaignScenesBuilder.EnsureClassOrigins`). Nationalité et dieu (`nationality`, `formerGod`) sauvegardés dans `SoldierRecord`, `RecruitCandidate` et `IncomingRecruit` ; `EnsureNationalities` (appelé par `EnsureCandidates`) complète les anciennes sauvegardes ; `FormatName` affiche « Nom (Pays) » ou « Nom (ancien serviteur de Dieu) ». `CampaignRules.CreateNew(settings)` tire le nom et la nationalité des soldats de départ (seule leur classe vient des réglages) ; `RecruitmentRules.OriginOf` vient de `CampaignSettings.GetOrigin`.
- `CampaignState` : `candidates` (`RecruitCandidate`), `candidatesMonthIndex`, `incomingRecruits` (`IncomingRecruit`) ; `SoldierRecord.deathDay` (jour + 1, 0 = inconnu) renseigné par `ApplyMissionResult`. `CampaignRules.AdvanceHours` reçoit une liste facultative `arrived`.
- `BaseClock` : s'arrête à l'heure d'arrivée d'une recrue, pause, sauvegarde, événement `RecruitsArrived`. `ProjectsHud` : recrues en route (`FormatIncomingRecruits`) et message d'arrivée.
- `UI/PersonnelHud` : fenêtre, onglets, lignes créées depuis des modèles (`UI/PersonnelRow` : texte et deux boutons), fenêtre de validation (renommer avec `InputField`, renvoyer), Entrée / Échap ; met le temps en pause à l'ouverture et rend la vitesse d'avant à la fermeture ; événement `Changed` écouté par `BaseScreenView` et `ProjectsHud`. `UiPointerGuard.IsTyping` : `CameraController` ignore ZQSD et A/E pendant une saisie.
- Éditeur : `CampaignScenesBuilder` retire le panneau SOLDATS, remonte TEMPS et CHANTIERS, ajoute le bouton PERSONNEL et la fenêtre (`BuildPersonnelWindow` : liste défilante `ScrollRect` avec barre, `CreatePersonnelRow`, `CreateInputField`) ; `EnsureRecruitableClasses` remplit les classes recrutables (toutes sauf `Class_Jaffa`) si la liste est vide.

### Livraison 31 : préparation de l'équipe et armurerie

- Données : `Combat/WeaponData` reçoit une catégorie (`WeaponCategory` : `Rifle`, `AssaultRifle`, `Sidearm`, `StaffWeapon` ; noms affichés par `WeaponCategories.GetName`) ; `Units/SoldierClassData` reçoit `allowedWeaponCategories`. Nouveau ScriptableObject `Campaign/ArmoryCatalog` (`Assets/Data/Campaign/ArmoryCatalog.asset`) : armes, armures et objets (grenades) avec prix (0 = pas en vente) et stock de départ, objet de départ ; l'identifiant d'un article est le nom de son fichier. `CampaignSettings.armoryCatalog` et `CampaignSettings.ArmoryRules` (offres, catégories autorisées, arme et armure de chaque classe, taille de l'équipe).
- Règles pures, testées : `Campaign/CampaignArmory` (`EnsureArmory` : stock et équipement de départ une seule fois, arme de classe pour un soldat qui n'en a pas ; `CheckEquip` / `TryEquip` rendent un `EquipCheck` ; `CheckBuy` / `TryBuy` un `BuyCheck` ; `ReturnEquipment` (renvoi) et `ClearEquipment` (mort) ; emplacements de l'équipe `EnsureSquad`, `AssignToSlot`, `ClearSlot`, `GetSquad`, `HasAvailableSoldier` ; textes `FormatEquipment`, `FormatSlotLine`, `FormatOffer`, `FormatAllowedCategories`, `FormatCheck`). Les vérifications reçoivent `armoryActive` (calculé par l'interface avec `BaseRules.GetDisabledRooms`).
- `CampaignState` : `armory` (`ArmoryStock` : identifiant et nombre), `armoryInitialized`, `squadSlots` (0 = emplacement vide), `squadInitialized` ; `SoldierRecord` : `weaponId`, `armorId`, `itemId`, statut `SoldierStatus.Wounded` et `IsAvailable` (utilisé par `ChooseMissionSquad`). `MissionReport.grenadeUserIds` : `CampaignMissionBridge` y met les survivants qui ont lancé une grenade (`UnitGrenades.HasThrown`) et `ApplyMissionResult` vide leur objet ; un mort perd son équipement ; `CampaignRecruitment.Dismiss` rend l'équipement et libère l'emplacement.
- En mission : `CampaignMissionBridge.ApplyEquipment` retrouve les fichiers dans le catalogue et appelle `UnitClass.SetEquipment(arme, armure)` (arme nulle = celle de la classe) et `UnitGrenades.SetLoadout` (null = pas de grenade).
- Interface : `UI/SquadPreparationHud` (emplacements, liste des soldats, équipement et articles, achats, LANCER LA MISSION, pause du temps, événement `Changed`) ; `BaseScreenView` n'a plus le lancement et affiche l'équipe depuis `squadSlots`. `UI/UiList` regroupe la création des lignes de liste depuis des modèles (utilisé aussi par `PersonnelHud`) ; `PersonnelRow.SetButtonTexts`.
- Éditeur : `CampaignScenesBuilder.EnsureArmoryCatalog` crée le catalogue s'il manque (et donne alors leur catégorie aux armes), remplit les armes autorisées des classes qui n'en ont pas, relie le catalogue aux réglages ; `BuildPreparationWindow` construit la fenêtre (`CreatePersonnelRow` accepte une hauteur et une taille de texte).

### Livraison 32 : porte des étoiles

- Règles pures, testées : `Campaign/GateGlyphs` (39 symboles numérotés comme dans la série, noms français, `PointOfOrigin` = 1 ; `CheckAddress` rend un `GateAddressCheck` : 6 symboles différents de 2 à 39 ; `GetDialSequence` ajoute le point d'origine en 7e position ; `FormatDialSequence` ; `IsValidDesignation` : format « G3X-219 »). ScriptableObject `Campaign/GateDestination` (`Assets/Data/Destinations`) : désignation, description, adresse, scène (vide = `CampaignSettings.MissionScene`). `CampaignSettings.destinations`, `FindDestination`, `GetMissionScene`.
- Mission : `CampaignSession.BeginMission(squad, destination)` garde `PendingDestination` ; `CampaignMissionBridge` le copie dans `MissionReport.destination`, affiché par `FormatMissionReport`.
- Interface : `UI/GateScreenHud` (fenêtre PORTE DES ÉTOILES : liste des destinations, adresse en 7 cases, PRÉPARER L'ÉQUIPE, pause du temps) ouvre `SquadPreparationHud.Open(destination, speedToResume)` (la vitesse d'avant est transmise pour être rendue à la fermeture) ; le lancement charge `GetMissionScene(destination)`. `UI/GateGlyphShapes` : dessin de chaque symbole (étoiles entre 0 et 1, traits par paires d'indices) ; `UI/GlyphIcon` (`MaskableGraphic`) le dessine en losanges et en traits, sans image.
- Éditeur : `CampaignScenesBuilder.EnsureDestinations` crée les 3 destinations si la liste des réglages est vide (un fichier existant est gardé) ; `BuildGateWindow` ; COMPOSER LA PORTE ouvre la fenêtre de la porte (la préparation de l'équipe n'a plus de bouton d'ouverture).

### Livraison 33 : retour de mission, blessures et soldats à terre

- Points de vie : `HitPoints.Revive` / `Health.Revive` (relever un personnage à 0 point, au moins 1 PV, événement `Revived`) ; `Health.TakeDamage(amount, attacker)` garde `LastAttacker` (`DamageRules.ApplyDamage` le reçoit de `ShotController` et `GrenadeThrower`).
- Soldats à terre : `Unit.IsDowned` et `DownedChanged`. `Combat/BleedOutTimer` (logique pure : 3 tours, `Tick` en fin de tour du joueur). `Combat/UnitDowned` (sur le préfabriqué du soldat) écoute `Health.Died` : à terre plutôt que mort, sauf mission perdue ; décompte à `TurnPhase.Enemy` ; à `MissionOver`, mort en cas de défaite ; `Rescue(hp, rescuer)` relève le soldat (points d'action dépensés). `EliminationHandler` ne retire plus un soldat qui a `UnitDowned` : `LieDown` / `GetUp` / `Eliminate` ; `UnitAnimator` remet l'animateur à zéro au `Revived`. Vigilance, abri et sélection écoutent `DownedChanged` ; `IsInPlay` exclut déjà les soldats à terre (vision, cibles des gardes).
- Secours : `SkillController` propose les soldats à terre voisins pour les Soins (`IsRescuable`) ; `Combat/StabilizeController` (sur Squad, action « Stabilize », touches 7 et pavé 7, 1 point, 1 PV, `FindTarget` : voisin à terre avec le moins de tours) et `UI/StabilizeHud` (bouton visible seulement si un soldat est à terre). `SquadListTile.SetDowned` / `FormatDowned`.
- Corps couché : l'animation de mort fait tomber le personnage vers l'avant (tête à 1,7 m devant ses pieds). `Units/LyingPlacement` (logique pure, testée) choisit l'orientation du modèle parmi 8 directions (les diagonales gardent tête et pieds sur la case ; coût pour un point sur une case voisine, plus haute, sans sol, occupée ou un obstacle ; à égalité, le moins de rotation) et le soulèvement nécessaire (plafonné à 0,5 m). `UnitAnimator` mesure la pose couchée au démarrage (`Animator.Play` à la fin du clip « Death », os de la tête, des pieds, des mains et du bassin, puis `Rebind` ; valeurs mesurées par défaut si la mesure échoue), puis pendant la chute (`LateUpdate`) garde le milieu du corps au-dessus de la case, tourne vers la direction choisie (20 premiers % du clip) et soulève progressivement. Remis à zéro au `Revived`. `HealthBar` et `ArmorBar` réapparaissent au `Revived`.
- Repères : `UI/DownedMarkersView` (sur le Canvas) écoute `UnitDowned.Changed` : anneau plat double face (`BuildRingMesh`, matériau `M_HealthBar` coloré par `MaterialPropertyBlock`) qui pulse sur la case, et texte « À TERRE / N tours » placé à l'écran au-dessus du corps (copie du modèle `DownedLabelTemplate`).
- Campagne : `SoldierRecord.woundPoints` et `kills` ; `CampaignState.missionReportPending` ; `MissionReport.soldierResults` (`SoldierMissionResult` : PV manquants, maximum, ennemis éliminés, tombé à terre), `confidenceBefore` / `confidenceAfter`. `CampaignMissionBridge` compte les ennemis éliminés à la fin de la mission (`Health.LastAttacker` de chaque ennemi mort) et remplit les résultats.
- Règles pures, testées : `Campaign/CampaignMedical` (`MedicalRules` : heures par PV manquant, ralentissement sans lit, fiches des salles ; `ApplyWound`, `GetBeds` (infirmeries actives, `BaseRules.GetDisabledRooms`), `HasBed`, `GetRemainingHours`, `Progress` heure par heure, textes). Les soins sont comptés en « points » : un blessé dans un lit en retire `NoBedSlowdown` par heure, les autres 1. `CampaignRules.AdvanceHours` fait avancer les soins (`medical`, `healed`) ; `ApplyMissionResult` applique les blessures après les jours de mission et marque le rapport à lire. `Campaign/MissionReportText` : texte du rapport.
- Base : `BaseClock.IsBlocked` inclut `missionReportPending` ; événement `SoldiersHealed` (pause seulement si `CampaignSettings.PauseOnHealed`). `UI/MissionReportHud` (fenêtre RAPPORT DE MISSION, événement `Closed`) passe avant `FundingReportHud`. `PersonnelHud` affiche la durée des soins (`CampaignRecruitment.FormatSoldier(…, woundText)`) et se met à jour quand le temps passe ; `ProjectsHud` ajoute les lignes de soins et le message « Guéri ». `CampaignSettings` : section Soins et `MedicalRules`.
- Éditeur : `CombatTestSceneBuilder` ajoute `StabilizeController`, le bouton STABILISER et `UnitDowned` au préfabriqué du soldat ; `CampaignScenesBuilder.BuildMissionReportWindow`.

### Livraison 34 : progression des soldats

- Données : `Campaign/ProgressionSettings` (ScriptableObject `Assets/Data/Campaign/ProgressionSettings.asset`, relié à `CampaignSettings`) : XP par ennemi, par mission, bonus de victoire, seuils des grades, noms et abréviations des grades terriens et jaffas (`RankTitle`). `SoldierClassData.Promotions` : une `PromotionStep` par promotion (PV, précision, compétence active et passive proposées).
- Sauvegarde : `SoldierRecord.xp`, `rank`, `skills` (identifiants choisis, dans l'ordre des promotions) ; `SoldierMissionResult.xpGained`, `rankBefore`, `rankAfter`. Une ancienne sauvegarde donne 0 XP et le premier grade.
- Règles pures, testées : `Campaign/CampaignProgression` avec `ProgressionRules` (construites par `CampaignSettings.ProgressionRules` ; l'origine du soldat et les promotions de sa classe sont lues par des fonctions, pour rester indépendantes des assets). `AwardMission` (appelée par `CampaignRules.ApplyMissionResult` pour les survivants, le grade ne baisse jamais), `GetPendingChoices` / `TryChooseSkill`, `GetHealthBonus` / `GetAimBonus` (somme des promotions atteintes), titres et textes (`FormatRankedName`, `FormatProgress`, `FormatPromotionChoice`…).
- Mission : `CampaignMissionBridge.ApplyRank` appelle `UnitClass.SetRankBonus` (PV maximum, précision via `Combatant.SetAimBonus` ; `Combatant.BaseAim` garde la précision sans bonus) et ajoute `Units/UnitRank` (grade, abréviation ; `UnitRank.GetRankedName` utilisé par `TacticalHud` et `UnitDetailsSheet`, qui ajoute la source « +N (grade) » au bonus de visée). `UI/RankInsignia` (`MaskableGraphic`) dessine les chevrons ou l'étoile sur `SquadListTile`.
- Base : `MissionReportText` ajoute XP et promotion ; `PersonnelHud` affiche la ligne de progression, le bouton PROMOTION (3e bouton de `PersonnelRow`, `UiList.AddRow(…, tertiary)`) et la fenêtre de promotion (`ConfigurePromotion`) ; grade abrégé dans `SquadPreparationHud`, `BaseScreenView.FormatSquad` et le mémorial.
- Éditeur : `CampaignScenesBuilder.EnsureProgression` crée `ProgressionSettings.asset` s'il manque et remplit les promotions vides des classes (`CreateDefaultPromotions`), construit la fenêtre PROMOTION ; `CombatTestSceneBuilder` ajoute l'insigne au modèle de vignette.

### Livraison 35 : découverte des adresses

- Salle : `RoomType.Supercomputer` ; `BaseLayout.CreateStartingRooms` l'ajoute à l'étage 2 (`StartingSupercomputerFloor/Column/Row`) ; `BaseRules.ShutdownOrder` l'arrête après la caserne. `BaseRules.FormatRoomLabel` coupe après le trait d'union le nom trop long d'une salle d'une case (`BaseView`).
- Destinations : interface `Campaign/IGateDestination` (désignation, description, adresse, scène), réalisée par `GateDestination` (fichiers fixes) et `DiscoveredAddress` (sauvegardée dans `CampaignState.discoveredAddresses`). `GateScreenHud` et `SquadPreparationHud.Open` travaillent sur `IGateDestination` ; `CampaignSettings.GetMissionScene(IGateDestination)`.
- Règles pures, testées : `Campaign/CampaignDiscovery` avec `DiscoveryRules` (`CampaignSettings.DiscoveryRules` : heures par adresse, fiches des salles, listes d'environnements et de détails, destinations fixes). `Progress` (points × super-ordinateurs actifs, via `BaseRules.GetDisabledRooms`), `CreateAddress` (désignation et adresse jamais déjà connues), `GetAvailableDestinations`, `EnsureDiscovery` (ancienne sauvegarde : super-ordinateur de départ une seule fois, drapeau `discoveryInitialized`), textes. `CampaignState.discoveryPoints` garde le calcul en cours.
- Temps : `CampaignRules.AdvanceHours(…, discovery, discovered)` (après la date, pour dater la découverte) ; `ApplyMissionResult(…, discovery)` remplit `MissionReport.discoveredAddresses`, affichées par `MissionReportText`. `BaseClock` : événement `AddressesDiscovered`, pause si `CampaignSettings.PauseOnAddressFound`. `ProjectsHud` : ligne « Recherche d'adresse » et message ; `RoomDetailsHud` : état du calcul dans la fiche d'un super-ordinateur, mis à jour à chaque heure (`BaseClock.TimeAdvanced`).
- Éditeur : `BaseVisualsBuilder` crée `Room_Supercomputer.asset` et son intérieur (baies de calcul et voyants), générateur à +14 par défaut ; `CampaignScenesBuilder.EnsureRooms` ajoute aux réglages les types de salles qui manquent ; fiche de salle agrandie (420 px).

### Livraison 36 : sauvegarde et chargement (modèle XCOM 2)

- Données : `Campaign/SaveGame.cs` : `SaveKind` (Manual, Auto, Quick, Ironman), `SaveTrigger` (CampaignStart, Change, MissionStart, MissionEnd, MonthlyReport, Exit), `SaveHeader` (nom, type, campagne, Ironman, lieu, date du jeu, budget, soldats, heure réelle), `SaveFile` (format 2 : en-tête + `CampaignState`). `CampaignState` : `campaignId` (0 = partie d'essai), `ironman`, `missionInProgress`, `missionSquad`, `missionDestination`, `missionScene` (la mission en cours est dans la partie : une sauvegarde du départ recharge la mission).
- Règles pures, testées : `SavePolicy` (`ShouldAutosave` : Ironman toujours, sinon seulement aux moments clés ; `CanSaveManually`, `CanLoadInGame`, noms, lieu, textes, `FillHeader`).
- Fichiers : `CampaignSaveSystem(folder)` (sans nombre d'emplacements) : `Save(state, kind, name, overwriteId)` (identifiants `save_c<N>_<ticks>`, `auto_c<N>_<ticks>`, `quick_c<N>`, `ironman_c<N>` ; écriture via un fichier temporaire ; heures strictement croissantes pour un tri sûr), `TryLoad`, `Delete`, `ListSaves` (en-têtes seuls, `SaveHeaderEnvelope`, la plus récente en premier), `GetMostRecent`, `GetNextCampaignId`, `TrimAutosaves`, `MigrateLegacySlots` (anciens `campaign_slotN.json` convertis puis renommés en `.bak`). `IsValidId` refuse tout chemin.
- Session : `CampaignSession.Begin(state)` (plus d'emplacement), `IsPersistent`, `IsIronman`, `HasUnsavedChanges`, `MarkDirty` ; `Checkpoint(trigger, settings, detail)` remplace tous les anciens `Save(SaveSlotCount)` (BaseClock : bilan mensuel → MonthlyReport, fermeture → Exit, temps qui passe → MarkDirty ; construction, personnel, préparation, rapports → Change ; `SquadPreparationHud.Launch` → MissionStart après `BeginMission(squad, destination, scene)` ; `CampaignMissionBridge` → MissionEnd) ; `SaveManual`, `QuickSave`, `Load`, `StartNewCampaign`, `TryRestartMission` (état JSON gardé au départ en mission), `GetSceneToLoad`.
- Interface : `UI/SaveLoadPanel` (modes Load et Save, lignes copiées d'un modèle, confirmation), `UI/PauseMenuHud` (Échap lu en `LateUpdate`, F5 / F9, gel du jeu : `BaseClock.Pause` ou `Time.timeScale = 0` + `InputActionLock` sur Tactical et Camera), `UI/MainMenuView` réécrit (CONTINUER, NOUVELLE CAMPAGNE avec Ironman, CHARGER, OPTIONS grisé). `Core/UiEscape` : les scripts qui utilisent Échap (`GateScreenHud`, `PersonnelHud`, `SquadPreparationHud`, `UnitDetailsHud`, `BaseConstructionController`, visée, grenade, vigilance, compétence) appellent `Consume` ; le menu pause ne s'ouvre que si Échap n'a pas servi. `BaseScreenView` : plus de bouton de retour au menu (le bouton MENU ouvre le menu pause), ligne d'état `FormatSaveStatus`.
- Réglages : `CampaignSettings.maxAutosaves` (3) remplace `saveSlotCount`.
- Éditeur : `Editor/SaveMenusBuilder` (fenêtre des sauvegardes, menu pause, confirmation) utilisé par `CampaignScenesBuilder` (menu principal reconstruit, base) et `CombatTestSceneBuilder` (bouton MENU en haut à droite) ; `CreateScrollList` et `CreateInputField` deviennent `internal`.

### Livraison 37 : arbres de compétences et spécialisations

- Données : `Skills/SkillTreeData` (ScriptableObject, `Assets/Data/SkillTrees/SkillTree_<Classe>.asset`) : rang de spécialisation (3) et liste de `SkillTreeNode` (identifiant, nom, description, rang 1-5, branche 0 = commune, 1 ou 2 = spécialisation, compétence active donnée, liste de `SkillModifier`). `Skills/PerkType` : types de bonus (précision, PV, déplacement, critique, critique de flanc, dégâts, défense, armure, grenades, munitions, régénération, tir de réaction, et pour une compétence : puissance, repos, utilisations, portée). `SoldierClassData.SkillTree` relie la classe à son arbre. `SkillData` : `SecondaryPower` (critique du Tir ajusté et de l'Analyse, défense du Kel'no'reem) et `DurationTurns`. `SkillKind` : AimedShot, FieldTriage, Shield, Meditation, Rally, Mark, SecondWind.
- Règles pures, testées : `Skills/SkillTreeRules` (`GetOptions` : les 2 choix d'un rang, limités à la branche choisie après la spécialisation ; `GetNodeState` : acquise, à choisir, verrouillée, non retenue ; `CollectModifiers`, `GetActiveSkill`, `SumForSkill`, `Validate` : forme de l'arbre). `Skills/SkillTreeText` (textes des bonus). `CampaignProgression` : `ProgressionRules.GetSkillTree`, `TryChooseNode`, `GetNextChoiceRank`, `TryGetChoiceOptions`, `GetSpecialSkill`, `GetSpecializationName` ; `TryChooseSkill(active)` choisit l'option 1 ou 2 quand la classe a un arbre (sinon les compétences provisoires) ; `MigratePlaceholderSkills` convertit les anciennes sauvegardes (appelée par `BaseScreenView` et `CampaignMissionBridge`).
- Mission : `CampaignMissionBridge.ApplySkills` ajoute `Skills/UnitPerks` (bonus du soldat, noms, spécialisation) et donne la compétence de spécialisation à `UnitSkills.SetSpecialSkill`. `UnitSkills` a 2 emplacements (`ClassSlot` touche 6, `SpecialSlot` touche 8), chacun avec son repos et ses utilisations ; `GetPower` / `GetCooldown` / `GetUsesPerMission` / `GetRange` ajoutent les bonus de l'arbre. Bonus lus par `UnitPerks.Get` dans `UnitMovement.MovementRange`, `UnitAmmo.Max`, `UnitArmor.Max`, `UnitGrenades.StartingCount`, `UnitDowned.BleedOutTurns`, `PassiveRules` (tir de réaction, régénération), `ShotPrediction` (défense de la cible, critique, critique de flanc, dégâts) et `CampaignMissionBridge.ApplyRank` (PV et précision). `Skills/UnitBuffs` : bonus temporaires (défense, précision, cible analysée) avec un tour de fin, lus par `ShotPrediction.CollectSkillModifiers` et passés à `HitChanceCalculator.Calculate(…, extraModifiers)`.
- Compétences : `SkillController` gère les 2 emplacements (action « Skill2 », touche 8, ajoutée à `InputSystem_Actions`) : visée pour Tir ajusté (`AimPurpose.AimedShot`, bonus via `ShotPrediction.SetShotBonus`, payé à la confirmation du tir), Feu de couverture (Suppression) et Analyse tactique (`AimPurpose.Mark`, sans munition, `TargetingController.SkillTargetConfirmed`) ; clic sur un allié pour le Bouclier ; effet immédiat pour Soins d'urgence, Kel'no'reem, Cri de guerre et Second souffle (`SkillRules.IsWithinArea`). `ShotController` ne prend pas de point pour le tir du Tir ajusté. Interface : second bouton de `SkillHud` (`ConfigureSpecial`), titres et aide de `TargetingHud`, textes de `FloatingTextView`, sections COMPÉTENCES, ARBRE DE COMPÉTENCES et effets dans `UnitDetailsSheet` / `UnitDetailsFormatter`.
- Base : `UI/SoldierSheetHud` (fiche du soldat : colonne d'informations, arbre construit à partir d'un modèle de case par rang et par branche, couleurs selon `SkillNodeState`, détail et bouton CHOISIR, événement `SkillChosen`), ouverte par le 4e bouton FICHE de `PersonnelRow` (`UiList.AddRow(…, fourth)`), événement `SoldierChanged` ; outil de test provisoire « +10 XP (TEST) » (`ConfigureDebugXp`, `CampaignProgression.GrantExperience`, bouton `DebugXpButton` violet de `BuildSoldierSheet`) ; `PersonnelHud` : fiche, ligne de progression avec la spécialisation, boutons de la promotion au nom des choix.
- Éditeur : `Editor/SkillTreesBuilder` (appelé par `CampaignScenesBuilder.EnsureProgression`) crée les 4 arbres et les 8 compétences des spécialisations s'ils manquent (un fichier existant est gardé), les vérifie (`Validate`) et les relie aux classes. `CampaignScenesBuilder.BuildSoldierSheet` construit la fiche ; fenêtre PROMOTION agrandie (1100 × 640). `CombatTestSceneBuilder` ajoute le bouton `SpecialSkillButton`.

### Livraison 38 : types d'ennemis, corps à corps, zat'nik'tel et bouclier

- Données : `Units/EnemyTypeData` (ScriptableObject, `Assets/Data/Enemies/EnemyType_<Type>.asset`) : clé du plan, nom, description, teinte et taille provisoires, PV, visée, arme (vide = corps à corps seulement), armure, grenade, déplacement, attaque au contact, couverture recherchée, insensibilité au zat, aura de précision (bonus, rayon), bouclier, arme récupérée. `WeaponData` : `stunsTarget` et attaque au contact (`meleeName`, `meleeMinDamage`, `meleeMaxDamage`). `ArmoryCatalog.AddWeaponIfMissing`. `ProgressionRules` : 5 XP par ennemi (`CreateDefault`, `ProgressionSettings.xpPerKill`).
- Personnage : `Units/UnitEnemyType` (`[DefaultExecutionOrder(-100)]`) applique le type dans `Awake` (`Health.SetMaxHealth`, `Combatant.Configure`, `UnitArmor.Configure`, `UnitGrenades.SetLoadout`, `UnitMovement.SetMovementRange`, `UnitEnergyShield.Configure`), teinte les `SkinnedMeshRenderer` (MaterialPropertyBlock) et agrandit le modèle en jeu ; registre des types actifs pour `GetAuraAimBonus` (lu par `ShotPrediction.CollectSkillModifiers`) ; `FormatTraits` pour la fenêtre F1.
- Règles pures, testées : `Combat/StunRules` (`StunOutcome` : None, Stunned, Neutralized, Immune ; `StunState` : tour perdu puis réveil ; `StunPhaseEffect`), `Combat/MeleeRules` (`MeleeAttack`, voisinage à 8 cases et 1,05 m de hauteur au plus, attaque du type puis de l'arme puis coup de crosse, tirage, choix de la cible), `EnemyDecisionMaker.PreferMelee`, `ChooseMeleeApproach`, `TargetOption.CanBeFinished` (prioritaire dans `ChooseTarget`).
- Dégâts : `DamageRules.ApplyDamage(…, attacker, bypassesShield)` : `Combat/UnitEnergyShield` absorbe d'abord (sauf au contact), puis l'armure ; `ArmorHit.ShieldAbsorbed`, `ShotResult.ShieldAbsorbed` / `Stun` / `IsMelee`, `WithAbsorbed`. `ShotController.Fire` : effet du zat (`StunRules.Resolve`), neutralisation = dégâts égaux aux PV restants, sans armure ni bouclier ; `Combat/UnitStun` (soldats et ennemis : `TryStun` retire les points, la vigilance et l'abri ; `OnPhaseStarted` suit `TurnStarted` et `PhaseChanged` ; `LateUpdate` retire à nouveau les points après le remplissage du tour).
- Corps à corps : `Combat/MeleeController` (sur Squad ; action « Melee », touches 9 et pavé 9 ajoutées à `InputSystem_Actions`) : `TryStrike` (1 point) et `Strike(attaquant, cible)` utilisé aussi par l'IA, événement `Struck`. `EnemyTurnController` : `EnemyActionKind.Melee`, `TryChooseMelee`, `StrikeInMelee` (tirs de réaction, annonce `MeleeAnnounced`), `PlayMeleeEnemy` (Unas) ; précision du fichier d'équilibrage appliquée seulement aux ennemis sans type (correction : elle remplaçait celle de leur arme, 60 au lieu de 55) ; un ennemi qui ne cherche pas de couverture tire au lieu de s'abriter ; pas de déplacement d'alerte pour un ennemi assommé.
- Interface : `UI/MeleeHud` (bouton CORPS À CORPS (9)), `UI/StunMarkersView` et `UI/ShieldMarkersView` (losanges, `UnitStatusMarkersView`), `FloatingTextView` (« ASSOMMÉ −1 », « NEUTRALISÉ », « INSENSIBLE », « Bouclier », coups au contact), `EnemyActionAnnouncer.FormatMelee`, `UnitDetailsSheet` / `UnitDetailsFormatter` (type, CAPACITÉS, assommé, bouclier, ligne « Au contact (touche 9) » pour les soldats, « assomme, puis neutralise » pour le zat).
- Campagne : `MissionReport.recoveredItems` (`RecoveredItem`, `AddRecovered`) rempli par `CampaignMissionBridge.CollectRecoveredWeapons` (victoire : une arme par ennemi éliminé dont le type en prévoit une) ; `CampaignRules.ApplyMissionResult` les ajoute au stock (`CampaignArmory.AddStock`) ou les efface en cas de défaite ; `MissionReportText.FormatRecovered`.
- Éditeur : `Editor/EnemyTypesBuilder` crée les 6 types, les armes `Weapon_EnemyStaff`, `Weapon_OfficerStaff`, `Weapon_Zat`, `Weapon_KullWrist` et `Armor_Kull` s'ils manquent (un fichier existant est gardé), et donne le « Coup de lance » (3 à 4) à `Weapon_JaffaStaff` s'il n'a pas d'attaque au contact. `MapLayout` : section `[TYPES]` (`GetEnemyTypeKey`, « jaffa » par défaut). `CombatTestSceneBuilder` : `UnitEnemyType`, `UnitStun`, `UnitEnergyShield` sur le prefab ennemi, `UnitStun` sur le prefab soldat, type et nom de chaque ennemi, `MeleeController`, bouton `MeleeButton`, `CreateStatusMarkers<TView>`. `CampaignScenesBuilder.EnsureArmoryCatalog` ajoute le zat au catalogue existant.

### Livraison 39 : modèle 3D du guerrier jaffa (seul modèle fait ; les suivants viseront un rendu plus réaliste)

- Outils Blender (hors `Assets`, versionnés) : `Tools/Blender/dth_character.py` (bibliothèque : squelette aux noms Mixamo en T-pose face à −Y, formes de base, corps par modificateur Skin, poids automatiques par distance aux os ou rigides, matériaux, assemblage, export FBX, photos Eevee) et `Tools/Blender/build_character.py` (un générateur par personnage, table `CHARACTERS`). Commande : `blender --background --factory-startup --python Tools/Blender/build_character.py -- --character jaffa_warrior --output Assets/Art/Characters/JaffaWarrior/JaffaWarrior.fbx [--preview dossier] [--blend fichier]`.
- Convention des matériaux : `Nom_M<métal %>_S<lissé %>` ; `Editor/CharacterMaterialPostprocessor` (`OnPreprocessMaterialDescription`, ordre 1000, modèles sous `Assets/Art/Characters/`) règle Metallic et Smoothness, que l'import FBX ne transmet pas.
- Données : `EnemyTypeData.model` (`Model`, `HasOwnModel`, `SetModel`) ; `UnitEnemyType.ApplyAppearance` ne teinte plus un type qui a son modèle.
- Éditeur : `CharacterModelSetup.ConfigureCharacterModel` (humanoïde vérifié ; le dossier Textures vide est retiré) ; `EnemyTypesBuilder` branche `Assets/Art/Characters/<Modèle>/<Modèle>.fbx` sur le type s'il existe ; `CombatTestSceneBuilder` crée un prefab par type qui a son modèle (`Enemy_JaffaWarrior.prefab`) et le choisit pour chaque ennemi de ce type.
- Contrôle : `Editor/CharacterPreviewCapture.CaptureFromCommandLine` (`-previewModel`, `-previewOutput` hors `Assets`, `-previewCompare`) photographie le modèle dans les postures du contrôleur (pose humanoïde par `HumanPoseHandler`, maillages figés par `BakeMesh`) et vérifie squelette, orientation, côtés, hauteur et matériaux.

### Livraison 40a : cartes de mission générées (forêt, élimination)

- Dossier `Assets/Scripts/Maps/` (namespace `DoorToHeaven.Maps`, assembly du jeu) :
  - `MapLayout` (déplacé depuis `Assets/Editor`, son `.meta` gardé) : plan lu dans un fichier ou rempli par le générateur (`CreateEmpty`, `SetLevel`, `SetRamp`, `SetObject`, `AddDeploymentCell`, `AddSoldierStart`, `AddEnemy`, `SetGate`, `SetDialDevice`), vérifié par `Validate`, réécrit en texte par `ToText` ; `IsGateFootprint` (7 cases, `GateHalfWidth`).
  - `MapRandom` : tirages déterministes (xorshift) propres à la carte, indépendants de ceux du combat.
  - `MapGenerationSettings` : réglages d'une génération (taille, relief, forêt, rochers, groupes d'ennemis, distances).
  - `MapGenerator.Generate(réglages, graine)` : porte sur un bord, relief (bruit à 2 octaves, seuils par quantiles, lissage, petits plateaux abaissés), rampes (un plateau sans accès possible est abaissé), régions isolées rattachées, arbres en bosquets et rochers, passages rouverts, zone d'arrivée et soldats, groupes d'ennemis (distances de marche et à vol d'oiseau) ; plan vérifié par `Validate`, sinon exception.
  - `MissionMapRules` : règles par type de mission (`MissionType.Elimination` : 48 ou 56 cases de côté, groupes provisoires) ; `CreateSettings` utilise sa propre suite de tirages.
  - `MapEnvironmentData` (ScriptableObject, menu *Door to Heaven > Maps > Environment*) : matériaux du relief et du sol, prefabs d'arbres et de rochers, réglages de génération. Fichier `Assets/Data/Maps/Environment_Forest.asset`.
  - `MapWorldBuilder` : construit le décor d'un plan au lancement (terrain plat créé en mémoire, colonnes de blocs, couche d'herbe sans collider, rampes, obstacles orientés selon la graine, porte et DHD) ; le relief est regroupé par `StaticBatchingUtility`.
  - `StargateView` : vortex et chevrons allumés pendant le déploiement, porte fermée ensuite.
  - `MissionMapBuilder` (objet « MissionMap » de CombatTest, `[DefaultExecutionOrder(-2000)]`) : choisit la carte (plan de la mission de campagne ; hors campagne, les réglages « Hors campagne » ; la carte de test en secours), construit le décor, règle `GridManager.SetSize`, la caméra (au-dessus de la zone d'arrivée, tournée comme la porte), `DeploymentController.SetZone` et `TurnManager.SetStartsWithDeployment`. Il crée ensuite les soldats et les ennemis **désactivés** sous un objet « Staging » inactif, les règle (nom, classe, type, groupe ; `CampaignMissionBridge.PrepareSquad`), puis les active : leur `Awake` voit leurs réglages définitifs. `PlanOverrideForTests` (interne) impose une carte aux tests en mode Play.
- Campagne : `MissionPlan` (graine, type, environnement, carte de test) et `MissionPlanner` (`CreatePlan`, `NewSeed`, `UsesTestMap`) ; `CampaignState.missionPlan`, `CampaignSession.PendingMissionPlan`, `BeginMission(…, plan)` (le plan fait partie de l'état du départ : « Recommencer la mission » redonne la même carte). `SquadPreparationHud.Launch` tire une graine au hasard. `GateDestination.UsesTestMap`, `CampaignSettings.TestDestination`, `ShowTestDestination` et `GetGateDestinations` (destinations fixes, adresses découvertes, puis la mission de test), utilisé par `GateScreenHud`. `CampaignMissionBridge.PrepareSquad` (une seule fois ; appelé par `MissionMapBuilder`, sinon par `Awake`) et `IsExcluded`.
- Éditeur : `CombatTestSceneBuilder` ne construit plus la carte. Il crée les objets « Squad » et « Enemies » vides et l'objet « MissionMap », réglé avec l'environnement, la carte de test, la porte, le DHD, les prefabs, les types d'ennemis, et les classes et noms hors campagne. `Editor/MissionMapAssetsBuilder` crée s'ils manquent :
  - `Environment_Forest.asset` ;
  - `Prefabs/Environment/Stargate_Mission.prefab` : anneau en 36 segments avec colliders (`RingLow` couverture partielle, `RingHigh` totale), 9 chevrons, vortex sans collider, dalle ;
  - `Prefabs/Environment/DialDevice.prefab` : socle, couverture partielle ;
  - `Data/Destinations/Destination_TEST.asset` : mission de test, ajoutée aux réglages de campagne (aussi par `CampaignScenesBuilder`).
- Le fichier `Assets/Scenes/CombatTest/CombatTest_TerrainData.asset` des versions précédentes n'est plus utilisé : le terrain est créé au lancement.

### Livraison 40b : bâtiments et structures

- Grille (`Assets/Scripts/Grid/`) :
  - `GridPosition.Level` : étage de la case (0 = sol, 1 = toit praticable) ; `WithLevel`, `GetDirectionIndex`. `TacticalGrid.LevelCount` (2), `CellIndexCount` et `GetCellIndex` (tous étages : taille des tableaux de cases vues), `HasUpperLevel`.
  - Échelles : `GridLink` et `TacticalGrid.Links` (passage direct entre deux cases, compté comme un pas) ; `GridLadder` (composant de l'échelle : case du pied, case du haut).
  - Côtés des cases : `CellEdge` (`EdgeKind` : None, Wall, LowWall, Window, Door ; couverture) ; `GridCell.GetEdge`. `TacticalGrid.TryGetEdgeBetween`, `TryGetClosedDoorBetween` ; un mur, un muret ou une fenêtre bloque le pas, une porte fermée le laisse passer.
  - `EdgeBarrier` : posé sur chaque mur, muret, fenêtre, porte et parapet. `GridManager.ScanColumnEdges` le lit avec un rayon à hauteur de genou tiré d'une case vers sa voisine, et enregistre le côté sur les deux cases. Les colliders des murs (18 cm) restent hors de la boîte qui cherche les obstacles des cases (0,8 × 0,8).
  - `GridManager.FindSurfaces` : une colonne a un second étage si une surface du calque du sol (un toit) laisse au moins `MinHeadroom` (2,2 m) au-dessus du sol. Une surface enterrée sous un bloc de relief est ignorée (`IsBuried`) : le dessus d'un bloc de 3 m reste une case du sol. `RescanEdgesAround` relit les côtés après une porte ouverte ou un muret détruit.
  - `GridDoor` (`IGridDoor`) : ouverte par `UnitMovement` au passage, elle reste ouverte, coupe ses colliders et fait relire les côtés.
  - `RoofSection` : toit effaçable (il ne reste que son ombre), liste `ActiveRoofs`, `NotifyVisibilityChanged`. `PointerRaycast` : rayon de la souris qui traverse les toits effacés, utilisé par le déplacement, la grenade, la vigilance et le déploiement.
- Systèmes adaptés aux étages et aux côtés :
  - `ReachableArea` (pas bloqués par les côtés, échelles) ; `MovementRangeView` et `FogOverlayView` (cases du toit) ; `VisionRules` et `SquadVision` (cases vues des deux étages) ;
  - `CoverEvaluator` (couverture donnée par le côté de la case) ;
  - `GrenadeRules` et `GrenadeThrower` (murets détruits ; la zone touche toutes les cases de toutes les hauteurs) ;
  - `UnitMovement` (montée le long de l'échelle, portes ouvertes en chemin) ; `EnemyTurnController` (cases voisines au même étage que le soldat).
- Cartes (`Assets/Scripts/Maps/`) :
  - `MapLayoutStructures` (partie de `MapLayout`) : `SiteKind` (nom en français : `SiteKindNames`, écrit dans la Console au lancement), `StructureStyle`, `RoofKind`, `MapStructure` (un bâtiment), `MapEdge` et `SetEdge` (côtés du plan, `IsDestructible` réservé aux murets), chemins (`SetPath`, `IsPath`), symboles des objets (caisse C, tonneau O, colonne P, statue S, brasero B, foyer F), `SetSite` et `SiteArea`.
  - `SitePlanner` (et `SitePlanner.Sites`) : emplacement du site (choisi avant le relief, gardé plat et sans arbres), plans des 5 sites, éléments isolés (`PlaceIsolatedStructures`), chemins (`CarvePath`, `CarveMainPath`).
  - `MapGenerator` : étapes `ChooseSite` (avant le relief), `BuildSite` (après les rampes) et `OpenWalledPockets` (filet de sécurité : une case enfermée par des murs est rouverte) ; le premier groupe d'ennemis est placé dans le site (`ChooseSiteGuardCells`). Sans site (réglages des tests), les tirages restent ceux de l'étape 40a.
  - `MapGenerationSettings.Site` et `IsolatedStructureCount` ; `MissionMapRules` : site tiré parmi les 5 (`SiteKinds`), 3 à 6 éléments isolés.
  - `StructureKitData` (ScriptableObject, `Assets/Data/Maps/StructureKit.asset`, menu *Door to Heaven > Maps > Structure Kit*) : matériaux par style, portes, échelles, couche de terrain et matériau des chemins, prefabs des objets (`GetProp(symbole, site)`).
  - `StructureBuilder.Build` : construit au lancement les murs, poteaux d'angle, sols, toits (plats avec parapet, ou toile de tente), échelles, portes (objet « Doors ») et objets de décor (objet « Props ») ; regroupement par `StaticBatchingUtility` en mode Play. `StructureMeshes` : boîtes et toits de tente dont la texture suit la position dans la scène (pas d'étirement).
  - `MapWorldBuilder` : `PaintPaths` (seconde couche du terrain, bords irréguliers) ; dessus des blocs en chemin ; pas d'herbe sous le sol des bâtiments.
  - `MissionMapBuilder` : champs `structureKit` et `obstacleLayer` (`ConfigureStructures`) ; il construit les structures après les obstacles et ajoute un `RoofVisibilityController` si la carte a des toits. `SiteOverrideForTests` impose une sorte de site aux tests.
  - `RoofVisibilityController` : toits effacés (soldat à l'intérieur, souris ; Alt gauche : tous affichés). `FireFlicker` : feu des braseros et du foyer (effet visuel seulement).
- Éditeur : `Editor/StructureAssetsBuilder.GetOrCreateKit` (appelé par `CombatTestSceneBuilder`) crée ce qui manque (un fichier existant est gardé) :
  - réglages d'import des textures et modèles de `Assets/Art/Environments/Structures/` (cartes de relief en Normal Map, modèles sans matériaux, animations, caméras ni lumières) ;
  - matériaux URP `Assets/Materials/Structures/M_Struct_*` et couche de terrain `TL_Path` (brillance constante) ;
  - prefabs `Assets/Prefabs/Structures/` (caisses, tonneau, fût, colonnes, obélisque, brasero, foyer ; collider, `CoverProvider`, et `DestructibleCover` pour ceux qu'une grenade détruit) ;
  - le kit `StructureKit.asset`.
- Ressources : textures et modèles CC0 de Poly Haven (environ 27 Mo), listés dans `Assets/Art/Environments/Structures/CREDITS.md`.
- Sol de la forêt (`Assets/Art/Environments/Forest/TL_ForestGround.terrainlayer`, créé à l'étape 40a) : brillance constante 0 depuis l'étape 40b. Par défaut, Unity lit la brillance d'une couche de terrain dans la transparence de sa texture, qui vaut 1 sur une image opaque : le sol brillait comme un miroir (tache du soleil, liseré blanc au bord des chemins, points orange près des feux). `CombatTestSceneBuilder.GetOrCreateForestGroundLayer` crée désormais la couche avec ce réglage ; une couche de terrain ajoutée plus tard doit faire de même.

### Livraison 40c : environnements, eau et lave, moment de la journée

- Choix de la carte (`Assets/Scripts/Maps/`) :
  - `EnvironmentResolver` (logique pure) : lit la première phrase de la description (sans accents ni majuscules) et rend un `EnvironmentChoice` : environnement (`forest`, `desert`, `snow`), `TerrainVariant` (Standard, Canyon, Dense, Open), `LiquidKind` (None, Ponds, Sea, Lava) et brume. Pour qu'un nouveau mot soit reconnu, l'ajouter aux listes en haut du fichier. `DescribeVariant` donne le texte écrit dans la Console.
  - `TimeOfDay` et `TimeOfDayRules` : moment tiré d'après la graine, avec une suite de tirages à part (la carte ne change pas) ; `NightVisionFactor` = 0,7.
  - `MissionPlan` : nouveaux champs `terrain`, `liquid`, `misty`, `timeOfDay`. Une ancienne sauvegarde ne les a pas : forêt sans particularité, de jour, donc la même carte. `MissionPlanner.CreatePlan` lit la description de la destination ; `CreatePlanFromDescription` sert aux scènes hors campagne et aux tests.
  - `MissionMapRules.ApplyVariant` : règle le relief, les arbres et le liquide selon la particularité. `ChooseSite` accepte des chances par sorte de site ; avec des chances égales, le tirage reste celui de l'étape 40b.
- Eau et lave :
  - Plan : symboles `W` (eau) et `L` (lave) dans `[OBJECTS]`, au niveau 0 seulement (vérifié par `Validate`).
  - `MapGenerator.PlaceLiquids` (après le site, avant les arbres) : mares, mer ou coulées, sur des cases libres et plates. Une case de sol reste autour des caisses, tonneaux et colonnes. `KeepEverythingReachable` noie les îlots de 30 cases au plus, et creuse un gué (`CarveFord`) vers les plus grands. Sans liquide, aucun tirage n'est fait : les cartes de l'étape 40b ne changent pas.
  - Grille : `GridCell.IsLiquid`. La case garde sa surface (`HasGround` reste vrai : la vue la voit, le brouillard de guerre la couvre), mais `IsWalkable` est faux. Le scan cherche le liquide avec une petite boîte sur `liquidLayers`, le calque « Water » de Unity, qui n'est pas dans les calques arrêtant la vue.
  - `MapWorldBuilder.BuildLiquids` : une surface par sorte de liquide, 3 cm au-dessus du sol. Le maillage suit les centres des cases (« marching squares ») : bords en biais plutôt que carrés, et la surface ne couvre jamais le centre d'une case sèche. Jusqu'à 8 lumières au-dessus de la lave.
- Environnements (`MapEnvironmentData`) : couleurs de l'eau et de la lave, trois éclairages (`MapLightingPreset` : jour, aube et crépuscule, nuit), chances des sites, parts des maisons d'un village, matériaux de bâtiments remplacés (`styleOverrides`, champ par champ ; un champ vide garde le matériau du kit), chemins teintés.
- `MapLightingController` (objet « MapLighting » de CombatTest) : applique le soleil ou la lune, la lumière ambiante en trois couleurs, la brume et une copie teintée du ciel. Ces réglages appartiennent à la scène : ils ne touchent ni la base ni le menu. Brume épaisse : densité × 2, au plus 0,02 (deux champs réglables).
- Vue réduite la nuit : `MissionMapBuilder.ApplyConditions` appelle `SetVisionFactor` sur `SquadVision` et `EnemyAwareness`. Chacun donne ensuite sa distance de vue à ses personnages (`Combatant.SetSightRange`). La portée de tir devient `Combatant.ShotRangeInCells` : portée de l'arme, sans dépasser la vue. **Tout code qui cherche une cible doit utiliser cette valeur, pas `Weapon.Range`** (déjà fait pour la visée, la vigilance et son cône, l'aperçu des lignes de vue et l'IA). De jour, la vue (20) couvre toutes les armes : rien ne change.
- Corrections du générateur :
  - un ennemi pouvait être placé sur une rampe ; le plan était alors refusé et la carte de test jouée à la place. Le tirage est toujours fait avant d'écarter la case, donc les cartes déjà valides ne changent pas ;
  - `ConnectIsolatedHighGround` (canyon seulement) : une hauteur isolée reçoit une rampe quand c'est possible, au lieu d'être aplanie.
- Éditeur : `Editor/EnvironmentAssetsBuilder` (appelé par `CombatTestSceneBuilder`) crée ce qui manque et garde les fichiers existants : `Environment_Desert.asset`, `Environment_Snow.asset`, matériaux (`Assets/Materials/Environments/`), textures et couches de sol (`Assets/Art/Environments/Desert`, `Snow`, `Liquids`), formes simples (`Assets/Prefabs/Environment/` : cactus, piton rocheux, sapins, rochers). La forêt existante reçoit seulement l'eau et la lave.
- Réglages hors campagne de l'objet « MissionMap » : description de l'adresse (vide : une des descriptions de la découverte des adresses, au hasard) et moment de la journée.
- Textures de sol (suite de l'étape) : `Editor/GroundTexturesBuilder` (appelé par `CombatTestSceneBuilder`) pose les textures CC0 de `Assets/Art/Environments/Ground` sur les couches de terrain et les matériaux du relief. Il ne remplace que les couleurs unies provisoires : une texture choisie à la main est gardée. Les anciennes textures unies (`T_ForestGround`, `T_DesertGround`, `T_SnowGround`) ne servent plus.
  - Blocs et rampes : `MapWorldBuilder` leur donne des maillages dont la texture suit la position dans la scène (`StructureMeshes.Box`, `WithWorldUv`), comme le terrain : le motif continue d'une case à l'autre.
  - Une couche de terrain multiplie la texture par sa teinte sans la convertir, un matériau la convertit : l'outil écrit `tint.linear` dans la couche pour obtenir la même couleur.

### Livraison 40d : types de missions

- Règles (`Assets/Scripts/Maps/`) : `MissionType` et `MissionTypeRules` (noms, consignes, limite de tours, chances des sites). `MapLayoutObjective` ajoute l'objectif au plan : symboles `A` (artefact), `N` (générateur), `Q` (prisonnier) dans `[OBJECTS]`. `MapGenerator.PlaceObjective` le pose en tout dernier, dans le site, sans couper aucun passage : une carte d'élimination reste la même qu'avant.
- Objectifs (`Assets/Scripts/Objectives/`) :
  - `MissionObjective` (base commune : case, limite de tours, texte du panneau, repère) et ses trois versions : `ArtifactObjective`, `CaptiveObjective`, `SabotageObjective`. Créés au lancement par `MissionMapBuilder.CreateObjective`.
  - `IMissionInteraction` : ce qu'un soldat peut faire à côté de lui (libellé, priorité, condition, effet). `InteractController` (sur Squad, action « Interact », touches 0 et pavé 0) garde la liste et propose la plus prioritaire. **Pour ajouter une interaction** (ouvrir un coffre, par exemple) : écrire une classe qui suit cette interface et l'enregistrer avec `Register`.
  - `InteractionRules.CanReach` : 8 cases autour, 1,05 m de dénivelé au plus, pas à travers un mur, une fenêtre ou une porte fermée.
  - `ExtractionController` (sur Mission) : DHD, porte rouverte (`OpenGate`), départ d'un soldat (`Leave`). L'événement `UnitLeaving` est envoyé **avant** que le soldat quitte la carte : l'objectif est marqué réussi avant que la fin de mission soit évaluée.
- Fin de mission : `MissionRules.Evaluate(MissionStatus, out MissionEndReason)` est une logique pure, testée seule. `MissionController` rassemble l'état et attend l'image suivante si un changement de phase est en cours (`TurnManager.IsChangingPhase`).
- `Unit` : `IsCaptive` (ni sélectionnable, ni visé, ni soigné) et `IsEvacuated` (sorti de la carte, vivant). `TargetFinder.IsInPlay` tient compte des deux.
- Campagne (`Assets/Scripts/Campaign/`) : `MissionAssignment` (type proposé par une adresse, d'après sa désignation et le nombre de visites `CampaignState.addressVisits`), `MissionRewards` (récompenses, réglables dans `CampaignSettings`), `CaptivePlanner` (identité du prisonnier d'après la graine). `MissionReport` garde le type, la raison de la fin et la récompense. Une ancienne sauvegarde n'a pas ces champs : élimination, comme avant.
- Interface : `ObjectiveHud` (panneau et repères), `InteractHud` (bouton), `ExtractionZoneView` (zone bleue ; `CellAreaMesh` partagé avec la zone de déploiement). STABILISER, CORPS À CORPS et INTERAGIR sont dans une pile à part, `ContextActionBar`, au-dessus de FIN DE TOUR : la ligne d'actions ne déborde plus sur les panneaux voisins.
- Éditeur : `MissionObjectivesBuilder` crée les prefabs `Objective_Artifact`, `Objective_Generator`, `Objective_Cage` (formes simples) s'ils manquent. L'objet « MissionMap » a un réglage « Mission hors campagne » pour essayer un type précis dans l'éditeur.
- Correction : `MovementRangeView` restait abonnée à l'événement statique `RoofSection.VisibilityChanged` après la fin d'une scène ; un toit effacé pendant la mission suivante provoquait une erreur. **Un abonnement à un événement statique doit toujours être retiré, même si les autres références sont déjà détruites.**
- Tests : `MissionTypeTests` (EditMode, 25) et `MissionObjectivePlayModeTests` (PlayMode, 4 missions jouées : artefact perdu puis rapporté, prisonnier ramené à la base, générateur détruit, délai dépassé).

### Livraison 40e : difficulté selon la campagne

- `Campaign/CampaignThreat` : niveau de menace d'après les jours et les victoires (logique pure). `SquadPreparationHud` l'écrit dans `MissionPlan.threatLevel` au départ. 0 (ancienne sauvegarde) vaut 1.
- `Maps/EnemyForceRules` : nombre de groupes (`GetGroupCount`) et tirage (`Draw`) parmi les lignes d'une `EnemyForceTable`. Le tirage a sa propre suite de nombres : changer le niveau ne change ni la taille, ni le site, ni le décor de la carte.
- `Maps/EnemyForceData` : les mêmes groupes dans un fichier réglable (`Assets/Data/Enemies/EnemyForces.asset`), créé par `EnemyTypesBuilder.EnsureEnemyForces` avec les valeurs de `EnemyForceTable.CreateDefault`, puis gardé tel quel.
- **Ajouter un type d'ennemi** : une entrée dans `EnemyTypesBuilder.EnsureEnemyTypes`, reconstruire la scène, puis l'ajouter à des groupes dans `EnemyForces.asset`.
- Objet « MissionMap » : réglage « Off Campaign Threat » (0 à 8) pour essayer un niveau en lançant la scène directement. La Console écrit le niveau de chaque mission.
- Tests : `EnemyForceTests` (EditMode, 14) et un tour joué au niveau 8 en mode Play.

### Étape 41 : comportements des groupes d'ennemis

- `AI/EnemyGroupBehavior` : les cinq comportements et leurs règles (`EnemyGroupRules` : tirage selon le niveau de menace, rayon d'un poste, derniers ennemis). `EnemyGroupMember` garde le comportement et la case de départ de chaque ennemi.
- `AI/EnemyAwareness.ProcessCalls` : alerte radio, renforts et recherche de l'escouade, au début de la phase ennemie. `TryGetPost` dit si un garde tient encore son poste ; `EnemyTurnController` écarte alors les cases trop éloignées.
- `AI/EnemyPatrolController` (sur EnemyForces) : fait marcher les patrouilles avant le tour des groupes alertés. `PatrolPlanner` (logique pure) choisit la boucle et les cases.
- Déplacements hors de vue : `UnitMovement.SpeedFactor` les accélère 6 fois ; `EnemyPatrolController.WaitForArrival` rétablit la vitesse normale dès que l'ennemi apparaît. Le tour ennemi est plus court.
- Plan de carte : section `[BEHAVIORS]`, facultative.
- Tests : `EnemyGroupBehaviorTests` (EditMode, 10) et 4 tests en mode Play.

### Étape 42 : compétences des ennemis

- **`AI/EnemySkillRules`** (logique pure) : conditions d'utilisation de la vigilance, de l'abri, de la désignation, de la suppression et de l'onde de choc. Les seuils viennent d'`EnemyBehaviorData`.
- **`AI/EnemySkillController`** (sur `EnemyForces`) : `EnemyTurnController` lui demande avant chaque tir si une compétence vaut mieux (`TryChoose`), puis la fait jouer (`Play`). Les compétences sont des `SkillData`, comme celles des soldats ; `EnemyTypeData.Skills` en donne la liste par type. **`AI/EnemySkills`** retient les temps de repos ; il est ajouté à la première utilisation.
- **`EnemyTurnController`** : trois actions de plus (`Overwatch`, `Hunker`, `UseSkill`) et un ordre de jeu où les ennemis qui désignent passent en premier.
- **`ReactionFireController`** gère les deux camps : tout personnage qui atteint une case pendant le tour de son camp peut subir les tirs des adversaires en vigilance. `ReactionEnded` prévient l'interface quand les tirs sont résolus.
- **`UnitOverwatch`, `UnitHunker`, `UnitSuppression`** sont maintenant sur les soldats et sur les ennemis. La fin de l'état dépend du camp : la vigilance et l'abri se terminent au début du tour de leur camp, la suppression à la fin du tour de celui qui la subit. `UnitSuppression` suit aussi son tireur (`Source`) et s'arrête s'il est hors de combat.
- **`UnitMovement.Interrupt`** rend au personnage la case où il s'arrête (avant, sa case logique restait sa destination : sans effet pour un ennemi éliminé, mais faux pour un soldat à terre).
- **Interface** : `OverwatchConeView` affiche en rouge les cases vues par un ennemi visible en vigilance (matériau `M_OverwatchConeEnemy`) ; `EnemyActionAnnouncer`, `FloatingTextView` et `TacticalHud` ont les nouveaux textes.
- **Tests** : `EnemySkillTests` (EditMode), `EnemySkillPlayModeTests` (mode Play). Les outils communs aux tests de mission sont dans `MissionPlayModeTestBase`.

### Étape 43 : renforts par anneaux de transport

- **`AI/ReinforcementRules`** (logique pure) : nombre de vagues, tirage d'une vague dans `EnemyForceTable`, choix de la place des anneaux, cases d'arrivée. **`ReinforcementSchedule`** (même fichier) est le calendrier : `Advance` est appelé une fois par phase ennemie et répond rien, avertir ou arriver.
- **Ennemis en réserve** : `MissionMapBuilder.CreateReserves` les crée au lancement, sous la carte (hauteur −40) et hors de la grille (`Unit.SetInReserve`). Beaucoup de systèmes lisent la liste des personnages une seule fois, dans leur `Start` : créés plus tard, les renforts seraient inconnus d'eux. `TargetFinder.IsInPlay` les ignore, car ils ne sont pas placés sur la grille ; `Unit.ArriveFromReserve` les y place.
- **`AI/ReinforcementController`** (sur `EnemyForces`) : `EnemyTurnController` lui donne la main au début de chaque phase ennemie (`PlayPhaseStart`), après les alertes radio et avant les patrouilles. `HasJustArrived` empêche un arrivant de jouer dans la même phase. Le déclenchement est une condition donnée par `MissionMapBuilder` (`MissionObjective.ShouldLeave`, ou `EnemyAwareness.IsAlerted` pour une élimination) ; une fois vraie, elle le reste.
- **`MissionController.GetStatus`** compte un ennemi en réserve seulement si son arrivée est annoncée (`Unit.IsIncoming`).
- **`AI/TransportRingsView`** : effet provisoire fait de `LineRenderer` et d'une lumière (matériau `M_TransportRings`). Un vrai modèle pourra le remplacer sans toucher au contrôleur (`ShowMarker`, `PlayArrival`).
- **Tests** : `ReinforcementTests` (EditMode, 8) et `ReinforcementPlayModeTests` (mode Play, 2).

### Étape 44 : menu des options

- **`Core/GameOptions`** : les préférences (données simples, avec leurs valeurs de départ) et `Sanitize`, qui ramène une valeur invalide dans ses limites. **`Core/GameOptionsStore`** : `Current` (toujours valable), lecture au lancement et écriture dans `options.json` (`Application.persistentDataPath`), application du son, de la synchronisation verticale et de la fenêtre. L'affichage n'est jamais modifié dans l'éditeur : Unity garderait le réglage dans le projet.
- **`UI/OptionCatalog`** : la liste des réglages (onglet, texte, aide, valeur affichée, effet des flèches). Ajouter un réglage : une variable dans `GameOptions`, une ligne dans `OptionCatalog`, et sa lecture dans le système concerné. Pas de scène à reconstruire.
- **`UI/OptionsPanel`** et **`UI/OptionRow`** : la fenêtre et ses lignes, dessinées par `Editor/OptionsMenuBuilder` dans les trois scènes. **`UI/ControlsCatalog`** lit les touches dans `InputSystem_Actions`.
- **Lecteurs** : `BaseClock` (pauses automatiques ; `pauseOnHealed` et `pauseOnAddressFound` ne sont plus dans `CampaignSettings`), `GameSpeedController` (vitesse de départ), `CameraController` (vitesses, rotation, bord de l'écran).
- **Tests** : `OptionsTests` (EditMode, 8) et `MenuPlayModeTests` (mode Play, 3 : menu principal, base, mission). Les tests en mode Play utilisent `GameOptionsStore.UseForTests` : ni lecture ni écriture des préférences du joueur.

### Étape 45 : porter un soldat à terre

- **`Units/Unit`** : `PickUp`, `PutDown`, `Carried` (le blessé), `Carrier` (son porteur) et l'événement `CarryChanged`. Un blessé porté n'est plus sur la grille ; `Evacuate` fait passer la porte aux deux, le blessé d'abord, pour que `MissionController` compte juste.
- **`Objectives/CarryController`** (sur `Squad`) : ajoute PORTER et POSER à la touche 0 et fait suivre le corps. **`Objectives/CarryRules`** (logique pure) choisit la case où poser le blessé ou celle où il tombe. `IMissionInteraction.ActionCost` permet une action gratuite.
- **Porteur** : `UnitMovement.MovementRange` retire `Unit.CarryMovementPenalty` ; les contrôleurs d'action (tir, vigilance, abri, rechargement, grenade, corps à corps, stabiliser, compétences) refusent un soldat dont `IsCarrying` est vrai.
- **`UnitDowned`** : `IsBleeding` (le compte tourne, au sol ou porté) est distinct de `CanBeRescued` (au sol seulement).
- **Tests** : `CarryTests` (EditMode, 3) et `CarryPlayModeTests` (mode Play, 2).

### Étape 46 : recherche, entraînement et matériaux

- **`Campaign/ResearchData`** (ScriptableObject, un fichier par projet dans `Assets/Data/Research`) : branche (laboratoire ou entraînement), prix, durée, conditions et effets. Ajouter un projet : créer un fichier et l'ajouter à la liste *Research Projects* de `CampaignSettings`. Un nouvel effet demande une valeur dans `ResearchEffectType` et sa lecture dans le système concerné.
- **`Campaign/CampaignResearch`** (logique pure) : conditions (`Check`), lancement et paiement (`TryStart`), avancement heure par heure (`Progress`), temps restant. **`Campaign/CampaignMaterials`** : paiement et récolte. **`Campaign/ResearchText`** : tous les textes.
- **`Campaign/TechnologyRules`** : ce que les règles ont besoin de savoir (projets, vitesse des Scientifiques), sans dépendre des réglages Unity.
- **`CampaignBonuses`** (dans `CampaignState`) : effets additionnés des projets terminés. `RefreshBonuses` les recalcule à partir de la liste des projets ; soins, adresses, XP, recrues et taille d'équipe les lisent.
- **Effets en mission** : `CampaignMissionBridge` ajoute les `SkillModifier` des projets terminés aux soldats, par le même chemin que les passifs des compétences.
- **Temps** : `CampaignRules.AdvanceHours` fait avancer la recherche avec les chantiers, à la base comme pendant une mission.
- **`UI/TechnologyHud`** : la fenêtre. **`Editor/ResearchBuilder`** crée les fichiers manquants (sans toucher aux fichiers existants) et dessine la fenêtre.
- **Emplacements de l'équipe** : la scène Base en contient autant que la plus grande équipe possible (`TechnologyRules.GetMaxSquadSize`) ; `SquadPreparationHud` montre ceux qui sont débloqués et ajuste leur largeur.
- **Sauvegardes plus anciennes** : elles se chargent avec 0 matériau et aucun projet.
- **Tests** : `ResearchTests` (EditMode, 13) et `ResearchPlayModeTests` (mode Play, 2).

### Étape 47 : atelier et équipement fabriqué

- **`Campaign/WorkshopRecipe`** (ScriptableObject, un fichier par fabrication dans `Assets/Data/Workshop`) : produit (arme, armure ou objet), quantité, prix, matériaux, arme démontée, durée, recherches nécessaires. Ajouter une fabrication : créer le produit, l'ajouter au catalogue de l'armurerie, créer la fiche et l'ajouter à la liste *Workshop Recipes* de `CampaignSettings`.
- **`Campaign/CampaignWorkshop`** (logique pure) : conditions (`Check`), commande et paiement (`TryOrder`), annulation avec remboursement (`Cancel`), avancement heure par heure (`Progress`). La file est la liste `production` de la sauvegarde. **`Campaign/WorkshopText`** : tous les textes.
- **`Combat/ItemData`** : classe commune des objets portés, avec deux sortes : **`GrenadeData`** (lancée, consommée) et **`GearData`** (accessoire, une liste de `SkillModifier` comme les compétences passives). `CampaignMissionBridge` donne la grenade à `UnitGrenades` et ajoute les effets de l'accessoire au soldat. Un nouvel accessoire ne demande donc aucun code.
- **Grenade étourdissante** : `GrenadeData.StunsVictims` et `DestroysCovers` ; `GrenadeThrower` applique `StunRules` (les règles du zat) à chaque personnage de la zone, et `GrenadeExplosion.Stuns` donne le détail aux affichages.
- **Perturbateur** : `WeaponData.SuperSoldierBonus`, ajouté par `ShotPrediction` quand la cible est un super-soldat.
- **Super-soldat à vaincre** : le bilan de mission note les types d'ennemis éliminés (`MissionReport.defeatedEnemies`), gardés dans la sauvegarde (`CampaignState.defeatedEnemies`) quand la zone est sécurisée. `ResearchData.requiredEnemy` s'en sert ; la même liste pourra servir à l'histoire.
- **`UI/WorkshopHud`** : la fenêtre. **`Editor/WorkshopBuilder`** crée les fichiers manquants et la dessine ; **`Editor/ProjectWindowBuilder`** contient ce qu'elle partage avec la fenêtre de recherche.
- **Sauvegardes plus anciennes** : elles se chargent avec une file vide et aucun ennemi noté.
- **Tests** : `WorkshopTests` (EditMode, 9) et `WorkshopPlayModeTests` (mode Play, 2).

### Étape 48 : histoire de la campagne

- **`Campaign/StoryChapterData`** (ScriptableObject, un fichier par chapitre dans `Assets/Data/Story`) : titre, texte, but, puis soit une destination (mission), soit une recherche. Une mission peut imposer un niveau de menace minimal, un lieu, une garde et la classe du prisonnier. Ajouter un chapitre : créer la fiche et la glisser dans la liste *Story Chapters* de `CampaignSettings`, dans l'ordre voulu.
- **`Campaign/CampaignStory`** (logique pure) : chapitre en cours, avancement après une mission ou une recherche, jauge d'invasion, compte à rebours, nouvelles à lire (`CampaignState.storyNews`). **`StoryRules`** regroupe les réglages lus dans `CampaignSettings`. **`Campaign/StoryText`** : tous les textes.
- **Mission de l'histoire** : `CampaignStory.PreparePlan` complète le `MissionPlan` au lancement (lieu, garde, prisonnier, menace minimale), puis `MissionMapBuilder` l'applique par `MissionMapRules.ApplyStory`. Les missions ordinaires passent par le même chemin, sans ces champs.
- **Fin de campagne** : `CampaignState.IsCampaignOver` (gagnée ou perdue) remplace le seul test de la défaite ; `lossReason` garde la cause. `BaseClock` est bloqué tant qu'une nouvelle n'est pas lue.
- **Ennemi unique** : `EnemyTypeData.IsUnique` retire la lettre du nom et empêche le tirage au hasard.
- **Recherche cachée** : `ResearchData.RequiredChapters` ; `TechnologyHud` ne liste pas un projet dont le chapitre n'est pas atteint.
- **`UI/StoryHud`** : bandeau et journal. Les nouvelles s'affichent dans `FundingReportHud`, à la suite des bilans. **`Editor/StoryBuilder`** crée les fichiers manquants et dessine l'interface.
- **Sauvegardes plus anciennes** : `EnsureStory` y démarre l'histoire au chapitre 1, jauge à zéro.
- **Tests** : `StoryTests` (EditMode, 11) et `StoryPlayModeTests` (mode Play, 2 : premier chapitre joué depuis la porte, mission finale avec Montu).

### Étape 49 : missions de défense et appels à l'aide

- **`Campaign/CampaignDistress`** (logique pure) : délai entre les appels, adresse, temps pour répondre, conséquences. L'appel en cours est gardé dans `CampaignState.distress`. `DistressRules` regroupe les réglages, lus dans `CampaignSettings` (rubrique « Appels à l'aide »). `MissionAssignment` donne le type `MissionType.Defense` à cette adresse ; ce type n'est jamais tiré au hasard ailleurs.
- **`Objectives/DefenseObjective`** (hérite de `MissionObjective`) : points du générateur, réparation, bouclier levé à la fin du tour prévu, explosion. **`Objectives/DefenseRules`** : toutes les valeurs (vagues, tours, points de vie, réparation), testables sans scène.
- **Vagues** : `ReinforcementController` (étape 43) sait maintenant enchaîner plusieurs vagues autour d'une cible (`SetWaves`). Les ennemis à venir sont créés au lancement, en réserve ; `Unit.IsArrivalCancelled` les écarte si le générateur est détruit.
- **Assaut du générateur** : `AI/EnemyTurnController.Assault.cs`, une partie de la classe `EnemyTurnController` (mot-clé `partial` : une même classe écrite dans deux fichiers). Un ennemi sur deux reçoit la cible, s'en approche et la frappe.
- **Déploiement** : `DeploymentController` distingue la zone de départ (autour du générateur) et les cases de sortie (`ExitCells`, devant la porte).
- **Essai hors campagne** : scène CombatTest, objet qui porte MissionMapBuilder, champ *Off Campaign Mission* = *Défense*.
- **Tests** : `DefenseTests` (EditMode, 10) et `DefensePlayModeTests` (mode Play, 4 : vagues et assaut, bouclier, générateur détruit, dernier ennemi battu).

### Étape 50 : équilibrage, renfort du commandement, portes

- **`Campaign/CampaignSupport`** (logique pure) : compte les soldats (vivants et en route) à chaque heure qui passe, et envoie des volontaires s'il en manque. Réglages dans `SupportRules`, créés par `CampaignSettings` et rangés dans `StoryRules.Support`, comme les appels à l'aide. L'annonce est une nouvelle de l'histoire (`StoryNewsType.Support`), donc la même fenêtre. `CampaignRecruitment.SendVolunteers` crée les volontaires comme des recrues ordinaires.
- **`Objectives/DoorInteraction`** : ouvrir une porte voisine avec la touche 0. Priorité la plus basse des interactions. `InteractionRules.TryFindClosedDoor` cherche la porte. `EnemyTurnController` s'en sert aussi : un ennemi ouvre la porte derrière laquelle se tient un soldat. `EnemyAwareness` regarde qui est vu après chaque interaction.
- **Correction dans `Maps/MapWorldBuilder`** : les rochers larges, tournés au hasard, débordaient et bloquaient les 4 cases voisines dans les cartes de désert, de canyon, de savane et de volcan (des ennemis s'y trouvaient hors de la grille). `KeepInsideCell` limite maintenant leur largeur et leur rotation.
- **Tests** : `SupportTests` (EditMode, 5), `DoorPlayModeTests` (mode Play, 2) ; le test du plateau volcanique compare aussi le plan et la grille.

### Étape 51 : sonde avant la mission

- **`Campaign/CampaignProbe`** (logique pure) : prix, refus, durée, rapport. `CampaignState.probe` garde l'adresse et le `MissionPlan` complet que la sonde a vu ; `SquadPreparationHud` le reprend au départ (`TakePlan`), sinon il en crée un avec `MissionPlanner.CreateCampaignPlan`.
- **Ennemis annoncés** : ils dépendent seulement de la graine et du niveau de menace (`MissionMapRules.CreateSettings`), pas de l'équipe. La base refait donc le même tirage que la scène de mission, sans construire la carte. `CampaignSettings` pointe vers le même fichier `EnemyForces.asset` que la scène CombatTest.
- **Silhouettes** : `EnemyGhostView` (étape du brouillard de guerre) les place au premier calcul de la vision si `MissionPlan.probed` est vrai. `MapLayout.IsUnderRoof` écarte les ennemis à l'intérieur. `DeploymentHud` agrandit son panneau d'aide.
- **Tests** : `ProbeTests` (EditMode, 5) et `ProbePlayModeTests` (mode Play, 1 : bouton de la porte, puis comparaison avec les vrais ennemis de la carte).

### Étape 52 : choix de la difficulté

- **`Campaign/CampaignDifficulty.cs`** : `CampaignDifficulty` (la valeur sauvegardée ; 0 = Vétéran, pour que les anciennes sauvegardes ne changent pas), `DifficultyLevel` (les effets d'une difficulté, en pourcentages et en bonus) et `DifficultyRules` (valeurs de départ, textes). La liste est modifiable dans `CampaignSettings`.
- **Budget et invasion** : `CampaignSettings.FundingRules` et `StoryRules` tiennent compte de la campagne en cours (`CampaignSession.Current`) et sont recréées si la difficulté change. `CampaignThreat.GetLevel` lit la difficulté de la partie qu'on lui donne.
- **Ennemis** : `MissionPlan` garde les bonus de visée et de points de vie au départ de la mission ; `MissionMapBuilder` les passe à `UnitEnemyType`.
- **Tests** : `DifficultyTests` (EditMode, 6), et le menu dans `MenuPlayModeTests`.

### Étape 53 : composition de la porte et jeu compilé

- **`UI/GateDialingTimeline.cs`** : le déroulé, sans affichage. `Evaluate(temps)` donne l'état de la porte (chevrons verrouillés, angle de l'anneau, vortex, surface bleue). Les durées sont les constantes du début du fichier.
- **`UI/GateDialingHud.cs`** : l'écran. `TryPlay` commence à charger la scène de la mission en arrière-plan (`LoadSceneAsync` avec `allowSceneActivation` à faux), joue l'animation, puis autorise l'ouverture. Le menu pause est coupé pendant ce temps : un chargement rapide (F9) resterait bloqué derrière la scène en attente.
- **`UI/RingGraphic.cs`** et **`UI/ChevronGraphic.cs`** : anneaux, disques et chevrons dessinés par le code, sans image. `Editor/GateDialingBuilder.cs` les assemble dans la scène Base.
- **`SquadPreparationHud.Launch`** : la sauvegarde du départ est faite avant l'animation. Sans animation (option coupée), la scène est chargée directement, comme avant.
- **`Editor/GameBuildMenu.cs`** : menu **Door to Heaven > Construire le jeu (.exe)**. Le jeu est créé dans `Builds/DoorToHeaven` (ignoré par Git). La première construction prend plusieurs minutes (préparation des shaders), les suivantes sont plus rapides. Le jeu compilé et l'éditeur partagent les mêmes sauvegardes et les mêmes préférences.
- **Tests** : `GateDialingTests` (EditMode, 3) et `GateDialingPlayModeTests` (PlayMode, 2 : départ avec et sans animation).

### Étape 54 : sons

- **`Audio/SoundId.cs`** : la liste des sons (leurs numéros sont enregistrés : ne pas les changer) et des trois familles (effets, interface, ambiance).
- **`Audio/SoundCatalog.cs`** : le catalogue (`Assets/Audio/Resources/SoundCatalog.asset`), une ligne par son : fichiers, volume, hauteur, rafale, fichiers superposés. `Editor/SoundAssetsBuilder.cs` y ajoute les sons manquants, sans toucher aux lignes existantes.
- **`Audio/SoundPlayer.cs`** : le lecteur, un objet `GameAudio` créé tout seul au lancement et gardé d'une scène à l'autre (24 voix, 2 sources d'ambiance en fondu, le seul micro du jeu). `SoundPlayer.Play(id)` et `SoundPlayer.PlayAt(id, position)`. Les sources sont en 2D : `SoundRules.GetMix` calcule le volume et la position gauche-droite d'après la place du son sur l'écran.
- **`Audio/MissionSounds.cs`** et **`Audio/BaseSounds.cs`** : écoutent les événements du jeu et demandent les sons. Les systèmes de jeu ne connaissent pas les sons ; deux événements ont été ajoutés pour eux : `UnitAmmo.Reloaded` et `GridDoor.Opened`.
- **`Audio/UiSoundListener.cs`** : bruit de tous les boutons, sans rien brancher sur chacun. **`Audio/SceneAmbience.cs`** : ambiance du menu et de la base.
- **`Audio/SoundRules.cs`** : son du tir selon l'arme, de l'impact, des pas et de l'ambiance selon la carte.
- **Ajouter un son** : un nom dans `SoundId`, une ligne dans `SoundAssetsBuilder` (ou directement dans le catalogue), un appel à `SoundPlayer`.
- **Tests** : `SoundTests` (EditMode, 12, dont un qui vérifie que chaque son du jeu a un fichier) et `SoundPlayModeTests` (PlayMode, 1).

### Étape 55 : sauvegarde en plein combat

Principe : la carte et les personnages sont reconstruits à l'identique par le numéro de la mission (`missionPlan`) ; la sauvegarde garde seulement ce qui a changé depuis, dans `CampaignState.missionSnapshot`.

- **`Campaign/MissionSnapshot.cs`** : les données écrites (tour, personnages, groupes, patrouilles, objectif, renforts, portes ouvertes, décors détruits, état des dés) et les dimensions de la carte pour vérifier que c'est bien la même.
- **`Campaign/MissionRecorder.cs`** (objet `Campaign` de la scène de mission) : `Record()` lit l'état du combat, `CanRecord` dit si c'est le bon moment, et la reprise se fait à la première image, après tous les `Start` : `TurnManager.BeginRestore`, remise en place, puis `EndRestore`. Il écrit aussi la sauvegarde « Tour » et, en Ironman, la partie après chaque action.
- **`Campaign/UnitSnapshots.cs`** : fait le tour des composants d'un personnage. Chaque composant garde la responsabilité de son état (`RestoreState`, `Capture`).
- **`CombatRandomSource`** (dans `Combat/RandomSource.cs`) remplace le hasard de .NET : son état tient dans un nombre, donc il se sauvegarde.
- **Règle pour la suite** : tout nouvel état de combat (compteur, bonus, objectif…) doit être ajouté à `MissionSnapshot`, sinon il sera perdu au chargement. Augmenter `MissionSnapshot.CurrentVersion` si le sens d'un champ change.
- **Défaut corrigé au passage** : ce que voyait un soldat restait affiché après sa chute ; `SquadVision` se recalcule maintenant quand un soldat tombe ou se relève.
- **Tests** : `SaveTests` (EditMode) et `CombatSavePlayModeTests` (PlayMode, 4). Un robot de test, hors du projet, a aussi sauvegardé et rechargé le combat à chaque tour de plusieurs dizaines de missions.

### Étape 56 : attaque de la base

- **`Campaign/CampaignBaseAttack.cs`** (logique pure) : `BaseAttackState` est sauvegardé dans la partie (attaques déjà lancées, heures restantes, attaque en cours). `Progress` annonce puis déclenche l'attaque, appelé par `CampaignRules.AdvanceHours` ; `ApplyMission` applique le résultat. Les réglages sont dans `CampaignSettings` et arrivent par `StoryRules.BaseAttack`.
- **`BaseDefenseDestination`** : la base est une « destination » comme une autre (`IGateDestination`), sans adresse. Toute la préparation de l'équipe et le départ en mission sont donc réutilisés ; `GateScreenHud.Open` renvoie vers elle pendant une attaque.
- **`BaseClock`** : la vitesse reste à 0 pendant une attaque. Ce n'est pas `IsBlocked`, qui fermerait aussi les fenêtres.
- **`Maps/BaseMapPlanner.cs`** : plan de la base (tables de salles, couloirs et portes), en miroir selon la graine, mobilier au hasard sans jamais couper un passage. Il produit un `MapLayout` ordinaire, construit par `MissionMapBuilder`.
- **`Objectives/BaseDefenseRules.cs`** : nombre de vagues, ennemis en plus, rayon de la grenade incapacitante, gardes.
- **`ReinforcementController.SetGate`** : les vagues passent par la porte au lieu des anneaux ; `StargateView.ShowDialing` allume les chevrons un tour avant.
- **`AI/ApproachField.cs`** : distance de marche depuis les soldats connus (parcours en largeur, portes comprises). `EnemyTurnController` s'en sert pour choisir vers où avancer, à la place de la distance en ligne droite.
- **Numéros à ne jamais changer** (sauvegardés) : `MissionType.BaseDefense` = 5, `StoryNewsType.BaseWarning` = 5 et `BaseAttack` = 6, `CampaignLossReason.BaseLost` = 2.
- **Tests** : `BaseDefenseTests` et `BaseAttackTests` (EditMode, 8 et 8), `BaseDefensePlayModeTests` et `BaseAttackPlayModeTests` (PlayMode, 3 et 2).

### Étape 57 : deuxième équilibrage de la campagne

- **`CampaignFunding`** : `FundingRules.MinFundingPercent` (réglage `minFundingPercent` de `CampaignSettings`). Le bilan garde `guaranteedPercent`, pour afficher « minimum garanti » seulement quand il a joué.
- **`CampaignSupport.GetVolunteerRank`** : grade des volontaires selon le niveau de menace. `SupportRules.VolunteerRank` est une fonction donnée par `CampaignSettings` : les règles du renfort ne connaissent pas le calcul de la menace.
- **`IncomingRecruit.rank`** : sauvegardé avec la recrue en route. À l'arrivée, `CampaignResearch.TrainRecruit` prend le plus haut des deux grades (volontaire ou instruction des recrues) et donne l'expérience correspondante.
- **`ReinforcementRules.GetMaxWaveSize`** : taille maximale d'une vague selon le type et le niveau ; `HeavyMinLevel` passe à 6.
- **Tests** : nouveaux cas dans `FundingTests`, `SupportTests` et `ReinforcementTests` ; valeurs de menace mises à jour dans `EnemyForceTests`.

### Étape 58 : comptoir d'échange

- **`Campaign/CampaignTrade.cs`** (logique pure) : `TradeState` est sauvegardé dans la partie (ouvert, mois des offres, demande, offres). `Progress`, appelé par `CampaignRules.AdvanceHours`, ouvre le comptoir puis renouvelle les offres quand le mois change. `Sell` vend un panier (identifiant → quantité), `TryBuy` livre une offre.
- **`TradeRules`** : créées par `CampaignSettings.CreateTradeRules`, transmises par `StoryRules.Trade` comme les autres événements de campagne. La valeur d'un équipement est calculée depuis le catalogue ou sa fabrication : ajouter une arme au jeu suffit pour qu'elle ait un prix.
- **`UI/TradeHud.cs`** et **`Editor/TradeBuilder.cs`** : la fenêtre et sa construction dans la scène Base. Les boutons du bas de l'écran sont placés par `CampaignScenesBuilder.CreateScreenButton`.
- **Numéros à ne jamais changer** (sauvegardés) : `StoryNewsType.Trade` = 7, `TradeOfferType`.
- **Tests** : `TradeTests` (EditMode, 7), `TradePlayModeTests` (PlayMode, 1).

### Étape 59 : expéditions

- **`Campaign/CampaignExpedition.cs`** (logique pure) : `ExpeditionState` est sauvegardé dans la partie (propositions, équipe partie, risque, heures restantes). `Progress`, appelé par `CampaignRules.AdvanceHours`, ouvre les expéditions, renouvelle les propositions et fait rentrer l'équipe. Une équipe déjà partie rentre même si les expéditions sont désactivées dans les réglages.
- **`ExpeditionTemplate`** : une sorte d'expédition, réglable dans `CampaignSettings`. En ajouter une nouvelle avec un but existant ne demande pas de code ; un nouveau but demande une ligne dans `ExpeditionType`, `ApplyReward` et `FormatReward`.
- **`SoldierStatus.Away`** = 3 : vivant mais indisponible. `SoldierRecord.IsAvailable` suffit donc à l'exclure des missions et de la défense de la base.
- **Compte rendu** : le texte est écrit au retour et gardé dans `StoryNews.detail`, car l'état de la partie a changé quand le joueur le lit.
- **`UI/ExpeditionHud.cs`** et **`Editor/ExpeditionBuilder.cs`** : la fenêtre, construite avec `ProjectWindowBuilder` comme la recherche et l'atelier.
- **Numéros à ne jamais changer** (sauvegardés) : `StoryNewsType.Expeditions` = 8 et `ExpeditionBack` = 9, `ExpeditionType`, `SoldierStatus`.
- **Tests** : `ExpeditionTests` (EditMode, 8), `ExpeditionPlayModeTests` (PlayMode, 1).

### Étape 60 : conseils en jeu

| Fichier | Rôle |
|---|---|
| `UI/TipCatalog.cs` | Textes des conseils (`TipData` : identifiant, lieu, titre, texte). Les touches s'écrivent `{Tactical/Reload}` et sont remplacées par les vraies (`ControlsCatalog.GetKeys`) |
| `UI/TipHud.cs` | La fenêtre : affiche un conseil, le note comme lu à la fermeture ; à la base, arrête le temps |
| `UI/TipWatcher.cs` | Base commune : vérifie les conditions quatre fois par seconde, seulement pour les conseils pas encore lus |
| `UI/MissionTips.cs`, `UI/BaseTips.cs` | Une ligne par situation : `Watch("mission.reload", () => …)` |
| `UI/HelpPage.cs` | Onglet AIDE des options |
| `Editor/TipsBuilder.cs` | Dessine les deux fenêtres et l'onglet |

Les conseils lus sont dans `options.json` (`GameOptions.seenTips`), pas dans les sauvegardes. Les systèmes du jeu ne connaissent pas les conseils : ce sont les conseils qui observent le jeu. Ajouter un conseil : une ligne dans `TipCatalog` et une ligne `Watch` ; un test vérifie que chaque texte a sa situation. Les tests en mode Play coupent les conseils (`showTips = false`), sauf `TipsPlayModeTests`.

### Étape 61 : surnoms, mémorial et historique

| Fichier | Rôle |
|---|---|
| `Campaign/SoldierNicknames.cs` | Listes de surnoms par classe, tirage sans doublon (`GiveEarned`), écriture (`Format`) et lecture d'un nom saisi avec des guillemets (`Split`) |
| `Campaign/CampaignHistory.cs` | `MissionLogEntry` (une mission passée), enregistrement (`Record`) et textes de l'onglet HISTORIQUE |
| `UI/PersonnelHud.cs` | Troisième onglet : résumé, mémorial, missions |

- `SoldierRecord.nickname` et `nicknameGiven` (un surnom retiré par le joueur n'est pas redonné) ; `CampaignState.missionLog`. Les anciennes sauvegardes se chargent avec une liste vide.
- `CampaignRules.ApplyMissionResult` donne les surnoms puis enregistre la mission, à la toute fin, quand grades et morts sont connus. La date est celle du **départ** de la mission, relevée avant l'avance du temps.
- Trois écritures d'un nom : `SoldierRecord.FullName` (complet), `CampaignProgression.FormatRankedName` (avec le grade), `CampaignProgression.FormatShortName` (grade et surnom seulement).

### Étape 62 : touches modifiables

| Fichier | Rôle |
|---|---|
| `Core/KeyBindings.cs` | Liste des commandes (`KeyCommand`), changement et échange (`Rebind`), touches réservées, application (`Apply`), événement `Changed` |
| `UI/ControlsCatalog.cs` | Noms des touches affichés ; `Format("ABRI ({Tactical/HunkerDown})")` donne « ABRI (3) » |
| `UI/KeyLabel.cs` | Texte fixe d'une scène qui cite une touche ; posé par `CombatTestSceneBuilder.SetKeyText` |
| `UI/ControlsPage.cs`, `UI/ControlRow.cs` | Onglet COMMANDES |

- `InputSystem_Actions` n'est jamais modifié : il garde les touches de départ. Les choix du joueur (`GameOptions.keys`, dans `options.json`) sont posés par-dessus au lancement (*binding overrides* de l'Input System).
- Une touche est une **place sur le clavier** (`<Keyboard>/w`), pas une lettre : le même réglage marche en AZERTY et en QWERTY, et l'affichage suit le clavier branché.
- **Règle** : ne jamais écrire une touche en dur dans un texte. Écrire `{Carte/Action}` et passer par `ControlsCatalog.Format` ou `KeyLabel`. Le test `NoTextOfTheGame_WritesAKeyByHand` le vérifie.
- **Nouvelle action** dans `InputSystem_Actions` : ajouter sa ligne dans `KeyBindings.Commands`, sinon le test `EveryCommand_ExistsInTheProject_AndNoKeyIsUsedTwice` échoue.

### Étape 63 : soldats capturés

| Fichier | Rôle |
|---|---|
| `Campaign/CampaignCaptivity.cs` | Toute la règle : qui est capturé (`ChooseCaptives`, `Capture`), le temps qui passe (`Progress`), la mission (`PreparePlan`, `ApplyMission`), les textes |
| `Campaign/CampaignState.cs` | `captives` (liste des prisonniers), `SoldierStatus.Captured`, `SoldierRecord.IsInService` |
| `Campaign/CaptivePlanner.cs`, `Objectives/CaptiveObjective.cs` | Le prisonnier de la carte prend l'identité du soldat (`MissionPlan.captiveSoldierId`) |
| `Campaign/CampaignMissionBridge.cs` | Relève les soldats laissés à terre et pose grade et compétences sur le prisonnier |

- **`IsAlive` ou `IsInService` ?** `IsAlive` : pas mort. `IsInService` : pas mort **et** pas prisonnier. Pour compter les lits, les soldes ou l'effectif, utiliser `IsInService` ; pour envoyer un soldat en mission, `IsAvailable`.
- Même modèle que les autres événements de campagne : un objet de réglages créé par `CampaignSettings`, porté par `StoryRules.Captivity` (`null` = règle coupée).
- `MissionReport.capturedSoldierIds` contient d'abord tous les soldats laissés à terre ; `ChooseCaptives` garde les plus expérimentés et déplace les autres dans `deadSoldierIds`.

### Étape 64 : binômes

| Fichier | Rôle |
|---|---|
| `Campaign/CampaignBonds.cs` | Points de cohésion, formation et niveaux (`AddShared`), partenaire (`FindPartner`), textes ; réglages `BondRules` et `BondLevel` |
| `Skills/UnitBond.cs` | En mission, sur les deux soldats : effet actif quand ils sont proches, bonus quand l'un tombe |
| `Combat/ShotPrediction.cs` | Ajoute « Binôme » et « Binôme de la cible » aux modificateurs du tir |

- `CampaignState.bonds` garde une ligne par paire de soldats partis ensemble ; `paired` marque les vrais binômes.
- La campagne pose `UnitBond` (`CampaignMissionBridge.ApplyBond`), dans les deux sens. Hors campagne, personne n'en a.
- Rien à ajouter dans `MissionSnapshot` : le lien est recalculé d'après la partie, et le bonus « Pour … » est un `UnitBuffs`, déjà enregistré.

### Étape 65 : décisions

| Fichier | Rôle |
|---|---|
| `Campaign/CampaignDecisionData.cs` | Une situation et ses deux choix (`DecisionOption`, `DecisionEffects`), modifiable dans l'Inspector |
| `Campaign/CampaignDecisions.cs` | Quand elles arrivent (`Progress`), application du choix (`Choose`), textes écrits d'après les effets |
| `UI/FundingReportHud.cs` | Fenêtre des nouvelles : deux boutons à la place de CONTINUER quand une décision attend |
| `Editor/DecisionsBuilder.cs` | Crée les 14 fichiers de `Assets/Data/Decisions` s'ils manquent |

- Une décision est une nouvelle (`StoryNewsType.Decision`, `detail` = nom du fichier) : elle arrête le temps comme les autres. Le choix la remplace par `DecisionResult`.
- Les conséquences affichées sont calculées depuis les effets : le texte et les chiffres ne peuvent pas se contredire.
- **Ajouter une décision** : clic droit dans `Assets/Data/Decisions` > Create > Door to Heaven > Décision, puis l'ajouter à la liste « Decisions » de `CampaignSettings`. Une option au moins doit être gratuite (un test le vérifie).

### Étape 66 : moral

| Fichier | Rôle |
|---|---|
| `Combat/MoraleSettings.cs` | Réglages (`Assets/Data/Soldiers/MoraleSettings.asset`), communs aux deux camps |
| `Combat/MoraleRules.cs` | Chance d'être secoué et tirage (logique pure testée) |
| `Combat/UnitMorale.cs` | Sur chaque prefab de personnage : quand il tombe (`Health.Died`), prévient les siens ; point d'action perdu, malus de visée |
| `UI/MoraleMarkersView.cs` | Losange violet (base commune `UnitStatusMarkersView`) |

- Même machine à états que « assommé » (`StunState`) : l'état attend la prochaine phase de son camp, la subit, puis se termine.
- Le tirage est calculé d'après la graine de la carte, le tour et les noms (`MoraleRules.Roll`) : rien de plus à enregistrer, et recharger ne change pas le résultat. L'état lui-même est dans `UnitSnapshot` (`shakenPending`, `shakenActive`).
- Le grade vient de `UnitRank` (posé par `CampaignMissionBridge`) ; hors campagne, tous les soldats sont sans grade.

### Étape 67 : opérations ennemies

| Fichier | Rôle |
|---|---|
| `Campaign/CampaignOperations.cs` | Liste (`EnemyOperation`, `OperationRules`), état sauvegardé (`OperationState`), calendrier, mission qui l'empêche, textes |

- L'opération en cours est **copiée** dans la partie : chaque règle lit ses effets par `CampaignOperations.GetEffects(state)`, qui rend un objet sans effet quand rien n'est en cours. Aucune règle n'a besoin de connaître la liste.
- Où les effets sont lus : `MissionPlanner.CreateCampaignPlan` (ennemis), `CampaignFunding.ApplyMonth`, `CampaignStory.Progress`, `CampaignMedical.GetHealingSpeed`, `CampaignDiscovery.GetHoursPerAddress`, `CampaignProbe.Check`, `CampaignTrade.IsOpen`, `CampaignExpedition.GetRisk`.
- **Ajouter une opération** : une ligne de plus dans la liste « Enemy Operations » de `CampaignSettings`, avec un identifiant nouveau. Son texte d'effet est écrit d'après les chiffres.

### Étape 68 : planeur de la mort

| Fichier | Rôle |
|---|---|
| `AI/GliderRules.cs` | Réglages (`GliderSettings`, dans `EnemyForceData`) et règles pures testées : missions concernées, bande choisie, cases exposées, carré de chaque tir |
| `AI/GliderController.cs` | Sur « EnemyForces » : annonce, passage, sauvegarde. Joué par `EnemyTurnController` après les renforts |
| `AI/GliderView.cs` | Image : zone rouge (`CellAreaMesh`), planeur provisoire, tirs |

- Le calendrier est celui des renforts (`ReinforcementSchedule`), avec `Postpone()` quand personne n'est à découvert.
- Les dégâts passent par `GrenadeThrower.Strafe` : mêmes règles qu'une explosion (couvertures détruites, bouclier, armure), mais seulement sur les personnages choisis.
- La bande, le calendrier et l'état du tirage sont dans `MissionSnapshot.glider` : recharger une sauvegarde ne change pas la zone.

### Étape 69 : couvertures explosives

| Fichier | Rôle |
|---|---|
| `Combat/ExplosiveCover.cs` | Composant des prefabs concernés (dégâts, rayon, chance sur un tir raté) et recherche : sur une case, entre un tireur et sa cible |
| `Combat/GrenadeThrower.cs` | `Trigger` fait sauter une couverture, `Explode` enchaîne celles qu'elle touche, `PreviewChain` prévoit le tout sans rien détruire |
| `Combat/ShotController.cs` | Après un tir raté, tire au sort l'explosion de `ShotPrediction.TargetExplosive` |

- Une couverture ne se déclenche qu'une fois (`TryTrigger`) : deux fûts voisins ne se relancent pas sans fin.
- Le tirage utilise le hasard du combat, enregistré avec la mission : recharger redonne le même résultat. Un conteneur détruit est enregistré comme toute couverture détruite, et ne réexplose pas au chargement.
- `StructureKitData.GetProp(symbole, site, x, z, graine)` remplace une partie des caisses goa'uld : le plan des cartes n'a pas changé.

### Étape 71 : caches ennemies

| Fichier | Rôle |
|---|---|
| `Objectives/CacheRules.cs` | Règles pures (missions concernées, délais, contenu, textes) et réglages `CacheSettings`, gardés dans `EnemyForces.asset` |
| `Objectives/MissionCache.cs` | Un coffre : action « PRENDRE… » proposée par `InteractController`, losange qui tourne |
| `Objectives/CacheController.cs` | Compte des coffres : prise, évacuation au début du tour ennemi, matériaux rapportés, sauvegarde |

- `MapGenerator.PlaceCaches` choisit les cases en tout dernier, avec un tirage à part : les cartes existantes ne changent pas.
- Le prefab `CacheChest` n'a pas de boîte de collision : le scan de la grille ne le voit pas.
- `MissionReport.cacheNaquadah` et `cacheTrinium` sont séparés de la récolte de fin de mission, que `CampaignMaterials.Collect` annule après une défaite.

### Étape 72 : poste de sécurité et iris

| Fichier | Rôle |
|---|---|
| `Objectives/IrisConsole.cs` | Action FERMER L'IRIS, proposée pendant qu'une vague est annoncée |
| `AI/ReinforcementController.cs` | `CloseIris` annule la vague annoncée ; `IsIrisUsed` est enregistré avec la mission |
| `AI/ReinforcementRules.cs` | `ReinforcementSchedule.Block` garde l'horaire de la vague suivante |
| `Maps/StargateView.cs` | Disque de métal dans l'anneau, copie du vortex d'une autre matière |

- `MissionPlan.securityPost` est fixé au départ de la mission, comme le niveau de menace : détruire ou éteindre la salle ensuite ne change rien au combat.
- `BaseMapPlanner.GetConsoleCell` réserve la case de la console : aucun meuble ne s'y pose. Le prefab `IrisConsole` n'a pas de boîte de collision.
- `MissionController.Reevaluate` vérifie la fin de mission après un événement qui n'élimine personne.
- `ObjectiveHud.FitPanel` allonge le panneau d'objectif quand plusieurs avertissements s'ajoutent.

### Étape 73 : feuillages qui s'effacent

| Fichier | Rôle |
|---|---|
| `Maps/CanopyRules.cs` | Calcul sans scène : le segment caméra → personnage traverse-t-il le feuillage (un ellipsoïde) ? |
| `Maps/CanopyVisibilityController.cs` | Vingt fois par seconde, efface les feuillages gênants (`ShadowCastingMode.ShadowsOnly`, comme `RoofSection`) |

- Le feuillage d'un arbre est tout ce qui est affiché sans collider ; le tronc et les rochers en ont un. Un nouveau modèle d'arbre fonctionne donc sans réglage, s'il respecte cette règle.
- Il s'efface à 1,1 fois sa taille et revient à 1,3 fois : il ne clignote pas quand la caméra bouge à peine.
- `MissionMapBuilder.WatchCanopies` ajoute le contrôleur, sur toutes les cartes.

### Étape 74 : pistes

| Fichier | Rôle |
|---|---|
| `Campaign/TrailData.cs` | Une piste (fichier de `Assets/Data/Trails`) : étapes, récompense, texte de fin |
| `Campaign/CampaignTrails.cs` | Règles, état sauvegardé (`CampaignState.trail`), étape suivante, récompense et textes |
| `Editor/TrailsBuilder.cs` | Crée les six pistes et les ajoute aux réglages, seulement si la liste est vide |

- La récompense réutilise `DecisionEffects` et `CampaignDecisions.Apply` (étape 65) : un nouvel effet de décision marche aussi au bout d'une piste.
- L'état garde une copie du type de mission et de la menace de l'étape en cours : modifier un fichier pendant une campagne ne change que les étapes suivantes. Si le fichier disparaît, la piste se ferme sans erreur.
- `CampaignTrails.ApplyMission` est appelé en dernier au retour de mission : le rapport dit alors si elle appartenait à l'histoire, à une opération ou à un prisonnier.

### Étape 75 : chacun son poste

- `CampaignResearch.CountHelpers` compte les soldats disponibles de certaines classes ; `GetHelpPercent` donne le bonus d'une salle (une version pour les recherches, une dans `CampaignDiscovery` pour les super-ordinateurs).
- Classes réglées dans `CampaignSettings` (`addressHelperClasses`, `trainerClass`) ; le pourcentage et le maximum sont ceux du laboratoire.

### Étape 76 : sauvetages et sabotages plus jouables

- `Unit.IsWantedAlive` : vrai pour un prisonnier, même libéré. `EnemyDecisionMaker.ChooseTarget` place ces cibles après toutes les autres.
- `SabotageObjective` écoute `GrenadeThrower.Exploded` : toute explosion lancée par un personnage retire ses dégâts à `Toughness` ; à zéro, `BlowUp` fait la même chose que la charge. Une explosion sans auteur (planeur) est ignorée.
- Dégâts reçus gardés dans `ObjectiveSnapshot.blastDamage` (sauvegarde du combat).
- `GrenadeHud.AppendGenerator` ajoute la ligne du générateur dans l'aperçu de la grenade.
- Limite de tours : constantes de `MissionTypeRules`.

### Étape 77 : monter sur les toits

- `FloorViewRules.ShowsRoof` (sans scène) : toit ou intérieur, d'après la distance de chaque étage dans la zone accessible (`UnitMoveController.CurrentArea`).
- `RoofVisibilityController` applique ce choix au bâtiment survolé et expose `Hovered` et `HasFloorChoice` ; `FloorHintHud`, créé par `ObjectiveHud`, affiche le texte sous la souris.
- `GridLadder.TryPick` trouve l'échelle sous la souris par calcul (distance entre le rayon et l'échelle) : lui donner un collider gênerait le scan de la grille et les lignes de vue. `UnitMoveController` vise alors l'autre bout de l'échelle.
- `FloorPlayModeTests` pilote une vraie souris simulée (Input System) : survol, clic droit, Alt gauche.

### Étape 78 : murs et feuillages selon la caméra

| Script | Rôle |
|---|---|
| `Maps/WallCutRules.cs` | Calculs sans scène : le mur fait-il face à la caméra, le mur ou le bâtiment est-il devant ce point ? Réglages (pied de 35 cm, marges) |
| `Maps/WallSection.cs` | Sur chaque morceau de mur, fenêtre, porte ou poteau : `SetCut` masque le modèle (`ShadowsOnly`) et affiche un pied bas. Le collider ne bouge pas |
| `Maps/WallVisibilityController.cs` | Vingt fois par seconde, choisit les morceaux à abaisser |
| `Maps/ViewFocus.cs` | Ce que le joueur doit voir : l'escouade, les ennemis repérés, la case sous la souris. Partagé par les murs, les toits et les feuillages |

- `StructureBuilder` pose un `WallSection` sur chaque morceau en construisant le bâtiment (`MarkAsWall`). Les poteaux d'angle suivent leurs murs : ils s'abaissent quand tous le sont.
- Deux marges (0,9 m pour abaisser, 1,2 m pour relever) évitent qu'un mur clignote quand la caméra bouge un peu.
- Le pied n'est créé que la première fois qu'un mur s'abaisse. Rien n'est ajouté aux sauvegardes : c'est de l'affichage.
- `CanopyVisibilityController` utilise aussi les cases accessibles et le point visé par la caméra. `RoofVisibilityController.HidesSomeone` ouvre un bâtiment qui cache quelqu'un.
- Pas de scène à reconstruire : `MissionMapBuilder` ajoute le contrôleur au lancement.
- Tests : `WallCutTests` (EditMode), `WallCutPlayModeTests` et `CanopyPlayModeTests` (PlayMode).

### Étape 79 : approche discrète et embuscade

| Script | Rôle |
|---|---|
| `AI/ConcealmentRules.cs` | Règles sans scène : part de la vue des gardes au repos, `AlertCause` (vu, attaqué, appelé) |
| `AI/EnemyAwareness.cs` | `IsSquadConcealed` (aucun groupe en alerte), distance de repérage réduite, soldat aperçu au passage, `CollectNoticedCells` pour l'affichage |
| `AI/SquadConcealment.cs` | Embuscade : `IsAmbush(tireur, cible)`, lu par `ShotPrediction` et `ReactionFireController` ; événement `Broken` |
| `UI/ConcealmentHud.cs` | Mention sous le tour, annonce de la fin, avertissement sous la souris |
| `UI/DetectionZoneView.cs` | Yeux rouges sur les cases surveillées : un seul maillage, refait quand la zone accessible change |

- L'escouade est dissimulée tant qu'aucun groupe n'est en alerte : l'état se déduit de l'alerte, déjà sauvegardée. Rien de nouveau dans `MissionSnapshot`.
- `MissionMapBuilder.PrepareConcealment` active la règle, sauf en défense. Pas de scène à reconstruire.
- Tests : `ConcealmentTests` (EditMode), `ConcealmentPlayModeTests` (PlayMode).

### Étape 80 : capture et interrogatoire

| Script | Rôle |
|---|---|
| `Objectives/CaptureInteraction.cs` | Action de la touche 0, inscrite dans toutes les missions par `InteractController` ; événement `Captured` |
| `Units/Unit.cs` | `IsDetained`, `Captor` : hors du combat comme un éliminé, mais vivant (`Health.IsDead` reste faux) |
| `Campaign/CampaignMissionBridge.cs` | Qui est ramené (`CollectCapturedEnemies`) ; une capture compte comme un ennemi éliminé |
| `Campaign/CampaignInterrogation.cs` | Règles, cellules, durée, tirage du résultat, textes. Les gains passent par `CampaignDecisions.Apply`, comme pour les décisions et les pistes |

- Sauvegardes : `UnitSnapshot.detained` et `captor` en mission ; `CampaignState.enemyPrisoners` à la base. Les anciennes parties se chargent sans prisonnier.
- `StoryNewsType.Interrogation = 19`.
- Tests : `InterrogationTests` (EditMode), `CapturePlayModeTests` (PlayMode).

### Étape 81 : mission de capture

| Script | Rôle |
|---|---|
| `Objectives/LeaderObjective.cs` | Objectif de la mission : suit l'état du chef (capturé, éliminé, parti), son repère, son départ par les anneaux |
| `Objectives/CaptureInteraction.cs` | `SurrenderHealth` : la cible se rend à 2 PV ou moins, même debout |
| `Units/Unit.cs` | `IsPrimaryTarget` : posé par l'objectif au début de la mission |
| `Maps/MissionMapBuilder.cs` | `CreateLeaderObjective` : le chef est le premier du groupe 1, celui qui garde le site ; ce groupe reste à son poste |
| `Campaign/MissionRewards.cs` | Récompense vivant ou éliminé, d'après `MissionReport.leaderCaptured` |

- `MissionType.Capture = 6`, `OffCampaignMission.Capture = 7`.
- L'objectif n'enregistre que le départ du chef : la capture et l'élimination se lisent sur le personnage, déjà enregistré.
- Tests : `MissionTypeTests` (EditMode), `LeaderPlayModeTests` (PlayMode).

### Étape 82 : seconde arme

| Script | Rôle |
|---|---|
| `Combat/UnitSidearm.cs` | Les deux armes d'un soldat et les munitions de celle qui est rangée ; ajouté par `UnitClass` si le soldat a une arme de poing |
| `Combat/SidearmController.cs` | Touche X (`Tactical/SwapWeapon`) et règles ; ajouté à « Squad » par `MissionMapBuilder` |
| `UI/SidearmHud.cs` | Bouton au-dessus du panneau du soldat, créé par `TacticalHud` au lancement |
| `Combat/UnitAmmo.cs` | `IsReloadable` : faux quand la seconde arme est en main ; `GetMagazine` : chargeur d'une arme pour ce soldat |

- L'arme en main reste `Combatant.Weapon` : aucun autre système n'a eu à changer.
- Armurerie : `EquipmentSlot.Sidearm = 3`, `SoldierRecord.sidearmId`. `ArmoryRules.Fits` dit quel objet va dans quel emplacement, `CanBeEmpty` lequel peut rester vide.
- Sauvegarde en mission : `UnitSnapshot.sidearmInHand` et `stowedAmmo`.
- Tests : `SidearmTests` (EditMode), `SidearmPlayModeTests` (PlayMode).

### Étape 83 : alliances

| Script | Rôle |
|---|---|
| `Campaign/CampaignAlliances.cs` | Règles, points, paliers, aides et textes (logique pure) ; état dans `CampaignState.alliances` |
| `UI/AllianceHud.cs` | Fenêtre ALLIANCES et son bouton, créés au lancement par `BaseScreenView` |
| `UI/RuntimeUi.cs` | Boutons, panneaux et textes créés pendant le jeu, sans reconstruire la scène |
| `Combat/EmergencyBeam.cs` | Rayon des Asgard, ajouté à la mission si `MissionPlan.emergencyBeam` ; appelé par `UnitDowned` |

- `AllianceRules` est le même objet dans `StoryRules.Alliances` et `TechnologyRules.Alliances` : les bonus permanents passent par `CampaignResearch.AddEffect`, comme ceux de la recherche.
- `CampaignAlliances.PreparePlan` écrit les aides dans le plan de la mission (`guardsReported`, `allyName`, `emergencyBeam`). Il est rappelé au départ, car le plan d'une sonde peut dater de plusieurs jours.
- Guerrier : `MissionMapBuilder.CreateAlly`, objet « Ally » de l'escouade. `CampaignMissionBridge.CollectAllies` écrit son sort dans le rapport.
- Points donnés par une décision, une piste ou un interrogatoire : `DecisionEffects.tokra`, `freeJaffa`, `asgard`.
- Un soldat ramené par le rayon a `Unit.IsBeamedHome` : il ne compte pas comme rentré par la porte (`MissionStatus.Evacuated`). Sauvegardé dans `UnitSnapshot.beamedHome`.
- Tests : `AllianceTests` (EditMode), `AlliancePlayModeTests` (PlayMode).

### Étape 84 : abordage d'un ha'tak

| Script | Rôle |
|---|---|
| `Maps/ShipPlanner.cs` | Plan du vaisseau : salles, trois ponts centraux, portes tirées d'après la graine, objets |
| `Maps/InteriorDraft.cs` | Dessin d'un intérieur (salles, murs, passages, objets sans rien couper), partagé par `ShipPlanner` et `BaseMapPlanner` |
| `Campaign/CampaignShips.cs` | Arrivée et départ du vaisseau, récompense, textes (logique pure) ; état dans `CampaignState.ship` |

- La description de l'adresse choisit la carte, comme pour les planètes : une première phrase avec « vaisseau » donne l'environnement `ship` (`EnvironmentResolver`), donc `MissionPlan.IsInsideShip` et le site `SiteKind.GoauldShip`.
- `MapGenerator.Generate` remplace alors le relief, le site et les arbres par `BuildShip`. L'arrivée, les ennemis, l'objectif et les caches gardent le code des autres cartes.
- `MissionMapRules.ApplyStory` donne la taille du vaisseau (43 × 48) et rapproche les groupes d'ennemis (14 cases au lieu de 24).
- **Sans reconstruire la scène** : `Environment_Ship.asset` n'est pas dans la liste de la scène de mission. Il est trouvé par `Environment_Base.asset` (« Linked Environments »).
- La base et le vaisseau ont maintenant l'ambiance sonore de l'intérieur et des pas sur un sol dur (avant : les oiseaux de la forêt).
- Tests : `ShipTests` (EditMode, 120 vaisseaux vérifiés), `ShipPlayModeTests` (PlayMode).

### Étape 85 : Réplicateurs

- **`Maps/InfestationRules`** (logique pure) : groupes, copies et séries selon la menace et la taille de l'essaim. `IsInfested(description)` reconnaît le mot « réplicateur » dans la description d'une adresse, ce qui permet aussi de lancer une mission d'essai hors campagne.
- **`InfestationSettings`** : les deux fiches sont rangées dans `EnemyForces.asset`, que la scène connaît déjà. Aucune scène n'est à reconstruire.
- **`EnemyTypeData`** : `immuneToEnergy`, `swarm` (un coup par tour, point rendu), `blockBody` (corps de blocs). `WeaponData.IsEnergyWeapon` dit si une arme est absorbée, `ShotPrediction.IsAbsorbed` l'annonce, `ShotController` l'applique et émet `ShotChained` quand un point est rendu.
- **`EnemyAwareness.SetSharedMind`** : pensée commune. `ProcessCalls` renvoie `EnemyCalls.Swarm`, annoncé par `EnemyTurnController.SwarmAlertAnnounced`.
- **`ReinforcementController.SetSpawner(mother)`** : les séries apparaissent à côté de la Mère et s'arrêtent à sa destruction. Les copies sont des ennemis en réserve, comme les renforts par anneaux : la sauvegarde en cours de mission n'a rien de plus à retenir.
- **`Units/ReplicatorView`** : corps provisoire construit au lancement. L'objet du modèle humain est désactivé, et non ses rendus, car `UnitVisibility` les rallume.
- **`Campaign/CampaignReplicators`** : `ReplicatorThreat` (dans `CampaignState.replicators`), `ReplicatorRules`, puis `Progress` (temps qui passe) et `ApplyMission` (retour de mission). Nouvelles : `ReplicatorsFound = 22`, `ReplicatorsSpread = 23`.
- **Tests** : `ReplicatorTests` (EditMode), `ReplicatorPlayModeTests` (PlayMode).

### Étape 86 : fatigue des soldats

- **`SoldierRecord.fatigueHours`** : une seule valeur enregistrée, les heures de repos à prendre. Absente d'une ancienne sauvegarde, elle vaut 0.
- **`Campaign/CampaignFatigue`** (logique pure) : `Progress` (temps qui passe, appelé par `CampaignRules.AdvanceHours`), `ApplyMission` (retour de mission), `GetLevel` et les textes. `FatigueRules` est rangé dans `MedicalRules.Fatigue` : sans lui (anciens appels, tests), personne ne se fatigue.
- **`Units/UnitFatigue`** : composant posé en mission par `CampaignMissionBridge.ApplyFatigue`. Il ne change pas pendant le combat, il n'y a donc rien à ajouter à la sauvegarde de mission. `ShotPrediction` ajoute le malus à la liste affichée, `UnitMorale.GetChance` ajoute le risque d'être secoué.
- **Tests** : `FatigueTests` (EditMode), `FatiguePlayModeTests` (PlayMode).

### Étape 87 : tir volontaire sur les couvertures explosives

- **`Combat/ExplosiveTargeting`** : ajouté au lancement par `TargetingController`, dont il est une partie séparée. Il cherche les `ExplosiveCover` à portée et en vue (`CanHit` : trois points de départ comme `LineOfSight`, la couverture ne se cache pas elle-même), garde celle qui est choisie et prévoit son explosion avec `GrenadeThrower.PreviewChain`.
- **`TargetingController`** : `SelectExplosive` et l'événement `ExplosiveConfirmed`. Choisir un ennemi oublie le conteneur, et inversement.
- **`ShotController.FireAtCover`** : paie le tir (`TryPay`, commun avec `Fire`), émet `CoverShot` (traînée, son, animation du tireur), puis appelle `GrenadeThrower.Trigger`.
- **`UI/ExplosiveTargetView`** : cases éclairées, créé par `GrenadeTargetView` avec le même matériau. Aucune scène n'est à reconstruire.
- **Tests** : `ExplosivePlayModeTests.AimingAtAContainer_ShowsTheBlast_ThenBlowsItUp`.

### Étape 88 : répit après un désastre

- **`Campaign/CampaignRespite`** (logique pure) : `IsDisaster`, `ApplyMission`, `Progress` et `GetMissionLevel`, seul point d'entrée du niveau de menace d'une mission (`MissionPlanner.CreateCampaignPlan`). `CampaignThreat.GetLevel` reste la menace réelle : le grade des volontaires et des prisonniers en dépend.
- **`CampaignState.respiteLevels` et `respiteHours`** : absents d'une ancienne sauvegarde, ils valent 0.
- **`DifficultyLevel.respiteLevels`** : maximum par difficulté.
- **`SupportRules.EmergencyBudget`** : la nouvelle « Renfort du commandement » enregistre « grade|somme » dans `detail` ; l'ancien format (« grade » seul) est toujours lu.
- **Tests** : `RespiteTests` (EditMode).

### Étape 89 : l'Ashrak

- **`Combat/UnitCloak`** (et `CloakState`, logique pure) : camouflage allumé, tombé ou déréglé, et cible choisie (`Prey`). Ajouté par `UnitEnemyType.Apply` quand la fiche a `IsCloaked`. `UnitCloak.IsHidden` est le test à utiliser avant de montrer ou de viser un ennemi.
- **Qui le voit** : `SquadVision.Refresh` ajoute la règle des 4 cases (`IsCloakPierced`) à la vue ordinaire ; `TargetFinder` écarte les ennemis cachés ; `ReactionFireController` ignore un ennemi camouflé tant que personne ne le devine sur la case atteinte.
- **`EnemyAwareness`** : son groupe est un « chasseur » (`IsHunter`). Il ne donne jamais l'alerte et ne compte pas parmi les derniers ennemis ; il entre en chasse à la phase ennemie qui suit la première alerte (`EnemyCalls.Hunter`).
- **`AI/EnemyTurnController.Hunter`** : son tour (`PlayHunter`), à part de celui des autres ennemis de corps à corps. `HunterRules.ChooseStalkCell` choisit la case d'attente, hors de la zone où on le devine quand c'est possible.
- **`Maps/AshrakSpawn`** : un groupe de plus, en dernier, pour que les autres ennemis gardent leur place. La fiche vient d'`EnemyForces` (`FindSpecial`) : la scène de mission n'a pas besoin d'être reconstruite.
- **`Campaign/CampaignAshrak`** (logique pure) : `AshrakHunt` est sauvegardé dans `CampaignState.ashrak`. `PreparePlan` est appelé au départ par `SquadPreparationHud`, après le plan de la sonde, qui ne peut donc pas le révéler. `CampaignMissionBridge.CollectAshrak` remplit `MissionReport.ashrak`.
- **Sauvegarde en mission** : `UnitSnapshot.cloaked` et `cloakJammed`. La cible vient du plan (`ashrakTargetId`).
- **Tests** : `AshrakTests` (EditMode), `AshrakPlayModeTests` (mode Play).

### Étape 90 : objets posés (fumigène, leurre, balise)

- **`Combat/FieldDevice`** (logique pure) : `FieldDeviceKind`, `FieldDevice` (case, rayon, force, dernier tour) et `FieldDeviceRules` (malus de fumée, cases montrées, durée, textes).
- **`Combat/FieldDevices`** : la liste des objets en place, ajoutée à « Squad » par `GrenadeThrower.Awake` (pas de scène à reconstruire). `FieldDevices.Active` est lu par `ShotPrediction` (ligne « Fumée »), `SquadVision` (cases montrées par une balise) et le tour ennemi.
- **`GrenadeData.Deploys`** : un objet posé est une `GrenadeData` qui n'explose pas (`IsDevice`). Tout le reste (visée, portée, stock, atelier) est partagé avec les grenades. `GrenadeThrower.DeviceLanded` remplace `Exploded`, d'où l'absence d'alerte.
- **`AI/EnemyTurnController.Decoy`** : avant chaque décision, `ChooseDecoy` cherche le leurre le plus proche en vue et à portée ; `ShotController.FireAtDecoy` fait payer le tir. Les ennemis de corps à corps et l'Ashrak ont leur propre tour et ne passent pas par là.
- **Affichage** : `UI/FieldDeviceView` (créé par `GrenadeEffectView`) et `UI/FieldDeviceLabels` (créé par `ObjectiveHud`).
- **Sauvegarde en mission** : `MissionSnapshot.devices`.
- **Tests** : `FieldDeviceTests` (EditMode), `FieldDevicePlayModeTests` et `CombatSavePlayModeTests` (mode Play).

### Étape 91 : le gène des Anciens

- **`Campaign/CampaignAncients`** (logique pure) : test des soldats (`Progress`, appelé après la recherche et l'arrivée des recrues), éveil (`Check`, `TryAwaken`), niveaux (`GetLevel`, `CollectModifiers`), textes. Réglages : `AncientRules`, créés par `CampaignSettings` et rangés dans `StoryRules.Ancients`.
- **Sauvegarde** : `SoldierRecord.gene`, `ancientPower` (nom du fichier de la compétence), `ancientMissions`, `awakening` ; `CampaignState.ancientGeneFound`. L'éveil réutilise les soins (`SoldierStatus.Wounded` et `woundPoints`), `awakening` ne change que le texte.
- **Recherche** : nouvel effet `ResearchEffectType.AncientGene`, qui met `CampaignBonuses.ancientGene` au-dessus de 0.
- **En mission** : troisième emplacement `UnitSkills.AncientSlot`, rempli par `CampaignMissionBridge`. Les niveaux sont des `SkillModifier` ordinaires (`UnitPerks`). Trois nouveaux `SkillKind` ; l'Onde de force passe par la visée (`AimPurpose.AncientWave`, avec sa propre portée), les deux autres par le choix d'un allié.
- **`UnitEnergyShield.GetOrAdd` et `Charge`** : un soldat peut recevoir un bouclier pendant la mission. L'événement `Added` prévient `ShieldMarkersView` ; `UnitSnapshot.shieldMax` le remet à la reprise d'une mission.
- **Interface** : `SoldierSheetHud.Ancients` (partie de la fiche), bouton de `SkillHud` créé au lancement, `ActionBarFit` (la barre d'actions tient entre ses deux voisins). Aucune scène à reconstruire.
- **Essai hors campagne** : case « Off Campaign Ancients » de `MissionMapBuilder`.
- **Tests** : `AncientTests` (EditMode), `AncientPlayModeTests` (mode Play).

### Étape 92 : préparation rapide de l'équipe

- **`Campaign/CampaignSquadSetup`** (logique pure) : `GetHelp` et `Apply` (compléter ou relever), `HasBetterGear` et `EquipBest` (équipement), textes.
- **`ArmoryOffer.Power`** : valeur qui classe deux armes de la même catégorie ou deux armures, calculée par `ArmoryCatalog` ; 0 pour ce qui ne se compare pas. `CampaignArmory.Exchange` : deux soldats échangent un objet.
- **`UI/SquadPreparationHud.Quick`** : partie de la fenêtre qui crée les deux boutons au lancement (copies d'ANNULER). Aucune scène à reconstruire.
- **Tests** : `SquadSetupTests` (EditMode), `SquadSetupPlayModeTests` (mode Play).

### Étape 93 : météo et conditions de mission

- **`Maps/MissionConditionRules`** (logique pure) : `Draw` (tirage d'après la graine), `IsPossible`, effets (`GetVisionFactor`, `GetNoticeFactor`, `GetMovementBonus`, `GetThrowBonus`, `GetShotPenalty`, `CutsTransmissions`, `GetCacheFactor`), `Apply` (garnison et caisses en plus, avant la génération de la carte ; la sonde fait le même calcul), textes. `MissionCondition` est sauvegardé : ne jamais changer ses nombres.
- **`MissionPlan.condition`**, tirée par `MissionPlanner.CreateCampaignPlan` ; `MissionReport.condition` et `conditionMoney` pour la prime.
- **`Maps/MissionConditions`** : la condition de la scène en cours, posée par `MissionMapBuilder` avant les personnages. `UnitMovement`, `GrenadeRules` et `ShotPrediction` la lisent.
- **`Maps/WeatherView`** : particules et bruit de pluie créés par le code ; `MapLightingController.ApplyWeather` : brume et lumière.
- **Essai hors campagne** : `Off Campaign Condition` de `MissionMapBuilder` (ignorée si elle est impossible sur la carte).
- **Tests** : `MissionConditionTests` (EditMode), `MissionConditionPlayModeTests` (mode Play).

### Étape 94 : canon de défense et piratage

- **`Maps/CannonRules`** (logique pure) : `Draw` (0, 1 ou 2 d'après la graine), `IsPossible`, `Apply` (un canon remplace le dernier garde du groupe le plus nombreux ; groupe à part, comportement « poste »). La sonde fait le même calcul. **`Combat/HackRules`** : portée et chances.
- **`MapGenerator.ChooseCannonCells`** : dehors, près du site, là où les cases libres autour se touchent toutes (`CountOpenNeighbors`) : un canon ne coupe jamais un passage.
- **`EnemyTypeData.IsStationary`** → `UnitMovement.IsFixed` (déplacement 0) et `CannonView`. Fiche rangée dans `EnemyForces.asset` (`FindSpecial`), comme l'Ashrak : la scène n'a pas à être reconstruite.
- **`Objectives/CannonInteraction`** : deux actions inscrites, au contact (priorité 6) et à distance (priorité 95, seulement quand rien d'autre n'est possible). Le tirage vient de `ShotController.RollPercent`, donc de la suite sauvegardée.
- **`Unit.Hack`** : comme un capturé (`IsDetained`, `IsEliminated`), mais il garde sa case et reste debout (`IsHacked`). `EnemyTurnController.Cannon` le fait tirer au début de la phase ennemie. `UnitSnapshot.hacked` le remet à la reprise d'une mission.
- **`Units/BlockBodyView`** : base commune des corps provisoires faits de blocs (`ReplicatorView`, `CannonView`) : création, matériau, chute en morceaux.
- **Essai hors campagne** : `Off Campaign Cannons` de `MissionMapBuilder`.
- **Tests** : `CannonTests` (EditMode), `CannonPlayModeTests` (mode Play).

### Étape 95 : liste « À FAIRE » de la base

- **`Campaign/CampaignAgenda`** (logique pure) : `Collect` remplit une liste d'`AgendaItem` (texte, fenêtre `AgendaTarget`, urgence, adresse). Il réutilise les vérifications de chaque système (`CampaignResearch.Check`, `CampaignWorkshop.Check`, `CampaignRecruitment.CheckRecruit`, `CampaignAncients.Check`…) : une ligne affichée est toujours réalisable.
- **`UI/AgendaHud`** : créé au lancement par `BaseScreenView` (pas de scène à reconstruire), rafraîchi avec le reste de l'écran. Il ne connaît pas les fenêtres : `BaseScreenView.OpenAgendaItem` ouvre la bonne. Pour ajouter une ligne : une méthode dans `CampaignAgenda`, et au besoin une valeur d'`AgendaTarget`.
- **Tests** : `AgendaTests` (EditMode), `AgendaPlayModeTests` (mode Play).

### Étape 96 : séquelles

- **`Campaign/CampaignTrauma`** (logique pure) : `GetChance`, `ApplyMission` (appelé par `CampaignRules.ApplyMissionResult`, juste avant la fatigue de la mission), `Check` / `TryTreat`, `OnHealed` (appelé par `CampaignMedical.Progress` à la sortie de l'infirmerie). Réglages `TraumaRules`, rangés dans `MedicalRules.Trauma`.
- **`Units/UnitTrauma`** : `SoldierTrauma` (numéros sauvegardés), `TraumaEffects` (noms, effets et valeurs, au même endroit pour la base et le combat) et le composant posé par `CampaignMissionBridge`. Lu par `ShotPrediction` (visée), `UnitMovement.MovementRange` et `UnitMorale`.
- **Sauvegarde** : `SoldierRecord.trauma`, `treating`, `hardened`. Une ancienne sauvegarde n'en a aucune : rien à convertir. En mission, le composant est reposé d'après la campagne, il n'y a rien dans `MissionSnapshot`.
- **Fiche** : `SoldierSheetHud.Treatment` crée le bouton à la première ouverture.
- **Tests** : `TraumaTests` (EditMode), `TraumaPlayModeTests` (mode Play).

### Étape 97 : anneaux de transport

- **`Maps/RingPadRules`** (logique pure) : `Draw` (d'après la graine), `TryChoose` (deux centres : neuf cases plates, sans mur ni toit, accessibles à pied), `GetDestination`.
- **`Maps/TransportRings`** : créé par `MissionMapBuilder.CreateRings`, il choisit ses places dans `Start`, quand la grille a lu le terrain ; la génération de la carte ne change pas. C'est aussi une `IMissionInteraction` (priorité 90).
- **`Unit.Transport`** : libère toutes les cases avant d'occuper les nouvelles, pour que des personnages puissent prendre la place les uns des autres.
- **`TransportRingsView`** : la vue des renforts sert aussi aux plateformes (`CreateTwin`, `ShowPad`, `PlayTransport`). **`UI/RingPadLabels`** : le texte au-dessus.
- **Sauvegarde en mission** : `MissionSnapshot.rings` (places et tour où ils seront prêts). Une photo d'avant l'étape 97 n'en contient pas.
- **Essai hors campagne** : `Off Campaign Rings` de `MissionMapBuilder`.
- **Tests** : `RingPadTests` (EditMode), `RingPadPlayModeTests` (mode Play).

### Étape 98 : directives du mois

- **`Campaign/CampaignDirectives`** (logique pure) : `Progress` au changement de mois (après `CampaignFunding.ProcessMonths`, pour que la directive du mois écoulé compte dans le bilan), `Choose`, `GetValue`.
- **Chaque système demande sa valeur** au moment de son calcul, avec `CampaignDirectives.GetValue(state, type)` : recherche, atelier, soins, expérience, financement, adresses, matériaux, fatigue, invasion, prix des recrues (`CampaignRecruitment.GetCost`). Rien n'est recopié dans `CampaignBonuses`, donc rien n'est à annuler à la fin du mois.
- **`CampaignState.directives`** : la directive en vigueur, sa valeur (retenue au moment du choix), les propositions. Une sauvegarde d'avant l'étape 98 reçoit son premier choix au bilan suivant.
- **`UI/DirectiveHud`** : créée au lancement par `BaseScreenView`, ouverte par `FundingReportHud.Closed` ou par la liste À FAIRE. `RuntimeUi.PlaceAtBottom` : bouton placé au bas de sa fenêtre, commun avec `AllianceHud`.
- **Tests** : `DirectiveTests` (EditMode), `DirectivePlayModeTests` (mode Play).

### Étape 99 : abattre le planeur

- **`GliderController.FireAtGlider`** : appelé par `GliderView.PlayPass` juste avant le premier tir du planeur ; chaque soldat retenu par `CanFireAtGlider` tire avec `ShotController.FireAtFlyer` (munition, tirage et dégâts habituels, sans cible `Unit`). S'il répond vrai, `PlayPass` joue la chute et ne mitraille rien.
- **`GliderRules`** (logique pure) : `GetHull`, `GetHitChance`, `GetDistance`.
- **Événements** : `FiredUpon` (dégâts de la salve, coque restante) pour l'annonce, `Crashed` pour le son.
- **Sauvegarde en mission** : `GliderSnapshot.hullDamage` et `shotDown`. **Rapport** : `MissionReport.gliderWreck`, matériaux ajoutés à ceux des ennemis par `CampaignMissionBridge.CollectWreck`.
- **Tests** : `GliderTests` (EditMode), `GliderPlayModeTests.Watchers_ShootItDown_BeforeItFires` (mode Play).

### Étape 100 : pièces d'armes

- **`Combat/WeaponModuleData`** (`ItemData`) : un effet (`ModuleEffect`) et une force. Six fichiers `Assets/Data/Items/Module_….asset`, déclarés dans `ArmoryCatalog.asset`.
- **Campagne** : emplacement `EquipmentSlot.Module` et `SoldierRecord.moduleId` ; `CampaignArmory` s'en occupe comme des autres objets. `Campaign/CampaignModules` (logique pure) calcule la chance d'en trouver une et la tire selon la graine de la mission ; `CampaignMissionBridge.CollectModule` l'ajoute au rapport.
- **Mission** : `Units/UnitWeaponModule`, posé sur le soldat par `CampaignMissionBridge.ApplyEquipment`. `ShotPrediction` lui demande la précision et le critique, `ShotController.Fire` l'éraflure, le tir gratuit et l'élimination, `ReloadController` les rechargements gratuits.
- **Sans pièce, aucun tirage de plus** : la suite des tirages d'une mission ne change pas.
- **Sauvegarde en mission** : `UnitSnapshot.moduleUses` (rechargements gratuits déjà faits).
- **Tests** : `ModuleTests` (EditMode), `ModulePlayModeTests` (mode Play).

### Étape 101 : trajet sous surveillance

- **`ReactionFireController.CollectThreats`** : pour un soldat et un trajet, au plus un `ReactionThreat` par ennemi visible en vigilance (tireur, première case surveillée, chance de toucher). La condition `WouldReact` est la même que celle du vrai tir : l'avertissement et la règle ne peuvent pas se contredire.
- **`UI/ReactionWarningHud`** (créé par `ObjectiveHud`) : texte et losanges, refaits seulement quand le trajet proposé change (`UnitMoveController.PreviewChanged`).
- **Tests** : `ReactionWarningPlayModeTests`, à la souris simulée. Les outils de souris de `FloorPlayModeTests` sont maintenant dans `PointerPlayModeTestBase`, pour les deux.

### Étape 102 : l'ennemi vise les conteneurs explosifs

- **`EnemyTurnController.Explosive.cs`** : `TryChooseExplosive` prévoit l'explosion de chaque couverture à portée (`GrenadeThrower.PreviewChain`, `ExplosiveTargeting.CanHit`) et choisit avec la même règle pure que la grenade (`EnemyDecisionMaker.ChooseGrenadeTarget`). `ShootExplosive` joue l'annonce, les tirs de réaction, puis `ShotController.FireAtCover`.
- Le tirage de `Explosive Shot Chance` n'a lieu que si un conteneur est intéressant : ailleurs, la suite des tirages ne change pas.
- **Tests** : `ExplosivePlayModeTests.AnEnemy_ShootsTheContainer_NextToSoldiers_OnceATurn`.

### Étape 103 : guetteur sur un toit

- **`Maps/LookoutRules`** (logique pure) : `Draw` décide au départ de la mission (`MissionPlan.lookout`, suite de tirages à part), `TryPlace` choisit le garde et la case une fois la carte générée. `MapLayout.EnemyStart` a un étage (`Level`).
- **`MissionMapBuilder`** pose l'ennemi à la hauteur du toit ; la grille trouve son étage toute seule (`TacticalGrid.WorldToGrid`). Sa case de poste (`EnemyGroupMember`) est sur le toit : l'IA l'y garde comme un autre poste.
- **Tests** : `LookoutTests` (EditMode), `LookoutPlayModeTests` (mode Play).

### Étape 104 : confort en combat

- **`UI/TurnFlowHud`** (créé par `TacticalHud`) : surveille les points du soldat choisi, passe au suivant (`UnitSelectionController.SelectNextReady`), change le bouton FIN DE TOUR et filtre la demande de fin de tour du joueur (`RequestEndTurn`). `TurnManager.EndTurn` n'est pas modifié : les tests et l'IA l'appellent comme avant.
- **Options** : `autoNextSoldier`, `warnIdleSoldier`, `autoEndTurn` dans `GameOptions`, affichées par `OptionCatalog`.
- **Tests** : `TurnFlowPlayModeTests`. Les autres tests de mission coupent le passage automatique pour choisir leurs soldats eux-mêmes.

### Étape 105 : évacuation d'un village

- **`MissionType.Evacuation`** (7), proposée par `CampaignDistress` (`DistressCall.raid`). `MissionTypeRules.IsVillageCall` regroupe défense et évacuation pour les règles communes (alliances, invasion, pas de cache ni de canon).
- **`Objectives/EvacuationRules`** : nombres et rythme, logique pure. **`EvacuationObjective`** : habitants, sauvetage (`UnitMovement.CellReached`), explosions (`GrenadeThrower.Exploded`), réussite et échec, sauvegarde (`ObjectiveSnapshot.villagers`).
- **`Objectives/Villager`** : un habitant occupe sa case (`IGridOccupant`) sans être un `Unit` : ni points de vie, ni tour de jeu, ni place dans l'équipe.
- **`MapGenerator.PlaceVillagers`** : cases tirées avec leur propre suite, la carte ne change pas.
- **`AI/EnemyTurnController.Raid`** : avant les patrouilles, l'ennemi le plus proche d'un habitant va le chercher. Il partage la marche vers un but avec l'assaut du générateur (`TryAdvanceAlong`).
- **`UI/VillagerLabels`** : un repère par habitant.
- **Tests** : `EvacuationTests` (EditMode), `EvacuationPlayModeTests` (mode Play).

### Étape 106 : M.A.L.P. armé

- **`Campaign/CampaignVehicles`** : logique pure (construit, emmené, en réparation, perdu) et textes. État dans `CampaignState.vehicle`, règles dans `StoryRules.Vehicle`.
- **`WorkshopRecipe.vehicle`** : une fabrication peut produire un véhicule (`SoldierClassData`), qui va au garage et non à l'armurerie. `ProductionCheck.AlreadyOwned` empêche d'en faire deux.
- **`MissionPlan.vehicle`**, décidé au départ ; `MissionMapBuilder.CreateVehicle` le crée comme le guerrier allié, à partir du prefab du soldat.
- **`Units/UnitVehicle`** : transforme ce personnage (`Unit.IsVehicle`), compte les réparations. **`RepairInteraction`** : la touche 0 du Scientifique.
- **`Unit.IsVehicle`** est lu là où une machine diffère d'un soldat : couverture, abri, corps à corps, secours, moral, étourdissement, soins, décompte des soldats, rayon des Asgard. `IMissionInteraction.AllowsVehicle` : faux par défaut, vrai seulement pour passer la porte.
- **`IGridOccupant.OccupantCover`** : ce qui occupe une case peut protéger ses voisines ; `CoverEvaluator` le lit, donc le tir, l'ennemi et les boucliers affichés suivent.
- **`GridPathfinder`**, paramètre `groundOnly` : sans les échelles.
- **`Units/MalpView`** : corps de blocs provisoire (`BlockBodyView`).
- **Tests** : `VehicleTests` (EditMode), `VehiclePlayModeTests` (mode Play).

### Étape 107 : percées et inspirations

- **`Campaign/CampaignInsights`** : logique pure (tirage à la fin d'une recherche, délais, travail offert, textes). État dans `CampaignState.insights`, règles dans `TechnologyRules.Insights`.
- **`ResearchData.IsBreakthrough`** : projet caché (`ResearchCheck.Hidden`) tant qu'il n'est pas proposé. Le reste (prix, durée, effets) est celui d'une recherche ordinaire.
- Une inspiration remplit d'avance la moitié de `ResearchProgress.points` au lancement : rien d'autre à changer dans l'avancement.
- Le tirage vient d'une graine faite du jour, des missions et du projet : recharger ne change rien.
- **Tests** : `InsightTests` (EditMode).

### Étape 108 : spécialistes civils

- **`Campaign/CampaignStaff`** : logique pure (postes, arrivées, textes). Le nombre est dans `CampaignState.staff`, le poste dans `BaseRoomRecord.specialist` ; les spécialistes libres se déduisent des deux.
- **`StaffRules`** est créé une fois par `CampaignSettings` et partagé par `TechnologyRules`, `DiscoveryRules`, `MedicalRules` et `StoryRules`.
- Vitesse : `CampaignResearch.GetStaffRate` (recherche, entraînement, atelier) ; ailleurs, `CampaignStaff.GetExtraHours` compte les heures gagnées depuis le début de la campagne, si bien qu'avancer heure par heure ou d'un coup donne le même résultat.
- Générateur : `CampaignResearch.RefreshGenerators(state, rules)`.
- **`UI/RoomStaffHud`** : bouton créé au lancement par `RoomDetailsHud`. Après un clic, `BaseConstructionController.ApplyRoomChange` sauvegarde et reconstruit la base, puis la salle est sélectionnée à nouveau.
- **Tests** : `StaffTests` (EditMode), `StaffPlayModeTests` (PlayMode).

### Étape 109 : derniers ennemis et villageois

- **`EnemyAwareness.SearchLostSquad`** (appelé à la fin de `ProcessCalls`) : compte les phases sans trace de chaque groupe (`LostTurns`), puis lui redonne la position de l'escouade. `IsSearching` le libère de son poste. Les deux sont sauvegardés dans `GroupSnapshot`.
- `EnemyTurnController.HuntAnnounced` → `EnemyActionAnnouncer`.
- **`EvacuationObjective.FormatBlastWarning`** : utilisé par `GrenadeHud` et `TargetingHud`.
- **`TargetFinder.CanSeeFrom`** et **`MeleeRules.CanReach`** : deux cases reliées par une échelle (`TacticalGrid.AreLinked`) se voient et s'atteignent. Test dans `StructureTests`.

### Étape 110 : caméra d'action

- **`CameraSystem/ActionCameraRules`** : logique pure (quel tir montrer, où placer la caméra ; la visibilité est donnée par une fonction).
- **`CameraController.BeginShot` / `EndShot`** : le plan remplace la vue tactique, qui continue d'être calculée ; le retour est un fondu entre les deux.
- **`UI/ActionCameraHud`**, créé par `TacticalHud` : écoute `ShotController.ShotResolved`, cache l'interface (un `CanvasGroup` par panneau), coupe l'affichage des repères au sol et des barres de vie (`Renderer.forceRenderingOff`, sans toucher à `enabled`) et pose un cadre transparent qui arrête les clics (`UiPointerGuard`).
- `GameOptions.actionCamera` ; les tests la coupent (`MissionPlayModeTestBase`).
- **Tests** : `ActionCameraTests` (EditMode), `ActionCameraPlayModeTests` (PlayMode).

### Étape 111 : bilan de fin de campagne

- **`Campaign/CampaignEpilogue`** : logique pure, trois textes relus dans `missionLog`, les dossiers des soldats, les binômes et `defeatedEnemies`. Rien de nouveau n'est sauvegardé, sauf `MissionLogEntry.villagersSaved`.
- **`UI/CampaignEpilogueHud`** : fenêtre et bouton créés par `FundingReportHud` la première fois qu'une campagne terminée est montrée.
- **Tests** : `EpilogueTests` (EditMode), fin de `StoryPlayModeTests` (PlayMode).

### Étape 112 : infiltré goa'uld

- **`Objectives/InfiltrationRules`** : règles pures (niveau, tirage, portée du symbiote, numéro de groupe à partir de 900). Le nombre d'infiltrés est tiré au départ dans `MissionPlan.infiltrators`.
- **`EvacuationObjective`** : l'ennemi est créé au lancement mais gardé inactif ; `Unmask` le pose sur la case du villageois, `SenseFrom` le signale. L'objectif enregistre les infiltrés et les suspects (`ObjectiveSnapshot`), donc la sauvegarde en mission ne change rien.
- **`EnemyTypeData.regeneration`** : points de vie rendus à chaque tour ennemi, utilisable par d'autres types.
- **`EnemyForceData.infiltrator` / `FindSpecial`** : types posés à part, hors du tirage normal.
- **Tests** : `EvacuationTests` (règles), `EvacuationPlayModeTests` (approche, symbiote, sauvegarde).

### Étape 113 : options avancées

- **`Campaign/CampaignOptions`** : `CampaignOption` (drapeaux sauvegardés, prochaine valeur 64) et `CampaignOptionRules` (textes et calculs purs).
- **Chemin** : fenêtre → `CampaignRules.CreateNew(…, options)` → `CampaignState.options` → `MissionPlan.options` → `MissionConditions.Options`, lu en combat par `UnitClass`, `UnitEnemyType`, `Health.GetWoundAimPenalty` et `UnitDowned`. Hors campagne : aucune option.
- **`Campaign/CampaignTalents`** : qualités d'un soldat (`SoldierTalent`), tirées une fois et ajoutées à ses effets permanents comme une compétence.
- **`CampaignSettings.StoryRules`** : recréées quand la difficulté ou les options de la campagne changent.
- **`UI/CampaignOptionsWindow`** : fenêtre créée au démarrage du menu principal, sans reconstruire la scène.
- **Tests** : `CampaignOptionTests` (EditMode), `CampaignOptionPlayModeTests` (PlayMode).

### Étape 114 : points de tactique

- **`Combat/TacticalFeats`** : composant créé par `MissionMapBuilder` ; il écoute `ShotController.TargetEliminated` (nouvel événement, avec la prévision du tir) et `MeleeController.Struck`. `FeatRules` (logique pure) lit les faits d'armes dans la prévision : libellés « embuscade » et « hauteur », cible flanquée.
- **`Campaign/CampaignTactics`** : points au retour de mission, prix, conditions et achat. Les compétences achetées sont dans `SoldierRecord.extraSkills`, à part de `skills` : le nombre de choix de promotion n'en dépend pas.
- **`CampaignProgression.Knows` / `GetNodeState`** : compétences choisies ou apprises.
- **`UI/SoldierSheetHud.Tactics`** : cases vertes, bouton APPRENDRE.
- **Sauvegarde** : `CampaignState.tacticsPoints`, `MissionSnapshot.feats`, `MissionReport.feats`.
- **Tests** : `TacticsTests` (EditMode), `TacticsPlayModeTests` (PlayMode).

### Étape 115 : sarcophage

- **`Campaign/CampaignSarcophagus`** : logique pure (découverte, conditions, usage, risque, textes). État : `CampaignState.sarcophagus`, `SoldierRecord.sarcophagusUses`. Règles : `SarcophagusRules`, dans `MedicalRules`.
- **`SoldierTrauma.Addiction`** (5) : séquelle à part, jamais tirée après une mission (`TraumaEffects.Count` reste à 4).
- **`UI/SoldierSheetHud.Sarcophagus`** : bouton de la fiche.
- **Nouvelle** `StoryNewsType.Sarcophagus` (29).
- **Tests** : `SarcophagusTests` (EditMode), `SarcophagusPlayModeTests` (PlayMode).

### Étape 116 : fiches des ennemis

- **`Units/EnemyAdvice`** : conseils par type, dans le code comme les astuces ; un test vérifie que chaque type en a un.
- **`Campaign/CampaignArchives`** : logique pure (types connus, fiches lues, recherche liée, textes). État : `CampaignState.readArchives`.
- **`UI/StoryHud.Archives`** : onglets créés à la première ouverture. Le BILAN est `CampaignEpilogueHud.CreateWindow`.
- **`EnemyForceData.Find` et `GetAllTypes`** : toutes les fiches d'ennemis, groupes et spéciaux.
- **`RuntimeUi.MakeWindowsOpaque`** : appelé par `BaseScreenView` au démarrage.
- **Tests** : `CampaignArchivesTests` (EditMode), `ArchivesPlayModeTests` (PlayMode).

### Étape 117 : outils d'essai (provisoires)

- **`Campaign/Testing/TestMission`** : choix de la prochaine mission, appliqués au plan dans `SquadPreparationHud.Launch`. Ni sauvegardés, ni gardés d'une mission à l'autre.
- **`Campaign/Testing/CampaignTestTools`** : liste des actions (libellé, effet, heures à passer).
- **`UI/Testing/TestToolsHud`** et **`MissionTestHud`** : la fenêtre de la base, et les boutons du menu pause.
- **`BaseClock.Skip`** : passe des heures tout de suite, avec les mêmes annonces que l'horloge.
- **Pour les retirer** : supprimer les dossiers `Testing` et leurs tests (`TestToolsTests`, `TestToolsPlayModeTests`), puis les lignes marquées « OUTIL DE TEST (étape 117) » dans `BaseScreenView`, `SquadPreparationHud`, `PauseMenuHud` et `BaseClock`.

### Étape 118 : voile de l'Ashrak

- **`Combat/UnitVeil`** : ajouté au soldat quand il allume son voile. `UnitVeil.Hides(soldat, case de l'ennemi)` est la seule question posée par le reste du code : `TargetFinder.CanSee`, `EnemyAwareness` (alerte, dernières cases connues, yeux rouges), `ReactionFireController`, `EnemyTurnController` (choix de case et grenade), `GliderController`. Il s'éteint tout seul en écoutant les tirs, le corps à corps, les compétences, les blessures et les tours.
- **L'objet** est une `GrenadeData` de type `FieldDeviceKind.Veil` (4) : `IsWorn` (utilisé sur soi, sans visée) et `IsReusable` (pas consommé). `GrenadeThrower.TryRaiseVeil` dépense le point et l'usage. Fichier : `Assets/Data/Items/Device_Veil.asset`.
- **Obtention** : `CampaignAshrak.ApplyMission` l'ajoute au stock (`AshrakRules.VeilItemId`), `MissionReport.ashrakVeil` pour le rapport.
- **Sauvegarde** : `UnitSnapshot.veilLastTurn`.
- **`UI/VeilView`** : silhouette et étiquette, provisoires.
- **Tests** : `VeilTests` (EditMode), `VeilPlayModeTests` (PlayMode).

### Étape 119 : prêtre goa'uld et Nish'ta

- **Présence** : `Maps/PriestRules` (tirage à part, `MissionPlan.priest`), appelé après `CannonRules` par la carte et par la sonde. Il remplace un membre d'un groupe : `EnemyForceData.FindSpecial("pretre")`.
- **La compétence** : `SkillKind.Nishta` (15), choisie dans `EnemySkillController.TryChoose` avant les autres. Règles pures dans `Combat/NishtaRules` (qui, quelle chance). Le hasard est celui du tour ennemi, enregistré avec la mission.
- **L'état** : `Combat/UnitNishta`, ajouté au soldat la première fois, et `Unit.IsControlled`. `TargetFinder.IsInPlay` est faux pour un soldat contrôlé : tout le code l'ignore sans autre changement (sélection, visée, vue de l'escouade, compétences). `TargetFinder.IsExposed` reste vrai : les explosions le blessent. `MissionController` le compte toujours sur le terrain.
- **Son tour** : `AI/EnemyTurnController.Puppets`, au début du tour ennemi, après les canons piratés.
- **Le libérer** : `Objectives/NishtaInteraction` (touche 0), inscrite dans toutes les missions.
- **Affichage** : `UI/NishtaView` (étiquette), vignette « NISH'TA », annonces, fiche F1, conseil `mission.nishta`.
- **Sauvegarde** : `UnitSnapshot.nishtaLastTurn`, `nishtaPriest`, `nishtaRecovered`.
- **Tests** : `NishtaTests` (EditMode), `NishtaPlayModeTests` et `CombatSavePlayModeTests` (PlayMode).

### Étape 120 : munitions spéciales, protections et trousse de secours

- **Quatre accessoires** (`GearData`, `Assets/Data/Items/Gear_…`) : seulement des données, avec quatre nouveaux effets permanents dans `PerkType` : `ArmorShred` (17, lu par `ShotController`), `MachineDamage` (18, lu par `ShotPrediction`), `ClearMind` (19, lu par `NishtaRules` et `UnitMorale`), `StunProof` (20, lu par `UnitStun.IsImmune`). `UnitStun.IsImmuneByNature` ne compte que les super-soldats et les machines.
- **La trousse** : un `GrenadeData` de type `FieldDeviceKind.Medkit` (5). `IsInstant` : elle sert sans viser, comme le voile ; `IsReusable` : elle revient à l'armurerie. Règles dans `Combat/MedkitRules` (qui soigner, combien), action dans `GrenadeThrower.TryTreat`, événement `Treated` pour le texte et le son.
- **Bouton** : `GrenadeHud.FormatButtonLabel` reçoit le nom du soldat que la trousse soignerait (`GrenadeController.Patient`).
- **Fiche F1** : `UnitPerks.Gear`, rempli par `CampaignMissionBridge`.
- **Atelier** : quatre recettes (`Assets/Data/Workshop`), créées aussi par `WorkshopBuilder`.
- **Tests** : `SpecialGearTests` (EditMode), `SpecialGearPlayModeTests` (PlayMode).

### Étape 121 : ouvrir les murs, et la charge de C4

- **Une seule règle** : `Grid/DestructibleCover` porte maintenant une solidité (`Strength`, en dégâts ; 0 pour les rochers, caisses et murets). `StructureBuilder.MakeBreachable` la pose sur les murs (`WallStrength`, 4), les portes, les fenêtres et la toile (`LightStrength`, 3). Tout le reste (aperçu, croix, sauvegarde, réactions en chaîne) suivait déjà ce composant.
- **Qui s'ouvre** : `GrenadeThrower.CollectDestructibleCovers` reçoit les dégâts de l'explosion, et ne garde un morceau de bâtiment que si l'explosion le traverse (`IsCrossedByBlast` : une case de chaque côté dans la zone).
- **Intérieurs** : `MapLayout.HasSolidWalls`, vrai pour la base et les vaisseaux (`InteriorDraft`).
- **La grille** est relue par `RescanCell`, comme pour un rocher : passages, couvertures, vue et chemins des ennemis sont à jour aussitôt.
- **Données** : `Assets/Data/Items/Grenade_C4.asset`, vendue à l'armurerie. `GrenadeData.OpensWalls` sert au texte et au conseil `mission.breach`.
- **Tests** : `BreachPlayModeTests`, `CombatSavePlayModeTests` (la brèche est encore là après un chargement).

### Étape 122 : l'embuscade d'une expédition

- **`Maps/AmbushRules`** (logique pure) : distances, taille des deux groupes et nombre de vagues selon le niveau. `Apply` remplace les groupes d'ennemis tirés pour une mission ordinaire.
- **`Maps/MapGenerator.Ambush`** (suite de `MapGenerator`) : `PlaceAmbush` choisit le départ de l'équipe d'après la distance **de marche** jusqu'à la zone d'arrivée, puis place un groupe sur le chemin et l'autre près de la porte. `SetStartZone` est partagé avec les missions de défense.
- **`Objectives/AmbushObjective`** : objectif déjà rempli au départ (`Mission.RestoreObjective`), `ShouldLeave` toujours vrai. À l'ouverture de la porte (`ExtractionController.GateOpened`), il appelle tous les groupes. L'approche discrète (étape 79) est permise pour ce type, alors qu'elle ne l'est pas pour les autres attaques ennemies.
- **`Campaign/CampaignExpedition.Ambush`** (suite de `CampaignExpedition`) : `StartAmbush` rend les soldats disponibles, `LaunchAmbush` sauvegarde puis charge la mission, `AbandonAmbush` les fait rentrer, `ApplyMission` donne ou non la récompense après le rapport. `ExpeditionState.ambushed` est sauvegardé : une partie rechargée retrouve le choix à faire.
- **`UI/FundingReportHud`** : la nouvelle `ExpeditionAmbush` (n° 30) montre deux boutons, comme une décision.
- `MissionType.Ambush` (n° 8) n'est jamais tiré par `MissionAssignment` et ne fait pas partie de `MissionTypeRules.All`. `MissionTypeRules.IsEnemyAttack` regroupe les missions où l'ennemi vient à l'équipe.

### Étape 123 : le Site Alpha et la reconquête de la base

- **`Campaign/CampaignAlphaSite`** (logique pure) : fondation (`TryFound`), travaux (`Progress`), évacuation (`TryEvacuate`, appelée par `CampaignBaseAttack.ApplyMission` avant de déclarer la campagne perdue), fin de la reconquête (`ApplyMission`). L'état `AlphaSiteState` est sauvegardé.
- **Le temps arrêté** : `baseAttack.underAttack` reste vrai tant que la base est perdue. Tout ce qui bloquait déjà pendant une attaque reste donc bloqué. `CampaignBaseAttack.GetDestination` choisit entre défendre et reprendre.
- **`MissionType.Recapture`** (n° 9), donné par `BaseRecaptureDestination`. Il fait partie de `MissionTypeRules.IsEnemyAttack` (ni cache, ni canon, ni prêtre…), et `StartsConcealed` lui laisse l'approche discrète.
- **Carte** : `BaseMapPlanner.GenerateOccupied` reprend le plan de la défense. L'équipe est devant la porte, un groupe ennemi par salle (`OccupiedAreas`), le chef près du générateur. Pas de pièce d'où l'on voit la salle de la porte. Deux places de garde (`RecaptureGuardCells`) : `CreateGuards`, déjà utilisé par la défense, y met deux gardes de la base.
- **Équilibre mesuré** par le robot avec 4 recrues mal équipées, niveaux 2, 4 et 6 : 2 victoires sur 12 sans les gardes, 8 sur 10 missions terminées avec eux.
- **`MissionPlan.IsInsideBase`** remplace les tests « type = défense de la base » là où il s'agit du lieu (météo, anneaux, outils d'essai).
- **Interface** : fiche dans `ExpeditionHud`, ligne dans `ProjectsHud`, bouton REPRENDRE LA BASE dans `BaseScreenView`. Rien à reconstruire dans les scènes.

### Étape 124 : le feu, une zone où l'on n'entre pas

- **`FieldDeviceKind.Fire`** (n° 6) : le feu est un objet posé comme la fumée. Durée, étiquette, affichage et sauvegarde viennent donc de l'étape 90. `GrenadeData.LeavesFire` distingue cette grenade, qui **explose et** laisse un objet, de `IsDevice` (n'explose pas, sans bruit).
- **`TacticalGrid.IsBurning`** : `FieldDevices` donne à la grille la liste des cases en feu (`GridManager.SetBurningCells`, qui prévient par `BurningChanged`). `GetReachableNeighbors` refuse un pas vers une case en feu, sauf à celui qui y est déjà. Toutes les recherches de chemin passent par là (soldats, ennemis, patrouilles) : aucune autre règle à écrire.
- **Brûlures** : `FieldDevices.Burn` au début du tour de chaque camp, après le retrait des feux éteints. Les victimes comptent pour le lanceur. `FieldDevices.Burned` prévient l'affichage (« FEU −2 »).
- **Conteneurs** : `GrenadeThrower.SetOnFire` fait sauter ceux de la zone. `PreviewChain(…, explosivesOnly)` les annonce pendant la visée.
- **IA** : `EnemyTurnController.Fire` sort du feu avant toute autre action. `AddCellOptions` écarte les cases en feu.

### Étape 125 : la mission d'exploration

- **`MissionType.Study`** (n° 10) et **`StudyRules`** (logique pure) : nombre de dalles, travail par action, textes. `StudySettings` contient les deux réglages de récompense.
- **Carte** : la première dalle est l'objet de l'objectif (`MapLayout.SlabSymbol`, `'I'`). Les deux autres utilisent `CacheSpots` (`MapGenerator.PlaceSlabs`). Quand la place manque, la distance puis l'écart demandés diminuent : il y a toujours trois dalles. `CacheRules.HasCaches` est faux pour ce type.
- **`StudyObjective`** : une seule interaction pour les trois dalles. `CanInteract` cherche celle qui est à portée du soldat et change le texte du bouton. `Cell` désigne la prochaine dalle à lire. L'état est sauvegardé dans `ObjectiveSnapshot.slabs`.
- **`StoneSlab`** : modèle provisoire sans collision. La case reste donc accessible.
- **Affichage** : `SlabLabels` (un repère par dalle, gardé au bord de l'écran), créé par `ObjectiveHud`.
- **Classe** : `SoldierClassData.CanDecipher`, sur le modèle de `CanHack`.
- **Campagne** : `MissionReport.slabsRead` → `MissionRewards.ApplyStudy` → `CampaignState.studyPoints`. `CampaignResearch.ProgressBranch` y prend ce qui manque au projet en cours. `GetRemainingHours` en tient compte tout de suite.

### Étape 126 : les équipes SG

- **`CampaignTeams`** (logique pure) et `SquadTeam`, dans `CampaignState.teams` : `Save` (équipe choisie → équipe SG), `Call` (équipe SG → emplacements), `FindTogether` (qui porte le nom en mission), `ApplyMission` (palmarès, `MissionReport.teamNumber`), textes. Une sauvegarde plus ancienne reçoit quatre équipes vides à la première lecture.
- **Ordre** : `ApplyMission` passe avant les pertes, dans `CampaignRules.ApplyMissionResult` : une équipe décimée garde son nom dans le rapport. `Get` retire ensuite les morts.
- **Interface** : `SquadPreparationHud.Teams` réutilise les lignes et la colonne de l'équipement (`showingTeams`, sur le modèle de `choosing`). Le bouton est créé au lancement : aucune scène à reconstruire.

### Étape 127 : les formats d'écran

- **`CanvasFit`** se branche au lancement du jeu sur le chargement des scènes et passe chaque `CanvasScaler` en mode `Expand` : le cadre de dessin de 1920 × 1080 tient toujours entier dans l'écran, et la place en plus va aux bords. Avant (`MatchWidthOrHeight`), le cadre était rogné dans un sens dès que l'écran n'était pas en 16:9.
- Les scènes existantes n'ont pas besoin d'être reconstruites ; les deux constructeurs de scènes écrivent maintenant `Expand` directement.

### Étape 128 : le journal du combat

- **`CombatLog`** (statique, sans objet de scène) garde les lignes. Il ne lit aucune règle de jeu : ce sont `EnemyActionAnnouncer.Show` et `FloatingTextView.Show` qui y écrivent quand ils affichent quelque chose. Le brouillard de guerre est donc respecté sans code en plus, et un nouvel effet affiché à l'écran arrive tout seul dans le journal.
- Le titre d'un tour attend la première ligne (`BeginTurn`), pour ne pas aligner des titres vides. Une explosion s'écrit en une ligne par victime.
- **`CombatLogHud`** (bouton, fenêtre, touche `Tactical/CombatLog`) est créé par `PauseMenuHud` au lancement ; le texte n'est refait qu'une fois par image, et seulement si la fenêtre est ouverte.

### Étape 129 : les Réplicateurs attaquent la base

- **Déclenchement** : `CampaignReplicators.Spread` met `ReplicatorThreat.seeksBase`. `CampaignBaseAttack.Progress` garde seul la main sur le calendrier : quand aucune attaque de Montu n'est due, il appelle `TryLeaveForBase` (vrai une seule fois) et marque l'attaque `BaseAttackState.replicators`. Alerte, attente du retour des équipes et arrêt du temps sont donc ceux de l'étape 56.
- **Nouvelles** : mêmes types (`BaseWarning`, `BaseAttack`, `BaseFallen`), avec `StoryNews.detail = SwarmDetail` : le texte ne dépend pas de l'état au moment où on le lit.
- **Plan** : `CampaignReplicators.PreparePlan` met `infested` pour une mission dans la base. `MissionMapBuilder` tire alors les vagues de `InfestationRules.CreateAssault` ; la reconquête (`Recapture`) passe par `InfestationRules.Apply`, comme un monde envahi.
- `replicators` reste vrai tant que la base est perdue : il dit à qui la reprendre. Il est effacé par la victoire.

### Étape 130 : les points de passage

- **`MovementRoute`** (logique pure, `Grid`) garde les points et le trajet jusqu'au dernier. `GridPathfinder.ComputeReachableArea` reçoit `stepsBefore` : la recherche part du dernier point, mais les distances comptent les pas déjà faits. Coûts, couleurs de la zone et chemins restent donc calculés par le même code.
- **`UnitMoveController`** : `ToggleWaypoint` (action `Tactical/Waypoint` tenue pendant `MoveOrder`), `ComputeArea` (depuis le soldat ou le dernier point). `RefreshArea`, appelé quand le soldat, ses points ou le terrain changent, efface le trajet. `PreviewPath` contient toujours le trajet entier : `ReactionWarningHud`, `ConcealmentHud` et `PathPreview` n'ont rien eu à apprendre.
- `hasDestination` empêche un clic hors de la zone d'envoyer le soldat au dernier point.

### Étape 131 : les dégâts prévus

- **`DamageForecast`** (logique pure) refait le calcul de `DamageRules` sans toucher à la cible : bouclier, puis `ArmorRules.Apply`, puis points de vie. Un test en mode Play compare la prévision aux vrais dégâts pour toutes les combinaisons : si une règle change d'un seul côté, il échoue.
- **`DamageForecastView`** (créé par `TargetingHud`) écoute la visée, les conteneurs et les grenades, et appelle `HealthBar.ShowForecast`. La barre ne se redessine à chaque image que pendant qu'elle clignote.

### Étape 132 : une arme par rôle

- `Combat/WeaponData.cs` : catégories 4 à 7 (`SubmachineGun`, `SniperRifle`, `Shotgun`, `MachineGun`) et trois réglages « Maniement » : `shotCost` (points d'action par tir), `movementModifier` (cases par déplacement), `sightMultiplier` (lunette). `closeRangeBonus` peut être négatif. Les armes plus anciennes gardent les valeurs neutres (1, 0, 1).
- `Combat/Combatant.cs` : `ShotRangeInCells` tient compte de la lunette ; `WatchRangeInCells` (vigilance, éventail, tirs de réaction) jamais ; `ShotCost`.
- `Combat/ShotController.GetShotCost(unit)` remplace la constante `ShotActionCost`. Le mode visée, la vigilance, les leurres et les remboursements (détente sensible, Réplicateurs) l'utilisent. `Skills/SkillController.GetActionCost(unit, skill)` : une compétence de tir ne coûte jamais moins qu'un tir.
- `Combat/TargetingController.cs` retire des cibles les ennemis que l'escouade ne voit pas (`UnitVisibility`) : la lunette porte plus loin que la vue, sans rien révéler.
- `Combat/UnitSidearm.GetMovementModifier` : poids de l'arme principale, lu par `UnitMovement.MovementRange`.
- `Maps/MissionConditionRules.GetDarkness` : ce qui raccourcit la vue, pour les textes.
- Données : 8 armes (`Assets/Data/Weapons`), 4 fabrications (`Assets/Data/Workshop`), catalogue, armes autorisées des classes ; `Assets/Editor/WorkshopBuilder.cs` les recrée si elles manquent.
- Tests : `EditMode/WeaponRoleTests.cs`, `PlayMode/WeaponRolePlayModeTests.cs`.

### Étape 133 : chances de tir au survol

- `UI/MoveShotPreviewHud.cs` (créé par `ObjectiveHud`) : une étiquette par ennemi de `LineOfSightPreviewView.VisibleEnemies`, recalculée à son événement `Changed` (nouvelle case, autre soldat, terrain modifié), puis seulement replacée à l'écran.
- `Combat/ShotPrediction.ComputeFrom(grid, tireur, case du tireur, …)` : même calcul que la visée, avec un tireur placé ailleurs. `Skills/UnitBond.GetAimBonus` reçoit donc la case du tireur.
- Test : `PlayMode/MoveShotPreviewPlayModeTests.cs` (la chance annoncée est celle de la visée après le déplacement).

### Étape 134 : vignettes complètes

- `UI/SquadTileStatus.cs` : ajouté par `SquadListHud` à chaque vignette (jamais au modèle). Il relit le soldat dix fois par seconde et compare un `Summary` au précédent ; la vignette n'est redessinée que s'il a changé. Lire plutôt qu'écouter : le voile et le bouclier sont des composants ajoutés pendant la mission, il n'y aurait rien à écouter au départ.
- `GetState(unit)` : ordre des états. Pour en ajouter un : une valeur dans `State`, son mot dans `FormatState` (12 caractères au plus, un test le vérifie) et sa condition au bon rang.
- `SquadListTile.PlaceUnderOverlay` range l'état sous le voile et remonte l'initiale ; `HasOverlay` cache l'état quand le voile est là.

### Étape 135 : répliques des soldats

- `UI/SquadLines.cs` : le catalogue. Une clé par moment (`kill`, `contact.kull`, `arrival.Forest`), `#scholar` ou `#jaffa` pour une voix. **Pour ajouter une phrase, il suffit de l'écrire dans son tableau** : les tests vérifient la longueur (78 caractères, nom compris), les doublons, et que chaque environnement et chaque type d'ennemi cité existe. Ne jamais accorder un mot avec celui qui parle : le jeu ne connaît pas son genre.
- `UI/SquadSpeechQueue.cs` : la file de parole, sans scène. Trois importances (`Ambience` seulement si personne ne parle, `Info` attend son tour, `Urgent` coupe la parole) ; une réplique qui a attendu plus de quatre secondes est oubliée.
- `UI/SquadChatter.cs` : créé par `SquadListHud`, il écoute les événements du combat, choisit celui qui parle (le plus proche, ou un soldat au hasard) et place la bulle. Il a son propre tirage au sort (`System.Random`) : celui du combat n'est pas décalé.
- `SquadVision.Enemies` et `SquadListHud.FindTile` : les deux seules ouvertures faites dans l'existant. Réglage : `GameOptions.squadLines`.

### Étape 136 : ordres de groupe

- `Units/SquadMovePlanner.cs` : choisit la place de chacun, sans scène. Les distances sont comptées à pied **depuis la case visée** (un seul calcul de zone, dans l'autre sens), puis chaque soldat prend la meilleure case de sa propre zone. Les poids sont en haut du fichier : une case de trajet vaut 2, le second point d'action 6, un voisin 3, un couvert 4.
- `Units/SquadMoveController.cs` : à côté de `UnitMoveController`, créé au début de la mission. Il ne crée pas de nouveau `TacticalMode` : il reste en mode `Move`, donc toutes les autres actions marchent, et `UnitMoveController.SetGroupMove` lui laisse le clic droit. Les départs sont **l'un après l'autre** : les tirs de réaction, l'alerte et le repérage arrêtent un seul soldat à la fois. Les places sont recalculées à chaque départ. `ITurnEndBlocker` empêche de finir le tour pendant la marche.
- `OverwatchController.WatchAll` et `CanWatchAll` : la règle « qui peut se mettre en vigilance » est maintenant dans une seule fonction (`CanWatch`).
- `UI/SquadOrdersHud.cs` : les boutons, la confirmation et les repères. Nouvelles touches `Tactical/GroupMove` (G) et `Tactical/WatchAll` (V), modifiables dans les options.

### Étape 137 : tireur d'élite

- `Maps/SniperRules.cs` : logique pure (missions, garde remplacé). Appelé par `MissionPlan`, `CampaignProbe` et `MissionMapBuilder` après le prêtre ; `LookoutRules.TryPlace` choisit le tireur en premier.
- `Combat/UnitPreparedShot.cs` : état « il vise ce soldat », ajouté au tireur la première fois. Liste statique `Active`, événement `Changed`. Il s'arrête seul si le tireur est blessé, assommé ou sous suppression, ou si le soldat n'est plus en jeu. `isAiming` est séparé de `target` : au changement de scène, le soldat peut être détruit avant le tireur.
- `AI/EnemyTurnController.Sniper.cs` : le tir préparé part au début du tour du tireur ; sinon la boucle habituelle décide, et l'action « tirer » devient « viser » si le soldat est à plus de 6 cases. `GetPreparedShotChance` donne la chance de toucher sur n'importe quelle case (−1 : tir perdu).
- `EnemyTypeData.TakesAim` : tout type d'ennemi peut utiliser ce comportement.
- `UI/PreparedShotView.cs` (créé par ObjectiveHud) : trait, étiquette et texte de survol.
- Sauvegarde : `UnitSnapshot.aimsAt`. Tests : `SniperTests`, `SniperPlayModeTests`, `CombatSavePlayModeTests`.


### Étape 138 : interception d'un al'kesh

- `Campaign/AirFight.cs` : le combat seul, logique pure (manœuvres, tirs, résultat). Il ne touche pas à la campagne et reçoit son hasard de l'extérieur : les tests le jouent des milliers de fois.
- `Campaign/CampaignAirspace.cs` : `AirspaceState` (sauvegardé : F-302, prochain éclaireur, graine du combat, épave), `AirspaceRules` (réglages), et les règles : `Progress`, `Sight`, `LetPass`, `CreateFight`, `ApplyFight` (tout ce que le combat change, d'un seul coup), `ApplyMission` (épave), textes.
- `UI/InterceptionHud.cs` : la fenêtre du combat, créée au lancement par `FundingReportHud`, qui montre d'abord la nouvelle et ses deux boutons. Depuis l'étape 174, fermer la nouvelle ne fait pas partir l'al'kesh.
- `WorkshopRecipe.fighter` : troisième sorte de produit, après l'équipement et le véhicule ; il va au hangar (`CampaignAirspace.AddFighter`). `ProductionCheck.HangarFull`.
- `SiteKind.CrashedShip` : la carte de l'épave, dessinée par `SitePlanner.BuildCrashedShip` avec les outils des autres sites (`RuinWalls`, `CarveAvenue`, `ScatterInSite`). Le décor (forêt, désert, neige) reste celui de l'adresse tirée.
- Tests : `EditMode/AirspaceTests`, `PlayMode/InterceptionPlayModeTests`.

### Étape 139 : sommation

- `Combat/SurrenderRules.cs` : les chances, logique pure testée.
- `Objectives/SurrenderInteraction.cs` : l'action de la touche 0, inscrite par `InteractController` avec la dernière priorité. Elle choisit l'ennemi (`Target`, `Chance`), tire au sort et prévient (`Answered`). Un accord passe par `CaptureInteraction.Take`, le même chemin qu'une capture.
- Un refus est noté sur l'ennemi (`Unit.HasRefusedSurrender`) et sauvegardé avec la mission (`UnitSnapshot.refusedSurrender`).
- Données : `EnemyTypeData.canSurrender` et `loyalty` ; `SoldierClassData.persuasion`.
- `UI/SurrenderLabel.cs` : le repère au-dessus de l'ennemi désigné, créé par `ObjectiveHud`.
- Tests : `EditMode/SurrenderTests`, `PlayMode/SurrenderPlayModeTests`.

### Étape 140 : appui aérien d'un F-302

- `AI/AirSupportRules.cs` : missions possibles et bande visée, logique pure testée. Les quatre tirs du passage sont ceux du planeur (`GliderRules.GetShot`).
- `AI/AirSupportController.cs` : visée, désignation, passage et sauvegarde. Ajouté à "Squad" par `MissionMapBuilder.PrepareAirSupport` quand `MissionPlan.airSupport` (dégâts) n'est pas nul et que le ciel le permet. `EnemyTurnController` lui donne la main au tout début de la phase ennemie.
- `GliderView.CreateFriendly` : une copie de la vue du planeur, avec une bande dorée et une silhouette de F-302 faite de formes simples (provisoire).
- `TacticalMode.AirSupport` : nouveau mode de clic ; les autres commandes attendent.
- `UI/AirSupportHud.cs` : le bouton et son texte d'aide, créés par `SquadOrdersHud`.
- Campagne : `CampaignAirspace.PrepareSupport` au départ, `ApplySupport` au retour (révision), `MissionReport.airSupportUsed`.
- Sauvegarde en mission : `AirSupportSnapshot`.
- Tests : `EditMode/AirSupportTests`, `PlayMode/AirSupportPlayModeTests`.

### Étape 141 : salles voisines

- `Campaign/RoomNeighbors.cs` : qui est utile à qui, salles qui se touchent, textes ; logique pure testée.
- `CampaignStaff.GetExtraPercent` ajoute les vitesses des spécialistes et du voisinage. La recherche, l'atelier, les soins et le calcul des adresses passent par elle ; les interrogatoires et `CampaignResearch.RefreshGenerators` font leur propre calcul.
- Les valeurs sont dans `StaffRules` (`NeighborPercent`, `NeighborEnergy`), déjà connues de toutes ces règles.
- `BaseManagement/PlacementBonusMarks.cs` : les « + » pendant la pose, calculés une fois par salle et par étage.
- Rien n'est sauvegardé : tout se déduit du plan de la base.
- Tests : `EditMode/RoomNeighborsTests`, `PlayMode/RoomNeighborsPlayModeTests`.

### Étape 142 : vortex de la porte

- `Maps/VortexRules.cs` : les cases touchées, d'après la case et l'orientation de la porte ; logique pure testée.
- `Objectives/GateVortex.cs` : ajouté à la porte par `MissionMapBuilder` ; dit qui se tient devant et emporte tout le monde à l'ouverture (`Burst`, événement `Swept`).
- `ExtractionController.OpenGate` (nous) et `ReinforcementController.OpenGate` (l'ennemi) le déclenchent.
- `IMissionInteraction.IsBlocked` : une action peut être proposée mais empêchée ; bouton grisé, son texte dit pourquoi.
- `StargateView.PlayVortex` : l'effet visuel, trois copies étirées du disque bleu (provisoire).
- `UI/GateVortexView.cs` : cases orange et texte au-dessus. `TurnFlowHud` prévient avant la fin du tour.
- `UnitDowned.DieAtOnce` : perte sans secours. Rien de nouveau à sauvegarder.
- Tests : `EditMode/VortexTests`, `PlayMode/VortexPlayModeTests`.

### Étape 143 : mine, pyramide et forteresse

- `Maps/SiteVarietyRules.cs` : quand un de ces lieux remplace le lieu ordinaire. Le résultat va dans `MissionPlan.site`, déjà sauvegardé et déjà lu par la carte : les tirages d'avant ne changent pas.
- `Maps/SitePlanner.Strongholds.cs` : `BuildMine`, `BuildPyramid`, `BuildFortress`, et les outils de relief (`Raise`, `PlaceStairs`, `TrySetRamp`). Le relief est posé après celui de la carte, sur le terrain plat gardé pour le site ; chaque hauteur reçoit donc ses rampes ici.
- `MapLayout.GetGround` (`GroundCover`) : aspect du sol d'une case, sans effet sur les règles ; lu par `MapWorldBuilder`.
- `StructureKitData` : 60 % de conteneurs parmi les caisses d'une mine.
- `SquadChatter.LookForSite` : répliques `site.<lieu>`.
- Tests : `EditMode/SiteVarietyTests` (dont chaque environnement avec eau, mer et lave) et `EditMode/StructureTests`, qui vérifie que toutes les cases sont accessibles.

### Étape 144 : décorations

- `Campaign/CampaignMedals.cs` : tout est là (logique pure testée) : `Deserves` et `Choose` (qui mérite quoi), `ApplyMission` (retour de mission), `Announce` et `Decide` (nouvelle à deux boutons), effets et textes. Chaque effet est un `SkillModifier`, comme une compétence : aucun code nouveau dans le combat.
- `SoldierRecord.medals` est sauvegardé ; les numéros de `MedalType` ne changent jamais.
- `SoldierMissionResult.savedComrade` et `defeatedChampion` sont remplis par `CampaignMissionBridge`. `UnitDowned.HasSavedComrade` est aussi dans la sauvegarde en plein combat.
- `FundingReportHud` montre les deux choix, comme pour une décision. Réglages : `CampaignSettings`, « Décorations ».
- Tests : `EditMode/MedalTests`, `PlayMode/MedalPlayModeTests`.

### Étape 145 : le Trust

- `Campaign/CampaignTrust.cs` : état (`TrustState`, sauvegardé), réglages (`TrustRules`) et logique pure testée : vols (`Strike`, `Apply`), enquête (`Decide`, `Find`, `AddLead`), retour de mission, textes. Même forme que `CampaignShips` et `CampaignAirspace`.
- `Maps/TrustForceRules.cs` : ce que devient le plan de mission (`MissionPlan.trust`, site « avant-poste terrien », gardes du quartier général).
- `EnemyForceData` : `Trust Groups` et `Trust Director`. `MissionMapBuilder.CreateForceTable` choisit entre les groupes des Goa'uld et ceux du Trust ; la sonde fait de même.
- Fichiers : `EnemyType_Agent`, `_Commando`, `_Cellule`, `_Directeur`, `Weapon_TrustSubmachineGun`, `Weapon_TrustRifle`. Nouvelle case `Human` dans `EnemyTypeData`.
- `FundingReportHud` montre les deux choix. Réglages : `CampaignSettings`, « Le Trust ».
- Tests : `EditMode/TrustTests`, `PlayMode/TrustPlayModeTests`.

### Étape 146 : maisons à étage

- La grille avait déjà deux étages par colonne : le « toit » (étage 1) devient un plancher. Aucune règle de déplacement, de vue ou de couverture n'a changé.
- `Maps/UpperFloorRules.cs` (logique pure) : appelé par `MissionMapBuilder.Awake` une fois la carte générée, avec sa propre suite de tirages. Il remplit `MapStructure` (trappe, fenêtres, caisses). `MissionPlan.upperFloors` garde la part choisie au départ : une mission commencée avant l'étape garde sa carte.
- `StructureBuilder.BuildUpperFloor` : plancher en plusieurs morceaux autour de la trappe (calque du sol), murs et caisses rangés dessous, toit sur le calque des obstacles (la grille l'ignore).
- `RoofSection` : un bâtiment à étage en a deux, reliés par `Above` et `Below`. `IFloorPart` prévient les murs de l'étage (`WallSection`), qui peuvent aussi être abaissés un par un.
- `FloorViewRules.GetView` : maison fermée, étage ouvert, ou rez-de-chaussée ouvert. `RoofVisibilityController` et `WallVisibilityController` appliquent.
- Réglages : `CampaignSettings`, « Maisons à étage », `Upper Floor Share`. Hors campagne : `Off Campaign Upper Floors` de `MissionMapBuilder`.
- Tests : `EditMode/UpperFloorTests`, `PlayMode/UpperFloorPlayModeTests`.

### Étape 147 : l'avant-poste des Anciens

- `Campaign/CampaignOutpost.cs` : `OutpostState` (dalles, adresse, heures restantes, E2PZ et son usage), `OutpostRules` (réglages) et toute la logique, sans Unity. Même modèle que l'épave (étape 138) et le Trust (étape 145) : `Progress` et `ApplyMission` depuis `CampaignRules`, `PreparePlan` depuis `MissionPlanner`, `AddDestinations` depuis `CampaignSettings`.
- **Dalles** : `ApplyMission` lit `MissionReport.slabsRead` (étape 125). `needed` monte après un échec, le compte ne redescend jamais.
- **Base** : `CampaignStaff.GetExtraPercent` ajoute la vitesse, `CampaignResearch.RefreshGenerators` pose l'énergie sur le premier générateur.
- **Fauteuil** : `CampaignStory.Progress` ralentit l'invasion. `CampaignOutpost.Progress` passe juste après l'espace aérien et appelle `CampaignAirspace.ShootDown`, la même fonction que le combat gagné.
- **Choix** : `FundingReportHud` affiche les deux boutons tant que `IsDecision` est vrai.

### Étape 148 : réentraînement et tri du personnel

- `Campaign/CampaignRetraining.cs` : conditions (`Check`), effet (`TryRetrain`) et textes. Vider `SoldierRecord.skills` suffit : `GetPendingChoices` compte de nouveau une promotion en attente par grade.
- `Campaign/SoldierSorting.cs` : tri stable d'une copie de la liste ; `CampaignState.soldiers` garde l'ordre d'arrivée. Le choix est dans `CampaignState.soldierSort`.
- `UI/SoldierSheetHud.Retraining.cs` : le bouton et sa confirmation. `PersonnelHud` crée le bouton TRI ; `SquadPreparationHud` lit le même ordre. Aucune scène à reconstruire.

### Étape 149 : les habitants

- `Maps/InhabitantRules.cs` : missions et lieux possibles. `MapGenerator.PlaceInhabitants` choisit les cases à la fin de la génération, avec une suite de tirages à part (`MapLayout.VillagerCells`, déjà utilisé par l'évacuation) ; le reste de la carte ne change pas. Le nombre vient de `MissionPlan.inhabitants` (0 dans une mission commencée avant).
- `Objectives/InhabitantHelpRules.cs` : choix de l'aide, logique pure. `Objectives/InhabitantController.cs` : une seule interaction (`IMissionInteraction`) pour tous ; il réutilise `Villager`, qui sait maintenant rester caché (`SetShown`).
- `Objectives/VillagerEscape.cs` : fuite et effet d'une explosion, communs avec `EvacuationObjective`.
- L'événement `EnemiesShown` est écouté par `EnemyGhostView`, qui pose les silhouettes : la logique ne connaît pas l'interface.
- `Campaign/CampaignInhabitants.cs` : `InhabitantReport` (dans `MissionReport`), effets sur la campagne et texte du rapport. Sauvegarde en mission : `InhabitantSnapshot`. Aucune scène à reconstruire.

### Étape 150 : les mondes alliés

- `Campaign/CampaignTreaties.cs` : toute la logique et les textes (`Treaty`, `TreatyRules`, `Sign`, `Break`, `ApplyMission`, `ApplyMonth`, `GetTotal`). La liste est dans `CampaignState.treaties`. Le don est choisi d'après la désignation : recharger la partie ne le change pas.
- Branchements : `CampaignRules.ApplyMission` (avant `CampaignDistress`, qui termine l'appel), `CampaignFunding.ApplyMonth` (matériaux), `CampaignStaff.GetSharedPercent` (infirmerie et laboratoire), `CampaignStory` (vitesse de l'invasion), `CampaignDistress.StartCall` et `Lose`.
- `StoryRules`, `FundingRules` et `StaffRules` partagent le même objet `TreatyRules`, créé par `CampaignSettings`.
- Un allié attaqué garde son adresse : `CampaignSettings.GetGateDestinations` retire l'entrée ordinaire pendant l'appel, pour ne pas la montrer deux fois.
- `UI/AllianceHud.cs` a une seconde page. Aucune scène à reconstruire.

### Étape 151 : explosions et étages

- `GrenadeRules.IsInBlast` et `GetBlastCells` ne prennent que l'étage du centre. `IsInSquare` garde l'ancienne règle, tous étages confondus, pour la balise.
- Tir venu du ciel : `GrenadeThrower.Strafe` reçoit la liste des cases exposées (`Predicate<GridPosition>`), calculée par `GliderRules.GetZone` : la case la plus haute de chaque colonne, si `GliderController.IsOutside` l'accepte.
- `GrenadeExplosion.Reaches(case)` : la seule question à poser pour savoir si une explosion touche quelque chose (villageois, habitants, générateur à saboter).

### Étape 152 : info-bulles

- `UI/HoverTip.cs` : `HoverTip.Attach(élément, () => texte)` suffit pour donner une info-bulle à n'importe quel élément d'interface. Le texte est demandé au moment de l'afficher, puis 4 fois par seconde. `HoverTipBubble` est la bulle, une par Canvas, au-dessus de tout et transparente aux clics.
- `UI/ActionHints.cs` : les textes de mission et les raisons d'un bouton grisé (logique pure, testée). Ces raisons suivent les conditions des contrôleurs : une nouvelle condition dans un contrôleur demande sa phrase ici.
- `UI/MissionHints.cs` (créé par TacticalHud) et `UI/BaseHints.cs` (appelé par BaseScreenView) les accrochent aux boutons, par leur nom.
- `CampaignFunding.CreateForecast` : le calcul du bilan, sorti de `ApplyMonth`, sans rien changer à la partie.

### Étape 153 : ennemis en vue

- `UI/EnemiesInViewHud.cs` (créé par ObjectiveHud) : relit trois fois par seconde les ennemis vus, calcule la prévision de tir de chacun et remplit la rangée. Elle copie le modèle d'icône de TargetIconsHud et vit dans la même rangée : l'une s'efface quand l'autre s'affiche.
- `TargetingController.CollectTargets` : ennemis vus par l'escouade et, parmi eux, ceux que le soldat pourrait viser, avec les mêmes règles que la visée.
- `EnemiesInViewHud.TryPlaceAtEdge` : place d'une flèche au bord de l'écran (logique pure, testée).
- `ActionHints.FormatEnemy` : texte de la bulle.

### Étape 154 : escorte

- `Objectives/EscortRules.cs` : logique pure. Tire au sort qui est l'émissaire, son nom, sa tenue et les textes qui le désignent.
- `Objectives/EscortObjective.cs` : objectif de mission et interaction (touche 0) sur la plateforme ; échec si l'émissaire meurt, repart par la porte ou si le temps est écoulé ; état sauvegardé.
- `Maps/MapGenerator.Escort.cs` : place la plateforme dans le dernier cinquième des distances de marche, sur 3 × 3 cases plates et libres, loin des ennemis postés.
- `Unit.IsGuest` : invité de l'escouade, ignoré par le compte des survivants et des pertes. `MissionMapBuilder.CreateEnvoy` le place avec l'escouade.
- `ExtractionController.LeaveByRings` : départ par les anneaux ; suit les mêmes règles que le départ par la porte.
- `MissionPlan.envoy`, `MissionReport.envoy` et `envoyName` : qui était escorté. `CampaignTreaties` signe le traité, `CampaignAlliances` donne les points.

### Étape 155 : simulation d'entraînement

- `Campaign/TrainingSimulation.cs` : règles. Crée une partie temporaire (`CampaignState.simulation`, numéro de campagne 0), son équipe et le plan de mission, puis la confie à `CampaignSession` comme un départ ordinaire.
- `Campaign/CustomMission.cs` : mission sur mesure (type, décor, moment, ennemis rares) et plan qui en découle. Partagée avec la fenêtre ESSAIS, dont `TestMission` hérite.
- `UI/SimulationWindow.cs` : fenêtre du menu principal, créée par `MainMenuView`.
- `SavePolicy.CanSaveManually` refuse une simulation ; `CampaignMissionBridge.FinishSimulation` remplace le bilan de campagne par une phrase.
- `CampaignResearch.CompleteAll` : termine toutes les recherches (élite, fenêtre ESSAIS).

### Étape 156 : statistiques de combat

- `Combat/CombatRecord.cs` : les compteurs d'un soldat (tirs, réussites, dégâts, tirs essuyés, cases) et `CombatHonours`, qui choisit les distinctions (logique pure).
- `Combat/CombatStats.cs` : écoute la mission et remplit les compteurs. Créé par `MissionMapBuilder` à côté de `TacticalFeats`.
- `Health.AnyDamaged` et `UnitMovement.AnyCellReached` : événements communs à tous les personnages, pour ne pas s'abonner à chacun.
- Compteurs enregistrés dans `UnitSnapshot.record` pendant une mission, dans `SoldierRecord.combat` pour la carrière.

### Étape 157 : objectif du mois

- `Campaign/CampaignGoals.cs` : `GoalType`, `GoalReward`, `GoalProfile`, `GoalRules` (réglages, dans `CampaignSettings`), `GoalState` (sauvegardé dans `CampaignState.goal`) et `CampaignGoals`, logique pure.
- `CampaignGoals.Progress` est appelé après le bilan mensuel (`CampaignRules.AdvanceHours`) : il vérifie l'objectif en cours, puis au changement de mois écrit le manqué et le nouveau dans le dernier `FundingReport` (`missedGoal`, `newGoal`, `newGoalReward`).
- `CampaignGoals.ApplyMission` est appelé en dernier, avant que le temps passe : les objectifs de mission s'ajoutent dans `goal.progress`, et la ligne du rapport est dans `MissionReport.goalNews`. Recherche et mondes nouveaux se comptent depuis `goal.baseline`.
- Atteint entre deux missions : nouvelle `StoryNewsType.GoalReached` (41).
- `FundingReportHud` : le texte rapetisse (15 au minimum) au lieu de déborder ; l'entretien des salles est écrit à la suite.
- Tests : `GoalTests` (EditMode).

### Étape 158 : textes qui débordent

- `RuntimeUi.ShrinkToFit(text, minSize)` : les réglages d'un texte qui rapetisse. Sans `VerticalWrapMode.Truncate`, Unity laisse déborder et ne réduit rien : c'était l'erreur des cases de l'équipe.
- Appliqué à `UiList.AddRow` (toutes les listes), `FundingReportHud`, `MissionReportHud`, `ProjectsHud` et `SquadPreparationHud`.
- `Tests/PlayMode/TextFitChecker.cs` : mesure la place vraiment occupée par les lettres et la compare à la fenêtre et aux boutons.
- `Tests/PlayMode/TextFitPlayModeTests.cs` : ouvre toutes les fenêtres de la base avec une campagne très chargée, puis un bilan et un rapport de mission remplis au maximum. **Nouvelle fenêtre : l'ajouter à ce test.**

### Étape 159 : comparer l'équipement

- `Campaign/EquipmentComparison.cs` : `FormatWeapon(portée, proposée)` et `FormatArmor`, logique pure sans accès à la partie.
- `SquadPreparationHud.FormatComparison` l'ajoute sous chaque offre de l'armurerie.
- Une nouvelle caractéristique d'arme doit y être ajoutée, comme dans `ArmoryCatalog.FormatWeaponStats`.
- Tests : `EquipmentComparisonTests` (EditMode).

### Étape 160 : tableau d'honneur

- `Campaign/HallOfFame.cs` : `HallEntry` (une campagne terminée, avec les trois textes du bilan complet déjà écrits) et `HallOfFame` (liste, lecture et écriture de `hall_of_fame.json`, textes des lignes). Le fichier est à côté du dossier `Saves`, pas dedans ; un fichier abîmé est copié en `.bak` avant d'être remplacé.
- `HallOfFame.Record` est appelé par `FundingReportHud` quand la fenêtre CAMPAGNE GAGNÉE ou PERDUE s'ouvre. Sans effet pour une partie sans numéro de campagne (essais dans l'éditeur) ou une simulation.
- `CampaignState.campaignKey` : clé unique donnée par `CampaignSession.StartNewCampaign`, parce qu'un numéro de campagne resservirait si toutes ses sauvegardes étaient effacées. Une sauvegarde plus ancienne est reconnue par son numéro et son premier soldat.
- `UI/HallOfFameWindow.cs` : sept lignes par page, créée par `MainMenuView`. Le bilan s'ouvre avec `CampaignEpilogueHud.Open(campaign, honours, memorial)`, la même fenêtre qu'à la base.
- Pendant les tests, le fichier va dans le dossier de sauvegarde des tests (`CampaignSaveSystem.DefaultFolderForTests`).

### Étape 161 : décisions personnelles

- `Campaign/DecisionSubjects.cs` : `DecisionSubject` (de qui parle la décision ; ordre enregistré dans les fichiers), choix du soldat (`Find`), remplacement de « {soldat} » (`Fill`), effets sur lui ou sur le repos de toute la base (`Apply`, `AddParts`).
- `CampaignDecisionData.subject` et cinq effets de plus dans `DecisionEffects` : `restDays`, `soldierRestDays`, `soldierExperience`, `soldierHardened`, `soldierWounded`. Le soldat choisi est gardé dans `StoryNews.soldierId`.
- `CampaignDecisions.Collect` écarte une décision personnelle quand personne ne convient ; `Apply` reçoit le soldat (null pour les récompenses de pistes, d'alliances et d'interrogatoires, qui utilisent les mêmes effets).
- `Assets/Editor/SoldierDecisionsBuilder.cs` contient les textes de départ ; ensuite tout se modifie dans `Assets/Data/Decisions/`. Pour écrire une décision personnelle : choisir **Subject** et mettre « {soldat} » dans les textes.
- `TextFitPlayModeTests.TheDecisions_HoldTheirTexts` ouvre toutes les décisions du projet avec un nom très long.

### Étape 162 : l'hôte de la Tok'ra

- `Campaign/CampaignHosts.cs` : valeurs, effets au combat (`CollectModifiers`), perte d'alliance (`GetLoss`) et textes. L'état est `SoldierRecord.symbiote` (nom du symbiote ; vide : aucun).
- C'est une décision ordinaire (`Assets/Data/Decisions/Decision_Host.asset`) avec un effet de plus, `DecisionEffects.soldierHost`, et le sujet `DecisionSubject.Volunteer`.
- `CampaignDecisionData.allianceLevel` et `ally` : palier d'alliance demandé. Une décision qui en demande un passe avant les autres dès qu'il est atteint.
- `PerkType.SymbioteSense` : lu par `EvacuationObjective.SenseFrom`. Les autres effets utilisent des compétences existantes (`Health`, `Regeneration`, `ClearMind`).
- `CampaignMedical.ApplyWound` double la vitesse de soins d'un hôte ; `SarcophagusCheck.Refused` grise le bouton du sarcophage.

### Étape 163 : tenues spéciales et lance-roquettes

- `Combat/ArmorData.modifiers` : une armure peut donner des `SkillModifier`, les mêmes effets que les talents et les accessoires.
  `IsSpecial` = au moins un effet ; `FormatStats()` sert à l'armurerie et à la fiche du soldat.
- `CampaignMissionBridge.ApplySkills` ajoute les effets de l'armure à `UnitPerks` : déplacement et grenades marchent sans autre code.
- `PerkType.Stealth` (22) est lu par `ConcealmentRules.GetNoticeRange(range, soldier)`, utilisé partout où `EnemyAwareness` compare une distance
  en approche discrète (début de tour, passage case par case, cases rouges). Une fois l'alerte donnée, il n'a plus d'effet.
- `ArmoryCatalog` donne une puissance de 0 aux tenues spéciales : `CampaignSquadSetup.EquipBest` ne les compare donc pas.
- `EquipmentComparison.ArmorEffects` : liste des effets d'armure à comparer ; un nouvel effet s'y ajoute.
- `GrenadeData.fliesStraight` ne change que le dessin du vol (`GrenadeEffectView`). Le lance-roquettes est une `GrenadeData` ordinaire.
- Tout est créé par `WorkshopBuilder.EnsureWorkshop`. Tests : `SpecialArmorTests`, `SpecialArmorPlayModeTests`.

### Étape 164 : le Prométhée

- `Campaign/CampaignPrometheus.cs` : `PrometheusState` (étape, hyperpropulsion, batailles) dans `CampaignState.prometheus`, `PrometheusRules` créées par
  `CampaignSettings` (`StoryRules.Prometheus` et `TechnologyRules.Prometheus` ; null : il n'existe pas), et toute la logique, sans scène.
- `WorkshopRecipe.shipStage` (1 à 3) : une étape est une fabrication ordinaire, avec sa file, son prix et son remboursement. `CampaignWorkshop.IsListed` ne montre
  que la suivante ; `ProductionCheck` a deux réponses de plus, `MissingStage` (10) et `MissingEngine` (11).
- `CampaignShips.ApplyMission` appelle `TakeEngine` ; `CampaignStory.Progress` appelle `TryRepel` avant de déclarer la défaite.
- `MissionPlan.shipCover`, rempli par `CampaignPrometheus.PreparePlan` : `MissionMapBuilder.CreateReserves` ne crée alors aucune vague.
- `GetExpeditionDays` sert au départ comme à l'affichage : la durée annoncée est toujours la vraie.
- Nouvelles : `StoryNewsType.Prometheus` (42) et `PrometheusBattle` (43). Tests : `PrometheusTests`, `ShipPlayModeTests`, `TextFitPlayModeTests` (chaque fiche de
  l'atelier est maintenant ouverte).

### Étape 165 : le dernier assaut

- `Campaign/CampaignFinale.cs` contient toutes les règles : `GetHelp` (qui répond à l'appel), `PreparePlan` (écrit `MissionPlan.finaleHelp` au départ), `Apply` (un groupe d'ennemis en moins), `WeakenShield`, `CollectModifiers` (armure et grenade des soldats) et les textes. Les drapeaux `FinaleHelp` sont enregistrés avec le plan : une mission rechargée garde ses aides.
- `UnitEnemyType.WeakenShield(percent)` : la part de bouclier est gardée dans le type, car `Apply` est rappelé quand le personnage est activé sur la carte et remettrait le bouclier plein.
- `StoryNewsType.Finale = 44` : la nouvelle est ajoutée par `CampaignStory.CompleteChapter` juste après celle du dernier chapitre.
- Le contrôle des textes qui débordent (étape 158) couvre maintenant aussi les menus et la mission : `TextFitMenusPlayModeTests` ouvre le menu principal, les options, la simulation, la nouvelle campagne et ses options avancées, puis en mission la fiche d'un personnage, le journal de combat et la pause.

### Étape 166 : le parcours des soldats

- `Campaign/SoldierDiary.cs` : `SoldierDiary` (dans `SoldierRecord.diary`) garde les lignes et le dernier état connu du soldat. `SoldierDiaries.Update` compare cet état à l'état actuel et écrit ce qui a changé. Les autres systèmes n'ont donc rien à signaler, et un nouveau système n'a qu'une comparaison à ajouter ici.
- Appels dans `CampaignRules` : à la fin de `AdvanceHours`, et trois fois dans `ApplyMissionResult` (avant la mission, au jour de la mission, puis au retour une fois les blessures et les grades connus). Les deux derniers donnent le rapport, d'où viennent le lieu et les blessures.
- `Campaign/SoldierBiography.cs` : phrases choisies par `SoldierDiary.seed`, un nombre calculé une seule fois à partir du nom. Phrases sans accord, car le jeu ne connaît pas le genre des soldats. Une nouvelle nationalité doit y recevoir ses villes (un test le vérifie).
- `UI/SoldierStoryWindow.cs` : la fenêtre, créée au premier usage par `PersonnelHud.Story.cs`. Le bouton de la fiche est dans `SoldierSheetHud.Story.cs`, qui prévient par l'événement `StoryAsked`.
- `SoldierEventType` est enregistré par numéro : prochain numéro libre 17.

### Étape 167 : le butin des ennemis

- `Objectives/LootRules.cs` : chances, contenu, durée et textes, sans Unity (testé en EditMode). Un nouveau type d'ennemi ne laisse rien tant que sa clé n'est pas ajoutée à `Chances`.
- `Objectives/LootController.cs`, créé par `MissionMapBuilder.CreateLoot` : écoute `Unit.Eliminated` (la liste des ennemis est complétée à chaque changement de tour, pour les renforts) et `UnitMovement.AnyCellReached` pour le ramassage. Il reprend le modèle du coffre des caches, réduit (`MissionCache.ShowAs` change sa couleur).
- `UI/LootLabels.cs` : repères à l'écran, créés par `ObjectiveHud`. Annonces dans `EnemyActionAnnouncer` et `FloatingTextView`.
- `MissionSnapshot.loot` : cases, contenu et tours sont enregistrés. `MissionReport.loot…` : quantités rapportées, ajoutées à la campagne par `CampaignMaterials.Collect`.

### Étape 168 : annonce des récompenses

- `Campaign/MissionOffer.cs` (nouveau, logique pure) : `Format(state, destination, rewards, story)` rassemble ce que donnent l'objectif (mêmes réglages que `MissionRewards`) et la destination spéciale (mêmes réglages que `CampaignDistress`, `CampaignShips`, `CampaignTrust`…). Une nouvelle récompense de mission doit y être ajoutée : `MissionOfferTests` compare l'argent et la confiance annoncés à ceux que `MissionRewards.Apply` donne vraiment.
- `UI/GateScreenHud.cs` : `FormatSubtitle` écrit la deuxième ligne d'une destination, `GetTag` son étiquette. Le texte du bas a une zone limitée (`MessageTop`) et rapetisse au lieu de monter sur les symboles.
- `Maps/EnvironmentResolver.GetShortName` : le décor en un mot.
- `UI/UiList.AddRow` : si le troisième bouton est caché, le texte va jusqu'au premier bouton visible (`UseFreePlace`).

### Étape 169 : conseils avant le départ

- `Campaign/SquadAdvice.cs` (nouveau, logique pure) : `Collect` rassemble les conseils pour l'équipe choisie, `Format` en fait une ligne. Pour en ajouter un : une condition de plus dans `Collect`, toujours avec « peut-on le suivre ? » (`IsClassFree`, `CanGet`).
- `UI/SquadPreparationHud.FormatAdvice` l'affiche ; le texte du bas de la fenêtre rapetisse quand il y a beaucoup à dire.
- `CampaignProbe.GetEnemies(probe, rules)` : les types vus par la sonde, sans reconstruire la table des ennemis à chaque appelant.

### Étape 170 : demandes d'armes

- `DecisionOption.costWeapon` et `costWeaponCount` : une arme donnée, prise dans la réserve. `CampaignDecisions.Collect` écarte une décision dont une arme manque ; `CanAfford` et `Choose` la vérifient et la retirent.
- `DecisionEffects.labDays` : jours de travail offerts au laboratoire (`CampaignState.studyPoints`, comme une mission d'exploration).
- `Assets/Editor/RequestDecisionsBuilder.cs` : contenu de départ des cinq fichiers `Decision_Area51`, `Decision_Village`, `Decision_Disguise`, `Decision_OtherTeam` et `Decision_Smith`.

### Étape 171 : nouvelles pistes

- `Assets/Editor/LateTrailsBuilder.cs` : contenu de départ des fichiers `Trail_Library`, `Trail_Harvest`, `Trail_Derelict` et `Trail_Servant`. Une étape de piste accepte maintenant l'exploration, la capture et l'escorte ; `TrailTests` refuse l'exploration et l'escorte à bord d'un vaisseau.
- `CampaignTrails.PreparePlan` tire l'émissaire sans les mondes alliés (l'adresse est provisoire).
- `TextFitPlayModeTests.TheTrails_HoldTheirTexts` ouvre chaque étape de chaque piste dans les deux fenêtres qui l'affichent.

### Étape 172 : bilan du tour ennemi

- `UI/EnemyTurnRecap.cs` : classe simple (pas un composant). `Begin` note les points de vie et l'état de chacun au début du tour ennemi, `End`
  compare et rend la ligne, `Format` (statique, testée en EditMode) l'écrit. Rien n'est sauvegardé : une partie chargée commence toujours à notre tour.
- `UI/EnemyActionAnnouncer.cs` : appelle les deux au changement de phase. `Display` montre un texte pour une durée ; chaque annonce a un numéro,
  pour qu'une ancienne n'efface pas une plus récente. Le bilan n'est pas recopié dans le journal du combat, qui a déjà chaque tir.
- Tests : `EnemyTurnRecapTests`, `EnemyTurnRecapPlayModeTests`. `SaveWindowPlayModeTests` couvre en plus la fenêtre des sauvegardes (sauvegarder,
  écraser, charger, supprimer, et textes à leur place), qui n'avait pas encore de test en jeu.

### Étape 173 : à découvert

- `Combat/ExposureCheck.cs` : la règle, sans état. `Collect` donne les ennemis repérés qui auraient un soldat à découvert sur une case ; mêmes
  briques que le tir (`TargetFinder.CanSeeFrom`, `CoverEvaluator.GetCover`, `Combatant.ShotRangeInCells`).
- `Combat/SquadExposure.cs` : créé au lancement par `ObjectiveHud`. Garde la liste des soldats exposés en ce moment. Le calcul lance des rayons ;
  un nombre résume donc la situation (places, ennemis repérés) et rien n'est refait tant qu'il ne change pas.
- `UI/MoveShotPreviewHud.cs` : étiquette au-dessus de la case survolée. `UI/SquadTileStatus.cs` : nouvel état `Exposed`, le moins prioritaire.
- `Campaign/CampaignExpedition.FormatActive` : texte court de l'expédition en cours, vérifié par `TextFitPlayModeTests`.
- Rien de nouveau dans les sauvegardes. Tests : `ExposurePlayModeTests`.

### Étape 174 : l'al'kesh reste à portée, boutons superposés

- `UI/SoldierSheetHud.Ancients.cs` : `HideSkillButtons` cache les trois boutons de l'arbre de la classe, créés au même endroit que ÉVEILLER.
- `Campaign/CampaignAirspace.cs` : `AirspaceState.scoutHours` (temps avant le départ) et `scoutExcused` (le premier ne coûte rien), sauvegardés.
  `Postpone` ferme la nouvelle sans décider, `CanIntercept` dit si un combat est possible, `Depart` fait partir l'al'kesh et ajoute la nouvelle
  `ScoutLeft`. `AnnounceReady` repose la question quand le premier F-302 devient prêt. Une sauvegarde plus ancienne, sans durée, reçoit le séjour normal.
- `Campaign/CampaignAgenda.cs` : `AddScout` et `AgendaTarget.Interception`. La ligne ouvre le combat par `FundingReportHud.TryIntercept`.
- `Tests/PlayMode/ButtonOverlapChecker.cs` : cherche les boutons affichés l'un sur l'autre. Appelé par `TextFitChecker`, il surveille donc toutes les
  fenêtres déjà parcourues par les tests. Un bouton caché derrière une fenêtre opaque n'est pas un défaut.
- Tests : `AirspaceTests`, `AgendaTests`, `InterceptionPlayModeTests`, `AncientPlayModeTests` (le clic de la souris arrive bien à ÉVEILLER).

### Assemblies et tests automatiques

- `Assets/Scripts/DoorToHeaven.asmdef` : tout le code du jeu forme l'assembly **DoorToHeaven** (références : `Unity.InputSystem`, `UnityEngine.UI`). `AssemblyInfo.cs` rend les fonctions `internal` visibles aux tests.
- Les outils d'éditeur (`Assets/Editor/`) restent dans l'assembly d'éditeur par défaut, qui voit automatiquement DoorToHeaven.
- `Assets/Tests/EditMode/` : assembly **DoorToHeaven.Tests.EditMode** (éditeur uniquement, non inclus dans le jeu). Tests NUnit : recherche de chemin sur de petites grilles construites à la main (`GridPathfinderTests`, 13 tests), points d'action et tours (`ActionPointsTests`, 16 tests), points de vie (`HealthTests`, 5 tests), couverture et chance de toucher (`CoverAndHitChanceTests`, 20 tests : dont abri, réglages de l'abri et prise de flanc), résolution des tirs, coups critiques et fin de mission (`ShotResolutionTests`, 13 tests), IA ennemie (`EnemyAiTests`, 20 tests : choix de la cible, prochaine action, choix des cases de couverture et d'avancée, réglages, phase ennemie déroulée par l'IA, élimination), vigilance et abri (`OverwatchTests`, 15 tests : cône, malus du tir de réaction, réglages, textes des annonces, état de vigilance et d'abri), munitions et rechargement (`AmmoTests`, 7 tests : chargeur, tirs, rechargement, gardes qui rechargent, textes), grenades (`GrenadeTests`, 11 tests : valeurs par défaut, zone, portée, cases refusées, nombre de grenades, mode précédent, bouton, décision et réglages des gardes, annonce), classes et armes (`SoldierClassTests`, 8 tests : classe appliquée, arme choisie à la préparation, soldat blessé, particularités des armes, munitions infinies, chance de toucher, textes), compétences actives (`SkillTests`, 13 tests : repos, utilisations, voisinage des Soins, soins et points rendus, Coordination, suppression et IA, textes), compétences passives (`PassiveTests`, 8 tests : valeurs sans passif, Discipline, Observateur, Gadgets, Symbiote, textes de la fenêtre de détail, réglages de l'animation de suppression), vitesse du jeu (`GameSpeedTests`, 4 tests : vitesses, annonces lisibles, vitesse appliquée, textes), aperçu des lignes de vue (`LineOfSightPreviewTests`, 2 tests : portée, mur qui bloque la vue), brouillard de guerre (`VisionTests`, 6 tests : vision partagée, distance de vue, cases vues et changements, case sans sol, garde caché, soldats toujours visibles), déploiement (`DeploymentTests`, 2 tests : règles de placement, phase de déploiement puis tour 1), liste des personnages (`SquadListTests`, 2 tests : initiale, vignette avec portrait, sélection et élimination), groupes d'ennemis (`EnemyGroupTests`, 3 tests : mémoire des positions, soldat absent, numéro de groupe), ciblage rapide (`QuickTargetingTests`, 4 tests : lettre et chance affichées, tri, cible suivante, rotation de la caméra), fenêtre de détail (`UnitDetailsTests`, 6 tests : personnage affiché et phases, fiche d'un soldat et bonus de visée, vue et portée la nuit, fiche d'un garde, textes, sélection des gardes et touches gardées), armures (`ArmorTests`, 5 tests : armes classiques, armes destructrices et critique, dégâts sur un personnage et textes, segments de la barre et ligne F1, choix de cible des gardes), réaction à l'alerte (`AlertReactionTests`, 4 tests : meilleure case protégée, case la plus protégée sans vraie couverture, garde qui reste en place, phases et réglages), animations des personnages (`CharacterAnimationTests`, 3 tests : posture jouée, pas de couverture à découvert, orientation vers la meilleure couverture), socle de la campagne (`CampaignTests`, 6 tests : nouvelle partie, équipe, bilan et mort définitive, textes, sauvegarde et relecture, session), plan de la base (`BaseLayoutTests`, 7 tests : salles de départ (dont le super-ordinateur), emplacements, placement refusé, énergie et lits, ancienne sauvegarde, sauvegarde de l'étape 27, étages), construction (`ConstructionTests`, 13 tests : accès par une salle du même type, ordre de désactivation faute d'énergie, dernière salle construite désactivée d'abord, creusement et voisinage, prix et durée, couloirs, salles et énergie, salle unique, budget et même salle deux fois, démolition en 6 heures puis remboursement, chantiers pendant une mission, heures et jours, sauvegarde des chantiers, textes), budget (`FundingTests`, 8 tests : nouvelle partie et prochain financement, bilan mensuel, confiance et missions comptées, budget négatif qui bloque puis fait perdre la campagne, bilan positif qui remet le compte à zéro, bilan tombé pendant une mission, ancienne sauvegarde sans bilans passés, textes), personnel (`RecruitmentTests`, 12 tests : candidats du mois et classes recrutables, renouvellement au changement de mois, prix et délai d'arrivée, refus sans lit, budget ou candidat, recrue en route pendant un bilan et une mission, renommer, renvoyer, date de la mort au mémorial, ancienne sauvegarde, textes, soldats de départ avec nom et nationalité au hasard (dont le Jaffa et son dieu), noms sans doublon et longueur maximale), préparation de l'équipe et armurerie (`ArmoryTests`, 13 tests : équipement de départ gratuit, armurerie préparée une seule fois et arme des recrues, ancienne sauvegarde, catégories d'armes par classe, échanges avec le stock, armurerie active exigée, achats, emplacements de l'équipe, morts, blessés et renvoyés retirés de l'équipe, équipement rendu au renvoi, grenade consommée et équipement perdu à la mort, soldat sans grenade, textes), porte des étoiles (`GateTests`, 8 tests : 39 symboles et point d'origine, adresses, composition avec le point d'origine, désignations, dessins des symboles, destinations et scène de mission, destination dans le bilan, les 3 destinations du projet), soldats à terre (`DownedTests`, 10 tests : décompte de 3 tours, arrêt du décompte, relever un personnage, événement et nouvelle chute, auteur du dernier coup, textes de la vignette et du repère, anneau, corps centré sur sa case en diagonale, jamais dans un obstacle, soulevé au-dessus d'un sol plus haut), soins et rapport de mission (`MedicalTests`, 8 tests : 2 jours par PV manquant, lits des infirmeries actives, lits aux premiers blessés et soins plus lents sans lit, sans infirmerie, blessures après les jours de mission avec ennemis éliminés et confiance, texte du rapport, ennemis et confiance, textes des soins), progression (`ProgressionTests`, 10 tests : XP et seuils avec les compétences provisoires, XP donnée hors mission (bouton de test), XP des survivants et promotion, grade qui ne baisse pas et double promotion, compétences dans l'ordre, améliorations par classe et par grade, titres terriens et jaffas, rapport de mission, bonus de grade en mission, insigne), découverte des adresses (`DiscoveryTests`, 10 tests : une adresse tous les 10 jours, plus vite avec 2 super-ordinateurs, calcul arrêté faute d'énergie mais gardé, adresses nouvelles et valides, adresse trouvée pendant une mission, ancienne sauvegarde, liste de la porte et sauvegarde, textes et nom de la salle sur deux lignes, réglages, données du projet), sauvegarde et chargement (`SaveTests`, 14 tests : moments des sauvegardes automatiques et Ironman, règles de sauvegarde et de chargement, noms et lieu, sauvegarde rapide, Ironman et écrasement dans un seul fichier, liste triée et rotation des sauvegardes automatiques, suppression et identifiants sûrs, conversion des anciens emplacements, session normale, partie d'essai, Ironman, sauvegarde du départ qui recharge la mission, recommencer la mission, textes, réglages), arbres de compétences (`SkillTreeTests`, 12 tests : forme de l'arbre, choix limités à la branche de la spécialisation, états des cases de la fiche, choix dans l'ordre et compétence de spécialisation, classe sans arbre, conversion des compétences provisoires, fenêtre de promotion, second emplacement et bonus des compétences, bonus de munitions, déplacement, armure, tir de réaction et régénération, bonus temporaires remplacés ou additionnés, zone et chance de toucher, textes), types d'ennemis (`EnemyTypeTests`, 16 tests : modèle propre qui remplace celui du garde, caractéristiques du type appliquées, Unas et texte des capacités, rayon du commandement, bouclier puis armure mais pas au contact, effets du zat, tour perdu puis réveil, super-soldat insensible, voisinage et attaques au contact, attaque du type avant celle de l'arme, coup qui ignore le bouclier, choix du corps à corps par l'IA, case d'approche, soldat assommé visé en premier, armes récupérées après une victoire seulement, textes), cartes générées (`MapGenerationTests`, 9 tests : même graine même carte, toutes les cases accessibles depuis la zone d'arrivée sur 40 graines, zone d'arrivée plate et dégagée devant la porte, ennemis groupés et hors de vue de l'arrivée sur des cartes de 48 × 48 et 56 × 56, plan réécrit en texte puis relu, porte d'un plan écrit à la main, erreurs de `Validate`, tailles et groupes des missions d'élimination, copie des réglages), bâtiments et structures (`StructureTests`, 12 tests : murs, murets et fenêtres qui bloquent le pas et porte franchie, couverture d'un côté seulement contre un tireur placé de l'autre côté, échelle du sol au toit en un pas, case du toit choisie au-dessus de la moitié de sa hauteur, côté partagé par les deux cases et murets seuls destructibles, maison construite lue par le scan (murs, porte, fenêtre, toit, parapet, échelle), haut bloc de relief lu comme un seul étage, chaque sorte de site loin de la porte avec ses bâtiments, toutes les cases accessibles et chaque toit à échelle aussi, chemins de la zone d'arrivée au site et premier groupe d'ennemis qui le garde, carte sans site sans bâtiment, mur ni chemin, chaque sorte de site tirée selon les graines), environnements et conditions (`EnvironmentTests`, 35 tests : carte et particularités de chaque description, destinations de départ, moment de la journée gardé par la graine et ses fréquences, vue et portée de tir la nuit, plan de mission, chances des sites et maisons selon l'environnement, matériaux remplacés champ par champ, effets du canyon, de la jungle et de la plaine sur la carte, mares, mer et lave placées sans couper la carte ni toucher les caisses, 120 cartes générées comme en mission avec les vrais fichiers d'environnement, cartes sans liquide inchangées, symboles W et L, maillage et scan de l'eau, éclairages). Total : 393 tests.
- `Assets/Tests/PlayMode/` : assembly **DoorToHeaven.Tests.PlayMode** (étape 40). `MissionMapPlayModeTests`, 7 tests qui lancent vraiment la scène CombatTest : carte générée (taille, soldats dans la zone d'arrivée, ennemis avec les points de vie de leur type et leur groupe, porte ouverte, cases et couvertures de la porte, DHD), carte de test (positions du plan), mission de campagne (partie d'essai en mémoire, jamais écrite : soldats envoyés, classe, graine de la mission), village généré (étape 40b : chaque côté du plan retrouvé par la grille, portes reliées, cases des toits à la bonne hauteur, échelles reliées, un toit effaçable par toit plat, côté libre après l'ouverture d'une porte), plateau volcanique (étape 40c : la lave du plan retrouvée par la grille, aucun personnage dessus), toundra de nuit (vue de 14 cases des deux camps, éclairage de nuit), et portée la nuit (un ennemi à plus de 14 cases reste caché et n'est jamais une cible ; avec la vue de jour, il en devient une). Un message d'erreur dans la Console fait échouer le test.
- Paquet `com.unity.test-framework` 1.9.0 (version fournie avec Unity 6000.7.1f1).

Lancer les tests :
- dans Unity : *Window > General > Test Runner*, onglet **EditMode**, **Run All** ;
- sans fenêtre (Unity fermé) :
  `"C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml`
  (ajouter `-testFilter NomDuTest` pour un seul test) ;
- tests en mode Play : onglet **PlayMode** du Test Runner, ou `-testPlatform PlayMode` dans la commande ci-dessus (la scène CombatTest doit avoir été reconstruite).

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
| Cartes de mission (2026-12-24) | Générées au lancement de la scène de mission, à partir d'une graine gardée dans la partie | Une carte différente à chaque visite sans créer de scène par carte ; la graine suffit pour redonner la même carte |
| Bâtiments (2026-12-24, choix du développeur) | Murs fins sur les bords des cases, lus par la grille (`EdgeBarrier`) ; deux étages par colonne (le sol et un toit) reliés par des échelles | Comme dans XCOM, un mur sépare deux cases praticables. Deux étages suffisent pour les toits plats, sans compliquer la recherche de chemin |
| Ressources graphiques des bâtiments (2026-12-24) | Textures et modèles CC0 de Poly Haven ; matériaux, prefabs et kit créés par un outil d'éditeur | Gratuits et sans obligation de citer l'auteur (choix du Game Director) ; l'outil recrée ce qui manque sans écraser l'existant |
| Eau et lave (2026-12-24, choix du développeur) | Un calque à part lu par la grille (`GridCell.IsLiquid`), plutôt qu'un obstacle ou un trou dans le sol | Un obstacle donnerait une couverture et arrêterait les tirs ; un trou ferait disparaître la case de la vue et du brouillard de guerre |
| Portée de tir la nuit (2026-12-24, choix du développeur) | Une seule valeur, `Combatant.ShotRangeInCells` (arme, sans dépasser la vue), utilisée par toute recherche de cible | La règle « le tireur doit voir sa cible » s'applique partout de la même façon, pour les soldats comme pour les ennemis |

## Décisions techniques à prendre

- Aucune pour l'instant. (Test Framework et Assembly Definitions : installés à l'étape 6, voir « Assemblies et tests automatiques ».)
