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

## Actions possibles

- Se déplacer (1 point, ou 2 en sprint), tirer (1 point), se mettre en vigilance (touche 2, tous les points restants), se mettre à l'abri (touche 3, tous les points restants). Recharger (touche 4) et lancer une grenade (touche 5) : voir la section « Arsenal » (phase 6). Compétences propres à chaque classe : voir « Classes et compétences » (phase 7). Interagir avec un objectif, le DHD ou la porte (touche 0, 1 point) : voir « Types de missions » (étape 40d).

## Combat (validé le 2026-12-21)

### Périmètre de la première version

- Ennemis immobiles, qui ne ripostent pas : leur comportement viendra avec l'intelligence artificielle.
- Tir avec chance de toucher et dégâts, points de vie, élimination, couverture simple, victoire et défaite.
- Tour ennemi présent mais vide : après « Fin de tour », le message « Tour ennemi » s'affiche environ une seconde, puis la main revient au joueur.

### Ennemis

- Un seul type pour le prototype : « Garde » (nom provisoire), modèle provisoire en capsule rouge.
- 4 ennemis placés dans la forteresse nord-est de ForestTest, positions indiquées dans le plan texte par les lettres `a` à `d`.
- Mêmes points de vie que les soldats ; précision et arme propres aux gardes (voir « Intelligence artificielle ennemie »).

### Points de vie et dégâts

- 5 points de vie par personnage.
- Dégâts du fusil : aléatoires, de 3 à 5 (2 tirs pour éliminer une cible en général).
- Pas de coup critique pour l'instant.
- À 0 point de vie, le personnage est éliminé immédiatement et libère sa case.

### Tir

- Un tir coûte 1 point d'action sur 2 (modifié le 2026-12-21 : il ne termine plus les actions du soldat). On peut donc tirer 2 fois, se déplacer puis tirer, ou tirer puis se déplacer.
- Chance de toucher, affichée avant de tirer :

| Élément | Effet |
|---|---|
| Précision de base du tireur | 70 % |
| Cible derrière une couverture partielle | −20 % |
| Cible derrière une couverture totale | −40 % |
| Tireur plus haut que la cible (au moins 1 niveau) | +10 % |
| Limites | entre 5 % et 95 % |

- Le pourcentage affiché est honnête : tirage aléatoire pur, sans correction cachée.
- Portée maximale : 20 cases, sans pénalité de distance.
- Une seule arme : le fusil standard, décrit par un fichier de données (dossier `Assets/Data/Weapons/`).
- Munitions illimitées, pas de rechargement.

### Ligne de vue et couverture

- On ne peut viser qu'un ennemi en ligne de vue : un rayon depuis les yeux du tireur doit l'atteindre sans être arrêté par le relief ou un arbre.
- Brouillard de guerre : un garde n'est montré que si un soldat le voit (section « Brouillard de guerre », modifié le 2026-12-22).
- Couverture simple et directionnelle : un obstacle adjacent à la cible et situé entre elle et le tireur la protège.
  - Couverture partielle : rocher, ou bloc d'un niveau plus haut que la cible.
  - Couverture totale : arbre, ou bloc de 2 niveaux ou plus au-dessus de la cible.
  - Un tireur qui contourne l'obstacle (prise de flanc) annule la protection.
- Affichage de la couverture pendant l'aperçu des déplacements : voir la section « Couverture avancée et coups critiques » (livraison 12b).

### Déroulé du tir

1. Touche **1** ou bouton « Tirer » : mode visée. La zone de déplacement disparaît, les ennemis visibles sont mis en évidence.
2. Clic sur un ennemi : il devient la cible. Un panneau affiche la chance de toucher, les dégâts possibles et le détail des bonus et malus.
3. Clic gauche sur la cible ou **Entrée** : tir. **Échap** ou **clic droit** : annulation.
- En mode visée, Entrée confirme le tir et ne termine pas le tour.
- Appuyer de nouveau sur 1, ou changer de soldat (Tab, clic), annule aussi la visée. Le bouton « Tirer » devient « Annuler » en mode visée.
- Seuls les ennemis en vue et à portée peuvent être choisis ; ils sont marqués d'un cercle rouge, plus grand sous la cible choisie.

### Ciblage rapide (validé le 2026-12-22)

- Pendant toute visée d'un ennemi (tir normal, tir de l'Assaut éclair, tir de suppression), une rangée d'icônes s'affiche au-dessus des boutons d'action : une icône par ennemi qu'on peut viser.
- Chaque icône montre la lettre du garde (« A ») ; sa chance de toucher est écrite en dessous. Les actions sans taux de succès (tir de suppression) n'affichent pas de pourcentage.
- Les icônes sont rangées de la meilleure à la moins bonne chance de toucher. Les gardes hors de vue ou hors de portée n'ont pas d'icône.
- Clic sur une icône : le garde devient la cible et la caméra se tourne vers lui. Le tir reste à confirmer (Entrée, bouton ou nouveau clic sur le garde).
- Touche **W** (clavier AZERTY) en mode visée : cible suivante, avec le même recentrage de la caméra. Sans cible choisie, W prend la meilleure.
- Cliquer directement sur un garde dans la scène fonctionne toujours, sans bouger la caméra.

### Retours visuels

- Trait lumineux du tireur vers la cible (à côté en cas d'échec).
- Texte flottant : « −4 » ou « Raté ».
- Barre de vie au-dessus de chaque personnage.
- Pas de caméra cinématique ni de son pour l'instant.

### Fin de mission

- Victoire : tous les ennemis sont éliminés.
- Défaite : tous les soldats sont éliminés.
- Depuis l'étape 40d, la fin dépend du type de mission et l'escouade peut rentrer par la porte : voir « Types de missions ».
- Un message s'affiche avec un bouton « Recommencer ».

### Plus tard

- Classes, armes et compétences : section « Classes et compétences ». Grenades, rechargement et destruction des rochers : section « Arsenal ».

## Intelligence artificielle ennemie (validé le 2026-12-21)

Ces règles remplacent, pour les gardes, le périmètre « ennemis immobiles, qui ne ripostent pas » de la première version du combat.

### Réveil et alerte

- Au départ, les gardes attendent, immobiles, et ne jouent pas.
- Les gardes forment des **groupes**, définis dans le plan de la carte (section `[GROUPS]`, par exemple `1 : a b`) ; un garde absent de la section forme un groupe à lui seul. ForestTest : groupe 1 = a et b (nord de la forteresse), groupe 2 = c et d (plus au sud). (Modifié le 2026-12-22, remplace l'alerte collective des 4 gardes.)
- Un groupe passe en alerte dès qu'un de ses membres voit un soldat (jusqu'à 20 cases), ou qu'un de ses membres est pris pour cible (tir, tir de suppression, grenade qui le touche). Les autres groupes ne sont pas prévenus et restent au repos, immobiles.
- Un groupe alerté le reste jusqu'à la fin de la mission. Seuls les gardes des groupes alertés jouent.
- Chaque groupe a son comportement depuis l'étape 41 (voir « Comportements des groupes ») ; à l'origine, tous étaient en **Assaut** (se couvrir, tirer, avancer vers la dernière position connue).
- Pas d'affichage permanent de l'alerte ; une alerte pendant le tour du joueur est annoncée (voir ci-dessous).

### Comportements des groupes (étape 41, mise en place le 2026-12-24 ; à valider)

Demandé le 2026-12-22 (Poste, Patrouille, Sentinelle, Renforts). Les valeurs ont été choisies par le développeur.

| Comportement | Au repos | Une fois en alerte | Où |
|---|---|---|---|
| **Assaut** | attend | se couvre, tire, avance vers l'escouade | groupes dispersés |
| **Poste** | attend | se bat sans s'éloigner de plus de 8 cases de sa position ; s'il perd un membre, les autres passent à l'assaut | groupe qui garde le site |
| **Patrouille** | fait une boucle de 3 points, une action par tour, à 14 cases de marche au plus de son départ | assaut | groupes dispersés (4 sur 9) |
| **Sentinelle** | attend | assaut, et **alerte radio** : à la fin du tour du joueur, tous les groupes sont prévenus et connaissent la position des soldats | site (1 fois sur 4), à partir du niveau de menace 2 |
| **Renforts** | attend | se met en route dès qu'un autre groupe est en alerte, au tour ennemi suivant | un seul groupe, à partir du niveau 3 |

- **Patrouille** : elle déclenche les tirs de vigilance (décidé le 2026-12-22). Elle ne s'approche pas à moins de 18 cases de la zone d'arrivée. Si elle voit un soldat, elle joue son dernier point d'action dans la foulée. Hors de vue, elle avance vite et sans être montrée.
- **Sentinelle** : l'annonce « SENTINELLES : empêchez-les de donner l'alerte ce tour-ci » prévient le joueur. Éliminer ou assommer (zat) tout le groupe avant la fin du tour évite l'alerte. La fenêtre F1 l'indique aussi. Les autres comportements ne sont pas montrés.
- **Derniers ennemis** : quand il en reste 3 ou moins et que plus aucun n'est en alerte, ils partent à la recherche de l'escouade. Le joueur n'a pas à fouiller toute la carte.
- Carte de test : ses groupes restent en Assaut. Un plan écrit à la main peut choisir avec la section `[BEHAVIORS]` (« 2 : patrouille »).

### Compétences des ennemis (étape 42, mise en place le 2026-12-24 ; à valider)

Demandé dans le plan de développement. Le choix des compétences et leurs valeurs ont été décidés par le développeur, sur le modèle de XCOM et avec les armes de la série.

**Postures, pour tous les ennemis armés d'une arme à distance**

| Posture | Quand | Effet |
|---|---|---|
| **Vigilance** | aucun soldat en vue mais une position connue, et rien d'utile à faire ; ou 1 fois sur 2 après une avancée, s'il est protégé et qu'il lui reste 1 point | cône de 90° vers le dernier soldat repéré, jusqu'à la portée de son arme : le premier soldat qui s'y **déplace** subit un tir de réaction (−15) |
| **Abri** | blessé (40 % de ses points de vie ou moins), couvert face à ceux qui le voient, meilleur tir à moins de 45 %, dernier point d'action | −20 de plus pour le toucher, comme pour un soldat à l'abri |

Une posture dépense tous les points restants et dure jusqu'au début du tour ennemi suivant.

**Compétences propres à un type** (1 point d'action, puis 2 tours de repos)

| Type | Compétence | Effet | Quand |
|---|---|---|---|
| Officier jaffa | **Désignation** | +15 pour toucher et +10 % de critique contre un soldat, jusqu'à la fin du tour ennemi | d'autres ennemis tirent après lui (l'officier joue toujours en premier) |
| Garde d'élite | **Tir de suppression** | le soldat a −30 pour toucher et ne peut pas se déplacer à son prochain tour | son meilleur tir a moins de 45 % de chances |
| Goa'uld | **Onde de choc** (appareil à main) | 2 dégâts à tous les soldats en vue à 4 cases ou moins, couvertures ignorées, et −20 pour toucher à leur prochain tour | 2 soldats à portée, ou un seul difficile à toucher |

- **Suppression** : mêmes règles que le Tir de suppression du Jaffa (décidé le 2026-12-22 : pas de déplacement). Nouveau pour les deux camps : elle s'arrête si le tireur est éliminé, à terre ou assommé. Le joueur peut donc libérer un soldat.
- **Tirs de réaction ennemis** : seulement sur un déplacement, pas sur un soldat qui tire sans bouger (comme dans XCOM). Un ennemi caché peut surveiller : il apparaît en tirant.
- **Soldat touché en chemin** : il repart s'il tient debout. À terre ou assommé par un zat, il s'arrête sur la case où il se trouve. La même règle s'applique aux ennemis.
- **À l'écran** : losange au-dessus de l'ennemi en vigilance et cases surveillées en rouge au sol, s'il est visible ; annonces « Garde A se met en vigilance », « Officier jaffa C : Désignation sur Bravo » ; textes « DÉSIGNÉ », « SUPPRESSION », « SONNÉ −2 » ; mention « SUPPRESSION » à côté du nom du soldat. La fenêtre F1 décrit la compétence de l'ennemi.
- Réglages : `Assets/Data/Enemies/EnemyBehavior_Guard.asset` (partie « Postures et compétences ») et `Assets/Data/Skills/Skill_EnemyMark`, `Skill_EnemySuppression`, `Skill_Shockwave`.

### Renforts par anneaux de transport (étape 43, mise en place le 2026-12-24 ; à valider)

Décidé par le développeur, sur le modèle des renforts de XCOM 2 (signalés un tour à l'avance) et des anneaux de la série. Le but : garder de la tension sur le chemin du retour.

| Type de mission | Déclenchement | Niveau 1 | Niveaux 2 à 5 | Niveaux 6 à 8 |
|---|---|---|---|---|
| Récupération, sauvetage, sabotage | l'objectif est atteint (artefact pris, prisonnier libéré, charge posée) | aucune vague | 1 vague | 2 vagues |
| Élimination | un premier groupe passe en alerte | aucune | aucune | 1 vague |

- **Avertissement** : au tour ennemi qui suit le déclenchement, des cercles dorés s'allument au sol et la caméra les montre : « ANNEAUX DE TRANSPORT : renforts ennemis au prochain tour ». Le panneau OBJECTIF le rappelle en rouge. Le joueur a un tour complet pour partir ou se placer en vigilance.
- **Arrivée** : au tour ennemi d'après, les anneaux montent, un éclair, et les ennemis apparaissent. Ils courent se mettre à couvert (déplacement gratuit de 4 cases ; les soldats en vigilance peuvent tirer) mais n'attaquent qu'à partir du tour suivant. Ils connaissent la position de l'escouade.
- **Seconde vague** : un tour de répit après l'arrivée de la première, puis un nouvel avertissement.
- **Composition** : un groupe dispersé possible à ce niveau de menace (voir « Difficulté selon la campagne »), sans les groupes uniques. 2 ennemis au plus jusqu'au niveau 5 (étape 57), et toujours contre une escouade de 1 ou 2 soldats.
- **Place des anneaux** : un carré libre de 3 × 3 cases, plat et à ciel ouvert, à 6 cases au moins des soldats (10 si possible) et à 5 cases au moins de la zone d'arrivée, plutôt du côté de la porte. S'il n'y en a aucun, la vague est annulée.
- **Fin de mission** : une vague annoncée compte parmi les ennemis à vaincre. Une vague pas encore annoncée ne compte pas : tout éliminer avant l'avertissement termine la mission comme d'habitude.
- Le niveau de menace n'est toujours pas montré au joueur. Carte de test : pas de renforts.

### Réaction à l'alerte (validé le 2026-12-22)

- Quand un groupe passe en alerte **pendant le tour du joueur** (un garde voit un soldat, ou un garde du groupe est pris pour cible), il a droit à **1 déplacement gratuit** vers une couverture, qui interrompt le tour du joueur.
- L'action du joueur se termine d'abord : fin du déplacement du soldat, explosion de la grenade, tir de l'Assaut éclair. Ensuite la caméra se tourne vers les gardes visibles du groupe, l'annonce « ENNEMIS REPÉRÉS » s'affiche, les gardes courent à couvert l'un après l'autre, puis la main revient au joueur (caméra recentrée sur le soldat sélectionné).
- Distance : au plus **4 cases** (réglage « Distance du déplacement d'alerte » dans EnemyBehavior_Guard). Le garde va sur la case la mieux protégée : exposée à découvert au moins de soldats, puis couverte face au soldat connu le plus proche, puis couverture complète. Sans vraie couverture accessible, il va quand même sur la case la plus protégée possible ; s'il est déjà le mieux protégé possible, il reste en place. Un garde sous suppression ne bouge pas.
- Le déplacement ne coûte rien : les gardes gardent leurs 2 points d'action au tour ennemi suivant.
- Il **déclenche les tirs de vigilance** des soldats, avec le malus habituel.
- Brouillard de guerre : la caméra et l'annonce ne concernent que les gardes visibles ; un garde caché court sans être montré, mais devient visible si sa course l'amène dans le champ de vision des soldats. Si aucun garde du groupe n'est visible, il n'y a ni annonce ni mouvement de caméra.
- Une fois à couvert, les gardes peuvent repérer d'autres soldats et alerter d'autres groupes, qui ont à leur tour leur déplacement gratuit.
- Pendant le tour ennemi, un groupe qui passe en alerte n'a pas ce déplacement : il joue normalement à son tour.
- Pendant l'interruption, le joueur ne peut rien faire (touches, clics, caméra, fin de tour).

### Caractéristiques des gardes

- 2 points d'action, mêmes coûts que les soldats : déplacement bleu 1 point, sprint jaune 2 points, tir 1 point.
- Un garde peut donc tirer 2 fois par tour.
- Précision 55 (soldats : 70 ; 65 jusqu'au 2026-12-23).
- Arme « Fusil de garde » : 1 à 2 dégâts par tir réussi (1 à 3 jusqu'au 2026-12-23), portée 20 cases. Les armes des soldats ne changent pas (3 à 5).
- Règles de tir identiques à celles du joueur : ligne de vue, portée, couverture (−20 / −40), bonus de hauteur, chance de toucher bornée entre 5 et 95 %.

### Comportement : d'abord se mettre à couvert, ensuite tirer

- « À couvert » : au moins une couverture partielle face à chaque soldat qui voit le garde (même règle que pour les tirs du joueur : côté qui fait face au tireur, cône de 120°). Si aucune case ne protège de tous, la case qui protège du plus grand nombre de soldats est la meilleure.
- Garde déjà à couvert et soldat en vue : il tire 2 fois.
- Garde à découvert, et case couverte atteignable avec 1 point (zone bleue) : il s'y déplace, puis tire avec son second point. Choix de la case, dans l'ordre : d'où il peut tirer, couverture totale plutôt que partielle, meilleure chance de toucher.
- Garde à découvert, et aucune case couverte atteignable avec 1 point : il sprinte (2 points) vers une case couverte de la zone jaune et ne tire pas ce tour-ci. Si aucune case couverte n'est atteignable même en sprintant, il reste sur place et tire 2 fois.
- Garde à couvert mais aucun soldat en vue : il avance vers la **dernière position connue** d'un soldat (vue par un membre de son groupe) et termine si possible sur une case couverte. Il peut quitter la forteresse. Une position revue par le groupe sans le soldat est oubliée ; sans aucune position connue, il reste à son poste. (Modifié le 2026-12-22 : auparavant il connaissait toujours la position des soldats.)
- Choix de la cible, à chaque tir (recalculé pour le second tir) : la meilleure chance de toucher ; à égalité, le soldat qui a le moins de points de vie.
- Entre deux choix presque aussi bons, un peu de hasard pour ne pas être trop prévisible.
- Pas de repli quand un garde est blessé, pour l'instant.

Précisions de mise en œuvre (livraison 10b). Les valeurs chiffrées (précision, distances, seuils, pauses) se règlent dans le fichier `Assets/Data/Enemies/EnemyBehavior_Guard.asset` (livraison 10c) :

- Le garde décide action par action : après chaque déplacement ou tir, sa situation est réévaluée.
- Une case que personne ne voit compte comme « à couvert ». Parmi les cases couvertes de la zone bleue, celles d'où il peut tirer passent en premier ; s'il ne trouve qu'une case cachée, il s'y rend et y reste ce tour-ci, sans tirer.
- « La case qui protège du plus grand nombre de soldats » (aucune case ne protège de tous, même en sprintant) : il va sur la case de la zone bleue qui le laisse exposé au moins de soldats, si elle fait mieux que sa case actuelle, puis tire ; sinon il reste et tire 2 fois.
- Une seule recherche de couverture par tour : une fois qu'il a cherché à se couvrir, il tire (ou reste caché).
- Avancer : un déplacement en zone bleue à la fois (1 point), ce qui lui permet de tirer avec le second point s'il voit un soldat en arrivant. Il choisit la case la plus proche du soldat le plus proche ; une case sans couverture du côté de ce soldat (ou vue à découvert par un soldat) compte comme 3 m plus loin. Il faut se rapprocher d'au moins 1 m, sinon il attend.
- Hasard : entre deux cases dont la chance de toucher diffère d'au plus 5 points (ou, pour avancer, dont le score diffère d'au plus 0,5 m), le choix se fait au hasard.
- Portée des menaces : un soldat menace une case s'il la voit à 20 cases ou moins (portée de son fusil).

### Déroulé du tour ennemi

- Les gardes alertés jouent l'un après l'autre ; la caméra se centre sur celui qui agit, avec une courte pause (environ 0,5 s) entre les actions.
- Chaque tir est annoncé (ex. « Garde A tire sur Bravo (55 %) »), puis affiché comme ceux du joueur : trait lumineux, « −N » ou « Raté ».
- Pas d'accélération du tour ennemi pour l'instant.

### Conséquences pour le joueur

- Un soldat à 0 point de vie est éliminé comme un garde (chute, disparition, case libérée, plus sélectionnable). S'il était sélectionné, le soldat suivant encore en vie est sélectionné.
- Défaite quand les 4 soldats sont éliminés : écran « DÉFAITE » et bouton « Recommencer ».

### Livraisons

| # | Contenu |
|---|---|
| 10a | Alerte collective et riposte sur place : 2 tirs par garde sans déplacement, fusil de garde, caméra qui suit, mort des soldats, défaite possible |
| 10b | Couvert puis tir : déplacements, règles de couverture, avancée vers les soldats |
| 10c | Finitions : annonce des tirs, réglages d'équilibrage dans un fichier de données, documentation |

## Vigilance (validé le 2026-12-22)

Un soldat en vigilance tire automatiquement sur un garde qui se déplace dans la zone qu'il surveille, pendant le tour ennemi.

### Activation

- Il faut au moins 1 point d'action. La vigilance dépense tous les points restants et termine le tour du soldat.
- Touche **2**, ou bouton « VIGILANCE (2) » dans la ligne d'actions.
- Le joueur choisit la direction surveillée : un cône partant du soldat (voir « Zone surveillée »).
- Une fois activée, la vigilance ne peut pas être annulée.
- Elle dure jusqu'au premier tir de réaction, ou au plus tard jusqu'au début du tour suivant du joueur.

### Zone surveillée

- Un cône orienté par le joueur, partant du soldat, jusqu'à la portée de son arme (20 cases ; 14 cases la nuit, étape 40c).
- Un garde est surveillé s'il se trouve dans ce cône et dans la ligne de vue du soldat.
- Ouverture du cône : 90°.
- Choix de la direction : après la touche 2, le cône suit la souris autour du soldat ; clic gauche pour valider ; Échap ou clic droit pour abandonner sans rien dépenser.
- Pendant le choix : éventail translucide au sol sur 20 cases, formé des cases dont le centre est dans le cône, chacune colorée à sa hauteur ; les cases que le soldat ne voit pas (pas de ligne de vue) sont en vert plus sombre : un garde qui s'y trouve ne déclenche pas de tir de réaction (décidé le 2026-12-22) ; les gardes qui seraient surveillés depuis cette direction sont entourés de rouge.
- Après validation : le cône reste affiché en plus pâle tant que la vigilance est active, y compris pendant le tour ennemi, avec la même distinction des cases sans ligne de vue.

### Déclenchement et tir de réaction

- Déclenché par un garde qui se déplace et entre dans la zone surveillée : le soldat tire sur la première case du trajet où le garde y est.
- Déclenché aussi par un garde qui tire depuis la zone surveillée (décidé le 2026-12-22) : le tir de réaction a lieu **avant** le tir du garde. Si le garde est éliminé, il ne tire pas.
- Un seul tir de réaction par vigilance.
- Chance de toucher : mêmes règles qu'un tir normal (couverture du garde sur la case où il se trouve, bonus de hauteur), avec un malus de −15 pour le tir de réaction (réglable dans le fichier `Assets/Data/Soldiers/OverwatchSettings.asset`, comme l'ouverture du cône).
- Dégâts de l'arme du soldat, sans changement (3 à 5).
- Le déplacement du garde s'interrompt le temps du tir. S'il survit, il termine son déplacement (ou tire) et poursuit son tour ; s'il est éliminé, son tour s'arrête.
- Plusieurs soldats en vigilance : chacun peut tirer une fois, l'un après l'autre, sur le même garde ou sur des gardes différents.

### Les gardes

- Les ennemis se mettent aussi en vigilance depuis l'étape 42 (voir « Compétences des ennemis »).
- Ils ignorent la vigilance des soldats : ils n'évitent pas les zones surveillées.

### Présentation

- Soldat en vigilance : marqueur au-dessus de la tête (losange lumineux), mention « Vigilance » dans le panneau du soldat ; ses points d'action sont à 0, son cercle de sélection est donc gris.
- Tir de réaction : la caméra se centre sur le garde, le bandeau annonce « Bravo : tir de réaction sur Garde A (40 %) », puis même trait lumineux et même texte flottant que les autres tirs.

### Livraisons

| # | Contenu |
|---|---|
| 11a | Mécanique : activation (touche 2, bouton), choix du cône, état de vigilance, déclenchement pendant le déplacement des gardes, tir de réaction avec malus, tests automatiques |
| 11b | Présentation : marqueur au-dessus du soldat, mention dans le panneau, annonce et caméra pendant le tir de réaction, réglages dans un fichier de données |

## Couverture avancée et coups critiques (validé le 2026-12-22)

### Coups critiques

- Chaque tir réussi a 10 % de chance d'être un coup critique, quelle que soit la position (pas de bonus de prise de flanc).
- Le critique n'est tiré que si le tir touche : sur un tir à 60 %, la chance réelle de critique est d'environ 6 %.
- Un critique ajoute +2 dégâts : fusil des soldats 5 à 7, fusil des gardes 3 à 5.
- Chance et bonus de critique sont des caractéristiques de l'arme (fichier de données de l'arme).
- Mêmes règles pour les gardes et pour les tirs de réaction.

### Se mettre à l'abri

- Touche **3**, ou bouton « ABRI (3) » dans la ligne d'actions.
- Il faut au moins 1 point d'action et au moins une couverture sur un des 4 côtés de la case. L'action dépense tous les points restants.
- Jusqu'au début du tour suivant du joueur, la couverture du soldat compte un cran de plus : partielle (−20 %) devient −40 %, totale (−40 %) devient −60 %.
- Le bonus ne s'applique que si le soldat est couvert face au tireur : un garde qui le prend de flanc ne subit aucun malus.
- Abri et vigilance ne se cumulent pas (les deux dépensent tous les points).
- Les gardes ne se mettent pas à l'abri (pour l'instant).

### Aperçu tactique (au survol d'une case de déplacement)

- Boucliers sur les côtés protégés de la case survolée : demi-bouclier = couverture partielle, bouclier plein = totale.
- Hors aperçu de déplacement, les boucliers restent affichés sur la case du soldat sélectionné (sauf pendant qu'il se déplace) : le joueur vérifie qu'il est bien à couvert.

### Présentation

- Panneau de visée : ligne « Critique : 10 % (+2 dégâts) » ; mention « Pris de flanc » si la cible a des couvertures mais aucune face au tireur, « À découvert » si elle n'en a aucune ; ligne « À l'abri » dans le détail du calcul.
- Coup critique : texte flottant « CRITIQUE −6 » en orange et trait lumineux plus épais.
- Soldat à l'abri : mention « À L'ABRI » dans le panneau du soldat (pas de marqueur au-dessus de la tête, choix du Game Director).

### Livraisons

| # | Contenu |
|---|---|
| 12a | Règles : coups critiques, se mettre à l'abri (touche, bouton, mention), panneau de visée, retours visuels des critiques, tests automatiques |
| 12b | Aperçu tactique : boucliers sur la case survolée, réglages de l'abri dans un fichier de données |

Réglage : le malus de l'abri (20 par défaut) se modifie dans `Assets/Data/Soldiers/HunkerSettings.asset`, même pendant le jeu.

## Arsenal : rechargement et grenades (validé le 2026-12-22)

### Rechargement

- Chargeur de 4 tirs (caractéristique de l'arme, fichier de données de l'arme). Chaque personnage commence la mission chargeur plein.
- Chaque tir dépense 1 munition, tir de réaction compris.
- Chargeur vide : impossible de tirer ni de se mettre en vigilance ; message « Chargeur vide — rechargez (4) ».
- Recharger : touche **4** ou bouton « RECHARGER (4) », coûte 1 point d'action, impossible si le chargeur est plein.
- Les gardes suivent la même règle : un garde qui voudrait tirer avec un chargeur vide recharge à la place.
- Affichage : ligne « Munitions : 3/4 » dans le panneau du soldat ; annonce « Garde X recharge ».

### Grenades

- 1 grenade par soldat et par mission, 1 par garde.
- Touche **5** ou bouton « GRENADE ×1 (5) » (nombre de grenades restantes), dans la ligne d'actions : coûte 1 point d'action.
- Portée : 10 cases, sur une case visible par le lanceur (pas de lancer par-dessus un mur).
- Explosion en carré de 3 × 3 cases autour du point d'impact, quel que soit le niveau des cases.
- 3 dégâts fixes à chaque personnage dans la zone : la grenade touche toujours et ignore la couverture.
- Tir ami : les soldats pris dans la zone sont blessés aussi.
- Destruction : les rochers (couvertures partielles) de la zone sont détruits ; les arbres et le relief résistent.
- Une grenade alerte le groupe de chaque garde qu'elle touche (modifié le 2026-12-22 : plus d'alerte générale au bruit).
- Visée : la zone d'explosion suit la souris, les personnages qui seront touchés et les rochers qui seront détruits sont signalés ; clic gauche pour lancer, clic droit ou Échap pour annuler.
- Affichage de la visée : carrés orange sur les 9 cases (gris si le lancer est impossible, avec la raison : « Hors de portée », « Case non visible »), cercles rouges sous les personnages touchés, croix rouge au-dessus des rochers détruits ; panneau « GRENADE » avec la liste des touchés (tir ami en orange).
- Lancer : petite grenade en arc, puis éclair orange et textes « −3 » au-dessus des personnages touchés.
- Réglages (dégâts, rayon, portée, nombre) dans un fichier de données.

### Grenades des gardes

- Un garde lance sa grenade, au lieu de tirer, si elle touche au moins 2 soldats, ou 1 seul soldat qu'il ne peut toucher au fusil qu'à moins de 40 %.
- Jamais si la zone toucherait un autre garde.
- Annonce « Garde X lance une grenade (2 soldats visés) », caméra sur le point d'impact, puis le lancer.
- Comme pour un tir, les soldats en vigilance qui surveillent le garde font leur tir de réaction juste avant le lancer.
- Un garde dont le chargeur est vide peut lancer sa grenade au lieu de recharger.
- Réglages (2 soldats, 40 %) dans le fichier d'équilibrage des gardes (EnemyBehavior_Guard, section « Grenade »).

### Livraisons

| # | Contenu |
|---|---|
| 13a | Rechargement : munitions des soldats et des gardes, touche et bouton, affichage, IA qui recharge |
| 13b | Grenades du joueur : mode visée, zone, dégâts, tir ami, destruction des rochers, trajectoire et explosion |
| 13c | Grenades des gardes : décision de l'IA, annonce et caméra, réglages |

## Classes et compétences (validé le 2026-12-22)

### Classes

Quatre classes inspirées de l'univers Stargate, une par soldat :

| Soldat | Classe | Rôle | Points de vie | Arme |
|---|---|---|---|---|
| Alpha | Soldat | Assaut | 5 | Fusil d'assaut |
| Bravo | Scientifique | Technologie et gadgets | 5 | Fusil standard |
| Charlie | Jaffa | Encaisser les coups (« tank ») | 7 | Lance Jaffa |
| Delta | Archéologue | Soutien des partenaires et surveillance | 5 | Arme de poing |

- Les noms (Alpha à Delta) sont provisoires : la gestion des noms et des soldats viendra avec la campagne.
- Affichage : nom de la classe à côté du nom du soldat dans le panneau en bas à gauche (« ALPHA — SOLDAT »).

### Armes

| Arme | Dégâts | Portée | Chargeur | Particularité |
|---|---|---|---|---|
| Fusil d'assaut | 3 à 5 | 20 | 4 | Critique 20 % |
| Fusil standard | 2 à 4 | 20 | 4 | — |
| Lance Jaffa | 4 à 6 | 15 | Infini (jamais besoin de recharger) | −10 % pour toucher |
| Arme de poing | 2 à 3 | 12 | 6 | +10 % pour toucher à 6 cases ou moins |

- Critique : 10 % (+2 dégâts) sauf mention contraire. Les gardes gardent leur fusil.
- La lance Jaffa est **destructrice d'armure** (voir « Armures »).

### Armures (validé le 2026-12-22)

- Points d'armure en plus des points de vie : l'armure encaisse les dégâts en premier, tant qu'il lui reste des points. Détruite, elle ne protège plus jusqu'à la fin de la mission.
- Porteurs pour l'instant : le Soldat (Gilet tactique) et le Jaffa (Armure Jaffa), 1 point chacun ; tous les gardes, 1 point (Armure légère de garde, depuis le 2026-12-23). L'Armure de garde (2 points) est gardée pour des ennemis plus forts. Plus tard, n'importe quel soldat selon l'équipement choisi avant la mission. Chaque armure a son fichier de réglages (Assets/Data/Armors) : nom, points, description.
- **Armes classiques** (fusils, arme de poing) : l'armure absorbe tous les dégâts jusqu'à sa destruction, mais s'use lentement : 3 dégâts absorbés détruisent 1 point d'armure (l'usure se cumule d'un tir à l'autre). Une armure de 2 points absorbe donc 6 dégâts classiques. Exemple : un tir de 4 sur une armure intacte de 2 points est absorbé ; l'armure passe à 1 point (usure 1/3) ; le tir suivant de 4 finit l'armure (2 dégâts) et retire 2 points de vie.
- **Armes destructrices** (lance Jaffa, grenades) : chaque dégât absorbé détruit 1 point d'armure. Exemple : 4 dégâts sur une armure de 2 = 2 points d'armure et 2 points de vie.
- **Coup critique** : il ignore l'armure (tous les dégâts aux points de vie, l'armure n'est pas abîmée).
- Un tir entièrement arrêté affiche « Absorbé » (en bleu) ; sinon le texte flottant indique les points de vie perdus.
- Affichage : barre d'armure bleue juste au-dessus de la barre de vie, un segment par point ; le dernier point restant se vide d'un tiers par dégât d'usure, un point détruit laisse un segment gris foncé. Ligne « Armure » dans la fenêtre de détail (F1) et mention « destructrice d'armure » sur l'arme.
- Les gardes visent, à chance de toucher égale, le soldat qui a le moins d'armure (puis le moins de points de vie).

### Compétences

Une compétence active et une passive par classe. Chaque compétence active a son propre bouton, affiché seulement pour la classe concernée. Depuis l'étape 37, une seconde compétence active vient de la spécialisation (touche 8, voir « Arbres de compétences et spécialisations »).

| Classe | Compétence active | Compétence passive |
|---|---|---|
| Soldat | **Assaut éclair** : se déplacer puis tirer, 1 point, repos de 2 tours | **Discipline** : son tir de réaction en vigilance n'a pas le malus de −15 % |
| Scientifique | **Soins** : +3 points de vie à un soldat voisin ou à lui-même (sans dépasser le maximum), 1 point, 2 fois par mission | **Gadgets** : 2 grenades au lieu d'1 |
| Jaffa | **Tir de suppression** : la cible a −30 % pour toucher jusqu'à la fin de son tour suivant, sans dégâts, 1 point, repos d'1 tour | **Symbiote** : récupère 1 point de vie au début de chaque tour (sans dépasser le maximum) |
| Archéologue | **Coordination** : un allié en vue à 5 cases ou moins regagne 1 point d'action, gratuite, repos de 3 tours | **Observateur** : son cône de vigilance est de 120° au lieu de 90° |

- Temps de repos : nombre de tours du joueur pendant lesquels la compétence est indisponible après usage. Seuls les Soins sont limités en nombre (2 par mission).
- Le Tir de précision (+20 % pour toucher, +2 dégâts, repos de 2 tours) est mis de côté pour la progression.

### Compétences actives : règles détaillées (validé le 2026-12-22)

- Touche **6** et bouton à la fin de la ligne d'actions, avec le nom de la compétence du soldat sélectionné (« SOINS ×2 (6) ») ; pendant le repos : « REPOS 2 », bouton grisé. La touche 7 sert à STABILISER ; la compétence de spécialisation (étape 37) a la touche **8** et son propre bouton.
- Repos : compétence utilisée au tour 3 avec un repos de 2 tours, indisponible aux tours 4 et 5, de nouveau disponible au tour 6.
- **Assaut éclair** : la zone bleue s'affiche (toutes ses cases) ; clic droit pour se déplacer. Le point et le repos sont dépensés au départ. À l'arrivée, la visée s'ouvre pour un tir sans coût supplémentaire ; on peut y renoncer (Échap), et s'il n'y a aucun ennemi en vue, le tir est perdu. Avant le déplacement, Échap ou la touche 6 annulent sans rien dépenser.
- **Tir de suppression** : même choix de cible qu'un tir (ligne de vue, portée de la lance Jaffa) ; pas de jet ni de dégâts, l'effet s'applique toujours. Le garde touché a −30 % sur ses tirs jusqu'à la fin de son prochain tour (losange orange au-dessus de lui, ligne « Sous suppression » dans le détail). Tant que l'effet dure, le Jaffa tire à intervalle régulier un trait orange qui passe juste à côté du garde : simple animation, sans jet ni dégâts (ajouté le 2026-12-22). Les grenades ne sont pas concernées. Un personnage sous suppression **ne peut pas se déplacer** (modifié le 2026-12-22, remplace « préfère se mettre à couvert ») : un garde qui voulait aller à couvert tire depuis sa case avec le malus, un garde qui voulait avancer attend. Les soldats ne pouvant pas encore être mis sous suppression, la règle ne concerne pour l'instant que les gardes. Mettre un garde sous suppression alerte les gardes.
- **Coordination** : gratuite (seulement le repos de 3 tours). Allié autre que l'Archéologue, en vue, à **5 cases** ou moins, à qui il manque au moins 1 point (le maximum de 2 n'est jamais dépassé), ni en vigilance ni à l'abri. Cercle vert sous les alliés possibles, clic gauche pour choisir.
- **Soins** : soldat blessé (ou **à terre**, étape 33 : il se relève avec les 3 PV des Soins) sur la case du Scientifique ou l'une des 8 cases autour (diagonales comprises) ; un soldat à pleine santé ne peut pas être choisi. Cercle vert, clic gauche pour choisir. Avec ses 2 points, le Scientifique peut d'abord se déplacer dans la zone bleue (clic droit) pour s'approcher d'un blessé, puis soigner : 2 points au total, un seul déplacement (modifié le 2026-12-22).
- Retours : « +3 PV », « +1 PA » ou « SUPPRESSION » au-dessus de la cible.
- Pendant la visée d'une compétence (Tir de suppression, tir de l'Assaut éclair), seul le bouton de la compétence devient « ANNULER » (touche 6) ; le bouton TIRER reste « TIRER (1) », grisé, et la touche 1 n'annule pas.
- Réglages de l'animation du tir de suppression (intervalle, variation, durée d'un trait, écart) dans le fichier `Assets/Data/Skills/SuppressionFireSettings.asset`.

### Compétences passives : règles détaillées (validé le 2026-12-22)

- Elles agissent toutes seules, sans bouton. Chaque passif est un fichier modifiable (`Assets/Data/Skills/Passive_….asset`) relié à sa classe.
- **Discipline** (Soldat) : son tir de réaction en vigilance n'a aucun malus (valeur 0 dans le fichier).
- **Gadgets** (Scientifique) : 2 grenades au début de la mission.
- **Symbiote** (Jaffa) : au début de chaque tour du joueur, s'il est blessé et encore en jeu, il récupère 1 point de vie (sans dépasser le maximum) ; « +1 PV » apparaît au-dessus de lui.
- **Observateur** (Archéologue) : son cône de vigilance est de 120° (aperçu pendant le choix, cône affiché et tirs de réaction).
- Le passif n'est pas rappelé pendant le choix de la vigilance : il est consultable dans la **fenêtre de détail** (touche **F1**, voir « Interface »).

### Livraisons

| # | Contenu |
|---|---|
| 14a | Classes, armes, points de vie, affichage de la classe dans le panneau du soldat |
| 14b | Compétences actives (boutons propres à chaque classe, repos en tours, Soins limités à 2) |
| 14c | Compétences passives, réglages, finitions |

## Vitesse du jeu (validé le 2026-12-22)

- Trois vitesses : ×1 (normale), ×2, ×4, choisies avec trois boutons « ×1 », « ×2 », « ×4 » en haut à droite ; le bouton de la vitesse en cours est mis en évidence.
- La vitesse accélère tout le jeu : déplacements et tirs des soldats et des gardes, pauses du tour ennemi, tirs de réaction, grenades, animations.
- La caméra pilotée au clavier et à la souris garde sa vitesse ; ses recentrages automatiques (sur un garde qui joue) suivent la vitesse choisie.
- Les annonces (« Garde A tire sur Bravo (55 %) ») accélèrent aussi, mais restent affichées au moins 0,4 seconde avant l'action.
- La vitesse en cours n'est pas enregistrée : chaque lancement, et chaque « Recommencer », repart à la vitesse choisie dans le menu des options (×1 au départ).

## Prévisualisation des lignes de vue (validé le 2026-12-22)

- Pendant le survol d'une case de destination, un trait blanc fin et droit relie les yeux du soldat (sur cette case) au torse de chaque garde qu'il pourrait viser depuis là : ligne de vue **et** portée de son arme, exactement la règle du tir.
- Les gardes qu'on ne verrait pas n'ont pas de trait ni de marqueur. Pas de chance de toucher affichée.
- Actif pour tous les déplacements (normal, Assaut éclair, approche des Soins), pour que le joueur anticipe ses mouvements.
- La ligne de vue étant symétrique, un garde relié par un trait pourra aussi voir le soldat sur cette case.

## Brouillard de guerre (validé le 2026-12-22)

- Distance de vue des soldats : 20 cases (comme la portée des fusils et la vue des gardes), avec la même ligne de vue que pour le tir. La nuit : 14 cases, pour les soldats et les gardes (étape 40c).
- Vision partagée : un garde vu par un soldat est montré à toute l'escouade. Pour lui tirer dessus, le tireur doit toujours le voir lui-même. La nuit, un tir ne dépasse donc pas 14 cases. Seule exception : la lunette du fusil de précision (étape 132).
- Au départ de la mission, tous les gardes sont cachés jusqu'à ce qu'un soldat les voie.
- Un garde caché garde son modèle, sa barre de vie et ses marqueurs invisibles ; il existe et agit normalement.
- La vue est recalculée à chaque case atteinte pendant un déplacement (soldat ou garde), à chaque élimination et quand un rocher est détruit : un garde apparaît dès qu'il entre dans le champ de vision.
- Tour ennemi : un garde caché agit sans être montré (pas de caméra, pas d'annonce, pas de pause). Un garde qui tire ou lance une grenade **se trahit** : il apparaît, puis redevient caché au prochain recalcul où personne ne le voit (décidé par le développeur, à valider).
- Aperçu des lignes de vue : traits seulement vers les gardes déjà repérés.
- Grenades : le lancer reste possible vers une case non vue, les dégâts s'appliquent aux gardes cachés, mais rien ne les signale (ni cercle, ni nom, ni « −N »).
- Sol (17b) : chaque case qu'aucun soldat ne voit est couverte d'un voile sombre, mis à jour à chaque case franchie par un soldat, à chaque élimination de soldat et quand un rocher est détruit. Une case est « vue » si un garde qui s'y tiendrait serait montré (même règle).
- Silhouettes (17b) : quand un garde déjà vu sort du champ de vision, une silhouette grise translucide reste à sa dernière position connue. Elle disparaît quand le garde réapparaît, quand un soldat revoit cette case (le garde n'y est plus) ou quand le garde est éliminé. Pas de silhouette au départ de la mission.

| # | Contenu |
|---|---|
| 17a | Vision partagée, gardes cachés ou montrés, adaptations (tour ennemi, aperçus, marqueurs, grenades) |
| 17b | Sol assombri hors de vue, silhouettes à la dernière position connue |

## Phase de déploiement (validé le 2026-12-22)

- Avant le tour 1, le joueur place ses soldats dans la zone de déploiement de la carte, dessinée dans son plan avec le symbole `D` (les positions de départ 1 à 9 en font partie). La taille dépend de chaque carte ; ForestTest : 5 × 5 cases au sud-ouest.
- Les soldats commencent sur leurs positions du plan ; le joueur ajuste s'il le souhaite.
- Placement : clic gauche sur un soldat pour le sélectionner, puis clic gauche sur une case libre de la zone (ou clic droit sur une case). Clic droit sur un autre soldat : les deux échangent leurs places.
- La zone est affichée en vert pendant le déploiement. Le compteur affiche « DÉPLOIEMENT », la ligne d'actions est cachée, un panneau d'aide s'affiche ; la fenêtre de détail (F1) reste disponible.
- Brouillard : le sol assombri suit le placement, mais aucun garde ne peut être révélé pendant le déploiement. La vue est calculée au lancement.
- Les gardes ne réagissent qu'à partir du tour 1 : un soldat déployé dans leur champ de vision les alertera au premier tour ennemi.
- Lancement : bouton « COMMENCER LA MISSION (Entrée) » à la place de « FIN DE TOUR ». La touche Entrée qui lance la mission ne termine pas aussi le tour 1.
- Une carte sans zone `D` commence directement au tour 1.

## Rendu des personnages (validé le 2026-12-22)

- Modèles 3D réalistes gratuits (Mixamo), téléchargés par le Game Director : un modèle pour tous les soldats, un modèle pour tous les gardes. Pas de distinction de classe sur le modèle.
- Tenue réaliste : aucune couleur d'équipe n'est appliquée sur le modèle (la couleur du soldat reste utilisée dans l'interface).
- Arme non visible pour l'instant.
- Animations : attente debout, marche (déplacement à 1 point d'action), course (déplacement à 2 points, Assaut éclair, réaction à l'alerte), tir, accroupi à couvert, blessure, mort.
- À l'arrêt, un personnage à côté d'une couverture (partielle ou totale) s'accroupit, tourné vers la meilleure couverture voisine. Il fait face à sa cible quand il tire, et regarde dans le sens de la marche quand il se déplace.
- À la mort, l'animation de mort est jouée, puis le corps disparaît.
- Taille des modèles : ramenés à 1,80 m (cases de 1 m).

## Base et campagne (validé le 2026-12-22)

Vision d'ensemble et étapes : DevelopmentPlan.md, Phase 8.

- Temps : des jours qui passent, avec un calendrier (comme XCOM). Départ le 1 janvier 2027. Une mission dure 1 jour pour l'instant ; la construction, les soins et le financement compteront en jours.
- (Remplacé à l'étape 36, voir « Sauvegarde et chargement ».) Sauvegarde : 3 emplacements. La partie est sauvegardée automatiquement dans son emplacement (nouvelle partie, fin de mission). La fin de mission est sauvegardée tout de suite : quitter le jeu ne permet pas d'annuler les pertes.
- (Remplacé à l'étape 36.) Menu principal au démarrage : Continuer (dernière partie sauvegardée), Nouvelle partie (choix de l'emplacement ; écraser une partie demande un second clic), Charger, Quitter.
- Soldats de départ : 6 soldats, un de chaque classe plus un Soldat (Assaut éclair) et un Scientifique : Alpha (Soldat), Bravo (Scientifique), Charlie (Jaffa), Delta (Archéologue), Echo (Soldat), Foxtrot (Scientifique). Depuis l'étape 30 (validé le 2026-12-22), ces noms ne servent plus : à chaque nouvelle partie, les soldats de départ gardent leur classe mais reçoivent un nom et une nationalité au hasard, comme des recrues.
- Mort définitive : un soldat éliminé en mission disparaît de la campagne (affiché « Mort au combat » dans la liste).
- Monnaie : dollars (« Budget : 1 000 000 $ » au départ).
- (Remplacé par la vue de la base, voir ci-dessous.) - Écran provisoire de la base (en attendant la vue 3D isométrique) : date, budget, liste des soldats, rapport de la dernière mission, équipe de la prochaine mission, bouton « LANCER LA MISSION », retour au menu principal.
- Mission : pour l'instant la scène CombatTest, avec les 4 premiers soldats vivants (remplacé à l'étape 31 par la préparation de l'équipe, voir plus bas). En fin de mission, « RETOUR À LA BASE » remplace « RECOMMENCER ».
- (Remplacé à l'étape 33.) Les survivants reviennent en pleine forme jusqu'à l'infirmerie. Depuis l'étape 33, un survivant qui a perdu des points de vie revient blessé (voir « Retour de mission, blessures et soldats à terre »).

### Vue de la base (validé le 2026-12-22)

- Base souterraine en 3D, vue en biais (proche de l'isométrique), un étage à la fois : les autres étages sont masqués. Page précédente / Page suivante ou les boutons MONTER / DESCENDRE changent d'étage.
- Caméra : les mêmes touches qu'en combat (ZQSD ou clic molette, molette pour le zoom, A/E pour tourner par quart de tour), limitée à l'étage.
- Chaque étage : 8 × 5 emplacements. La rangée du milieu est un couloir, avec un ascenseur et un escalier qui relient les étages (l'escalier servira peut-être plus tard). Les emplacements libres sont de la roche à creuser.
- Tailles des salles : salle de la porte 2 × 2, salle de commandement 2 × 1, les autres 1 × 1.
- Disposition de départ : étage 1 caserne, armurerie, infirmerie ; étage 2 générateur et super-ordinateur à côté (étape 35) ; étage 3 salle de la porte et salle de commandement à côté.
- Intérieurs simplifiés en formes simples : lits superposés, râteliers et caisses, lits médicaux, réacteur, anneau de la porte avec rampe, postes de contrôle et table de briefing. Murs bas pour voir l'intérieur ; nom de la salle au-dessus.
- Clic sur une salle : cadre lumineux et fiche (rôle, taille, étage, capacité, énergie).
- Valeurs proposées (modifiables dans les fiches `Assets/Data/Rooms`) : caserne 8 lits, énergie −2 ; armurerie −2 ; infirmerie 2 lits, −2 ; générateur +14 (+12 jusqu'à l'étape 35) ; salle de la porte −4 ; commandement −1 ; super-ordinateur −2. Total au départ : 13 / 14. L'effet de l'énergie (limite ou simple information) sera décidé avec la construction.
- Interface : la vue 3D remplace l'écran provisoire. En haut au milieu, « COMPOSER LA PORTE » (départ en mission) et l'équipe ; en haut à gauche, date, budget, énergie et lits (« Lits : 6 / 8 ») ; à gauche, les soldats ; en haut à droite, l'étage ; à droite, la fiche de la salle ; en bas à droite, le rapport ; en bas à gauche, le menu principal.

### Construction (validé le 2026-12-22)

- Deux temps : on **creuse** d'abord la roche (prix et durée), puis on **construit** un couloir ou une salle sur l'emplacement creusé.
- Creuser : un emplacement de roche voisin (pas en diagonale) d'un espace déjà ouvert (couloir, ascenseur, escalier, salle ou emplacement creusé). En survolant la roche, un symbole (une pioche dans un cadre carré) s'affiche à plat, directement sur la case, sans animation : vert si c'est possible (avec le prix et la durée au-dessus), rouge avec la raison sinon. Un clic demande de valider (« Creuser cet emplacement ? Coût — Durée »).
- Couloirs : constructibles, sur un emplacement creusé voisin d'un couloir, de l'ascenseur ou de l'escalier. Ils prolongent la circulation.
- Salles : sur des emplacements creusés, dont au moins un touche un couloir (ou l'ascenseur, l'escalier), ou une salle du même type, construite ou en chantier : deux casernes côte à côte communiquent directement (validé le 2026-12-22). Une même salle peut être construite plusieurs fois ; la salle de la porte et la salle de commandement sont uniques (ni construites une deuxième fois, ni démolies). D'autres types de salles viendront.
- Énergie : une salle qui consomme de l'énergie est refusée s'il n'en reste pas assez (les salles en chantier comptent déjà) ; le générateur se construit toujours. Un générateur en chantier ne produit rien avant d'être terminé.
- Manque d'énergie (par exemple après la démolition d'un générateur ; validé le 2026-12-22) : tant que la consommation dépasse la production, des salles sont désactivées dans cet ordre : infirmerie, armurerie, caserne, super-ordinateur (validé le 2026-12-23), salle de commandement, et enfin salle de la porte (le générateur ne l'est jamais). Pour un même type, la salle construite en dernier est désactivée la première. Une salle désactivée ne consomme plus et ne fonctionne plus : elle est grisée avec la mention « DÉSACTIVÉE », sa fiche l'indique, les lits d'une caserne désactivée ne comptent pas, et sans salle de la porte active on ne peut pas partir en mission. La ligne d'énergie l'indique en rouge (« (2 salles désactivées) »). Les salles se rallument d'elles-mêmes quand l'énergie revient.
- Pas de limite au nombre de chantiers en même temps. Le prix est payé au lancement du chantier ; un chantier (démolition comprise) ne peut pas être annulé.
- Démolir une salle (bouton DÉMOLIR de sa fiche, avec validation) prend 6 heures. Pendant ce temps, la salle est remplacée par un chantier « Démolition » (elle compte encore pour l'énergie et les lits) ; à la fin, 50 % de son prix est rendu et ses emplacements redeviennent creusés.
- Interface : bouton **CONSTRUIRE** en bas au milieu, qui ouvre la liste (couloir, puis chaque salle avec prix, durée et énergie). Un choix affiche un cadre vert (possible) ou rouge (impossible, avec la raison) sous la souris ; clic gauche pour lancer le chantier, clic droit ou Échap pour annuler (le bouton devient ANNULER). Le mode couloir reste actif après un clic, pour en poser plusieurs ; une salle posée termine le placement. Pas de validation pour un couloir ou une salle (seulement pour creuser et démolir).
- Chantiers : affichés dans la base (balisage, échafaudage) avec leur nom et le temps restant ; liste « CHANTIERS » à gauche (nom, étage, temps restant).
- Temps (comme XCOM) : à la base, le temps passe heure par heure ; boutons PAUSE, ×1 (1 heure par seconde), ×6, ×24 (1 jour par seconde) ; ×1 au départ. Quand un chantier se termine, le temps se met en pause avec un message. La date affiche l'heure (« 1 janvier 2027 — 14 h 00 »). Les chantiers avancent aussi pendant les missions (1 jour par mission).
- (Remplacé à l'étape 36 : en partie normale, sauvegardes automatiques seulement aux moments clés ; en Ironman, après chaque action.) Sauvegarde automatique : en plus de la nouvelle partie et de la fin de mission, à chaque chantier lancé ou terminé, démolition, départ en mission, retour au menu et fermeture du jeu.
- Valeurs proposées (modifiables : `Assets/Data/Campaign/CampaignSettings.asset` pour le creusement, les couloirs et le remboursement ; fiches `Assets/Data/Rooms` pour les salles) :

| Construction | Prix | Durée |
|---|---|---|
| Creuser un emplacement | 50 000 $ | 2 jours |
| Couloir | 25 000 $ | 1 jour |
| Caserne | 150 000 $ | 5 jours |
| Armurerie | 120 000 $ | 4 jours |
| Infirmerie | 180 000 $ | 6 jours |
| Générateur | 200 000 $ | 6 jours |
| Super-ordinateur | 160 000 $ | 5 jours |
| Laboratoire (étape 46) | 180 000 $ | 6 jours |
| Centre d'entraînement (étape 46) | 125 000 $ | 5 jours |
| Atelier (étape 47) | 150 000 $ | 5 jours |
| Démolition | rend 50 % du prix (à la fin) | 6 heures |

### Budget (validé le 2026-12-22)

- Bilan le **1er de chaque mois** (comme XCOM), pour le mois écoulé. Premier bilan le 1er février 2027.
- **Confiance du gouvernement** (0 à 100 %, 60 % au départ) : financement du mois = financement de base × confiance, avec un **minimum garanti de 40 %** (étape 57). Elle monte avec les victoires (+5), baisse avec les défaites (−10) et chaque soldat perdu (−3). Elle change dès la fin de la mission.
- **Dépenses** du bilan : entretien de chaque salle construite (même désactivée ; une salle en chantier ne coûte rien) et solde de chaque soldat vivant.
- **Fenêtre « BILAN MENSUEL »** : missions du mois, confiance, financement, entretien détaillé par type de salle, solde des soldats, bilan du mois (vert ou rouge), budget avant → après. Le temps se met en pause et reste arrêté tant qu'elle n'est pas fermée (CONTINUER). Un bilan tombé pendant une mission s'affiche au retour à la base.
- **Budget négatif** : permis, mais plus rien ne se construit (budget insuffisant). Le budget s'affiche en rouge et le bilan prévient. **Deux bilans négatifs d'affilée** : le gouvernement met fin au programme, la campagne est perdue (depuis l'étape 48, l'invasion peut aussi la faire perdre ; fenêtre « CAMPAGNE PERDUE », retour au menu principal ; la sauvegarde perdue rouvre cette fenêtre). Un bilan positif remet le compte à zéro.
- Pas de récompense directe de mission pour l'instant : elles viendront avec les missions.
- Affichage en haut à gauche, sous les lits : « Confiance du gouvernement : 60 % » et « Prochain financement : 1 février 2027 ». La fiche d'une salle indique son entretien mensuel.
- Valeurs proposées (modifiables : `CampaignSettings.asset` pour le financement, la confiance, la solde et le nombre de bilans négatifs ; fiches `Assets/Data/Rooms` pour l'entretien) :

| Poste | Valeur |
|---|---|
| Financement de base (à 100 % de confiance) | 600 000 $ par mois |
| Confiance de départ | 60 % (soit 360 000 $) |
| Minimum garanti (étape 57) | 40 % du financement de base (soit 240 000 $) |
| Victoire / défaite / soldat perdu | +5 / −10 / −3 points de confiance |
| Solde d'un soldat | 5 000 $ par mois |
| Entretien : caserne, armurerie | 10 000 $ par mois chacune |
| Entretien : infirmerie / générateur | 15 000 $ / 20 000 $ par mois |
| Entretien : salle de la porte / commandement | 50 000 $ / 25 000 $ par mois |
| Entretien : super-ordinateur (étape 35) | 15 000 $ par mois |
| Entretien : laboratoire / centre d'entraînement (étape 46) | 20 000 $ / 10 000 $ par mois |
| Entretien : atelier (étape 47) | 15 000 $ par mois |
| Bilans négatifs d'affilée avant la fin | 2 |

Au départ : 360 000 $ − 145 000 $ d'entretien − 30 000 $ de solde = **+185 000 $ par mois** (+200 000 $ avant le super-ordinateur de l'étape 35).

### Personnel et recrutement (validé le 2026-12-22)

- Bouton **PERSONNEL** en bas de l'écran de la base, à côté de CONSTRUIRE. Il ouvre une fenêtre à deux onglets ; le temps est en pause tant qu'elle est ouverte. Les soldats ne sont plus affichés directement sur l'écran de la base.
- Onglet **SOLDATS** : lits occupés et solde mensuelle ; un soldat par ligne (nom, classe, missions) avec **RENOMMER** (nom de 20 caractères au plus) et **RENVOYER** (après validation : le soldat quitte définitivement la base, son lit est libéré et sa solde n'est plus payée) ; les recrues **en route** avec leur temps d'arrivée ; le **MÉMORIAL** des soldats morts au combat (nom, classe, missions, date de la mort).
- Onglet **RECRUTEMENT** : une liste de **4 candidats renouvelée le 1er de chaque mois**. Chaque candidat a un nom (prénom et nom de plusieurs nationalités, tirés au hasard) et une classe imposée : Soldat, Archéologue ou Scientifique. Le **Jaffa ne se recrute pas** : il s'obtiendra plus tard par des missions ou des événements.
- Recruter coûte **25 000 $** (prix unique) et le candidat quitte la liste. La recrue arrive à la base **3 jours plus tard**. Elle apparaît dans la liste des chantiers (« Recrue : nom — 2 j 5 h ») et le temps se met en pause à son arrivée. Son lit est réservé dès le recrutement ; sa solde n'est payée qu'une fois arrivée.
- On ne peut pas recruter sans **lit libre** dans les casernes actives (soldats et recrues en route comptent), ni sans budget suffisant : le bouton RECRUTER est grisé et la raison est affichée. Si une caserne est désactivée, les soldats en trop restent à la base.
- **Noms et nationalités** (validé le 2026-12-22) : chaque soldat a une nationalité, pour l'instant tirée au hasard parmi 13 pays (France, États-Unis, Japon, Nigeria, Italie, Brésil, Allemagne, Inde, Mexique, Suède, Turquie, Ghana, Égypte). Le prénom et le nom sont tirés dans les noms de ce pays (« Yuki Watanabe (Japon) »). Un Jaffa a un seul nom de forme jaffa, inventé pour le jeu, et pas de nationalité : à la place, le nom du dieu qu'il servait avant de rejoindre les forces de la Terre, tiré au hasard parmi des divinités égyptiennes qui ne sont pas des personnages de la série (« Kor'val (ancien serviteur de Sobek) »). Cela vaut pour les candidats et pour les soldats de départ. Les soldats des sauvegardes plus anciennes gardent leur nom et reçoivent une nationalité (ou un dieu, pour un Jaffa) au hasard. La nationalité ou le dieu s'affiche entre parenthèses après le nom dans la fenêtre PERSONNEL ; ils n'ont pas d'effet en jeu.
- Valeurs modifiables dans `CampaignSettings.asset` (rubrique Recrutement) : prix, délai d'arrivée, nombre de candidats, classes recrutables. L'origine d'une classe (Terre ou Jaffa) se règle dans sa fiche (`Assets/Data/Classes`).

### Préparation de l'équipe et armurerie (validé le 2026-12-22)

- La fenêtre **PRÉPARATION DE L'ÉQUIPE** s'ouvre après le choix de la destination dans la fenêtre de la porte (étape 32) ; le temps est en pause tant qu'elle est ouverte. **LANCER LA MISSION** (dans la fenêtre) part en mission ; **ANNULER** ou Échap referme la fenêtre en gardant les choix.
- **1 à 4 soldats** partent en mission (5 puis 6 avec les programmes du centre d'entraînement, étape 46). En haut, 4 emplacements à la manière de XCOM (nom, classe, équipement) : on clique sur un emplacement, puis on choisit un soldat dans la liste de gauche (**CHOISIR**). Un soldat déjà dans un autre emplacement change de place ; celui qui occupait l'emplacement en sort. **RETIRER DE L'ÉQUIPE** vide l'emplacement. À la première ouverture, l'équipe est formée des 4 premiers soldats disponibles ; ensuite, elle est gardée d'une mission à l'autre (un soldat mort, blessé ou renvoyé libère sa place).
- Statut **Blessé** : le soldat est grisé et ne peut pas partir. Les blessures (qui les donne, durée, infirmerie) sont décrites dans « Retour de mission, blessures et soldats à terre » (étape 33).
- **Équipement** de chaque soldat : une **arme**, une **armure** (ou aucune) et un **objet** (une grenade, un accessoire permanent depuis l'étape 47, ou rien). À droite de la fenêtre, **CHANGER** propose les articles de l'armurerie pour cet emplacement, avec leurs caractéristiques et le stock : **ÉQUIPER** (si un exemplaire est en stock) et **ACHETER** (ajoute un exemplaire au stock, payé sur le budget). L'objet retiré retourne en stock. Un soldat garde toujours une arme.
- **Armes autorisées par classe** (catégories) : Soldat — fusil d'assaut, fusil, arme de poing ; Scientifique — fusil, arme de poing ; Archéologue — arme de poing, fusil ; Jaffa — lance jaffa, fusil d'assaut, fusil. Quatre autres catégories depuis l'étape 132 (voir « Une arme par rôle »). Les armes d'une autre catégorie ne sont pas proposées. Les armures ne dépendent pas de la classe.
- **Armurerie** : stock limité, achats avec le budget. Changer d'équipement ou acheter demande une **armurerie active** (construite et alimentée en énergie) ; sans elle, l'équipe peut quand même partir avec l'équipement actuel.

| Article | Prix | Stock de départ |
|---|---|---|
| Fusil d'assaut | 40 000 $ | 1 |
| Fusil standard | 25 000 $ | 2 |
| Arme de poing | 10 000 $ | 2 |
| Lance jaffa | pas en vente | 0 |
| Gilet tactique | 30 000 $ | 1 |
| Armure jaffa | pas en vente | 0 |
| Grenade | 5 000 $ | 4 |
| Viseur laser (accessoire, étape 47) | 35 000 $ | 0 |
| Grand chargeur (accessoire, étape 47) | 20 000 $ | 0 |
| Équipement fabriqué à l'atelier (étape 47) | pas en vente | 0 |

- L'équipement **reste sur le soldat** entre les missions. Une **grenade lancée** en mission est consommée : l'emplacement d'objet est vide au retour. Un soldat **mort** perd son équipement ; un soldat **renvoyé** rend le sien à l'armurerie.
- Les soldats de départ (et ceux des sauvegardes plus anciennes) reçoivent gratuitement l'arme et l'armure de leur classe et une grenade. Une recrue arrive avec l'arme de sa classe, sans armure ni objet.
- Valeurs modifiables : `Assets/Data/Campaign/ArmoryCatalog.asset` (articles, prix — 0 = pas en vente —, stock de départ, objet de départ), catégorie de chaque arme dans sa fiche (`Assets/Data/Weapons`), armes autorisées dans la fiche de chaque classe (`Assets/Data/Classes`), nombre de soldats dans `CampaignSettings.asset`.

### Porte des étoiles (validé le 2026-12-23)

- **COMPOSER LA PORTE** ouvre la fenêtre **PORTE DES ÉTOILES** ; le temps est en pause. Ordre : choix de la destination, puis **PRÉPARER L'ÉQUIPE** (fenêtre de préparation de l'équipe), puis **LANCER LA MISSION**. **FERMER** ou Échap referme la fenêtre.
- On choisit une destination dans la **liste des missions disponibles**. Le joueur ne compose pas l'adresse lui-même : elle est composée automatiquement. La liste contient les 3 destinations de départ, puis les adresses découvertes par les super-ordinateurs (voir « Découverte des adresses »).
- Chaque destination a une **désignation** au format de la série, avec un **G** à la place du P (« G3X-219 »), une description et une **adresse** : 6 symboles, puis le **point d'origine de la Terre** en 7e position (case dorée).
- Les **39 symboles** sont ceux de la porte de la Voie lactée dans la série, dans le même ordre : 1 Terre (point d'origine), 2 Coupe, 3 Vierge, 4 Bouvier, 5 Centaure, 6 Balance, 7 Tête du Serpent, 8 Règle, 9 Scorpion, 10 Couronne australe, 11 Écu de Sobieski, 12 Sagittaire, 13 Aigle, 14 Microscope, 15 Capricorne, 16 Poisson austral, 17 Petit Cheval, 18 Verseau, 19 Pégase, 20 Sculpteur, 21 Poissons, 22 Andromède, 23 Triangle, 24 Bélier, 25 Persée, 26 Baleine, 27 Taureau, 28 Cocher, 29 Éridan, 30 Orion, 31 Petit Chien, 32 Licorne, 33 Gémeaux, 34 Hydre, 35 Lynx, 36 Cancer, 37 Sextant, 38 Petit Lion, 39 Lion. Leurs icônes sont dessinées par le jeu : les étoiles de chaque constellation reliées par des traits, et une pyramide surmontée d'un soleil pour la Terre.
- Les 3 destinations de départ montrent les trois environnements : **G3X-219** (forêt tempérée, ancien poste avancé), **G5C-118** (désert de sable, relevés d'énergie anormaux), **G2R-604** (toundra enneigée et brumeuse, ruines). Depuis l'étape 40, chaque départ crée une nouvelle carte (voir « Cartes de mission générées ») : une adresse reste disponible après la mission et sa carte change à chaque visite. Depuis l'étape 40c, la description choisit l'environnement de la carte (voir « Environnements et conditions »). Une 4e destination provisoire, **TEST**, mène toujours à la carte faite à la main ForestTest ; elle sera retirée plus tard.
- **Composition de la porte** (étape 53, mis en place le 2026-12-25 ; à valider) : après **LANCER LA MISSION**, la porte apparaît en plein écran. L'anneau des 39 symboles tourne, dans un sens puis dans l'autre ; à chaque symbole, un **chevron** s'allume (« Chevron 3 enclenché ») et le symbole s'ajoute à l'adresse, en bas. Le 7e est le point d'origine (« Chevron 7 verrouillé ! »), puis le vortex jaillit et la surface bleue se forme. L'animation dure environ 9 secondes, pendant lesquelles la mission se charge. **Clic, Espace, Entrée ou Échap : passer**. L'option **Composition de la porte** (onglet JEU) la retire tout à fait. Pas de petite cinématique pour l'instant.
- Le bilan de la dernière mission indique la planète visitée (« G3X-219 : VICTOIRE en 6 tours. Aucune perte. »).
- Sans salle de la porte active, PRÉPARER L'ÉQUIPE est grisé et la raison est affichée.
- Valeurs modifiables : fichiers `Assets/Data/Destinations` (désignation, description, adresse de 6 symboles de 2 à 39, scène de la mission ; vide = celle des réglages) et liste des destinations dans `CampaignSettings.asset`.

### Sonde avant la mission (étape 51, demandé le 2026-12-22, mis en place le 2026-12-25 ; à valider)

Comme dans la série, une sonde peut passer la porte avant l'équipe. Comme la « chambre de l'ombre » de XCOM 2, elle annonce ce qui attend les soldats.

- Bouton **ENVOYER UNE SONDE** dans la fenêtre de la porte : **20 000 $**, tout de suite (le temps reste en pause).
- **Son rapport** remplace la dernière ligne de la fenêtre : nombre d'ennemis et leurs types (sans compter d'éventuels renforts), moment de la journée, taille de la carte. La préparation de l'équipe rappelle les ennemis, pour choisir l'équipement.
- **Au début de la mission**, les ennemis qui étaient **dehors** sont marqués par une silhouette grise à l'endroit où la sonde les a vus. Ils ont pu bouger (patrouilles). Ceux qui sont dans un bâtiment ne sont pas montrés. Le panneau DÉPLOIEMENT le rappelle.
- Les informations sont bonnes **2 jours**. Une seule sonde à la fois : en envoyer une vers une autre adresse fait oublier la précédente.
- La mission vue par la sonde est gardée : c'est bien celle que l'équipe jouera (même carte, mêmes ennemis).
- Pas de sonde pour un appel à l'aide (les ennemis ne sont pas encore arrivés) ni pour la mission TEST.
- Réglages : `CampaignSettings`, rubrique « Sonde ».

### Découverte des adresses (validé le 2026-12-23)

- Les nouvelles adresses de la porte sont calculées par le **super-ordinateur**, une salle de 1 × 1 qui se construit comme le générateur et les autres salles (bouton CONSTRUIRE), autant de fois qu'on veut. La base de départ en a **un**, à l'étage 2 à côté du générateur. Une ancienne sauvegarde le reçoit une fois, si l'emplacement est libre.
- **Une jauge commune** : chaque super-ordinateur actif ajoute 1 point de calcul par heure ; une adresse est trouvée tous les **240 points**. Avec 1 super-ordinateur, une adresse tous les **10 jours** ; avec 2, tous les 5 jours, etc. Le calcul continue pendant les missions.
- Un super-ordinateur désactivé faute d'énergie ne calcule plus (il s'arrête après la caserne et avant la salle de commandement) ; le calcul déjà fait n'est pas perdu. Un super-ordinateur peut être démoli, même le dernier : la recherche s'arrête alors.
- Chaque nouvelle adresse est créée au hasard : une désignation au format de la série (« G4K-731 »), 6 symboles différents (jamais le point d'origine), et une courte description (un environnement et un détail, par exemple « Désert de sable rouge. Traces d'un ancien champ de bataille. »). Elle ne reprend jamais une désignation ou une adresse déjà connue. Elle mène, comme les autres, à une carte générée, dans l'environnement de sa description (étape 40c).
- Les adresses découvertes **restent disponibles** et s'ajoutent à la liste de la fenêtre de la porte, après les 3 destinations de départ.
- Découverte à la base : le **temps se met en pause** avec le message « Nouvelle adresse : G4K-731 — À choisir dans la fenêtre de la porte ». Cette pause se désactive dans le menu des options. Découverte pendant une mission : le rapport de mission l'annonce.
- Affichage : la liste CHANTIERS montre « Recherche d'adresse — 4 j 6 h » (« (2 super-ordinateurs) » s'il y en a plusieurs, « arrêtée » sans super-ordinateur actif). La fiche d'un super-ordinateur indique la prochaine adresse, le nombre de super-ordinateurs actifs et le nombre d'adresses découvertes. Au-dessus de la salle, le nom passe sur deux lignes (« SUPER- / ORDINATEUR »).
- Chaque **Scientifique** et chaque **Archéologue** en état de partir accélère le calcul de 10 % (étape 75).
- Valeurs proposées, modifiables : fiche `Assets/Data/Rooms/Room_Supercomputer.asset` (prix 160 000 $, 5 jours, énergie −2, entretien 15 000 $ par mois) ; `CampaignSettings.asset`, section « Découverte des adresses » (240 heures de calcul par adresse, pause à la découverte, listes d'environnements et de détails ; vides = listes proposées par le jeu). Le générateur produit maintenant +14 au lieu de +12, pour que la base de départ garde 1 point d'énergie libre.
- Demandé le 2026-12-23, fait depuis : des **adresses fixes** nécessaires à l'histoire (étape 48), et des adresses données en **récompense de certaines missions**, comme un chemin de quête (étape 74).

### Retour de mission, blessures et soldats à terre (validé le 2026-12-23)

**En mission : soldats à terre** (comme XCOM)

- Un soldat qui tombe à 0 point de vie ne meurt pas tout de suite : il est **à terre**. Il est couché, ne peut plus être sélectionné ni agir, ne donne plus de vision ; sa vigilance et son abri s'arrêtent. Sa vignette de la liste des personnages affiche « À TERRE » et les tours qui restent.
- Repères (demandé le 2026-12-23) : un **anneau rouge qui pulse** sur le sol de sa case et, au-dessus du corps, « **À TERRE** » avec le **nombre de tours** avant la mort, toujours lisible ; au dernier tour, la pulsation s'accélère. Le corps est couché **sur sa propre case** (en diagonale, pour tenir dans 1 m), jamais dans un mur ou un rocher, et au-dessus du sol. Les barres de vie et d'armure réapparaissent quand il est secouru.
- Les gardes l'**ignorent** : ils ne le visent pas et il ne subit plus de dégâts.
- Il meurt au bout de **3 tours** s'il n'est pas secouru. Le compte baisse à la fin de chaque tour du joueur : un soldat tombé pendant le tour ennemi a donc 3 tours complets du joueur pour être secouru.
- Deux façons de le secourir, depuis sa case ou l'une des 8 cases autour (diagonales comprises) :
  - **Soins** du Scientifique : il se relève avec les points de la compétence (3 PV).
  - **STABILISER** (touche **7**, 1 point d'action), pour n'importe quel soldat : il se relève avec 1 PV. Le bouton n'apparaît que si un soldat est à terre ; il est grisé si aucun soldat à terre n'est à côté. S'il y en a plusieurs, celui qui a le moins de tours devant lui est secouru.
- **Le porter** (étape 45, mis en place le 2026-12-24, à valider ; comme dans XCOM 2) : à côté de lui, touche **0** « PORTER BRAVO » (1 point d'action).
  - Le porteur avance de **2 cases de moins** par action et ne peut ni tirer, ni utiliser ses autres actions (mention « PORTEUR »). Il peut encore interagir : prendre l'artefact, composer la porte…
  - Le compte à rebours **continue** : pour le secourir, il faut le poser (touche **0** « POSER LE BLESSÉ », gratuit, sur une case libre à côté).
  - Le porteur qui **passe la porte** l'emmène : il est sauvé, avec tous ses points de vie à soigner. Le prisonnier à terre se ramène de la même façon.
  - Si le porteur tombe, le blessé tombe à côté de lui.
- Un soldat relevé se bat de nouveau au tour suivant (ses points d'action du tour sont perdus).
- Victoire avec des soldats encore à terre : ils sont ramenés à la base, avec tous leurs points de vie à soigner. Défaite (tous les soldats morts ou à terre) : les soldats à terre meurent.

**Retour à la base : rapport de mission**

- À l'arrivée à la base, la fenêtre **RAPPORT DE MISSION — désignation** s'ouvre ; le temps reste arrêté tant qu'elle n'a pas été lue (CONTINUER). Un bilan mensuel tombé pendant la mission s'affiche ensuite.
- Contenu : résultat et nombre de tours ; une ligne par soldat envoyé (indemne, blessé avec les PV à soigner et la durée des soins, tombé à terre, mort au combat ; ennemis éliminés) ; confiance du gouvernement avant → après.
- Effets sur la confiance inchangés (victoire +5, défaite −10, −3 par mort).
- Ennemis éliminés : le soldat qui a porté le dernier coup (tir ou grenade) en est crédité ; le total est gardé dans sa fiche.

**Blessures et soins**

- Tout survivant revenu avec des points de vie en moins est **blessé** et ne peut pas partir en mission.
- Durée des soins : **2 jours par PV manquant** dans un lit d'infirmerie. Chaque infirmerie active a **2 lits** ; les lits vont aux blessés dans l'ordre de la liste des soldats. Les blessés sans lit (en trop, ou sans infirmerie active, par exemple faute d'énergie) guérissent **2 fois plus lentement**.
- Les soins commencent au retour : les jours de la mission ne comptent pas pour les nouveaux blessés (ceux restés à la base continuent de guérir).
- Affichage : PERSONNEL (« blessé — 4 j 6 h », « (sans lit : soins 2 fois plus lents) ») et la liste des chantiers (« Soins : Nom — 4 j », « (sans lit) »). Quand un soldat guérit, un message s'affiche (« Guéri : Nom ») sans mettre le temps en pause. La pause à la guérison s'active dans le menu des options.
- Valeurs modifiables dans `CampaignSettings.asset` (section Soins) : heures de soins par PV manquant (48), ralentissement sans lit (2), pause à la guérison. Délai avant la mort d'un soldat à terre : composant `UnitDowned` du soldat (3 tours).
- Rentrer avant la fin des combats : voir « Types de missions » (retour par la porte, étape 40d).

### Progression des soldats (validé le 2026-12-23)

**Expérience (XP)**

- Gagnée à chaque mission par les soldats qui en reviennent vivants (même tombés à terre puis ramenés) : **5 XP par ennemi éliminé** (dernier coup ; 10 avant l'étape 38, réduit pour ralentir la progression), **10 XP** pour la mission, **+5 XP** en cas de victoire. Les morts ne gagnent rien.
- Exemple : une victoire avec 1 ennemi éliminé rapporte 25 XP.

**Grades** : 6 grades, tout le monde commence au premier.

| Grade | XP | Terriens | Jaffas |
|---|---|---|---|
| 1 | 0 | Recrue (Rec) | Novice (Nov) |
| 2 | 20 | Soldat de 1re classe (1CL) | Guerrier (Gue) |
| 3 | 60 | Caporal (Cal) | Garde du temple (Gar) |
| 4 | 120 | Sergent (Sgt) | Maître d'armes (Mtr) |
| 5 | 200 | Lieutenant (Lt) | Second Prime (2nd) |
| 6 | 300 | Capitaine (Cne) | Prima (Prima) |

- Seul le **Prima** (First Prime en anglais, le grade de Teal'c) existe dans la série ; les autres grades jaffas sont inventés dans son esprit. Les Jaffas utilisent leurs propres grades.
- Un grade n'est jamais perdu. Une mission peut faire gagner deux grades d'un coup.
- Le grade abrégé précède le nom partout (« Sgt Ren Nakamura ») : base, PERSONNEL, préparation de l'équipe, rapport de mission, mémorial, mission (nom du soldat sélectionné, fenêtre F1). Les vignettes de la liste des personnages en mission portent un **insigne** dessiné par le jeu : 1 à 4 chevrons, puis une étoile au dernier grade ; argent pour les Terriens, or pour les Jaffas. Pas d'insigne au premier grade.

**Améliorations à chaque promotion** (automatiques, différentes selon la classe)

| Classe | Précision par promotion | +1 PV aux promotions n° (la 1re mène au 2e grade) |
|---|---|---|
| Soldat | +4 % | 2 et 4 |
| Scientifique | +3 % | 3 et 5 |
| Jaffa | +2 % | 1, 3 et 5 |
| Archéologue | +5 % | 4 |

- Les bonus s'additionnent (un Sergent Soldat a +12 % de précision et +1 PV). En mission, la fenêtre F1 détaille le bonus de visée du grade (« +12 (Sergent) »).
- Valeurs modifiables dans chaque fichier de classe (liste *Promotions*), et XP et seuils dans `ProgressionSettings.asset`.

**Compétences**

- À chaque promotion, le joueur choisit **1 compétence sur 2** dans l'arbre de sa classe. Le choix est définitif.
- Étape 37 : les emplacements provisoires sans effet (`comp_active_<classe>_<n>`) sont remplacés par les vrais arbres de compétences, avec une spécialisation au 4e grade (voir « Arbres de compétences et spécialisations » ci-dessous).

**Promotion**

- Le rapport de mission l'annonce sur la ligne du soldat (« +25 XP — PROMU : Soldat de 1re classe »).
- Dans PERSONNEL, la ligne du soldat montre son grade, son XP (« Sergent — XP 130 / 200 »), ses ennemis éliminés, ses compétences et « PROMOTION À CHOISIR ». Le bouton **PROMOTION** ouvre une fenêtre avec les améliorations gagnées et les 2 compétences proposées (ou PLUS TARD). Le bouton **FICHE** montre l'arbre complet (étape 37). Avec plusieurs promotions en attente, elles s'enchaînent.
- Un soldat blessé peut être promu et choisir sa compétence ; il en profitera en mission une fois guéri (un blessé ne part pas en mission).
- La mort d'un soldat gradé n'entraîne pas de perte de confiance supplémentaire.

### Arbres de compétences et spécialisations (mis en place le 2026-12-23 ; à valider)

Le Game Director a demandé des compétences inspirées de la série et du format XCOM, sans questions préalables : les noms et les valeurs ci-dessous sont des propositions, à revoir ensemble.

**Principe** (sur le modèle de XCOM 2)

- Chaque classe a son **arbre** de 5 rangs, un par promotion (le rang 1 se choisit en passant au 2e grade). À chaque rang, le joueur choisit **1 compétence sur 2**, définitivement.
- **Rangs 1 et 2** : choix communs à toute la classe.
- **Rang 3** (promotion au 4e grade : Sergent ou Maître d'armes) : la **spécialisation**. Chaque choix donne une **nouvelle compétence active** (touche **8**) et décide de la suite de l'arbre : aux rangs 4 et 5, seules les 2 compétences de la branche choisie sont proposées.
- Les autres compétences sont **passives** : un bonus permanent (précision, PV, déplacement, critique, défense, armure, munitions, grenades, dégâts…) ou l'amélioration d'une compétence active (plus forte, plus d'utilisations, repos plus court, plus de portée).
- La compétence de classe (touche 6) et le passif de classe restent ; la spécialisation s'y ajoute.
- **Défense** (nouvelle notion) : « +10 en défense » veut dire que les tirs ennemis contre ce soldat ont −10 % pour toucher. La ligne « Défense » apparaît dans le détail des chances de toucher.
- Univers : vocabulaire de la série (Goa'uld, naquadah, Kel'no'reem, Prima), aucun personnage de la série.

**Soldat** — Tireur d'élite ou Appui-feu

| Rang | Choix |
|---|---|
| 1 | Tireur entraîné (+5 % de précision) · Condition physique (+1 PV, +1 case de déplacement) |
| 2 | Chargeur grande capacité (+1 munition) · Flanqueur (+20 % de critique sur une cible flanquée) |
| 3 | **Tireur d'élite** (Tir ajusté) · **Appui-feu** (Feu de couverture) |
| 4 | Tireur d'élite : Œil de lynx (+5 % de précision, +10 % de critique) · Tir mortel (+1 dégât) — Appui-feu : Grenadier (+1 grenade) · Feu nourri (Feu de couverture −40 % au lieu de −30 %) |
| 5 | Tireur d'élite : Tireur d'exception (Tir ajusté : repos 2 au lieu de 3) · Précision chirurgicale (+15 % de critique) — Appui-feu : Couverture permanente (Feu de couverture : repos 1 au lieu de 2) · Blindage renforcé (+1 armure) |

**Scientifique** — Médecin de combat ou Technologie extraterrestre

| Rang | Choix |
|---|---|
| 1 | Trousse de terrain (Soins : 4 PV au lieu de 3) · Bricoleur (+1 grenade) |
| 2 | Esprit analytique (+5 % de précision, +5 % de critique) · Réflexes (+10 en défense) |
| 3 | **Médecin de combat** (Soins d'urgence) · **Technologie extraterrestre** (Bouclier personnel) |
| 4 | Médecin : Pharmacie de campagne (Soins : 3 fois par mission) · Stimulants (Soins d'urgence : 3 PV au lieu de 2) — Technologie : Champ renforcé (Bouclier : −35 % au lieu de −25 %) · Recharge rapide (Bouclier : repos 2 au lieu de 3) |
| 5 | Médecin : Triage rapide (Soins d'urgence : 3 cases au lieu de 2) · Médecine de pointe (Soins d'urgence : 3 fois par mission) — Technologie : Munitions au naquadah (+1 dégât) · Projecteur de champ (Bouclier : 10 cases au lieu de 6) |

**Jaffa** — Gardien ou Chef de guerre

| Rang | Choix |
|---|---|
| 1 | Force du guerrier (+2 PV) · Maîtrise de la lance (+5 % de précision) |
| 2 | Symbiote vigoureux (Symbiote : 2 PV par tour au lieu d'1) · Suppression écrasante (Tir de suppression −40 % au lieu de −30 %) |
| 3 | **Gardien** (Kel'no'reem) · **Chef de guerre** (Cri de guerre) |
| 4 | Gardien : Cuirasse renforcée (+1 armure) · Endurci (+10 en défense) — Chef de guerre : Voix du Prima (Cri de guerre : +15 % au lieu de +10 %) · Charge (+1 case de déplacement) |
| 5 | Gardien : Inébranlable (à terre, 2 tours de plus avant de mourir) · Méditation profonde (Kel'no'reem : 5 PV au lieu de 3) — Chef de guerre : Exemple vivant (Cri de guerre : 3 fois par mission) · Frappe du guerrier (+1 dégât) |

**Archéologue** — Érudit ou Explorateur

| Rang | Choix |
|---|---|
| 1 | Œil exercé (+5 % de précision) · Marcheur infatigable (+1 case de déplacement) |
| 2 | Plan de bataille (Coordination : repos 2 au lieu de 3) · Prudence (+10 en défense) |
| 3 | **Érudit** (Analyse tactique) · **Explorateur** (Second souffle) |
| 4 | Érudit : Connaissance des Goa'uld (Analyse tactique : +25 % au lieu de +15 %) · Liaison radio (Coordination : 9 cases au lieu de 5) — Explorateur : Pied léger (+1 case de déplacement) · Vigilance (tir de réaction −5 % au lieu de −15 %) |
| 5 | Érudit : Linguiste (Analyse tactique : repos 2 au lieu de 3) · Maître stratège (Coordination : repos réduit d'un tour de plus) — Explorateur : Survivant (Second souffle : 2 fois par mission) · Insaisissable (+15 en défense) |

**Compétences actives des spécialisations** (touche 8)

| Compétence | Effet | Coût | Repos | Limite |
|---|---|---|---|---|
| Tir ajusté | Un tir avec +15 % pour toucher et +20 % de critique | 1 point, tir compris (1 munition) | 3 tours | — |
| Feu de couverture | Comme le Tir de suppression du Jaffa : la cible a −30 % pour toucher et ne peut plus se déplacer jusqu'à la fin de son prochain tour, sans dégâts | 1 point | 2 tours | — |
| Soins d'urgence | +2 PV à chaque soldat blessé à 2 cases ou moins (lui compris, diagonales comprises) | 1 point | 3 tours | 2 par mission |
| Bouclier personnel | Un allié en vue à 6 cases ou moins, ou lui-même : +25 en défense jusqu'au début du prochain tour | 1 point | 3 tours | — |
| Kel'no'reem | +3 PV (sans dépasser le maximum) et +20 en défense jusqu'au début du prochain tour | 2 points | 4 tours | — |
| Cri de guerre | Les soldats à 6 cases ou moins (lui compris, sans ligne de vue) ont +10 % pour toucher pendant ce tour et le suivant | 1 point | 3 tours | 2 par mission |
| Analyse tactique | Un ennemi en vue, à portée de son arme : les tirs de toute l'escouade contre lui ont +15 % pour toucher et +15 % de critique pendant ce tour et le suivant. Ni jet, ni munition | 1 point | 3 tours | — |
| Second souffle | Regagne 1 point d'action (sans dépasser 2), seulement s'il lui en manque un | gratuit | — | 1 par mission |

- Tir ajusté, Feu de couverture et Analyse tactique ouvrent la visée comme TIRER. Annuler la visée (Échap ou touche 8) ne dépense rien.
- Bouclier personnel : cercle vert sous les alliés possibles, clic gauche pour choisir (comme Coordination).
- Soins d'urgence, Kel'no'reem, Cri de guerre et Second souffle agissent aussitôt. Les Soins d'urgence ne relèvent pas un soldat à terre (seuls les Soins du Scientifique le font) et ne sont possibles que s'il y a au moins un blessé à portée.
- Durées : « jusqu'au début du prochain tour » couvre le tour des gardes ; « pendant ce tour et le suivant » dure jusqu'au début du 2e tour suivant. Un même bonus relancé remplace le précédent (il ne s'additionne pas).
- Retours au-dessus du personnage : « +3 PV », « +1 PA », « +25 DÉFENSE », « ANALYSÉ », ou le nom de la compétence au-dessus du lanceur (Soins d'urgence, Cri de guerre).
- Les gardes n'utilisent pas ces compétences.

**Fiche du soldat** (à la base)

- Dans PERSONNEL, bouton **FICHE** sur la ligne de chaque soldat. La ligne indique aussi « Spécialisation : X — N compétences ».
- À gauche : identité, état (blessé, en mission…), missions, ennemis éliminés, progression (grade, XP), caractéristiques (PV, précision, bonus des compétences), équipement et compétences.
- À droite : l'**arbre complet**, une ligne par rang avec le nom du grade, les 2 branches côte à côte à partir de la spécialisation. Couleurs : **or** = acquise, **bleu** = à choisir maintenant, **gris** = verrouillée (grade pas encore atteint), **sombre** = non retenue (l'autre choix du rang ou l'autre branche).
- Un clic sur une compétence affiche sa description en bas. Si elle est à choisir, le bouton **CHOISIR** la prend (comme la fenêtre PROMOTION). FERMER ou Échap ferme la fiche.
- **Outil de test provisoire** (demandé le 2026-12-24, à retirer plus tard) : bouton violet **+10 XP (TEST)** en haut de la fiche. Il donne 10 XP au soldat ; s'il franchit un seuil, il est promu et la compétence à choisir s'affiche aussitôt en bleu. Grisé au grade maximal.
- La fenêtre **PROMOTION** propose les 2 compétences du rang par leur nom, avec leur description ; au rang 3, elle annonce le choix de la spécialisation.

**Anciennes sauvegardes** : les compétences provisoires (`comp_active_…`, `comp_passive_…`) sont converties au chargement : une « active » devient le 1er choix de son rang, une « passive » le 2e.

### Sauvegarde et chargement (mis en place le 2026-12-23, sur le modèle de XCOM 2 ; à valider)

Le Game Director a demandé un système « comme dans les jeux du même type », sans questions préalables : les choix ci-dessous sont des propositions, à ajuster.

- **Plus d'emplacements** : autant de sauvegardes que voulu, chacune avec un nom. Chaque partie appartient à une **campagne numérotée** (Campagne 1, 2, 3…) qui regroupe ses sauvegardes.
- **Cinq sortes de sauvegardes** :
  - **Manuelle** : depuis le menu pause, bouton SAUVEGARDER (à la base, et en mission depuis l'étape 55). Nom proposé « Sauvegarde du 4 janvier 2027 » (en mission : « Combat — G3X-219 »), modifiable (40 caractères). On peut aussi **écraser** une sauvegarde manuelle de la même campagne (confirmation demandée).
  - **Rapide** : **F5** à la base ou en mission (une par campagne, remplacée à chaque fois), **F9** pour la recharger aussitôt. Un message bref le confirme en bas de l'écran.
  - **Automatique** : au début de la campagne, au **départ en mission**, au **retour de mission** (victoire ou défaite) et au **bilan mensuel**. Les **3 plus récentes** de chaque campagne sont gardées (réglage `maxAutosaves`), les plus anciennes sont effacées. Les actions à la base (construire, acheter, recruter, laisser passer le temps) ne créent pas de sauvegarde : comme dans XCOM 2, il faut sauvegarder soi-même.
  - **Tour** (étape 55) : en mission, écrite toute seule au début de chaque tour du joueur. Une seule par campagne, remplacée à chaque tour.
  - **Ironman** : choisi en créant la campagne. Une **seule** sauvegarde, réécrite **après chaque action** (et en quittant), à la base comme en mission. Pas de sauvegarde manuelle, pas de F5 / F9, pas de chargement en cours de partie, pas de « Recommencer la mission ». Les boutons de quitter deviennent « SAUVEGARDER ET QUITTER ».
- **Sauvegarde du départ en mission** : elle garde la mission en cours ; la charger relance directement la mission (mêmes soldats, même équipement, même destination).
- **Sauvegarde en plein combat** (étape 55, mise en place le 2026-12-25 ; à valider) : comme dans XCOM 2, le combat se sauvegarde **pendant le tour du joueur, quand aucune action n'est en cours** (déplacement, tir, visée…). La charger remet la mission au même tour :
  - soldats et ennemis à leur place, avec leurs points de vie, armure, bouclier, munitions, grenades, points d'action, vigilance, abri, compétences utilisées, soldats à terre ou portés ;
  - ce que l'équipe sait des ennemis (visibles, silhouettes grises), les groupes alertés, les patrouilles, les renforts en route ;
  - l'objectif, la porte des étoiles, les portes ouvertes et les décors détruits.
  - **Les dés sont sauvegardés** : recharger et refaire exactement la même action donne le même résultat (option par défaut de XCOM 2). Jouer autrement change la suite.
  - Pendant le **déploiement**, la sauvegarde reprend au déploiement. **RECOMMENCER LA MISSION** repart toujours du départ de la mission.
  - En **Ironman**, quitter en plein combat reprend le combat à la dernière action : on ne peut plus annuler une perte en quittant.
  - Si une mise à jour du jeu a changé la carte entre-temps, la mission reprend depuis son départ.
- **Menu principal** : CONTINUER (la sauvegarde la plus récente, toutes campagnes confondues ; son résumé est écrit sous le bouton), NOUVELLE CAMPAGNE (bouton « MODE IRONMAN : NON / OUI » avec son explication, puis COMMENCER), CHARGER, OPTIONS, QUITTER.
- **Fenêtre des sauvegardes** (CHARGER et SAUVEGARDER) : liste à gauche, la plus récente en haut. Chaque ligne : nom, type (Manuelle, Automatique, Rapide, Tour, Ironman), campagne, lieu (« Base », « En mission : P3X-774 » ou « En mission : P3X-774 (tour 5) »), date du jeu, budget, soldats en vie, et « Enregistrée le 23/12/2026 à 22:23 » (heure du PC). À droite : le détail de la sauvegarde choisie, les boutons CHARGER (ou ÉCRASER) et SUPPRIMER (confirmation demandée ; supprimer une sauvegarde Ironman prévient que la campagne sera perdue). En sauvegardant, seules les sauvegardes de la campagne en cours sont montrées. RETOUR ou Échap ferme la fenêtre.
- **Menu pause** (à la base et en mission) : touche **Échap** ou bouton **MENU (Échap)** (en bas à gauche à la base, en haut à droite sous la vitesse en mission). Échap ferme d'abord ce qui est ouvert (fenêtre, visée, construction en cours…) ; c'est quand il n'y a plus rien à fermer qu'il ouvre le menu pause. Le jeu est arrêté pendant le menu (temps de la base en pause, combat figé, touches du jeu coupées). Boutons : REPRENDRE, SAUVEGARDER (en mission : à son tour, quand aucune action n'est en cours), CHARGER, RECOMMENCER LA MISSION (en mission seulement : retour à l'état du départ en mission, confirmation demandée), OPTIONS, MENU PRINCIPAL, QUITTER LE JEU. Un texte indique la campagne et si des progrès ne sont pas sauvegardés.
- **Progrès non sauvegardés** : quitter (menu principal, quitter le jeu, charger une autre partie) demande une confirmation s'il y a des progrès non sauvegardés ou une mission en cours. La ligne en bas à droite de la base l'indique aussi (« Campagne 1 — progrès non sauvegardés · F5 : sauvegarde rapide · F9 : chargement rapide · Échap : menu »).
- **Anciennes sauvegardes** (emplacements 1 à 3) : converties automatiquement en sauvegardes manuelles « Ancienne sauvegarde (emplacement N) », chacune dans sa propre campagne. L'ancien fichier est gardé, renommé en `.bak`.
- **Partie d'essai** (scène Base lancée directement dans l'éditeur) : rien n'est sauvegardé automatiquement ; SAUVEGARDER en fait une campagne.
- Emplacement des fichiers : `%USERPROFILE%\AppData\LocalLow\<société>\<jeu>\Saves` (un fichier `.json` par sauvegarde).

### Menu des options (demandé le 2026-12-23, étape 44 mise en place le 2026-12-24 ; à valider)

- Ouvert par le bouton **OPTIONS** du menu principal et du menu pause (à la base et en mission). RETOUR ou Échap le ferme.
- Chaque changement s'applique tout de suite. **VALEURS DE DÉPART** remet tous les réglages comme au début.
- Les préférences sont communes à toutes les campagnes, dans un fichier à part (`options.json`, à côté du dossier `Saves`).

| Onglet | Réglages (valeur de départ) |
|---|---|
| **JEU** | Vitesse au début des missions (×1) ; pauses automatiques du temps de la base : chantier terminé ou recrue arrivée (oui), soldat guéri (non), adresse trouvée (oui) ; composition de la porte au départ des missions (oui) |
| **CAMÉRA** | Vitesse de déplacement, sensibilité du clic molette, vitesse du zoom (100 %, de 50 à 200 %) ; inverser la rotation (non) ; défilement au bord de l'écran (non) |
| **AFFICHAGE** | Plein écran ou fenêtre, résolution (celle de l'écran), synchronisation verticale (oui), limite d'images par seconde (aucune). Sans effet dans l'éditeur Unity : ces réglages servent dans le jeu compilé |
| **SON** | Volume général, effets, interface, ambiance (100 % chacun, étape 54) |
| **COMMANDES** | Liste des touches (lecture seule), avec les lettres du clavier branché |

- Plus tard : changer les touches, volume de la musique quand il y en aura, qualité graphique.

### Sons (étape 54, mis en place le 2026-12-25 ; à valider)

Tous les sons sont libres de droits (**CC0**) : liste, auteurs et usages dans `Assets/Audio/SOURCES.md`. Pas de musique ni de voix pour l'instant.

- **Armes** : vrais enregistrements pour les armes terrestres (fusil, rafale du fusil d'assaut, pistolet) ; sons d'énergie pour la lance jaffa, le zat et les armes des super-soldats. L'**impact** s'entend juste après : chair, armure, bouclier, ou balle perdue.
- **Combat** : grenade lancée, explosion, grenade étourdissante, décor détruit, corps à corps, rechargement, vigilance, abri, compétence, soins, chute d'un corps, porte ouverte, anneaux de transport, action sur un objectif.
- **Pas** selon le sol : terre, sable, neige, roche, boue du marais.
- **Déroulement** : début du tour du joueur, début du tour ennemi, alerte, renforts, victoire, défaite.
- **Porte des étoiles** : anneau qui tourne, chevron, vortex, réouverture au DHD.
- **Interface** : clic sur un bouton (son différent s'il est grisé), nouvelle reçue, chantier ou recherche terminés.
- **Ambiances** en boucle : menu, base, forêt, nuit, vent du désert et du littoral, vent froid, marais, volcan. Elles changent en fondu.
- Un son est plus faible quand il vient de loin ou hors de l'écran, et part à gauche ou à droite selon sa place.
- Les **pas et les gestes d'un ennemi caché** dans le brouillard de guerre ne font aucun bruit : ils trahiraient sa position. Ses tirs et ses explosions s'entendent.
- **Changer un son** : ouvrir `Assets/Audio/Resources/SoundCatalog.asset`, trouver sa ligne et y glisser un autre fichier audio ; le volume et la hauteur se règlent au même endroit.

### Recherche, entraînement et matériaux (étape 46, mis en place le 2026-12-25 ; à valider)

Tout a été décidé par le développeur pendant sa session autonome, sur le modèle de XCOM (laboratoire et école des officiers) et de la série (naquadah, trinium). Les noms et les valeurs sont des propositions.

**Matériaux**

- Deux matériaux : le **naquadah** et le **trinium**. Ils sont récupérés sur les ennemis éliminés, seulement après une **victoire avec la zone sécurisée** (comme les armes). Ils ne s'achètent pas.
- Le stock s'affiche en haut à gauche de l'écran de la base ; le rapport de mission indique ce qui a été rapporté.

| Ennemi | Naquadah | Trinium |
|---|---|---|
| Guerrier jaffa | 1 | 1 |
| Officier jaffa, garde au zat | 2 | 1 |
| Garde d'élite | 2 | 2 |
| Goa'uld | 4 | 2 |
| Super-soldat | 3 | 4 |
| Unas | 0 | 0 |

**Règles communes**

- Deux nouvelles salles de 1 × 1 à construire : le **laboratoire** (énergie −3) et le **centre d'entraînement** (énergie −1). Au départ, il reste 1 point d'énergie : le centre tient tout de suite, le laboratoire demande d'abord un second **générateur**.
- Bouton **RECHERCHE** en bas de l'écran de la base, ou **OUVRIR** dans la fiche de la salle : fenêtre RECHERCHE ET ENTRAÎNEMENT, un onglet par salle, le temps en pause.
- **Un seul projet à la fois** par salle (un au laboratoire, un au centre). Il est payé au lancement. On peut en changer : le travail déjà fait est gardé et le projet n'est pas payé une seconde fois.
- Deux salles du même type travaillent deux fois plus vite. Au laboratoire, chaque **Scientifique** en état de partir (pas blessé) ajoute 10 % de vitesse (5 au plus). Au centre d'entraînement, ce sont les **Jaffas** (étape 75).
- Une salle désactivée faute d'énergie ne travaille plus ; rien n'est perdu. Ce sont les deux premières désactivées (centre d'entraînement, puis laboratoire).
- À la fin d'un projet, le temps se met en pause avec un message (réglable avec les pauses des chantiers). Un projet terminé pendant une mission est annoncé dans le rapport.

**Laboratoire**

| Recherche | Prix | Durée | Condition | Effet |
|---|---|---|---|---|
| Étude du naquadah | 20 000 $, 4 naquadah | 5 j | — | +25 % de matériaux récupérés |
| Étude du trinium | 20 000 $, 4 trinium | 5 j | — | ouvre les munitions |
| Munitions à pointe de trinium | 45 000 $, 10 trinium | 8 j | Étude du trinium | +1 dégât pour toute l'équipe |
| Dérive stellaire | 30 000 $ | 6 j | — | adresses trouvées 50 % plus vite |
| Médecine goa'uld | 40 000 $, 6 naquadah | 7 j | Étude du naquadah | soins 50 % plus rapides |

**Centre d'entraînement** (il faut au moins un soldat vivant de la base au grade demandé)

| Programme | Prix | Durée | Condition | Effet |
|---|---|---|---|---|
| Stand de tir | 50 000 $ | 5 j | 2e grade | +3 en visée pour toute l'équipe |
| Retours d'expérience | 40 000 $ | 4 j | 2e grade | +25 % d'XP |
| **Équipe de 5** | 75 000 $ | 4 j | Caporal (3e grade) | 5 soldats par mission |
| Parcours du combattant | 80 000 $ | 7 j | Caporal | +1 PV |
| **Équipe de 6** | 125 000 $ | 6 j | Sergent (4e grade), Équipe de 5 | 6 soldats par mission |
| Instruction des recrues | 60 000 $ | 5 j | Sergent | les recrues arrivent au 2e grade |

- Le nombre d'ennemis ne dépend pas de la taille de l'équipe : une équipe de 6 est un vrai avantage, qui se paie.
- Valeurs modifiables : une fiche par projet dans `Assets/Data/Research` ; matériaux dans les fiches des ennemis (`Assets/Data/Enemies`) ; vitesse des Scientifiques dans `CampaignSettings.asset`.
- Suite : l'atelier (étape 47, ci-dessous) fabrique de l'équipement avec les matériaux et ajoute 7 recherches au laboratoire.

### Atelier : fabrication d'équipement (étape 47, mis en place le 2026-12-25 ; à valider)

Décidé par le développeur pendant sa session autonome, sur le modèle de XCOM (étudier l'arme de l'ennemi, puis en fabriquer une meilleure) et de la série (lances jaffas, zat'nik'tel, réacteur au naquadah, arme capable d'arrêter un super-soldat). Les noms, les prix et les durées sont des propositions.

**La salle**

- **Atelier** : salle de 1 × 1, 150 000 $, 5 jours, énergie −2, entretien 15 000 $ par mois. Bouton **ATELIER** en bas de l'écran de la base, ou **OUVRIR** dans la fiche de la salle.
- La fenêtre montre à gauche ce qui peut être fabriqué (puis, en gris, ce qui reste à rechercher), à droite la fiche de l'objet et la **file de fabrication**.
- **FABRIQUER** paie tout de suite le budget, les matériaux et, pour la lance améliorée, une lance jaffa du stock. La file contient 6 commandes au plus, faites l'une après l'autre. **ANNULER** rend tout.
- Deux ateliers travaillent deux fois plus vite. Un atelier sans énergie s'arrête, rien n'est perdu (il est désactivé juste après le centre d'entraînement).
- L'objet terminé rejoint le stock de l'armurerie ; le temps se met en pause avec un message, ou l'objet est annoncé dans le rapport de mission.

**Recherches ajoutées au laboratoire**

| Recherche | Prix | Durée | Condition | Effet |
|---|---|---|---|---|
| Étude de la lance jaffa | 20 000 $, 1 lance du stock | 5 j | — | ouvre les armes au naquadah et la lance améliorée |
| Étude du zat'nik'tel | 25 000 $, 1 zat du stock | 5 j | — | ouvre le zat et la grenade étourdissante |
| Alliages de trinium | 35 000 $, 8 trinium | 6 j | Étude du trinium | ouvre le gilet et les plaques |
| Explosifs au naquadah | 35 000 $, 8 naquadah | 6 j | Étude du naquadah | ouvre la grenade au naquadah |
| Armes au naquadah | 60 000 $, 12 naquadah, 4 trinium | 10 j | Études du naquadah et de la lance | ouvre 3 armes à feu |
| Réacteur au naquadah | 60 000 $, 12 naquadah | 8 j | Étude du naquadah | chaque générateur produit 7 points d'énergie de plus |
| Étude du super-soldat | 75 000 $, 8 naquadah, 8 trinium | 10 j | un super-soldat vaincu, zone sécurisée | ouvre le perturbateur et l'armure renforcée |

L'arme étudiée est démontée : elle quitte le stock. La liste du laboratoire montre d'abord le projet en cours, puis ce qui est possible, ce qui est bloqué et enfin ce qui est terminé.

**Fabrications**

| Objet | Effet | Prix | Durée |
|---|---|---|---|
| Gilet au trinium | 2 points d'armure | 20 000 $, 8 trinium | 4 j |
| Plaques de trinium (accessoire) | +2 PV | 12 000 $, 5 trinium | 3 j |
| 2 × Grenade au naquadah | 5 dégâts, zone 3 × 3 | 8 000 $, 3 naquadah | 2 j |
| 2 × Grenade étourdissante | assomme, zone 3 × 3 | 5 000 $, 1 naquadah, 1 trinium | 2 j |
| Zat'nik'tel | comme ceux des gardes | 20 000 $, 4 naquadah, 1 trinium | 3 j |
| Fusil d'assaut au naquadah | 4–6 dégâts | 35 000 $, 5 naquadah, 3 trinium | 5 j |
| Fusil au naquadah | 3–5 dégâts | 25 000 $, 4 naquadah, 2 trinium | 4 j |
| Pistolet au naquadah | 3–4 dégâts | 15 000 $, 3 naquadah, 1 trinium | 3 j |
| Lance améliorée | 5–7 dégâts, visée −5 | 25 000 $, 6 naquadah, 3 trinium, 1 lance du stock | 5 j |
| Perturbateur | 2–4 dégâts, **+5 contre un super-soldat**, destructeur d'armure | 40 000 $, 8 naquadah, 4 trinium | 6 j |
| Armure renforcée | 3 points d'armure | 45 000 $, 4 naquadah, 14 trinium | 6 j |

Prix en dollars divisés environ par deux à l'étape 57 ; matériaux et durées inchangés.

**Règles en mission**

- **Accessoire** (plaques, viseur laser +8 en visée, grand chargeur +2 munitions) : il occupe l'emplacement d'objet à la place d'une grenade. Il n'est pas consommé ; il est perdu seulement si le soldat meurt.
- **Grenade étourdissante** : chaque personnage de la zone perd son prochain tour, **soldats compris**. Elle ne met jamais hors de combat et ne détruit pas les couvertures. Un bouclier personnel levé et les super-soldats y résistent.
- L'armurerie ne montre que ce qui est en vente, en stock ou porté : le reste apparaît quand il a été fabriqué.
- Valeurs modifiables : une fiche par fabrication dans `Assets/Data/Workshop`, objets dans `Assets/Data/Items`, armures dans `Assets/Data/Armors`, armes dans `Assets/Data/Weapons`.

### Comptoir d'échange (étape 58, mis en place le 2026-12-25 ; à valider)

Sur le modèle du marché noir de XCOM 2, adapté à l'univers : un monde neutre où tous les voyageurs de la porte font du commerce, sauf ceux qui servent un Goa'uld. Il donne une utilité aux surplus (naquadah, trinium, armes prises à l'ennemi).

- **Ouverture** : au jour 20, une fenêtre l'annonce et le bouton **COMPTOIR** s'allume en bas de l'écran de la base. Le temps est en pause tant que la fenêtre est ouverte.
- **Vendre** : les boutons − , + et TOUT composent un panier ; le bouton VENDRE affiche la somme et valide. Seul ce qui est rangé à l'armurerie peut être vendu, jamais l'équipement que porte un soldat.
- **Demande du mois** : une marchandise (naquadah, trinium ou une arme prise à l'ennemi) est payée 50 % plus cher. Elle change le 1er de chaque mois et n'est jamais la même deux mois de suite.
- **Offres du mois** : 4 offres au hasard, chacune s'achète une fois.

| Vente | Prix payé à la base |
|---|---|
| 1 naquadah | 4 000 $ |
| 1 trinium | 2 500 $ |
| Lance jaffa | 4 000 $ |
| Zat'nik'tel | 9 600 $ |
| Tout autre équipement | un quart de sa valeur (son prix d'achat, ou celui de sa fabrication, matériaux compris) |

| Offre possible | Prix |
|---|---|
| 8 naquadah / 12 trinium | 64 000 $ / 60 000 $ |
| Un équipement que la Terre ne vend pas (sauf les meilleurs : perturbateur, armure renforcée, lance améliorée) | une fois et demie sa valeur |
| Un combattant expérimenté (1 à 3 promotions, selon la menace) : il lui faut un lit libre et 3 jours de voyage | 40 000 $ + 20 000 $ par promotion |
| L'adresse d'un nouveau monde, ajoutée tout de suite | 40 000 $ |

- Acheter ou fabriquer pour revendre ne rapporte jamais rien (vérifié par un test).
- Réglages : `CampaignSettings`, rubrique « Comptoir d'échange ».

### Expéditions (étape 59, mise en place le 2026-12-26 ; à valider)

Sur le modèle des opérations secrètes de XCOM 2 et des petites équipes d'exploration de la série : toutes les portes ne mènent pas à un combat. Elles donnent du travail aux soldats qui ne sont pas dans l'équipe de mission.

- **Ouverture** : au jour 6, une fenêtre l'annonce et le bouton **EXPÉDITIONS** s'allume en bas de l'écran de la base.
- **Départ** : 3 propositions, une seule équipe de **2 soldats** à la fois. Ils sont absents pendant l'expédition : pas de mission, pas de changement d'équipement, pas de renvoi. Un soldat pris dans l'équipe de mission la quitte.
- **Retour** : la récompense est toujours obtenue. Une fenêtre raconte l'expédition ; chaque soldat gagne l'expérience d'une mission réussie (15 XP).
- **Embuscade** : le risque est affiché avant le départ. S'il se réalise, un des deux soldats rentre blessé (2 à 4 points de vie à soigner). Personne ne meurt en expédition.
- **Alerte à la base** : l'attaque de la base (étape 56) attend le retour de l'équipe, et aucune expédition ne part tant que l'alerte dure.
- **Choisir son équipe** : un soldat de la classe adaptée divise le risque par deux, et chaque promotion des deux soldats retire 2 points de risque.
- Les propositions changent le 1er de chaque mois, et la liste se complète après chaque retour. Jamais deux fois le même but en même temps.

| Expédition | Durée | Rapporte | Risque | Classe adaptée |
|---|---|---|---|---|
| Filon de naquadah | 5 j | 8 naquadah | 15 % | Scientifique |
| Mine de trinium | 5 j | 12 trinium | 15 % | Scientifique |
| Ruines anciennes | 4 j | l'adresse d'un nouveau monde | 10 % | Archéologue |
| Rencontre avec un peuple | 6 j | confiance +4 | 10 % | Archéologue |
| Infiltration d'un chantier naval | 8 j | invasion −1 cran | 35 % | Jaffa |
| Camp des rebelles jaffas | 6 j | 40 XP de plus pour chacun | 5 % | Jaffa |
| Escorte d'un convoi | 5 j | 50 000 $ | 20 % | Soldat |
| Camp de réfugiés | 6 j | un combattant rejoint la base (grade selon la menace) | 10 % | Soldat |

- L'infiltration n'est proposée que si les préparatifs de l'invasion ont commencé.
- Réglages : `CampaignSettings`, rubrique « Expéditions » (chaque sorte a sa durée, sa récompense, son risque et sa classe).

### Histoire de la campagne (étape 48, mis en place le 2026-12-25 ; à valider)

Décidé par le développeur pendant sa session autonome. Jusqu'ici, la campagne n'avait pas de fin. Comme dans XCOM, elle a maintenant un ennemi, un but et une menace qui monte. Les noms et les textes sont inventés : aucun personnage de la série n'est repris.

**L'adversaire** : **Montu**, un Goa'uld qui se fait passer pour un dieu de la guerre et prépare l'invasion de la Terre.

**Les sept chapitres**

| Chapitre | But | Condition | Effet une fois accompli |
|---|---|---|---|
| 1. Le rebelle | Mission de sauvetage sur G6S-204 (camp jaffa) | — | le prisonnier, toujours un Jaffa, rejoint la base |
| 2. Le métal des dieux | Recherche « Étude du naquadah » | un laboratoire | — |
| 3. Le dépôt | Mission de sabotage sur G7M-418 | menace 3 au moins | −3 crans d'invasion |
| 4. Les archives du temple | Mission de récupération sur G2T-957 | menace 4 au moins | −1 cran |
| 5. Le cristal | Recherche « Cristal de données » (40 000 $, 4 naquadah, 7 j) | — | — |
| 6. Le chantier naval | Mission de sabotage sur G9V-302, garde renforcée | menace 6 au moins | −4 crans |
| 7. Le dieu de la guerre | Mission d'élimination sur G8Z-711 : Montu et ses super-soldats | menace 8 | **campagne gagnée** |

- Une mission de l'histoire a une adresse fixe, en tête de la liste de la porte avec la mention **HISTOIRE**. Son type et son lieu ne changent pas. Après un échec, l'adresse reste : la mission se retente. Une fois le chapitre accompli, l'adresse disparaît.
- « Menace au moins » : si la campagne est encore facile, la mission est jouée au niveau indiqué. Se presser est donc possible, mais risqué.
- Chaque chapitre s'annonce par une fenêtre à la base. Le temps reste arrêté jusqu'à **CONTINUER**.
- Le bandeau en haut de la base montre l'objectif du moment et la jauge d'invasion. **JOURNAL** ouvre la liste des chapitres, avec leurs textes et un bouton qui mène à la porte ou au laboratoire.

**L'invasion**

- Jauge de 12 crans, visible dès le départ. Elle gagne 1 cran tous les 9 jours (8 avant l'étape 70) : elle est pleine en trois mois et demi environ si le joueur ne fait rien.
- Une mission de **sabotage** réussie, même ordinaire, retire 1 cran. Les chapitres 3, 4 et 6 en retirent davantage.
- Jauge pleine : la flotte part dans **20 jours**. Le bandeau passe au rouge et un message prévient. Retirer un cran, même à ce moment-là, arrête le compte à rebours.
- Compte à rebours écoulé : la Terre est envahie, la campagne est perdue.

**Fin de la campagne**

- **Gagnée** : Montu vaincu. La fenêtre donne la durée, les missions, les ennemis éliminés, les soldats en vie et les morts au combat, puis retour au menu principal.
- **Perdue** : invasion, ou deux bilans négatifs d'affilée (voir Budget).
- La liste des sauvegardes signale les campagnes terminées.

**Montu** : 12 PV, visée 70, bouclier personnel de 12 points, lance d'officier, frappe au contact 4 à 6, onde de choc, +10 en visée aux ennemis proches, insensible au zat. Il laisse 10 naquadah et 5 trinium.

- Valeurs modifiables : une fiche par chapitre dans `Assets/Data/Story` ; rythme de l'invasion dans `CampaignSettings.asset`.

## Types d'ennemis (étape 38, mis en place le 2026-12-24 ; valeurs à ajuster après les essais)

Le garde devient le **guerrier jaffa** ; cinq autres types d'ennemis s'y ajoutent. En attendant leurs modèles 3D, tous utilisent le modèle humanoïde du garde, avec une teinte et une taille propres à leur type (provisoire).

### Les six types

| Type (clé du plan) | PV | Visée | Arme à distance | Au contact | Armure | Particularités | Récupéré après une victoire |
|---|---|---|---|---|---|---|---|
| Guerrier jaffa (`jaffa`) | 5 | 55 | Lance Jaffa : 1 à 2, portée 15, sans rechargement, détruit l'armure | Coup de lance 2 à 3 | légère (1) | 1 grenade | 1 lance Jaffa |
| Officier jaffa (`officier`) | 7 | 60 | Lance d'officier : 2 à 3 | Coup de lance 2 à 4 | de garde (2) | 1 grenade ; **commandement** : +10 en visée aux autres ennemis à 6 cases ou moins | 1 lance Jaffa |
| Garde au zat (`zat`) | 4 | 50 | Zat'nik'tel : 1 dégât, portée 12, chargeur de 3, **assomme** | coup de crosse 1 à 2 | légère (1) | — | 1 zat'nik'tel |
| Unas (`unas`) | 10 | — | aucune | Griffes 3 à 4 | aucune | 9 cases par déplacement ; fonce au contact ; plus grand | — |
| Goa'uld (`goauld`) | 6 | 65 | Zat'nik'tel | Appareil à main 3 à 5 | aucune | **bouclier personnel** de 8 points | — |
| Super-soldat (`kull`) | 12 | 60 | Arme de poignet : 3 à 4, portée 16, sans rechargement | coup de crosse 1 à 2 | de super-soldat (3) | 5 cases par déplacement ; **insensible au zat** ; avance à découvert | — |

- Chaque type est un fichier de données modifiable dans l'Inspector : `Assets/Data/Enemies/EnemyType_*.asset` (points de vie, visée, arme, armure, grenade, déplacement, attaque au contact, capacités, arme récupérée, teinte et taille).
- Le nom affiché est celui du type suivi de la lettre du plan : « Officier jaffa A », « Unas D ».
- La fenêtre de détail (F1) d'un ennemi montre son type, sa description et une section **CAPACITÉS**.

### Placement dans le plan de carte

- Nouvelle section **[TYPES]** du plan (`Assets/Data/Maps/ForestTest.txt`) : une ligne par type, « officier : a » (clé du type, deux-points, lettres des ennemis). Un ennemi absent de cette section est un guerrier jaffa.
- La carte de test a maintenant 6 ennemis, un de chaque type : A officier et B guerrier (groupe 1, nord de la forteresse), C garde au zat et D Unas (groupe 2), E Goa'uld et F super-soldat (groupe 3, sur la colline à l'ouest).
- Sur les cartes générées, les types sont tirés selon le niveau de menace (étape 40e).

### Corps à corps (soldats et ennemis)

- Touche **9** ou bouton « CORPS À CORPS (9) », visible quand un ennemi **visible** est sur l'une des 8 cases autour du soldat (diagonales comprises) et à une hauteur proche (1 niveau d'écart au plus).
- Coûte **1 point d'action**. Le coup **touche toujours** et ignore la couverture ; pas de coup critique. L'armure compte ; le bouclier personnel, non.
- Cible : l'ennemi au contact le plus facile à abattre (le moins de points de vie et d'armure).
- Attaque : celle du type d'ennemi, sinon celle de l'arme (lance Jaffa des soldats : « Coup de lance » 3 à 4), sinon un **coup de crosse** de 1 à 2.
- Les ennemis armés frappent au contact plutôt que tirer quand le coup fait en moyenne au moins autant que le tir (chance × dégâts moyens). Les soldats en vigilance qui les surveillent tirent juste avant. Annonce « Unas D frappe Bravo (Griffes) ».
- L'Unas, sans arme, fonce vers le soldat connu le plus proche et frappe dès qu'il est au contact.

### Zat'nik'tel

- Premier tir réussi : 1 dégât, et la cible est **assommée** : elle perd ses points d'action restants, sa vigilance et son abri, puis **tout son prochain tour**. Elle se réveille au début du tour adverse suivant. Texte « ASSOMMÉ −1 », losange **bleu électrique** au-dessus d'elle.
- Second tir réussi sur une cible assommée : elle est **neutralisée** (un soldat tombe à terre, un ennemi est éliminé). Texte « NEUTRALISÉ ».
- Le super-soldat est insensible (texte « INSENSIBLE ») ; un bouclier personnel actif arrête le tir et son effet.
- Un ennemi armé d'un zat vise en priorité un soldat assommé.

### Bouclier personnel (Goa'uld)

- 8 points qui arrêtent d'abord les dégâts des tirs et des grenades (texte « Bouclier » quand il arrête tout), puis l'armure et les points de vie prennent le reste. Il ne se recharge pas pendant la mission.
- Les coups au contact passent dessous : c'est la façon la plus sûre de vaincre un Goa'uld.
- Losange **doré** au-dessus du Goa'uld tant que le bouclier tient ; ligne « Bouclier personnel : X / 8 » dans la fenêtre de détail.

### Commandement (officier jaffa)

- Les autres ennemis à 6 cases ou moins de l'officier (diagonales comprises) ont +10 en visée. Plusieurs officiers ne cumulent pas leur bonus. Le bonus disparaît quand l'officier est éliminé.

### Armes récupérées

- Après une **victoire**, chaque ennemi éliminé dont le type le prévoit laisse son arme : elle rejoint le stock de l'armurerie (lance Jaffa pour les guerriers et officiers, zat'nik'tel pour les gardes au zat). Rien n'est rapporté d'une défaite.
- Le rapport de mission les liste : « Armes récupérées : 2 × Lance Jaffa, 1 × Zat'nik'tel (armurerie) ».
- Le zat'nik'tel entre au catalogue de l'armurerie (arme de poing, pas en vente) : un Soldat, un Scientifique ou un Archéologue peut l'emporter.

## Modèles 3D des personnages (étape 39, le 2026-12-24 : guerrier jaffa seulement)

- Choix du Game Director : un modèle par type d'ennemi (6) et un modèle par classe de soldat (4), au plus près des costumes de la série ; un type qui a son propre modèle n'est plus teinté (seule sa taille est gardée) ; animations : corps à corps pour tous et animations propres aux Unas.
- Les modèles sont construits par des scripts Blender (aucun outil payant) ; les fichiers des modèles restent hors de GitHub, seuls les scripts sont versionnés.
- Pilote : le **guerrier jaffa** (crâne rasé, emblème doré sur le front, armure de plaques sombres avec liseré doré, épaulières à 3 lames, cotte de mailles aux bras, ceinture à boucle dorée, jupe de lames, jambières et bottes de cuir). Rendu stylisé (« figurine détaillée »), il utilise les animations des autres personnages.
- Sans le fichier du modèle (autre ordinateur), le type reprend l'apparence provisoire (modèle du garde).
- Avis du Game Director : ce rendu n'est pas celui attendu. Le guerrier jaffa reste en jeu en attendant ; les autres modèles seront faits plus tard avec une méthode plus réaliste.

## Cartes de mission générées et types de missions (étape 40, demandé le 2026-12-24)

Choix du Game Director (2026-12-24) :
- **Environnement** : celui de la description de l'adresse (« Désert… » donne une carte de désert) : étape 40c, voir « Environnements et conditions ».
- **Décor** : relief, arbres et rochers ; à l'étape 40b, des structures (ruines, murets, caisses goa'uld, colonnes de temple) et de vrais bâtiments où l'on peut entrer.
- **Taille** : comme dans XCOM, variable selon la mission. Repères (recherches du 2026-12-24) : XCOM 2 assemble des morceaux de 16 × 16, 16 × 32 et 32 × 32 cases ; les cartes de XCOM: Enemy Unknown (2012) font environ 40 à 67 cases de côté (par exemple 52 × 39, 56 × 42, 56 × 56, 67 × 56), et jusqu'à 74 × 74 ou 100 × 98 cases pour les vaisseaux écrasés. Missions d'élimination : chaque côté fait **48 ou 56 cases**, au hasard (48 × 48, 48 × 56 ou 56 × 56).
- **Porte des étoiles sur la carte** : l'escouade arrive par la porte (zone d'arrivée devant elle) et, selon le type de mission, y revient pour repartir.
- **Types de missions** : **Élimination** (étape 40a) ; **Récupération** (rapporter un artefact à la porte), **Sauvetage** (escorter un prisonnier jusqu'à la porte) et **Sabotage**, à l'étape 40d. **Défense** : plus tard. Reconnaissance : non retenue.
- **Fin de mission** : elle dépend du type. Une **limite de tours** seulement pour certains types (sabotage, sauvetage…).
- **Fenêtre de la porte** : elle indique le type de mission et l'environnement, pas la difficulté (étape 40d, voir « Types de missions »).
- **Difficulté** : elle suit l'avancement de la campagne, avec un choix d'ennemis qui s'élargit au fil du temps (étape 40e, voir « Difficulté selon la campagne »).
- **Mission de test** : 4e choix de la fenêtre de la porte (TEST), sur la carte faite à la main ForestTest ; elle sera retirée plus tard.

### Carte générée (étape 40a, mise en place le 2026-12-24 ; à valider)

- Chaque départ en mission tire une **graine** (un nombre) gardée dans la partie : « Recommencer la mission » et le chargement d'une sauvegarde faite au départ redonnent la même carte ; une nouvelle visite de l'adresse donne une nouvelle carte. Une modification future du générateur pourra changer la carte d'une graine.
- La **porte des étoiles** est près d'un bord, tournée vers l'intérieur de la carte. Son anneau occupe 7 cases : le bas de l'anneau (les 3 cases du centre) donne une **couverture partielle**, les côtés une **couverture totale**. Le **DHD** est à côté (1 case, couverture partielle).
- La **zone d'arrivée** (déploiement) fait 4 rangées de 7 cases juste devant la porte, à plat et dégagée. La porte est ouverte (vortex bleu, chevrons allumés) pendant le déploiement et se ferme quand la mission commence. La caméra démarre au-dessus de la zone, tournée vers la carte.
- **Relief** en blocs de 1 ou 2 niveaux avec des rampes. Aucune zone n'est isolée : toutes les cases praticables sont accessibles depuis la zone d'arrivée.
- **Forêt** : bosquets denses et clairières (environ 8 % d'arbres et 3 % de rochers), un peu plus de rochers au pied des falaises.
- **Ennemis** en groupes de 2, loin de la zone d'arrivée : le centre de chaque groupe à au moins 24 cases de marche et 24 cases à vol d'oiseau de la zone, et chaque ennemi à au moins 22 cases. Ils sont donc hors de vue au premier tour (vue : 20 cases). Sur une carte qui manquerait de place, ces distances seraient réduites. Les membres d'un groupe sont placés de préférence à couvert.
- **Ennemis** : 3 ou 4 groupes selon le niveau de menace de la campagne (étape 40e, voir « Difficulté selon la campagne »).
- Scène lancée directement dans l'éditeur (hors campagne) : une nouvelle carte à chaque lancement, avec 4 soldats (la graine, l'environnement, le moment de la journée et la sorte de site sont écrits dans la Console). L'objet « MissionMap » de la scène permet d'imposer une graine, une description d'adresse, un moment de la journée ou la carte de test.
- Une mission commencée avant l'étape 40 (ancienne sauvegarde) se joue sur la carte de test.

### Bâtiments et structures (étape 40b, mise en place le 2026-12-24 ; à valider)

Choix du Game Director (2026-12-24) :
- cinq sortes de sites : village, temple goa'uld en ruine, temple goa'uld intact, camp jaffa, avant-poste terrien ;
- des chemins sur les cartes qui ont des bâtiments ;
- un site principal loin de la porte, et des éléments isolés ailleurs ;
- des bâtiments inventés par le jeu à chaque carte ;
- des murs fins entre les cases ;
- des toits qui s'effacent pour voir l'intérieur ;
- des toits plats où l'on marche, avec des échelles ;
- des portes qui s'ouvrent toutes seules et cachent l'intérieur tant qu'elles sont fermées ;
- des fenêtres à travers lesquelles on voit et on tire, sans passer ;
- des grenades qui détruisent les caisses et les murets ;
- un groupe d'ennemis posté dans le site ;
- des modèles gratuits (licence CC0), trouvés par le développeur.

- **Site principal** : chaque carte générée en a un, tiré au hasard parmi les cinq sortes. Il est placé parmi les emplacements les plus éloignés de la porte, sur un terrain plat et sans arbres, et fait environ 18 à 23 cases de côté.
  - **Village** : une place centrale et 4 à 7 maisons tournées vers elle, en pierre, en torchis ou en bois. Une maison peut avoir une 2e porte ou 2 pièces, et a 1 à 3 fenêtres. Toits plats à 3 m avec rebord, sauf pour les maisons en bois ; au moins une maison a une échelle. Le village a aussi des murets de jardin en pierre, des caisses et des tonneaux.
  - **Temple goa'uld intact** : grande salle tournée vers la porte des étoiles, avec des portes doubles dorées et deux rangées de colonnes. Au fond, un sanctuaire derrière un mur percé d'une porte, avec un obélisque. 4 fenêtres. Toit plat à 4 m avec rebord et une échelle à l'arrière. Une allée bordée de braseros et d'obélisques mène à l'entrée. 1 ou 2 annexes.
  - **Temple en ruine** : même plan, sans toit ni portes. Les murs ont des hauteurs inégales. Par endroits, ils sont effondrés en murets ou ouverts en brèches. Des colonnes sont tombées (éboulis), et des murets de grès sont éparpillés autour.
  - **Camp jaffa** : palissade de rondins de 2,6 m, percée de deux entrées de 3 cases encadrées de braseros. 3 à 5 tentes sont tournées vers un foyer central. Des tas de caisses goa'uld sont posés contre la palissade.
  - **Avant-poste terrien** : une cour centrale et 2 à 4 bâtiments préfabriqués en tôle, avec fenêtres et toit plat à 2,8 m (échelle à l'arrière). 4 à 6 murets de sacs de sable près des bords, des caisses militaires et des fûts de carburant.
- **Éléments isolés** : 3 à 6, hors du site et de la zone d'arrivée. Ce sont des murets, des tas de caisses, et des colonnes, des caisses goa'uld ou des tonneaux selon le site. Les murets sont en grès près d'un temple, en sacs de sable près de l'avant-poste, en pierre ailleurs.
- **Chemins** : en terre caillouteuse. Ils vont de la zone d'arrivée jusqu'au site, et relient les bâtiments du site. Ils sont décoratifs : aucun effet sur le déplacement.
- **Murs entre les cases** : les murs sont fins et posés sur le bord commun de deux cases. Les deux cases restent praticables.

| Élément sur un bord de case | Passage | Vue et tirs | Couverture | Grenade |
|---|---|---|---|---|
| Mur, palissade | bloqué | bloqués | totale | résiste |
| Paroi de tente | bloqué | bloqués | partielle | résiste |
| Muret (pierre, grès, sacs de sable) | bloqué | passent au-dessus | partielle | détruit |
| Fenêtre | bloqué | passent | partielle | résiste |
| Porte fermée | s'ouvre au passage | bloqués | totale | résiste |
| Porte ouverte | libre | passent | aucune | — |
| Rebord d'un toit plat | bloqué | passent au-dessus | partielle | résiste |

| Objet dans une case (infranchissable) | Couverture | Grenade |
|---|---|---|
| Caisses (bois, goa'uld, militaires), tonneaux, fûts | partielle | détruits |
| Colonnes, obélisques | totale | résistent |
| Braseros, foyer | aucune | résistent |

- **Portes** : une porte s'ouvre toute seule quand un soldat ou un ennemi passe, puis reste ouverte.
- **Toits** :
  - Un toit s'efface quand un soldat est à l'intérieur du bâtiment, ou quand la souris survole le bâtiment : on voit l'intérieur et on peut y choisir une case.
  - Maintenir **Alt gauche** affiche tous les toits, pour choisir une case sur un toit.
  - Les toits plats se parcourent. On y monte par une **échelle**, qui compte pour une case de déplacement.
  - Le toit des tentes ne se parcourt pas.
- **Ennemis** : le premier groupe garde le site, de préférence à couvert ou à l'intérieur des bâtiments. Les autres groupes restent dispersés loin de l'arrivée, comme à l'étape 40a.
- **Carte de test ForestTest** : elle n'a pas de bâtiments (son plan texte ne sait pas encore les décrire).
- Décisions prises par le développeur, à valider :
  - les valeurs de couverture des tableaux ci-dessus ;
  - un muret ne s'enjambe pas ;
  - une porte reste ouverte une fois ouverte ;
  - une échelle compte pour une case ;
  - Alt gauche affiche tous les toits ;
  - une grenade touche toutes les cases de sa zone, à l'étage où elle éclate (étape 151 : avant, elle touchait aussi le toit au-dessus) ;
  - le fût rouge de l'avant-poste n'explose pas (un fût explosif pourra venir plus tard) ;
  - les braseros et le foyer ne protègent pas ;
  - les murs en ruine gardent au moins 2,3 m de haut : ils cachent toujours un personnage debout.

### Environnements et conditions (étape 40c, mise en place le 2026-12-24 ; à valider)

Choix du Game Director (2026-12-24) :
- trois environnements pour commencer (forêt, désert, neige) ; chaque description d'adresse mène au plus proche, et d'autres environnements pourront venir plus tard ;
- l'aspect **et** la forme des cartes changent, mais chaque environnement garde assez de couvertures ;
- l'eau profonde et la lave bloquent le passage, pas la vue ni les tirs ; pas de terrain difficile ;
- lumière, ciel et brume propres à chaque environnement ; moment de la journée tiré au hasard (jour, aube, crépuscule, nuit) ; la nuit réduit la vue ;
- pas de météo pour l'instant (à revoir peut-être plus tard, voir le plan de développement) ;
- sites plus ou moins fréquents selon l'environnement ;
- matériaux des bâtiments accordés à l'environnement ;
- formes simples en attendant de vrais modèles ;
- textures de sol et nouvelles destinations de départ : plus tard.

**Carte selon la description.** Seuls les mots de la première phrase comptent (« Désert de sable rouge. ») ; le détail qui suit (« Traces d'un ancien champ de bataille. ») ne change pas la carte.

| Description | Environnement | Particularité |
|---|---|---|
| Forêt tempérée | Forêt | — |
| Jungle humide | Forêt | végétation dense : presque deux fois plus d'arbres |
| Plaine herbeuse | Forêt | terrain ouvert : environ trois fois moins d'arbres, autant de rochers |
| Marais brumeux | Forêt | mares (jusqu'à 8 % de la carte environ) et brume |
| Littoral battu par les vents | Forêt | mer le long d'un bord, sur le côté de la porte (jusqu'à 12 % environ) |
| Désert de sable rouge | Désert | — |
| Canyon rocheux | Désert | beaucoup plus de falaises et de hauteurs, jusqu'à 2 niveaux |
| Savane aride | Désert | terrain ouvert |
| Plateau volcanique | Désert | coulées et bassins de lave (jusqu'à 5 % environ) |
| Toundra glacée | Neige | — |

- Une description inconnue donne une forêt. Les mots « dense », « brumeux » ou « brouillard » comptent dans toute description : **G2R-604** (toundra enneigée et brumeuse) a de la neige et de la brume.

**Les trois environnements** :

| | Forêt | Désert | Neige |
|---|---|---|---|
| Relief | blocs et rampes, jusqu'à 2 niveaux | dunes basses, un seul niveau | collines larges, jusqu'à 2 niveaux |
| Couverture totale | arbres en bosquets | cactus et pitons rocheux, plus rares | sapins enneigés, moins nombreux |
| Couverture partielle | rochers | beaucoup de rochers | rochers enneigés |
| Chances des sites (village, temple en ruine, temple intact, camp jaffa, avant-poste terrien) | égales | 2, 3, 3, 3, 1 | 2, 2, 1, 2, 3 |
| Maisons du village | pierre 45 %, torchis 40 %, bois 15 % | torchis 75 %, pierre 25 % | bois 70 %, pierre 30 % |
| Bâtiments | matériaux habituels | torchis ocre, tentes et sacs de sable couleur sable | bois sombre et toits enneigés, tentes gris clair |
| Sol (textures gratuites CC0) | herbe rase, roche grise | sable, roche brune | neige, roche gris bleu |

**Eau profonde et lave** :
- Personne ne peut y marcher, ni s'y arrêter. La vue et les tirs passent au-dessus. Elles ne donnent aucune couverture. Une grenade peut y être lancée.
- Toujours au niveau du sol, loin de la porte, hors du site, des chemins et des rampes. Une case de sol au moins reste autour des caisses, des tonneaux et des colonnes.
- Elles ne coupent jamais la carte : un petit îlot (30 cases au plus) est noyé ; un plus grand est relié par un gué d'une case de large.
- La lave éclaire ses abords.

**Moment de la journée** : tiré au départ et gardé dans la partie (le même en recommençant la mission).

| Moment | Fréquence | Effet |
|---|---|---|
| Jour | 1 fois sur 2 | — |
| Aube, crépuscule | 1 fois sur 8 chacun | lumière basse et orangée, longues ombres ; aucun effet sur les règles |
| Nuit | 1 fois sur 4 | vue réduite de 20 à **14 cases** pour les soldats et les ennemis |

- La nuit, personne ne tire au-delà de sa vue : une arme qui porte à 20 cases ne tire qu'à 14 (visée, vigilance, ennemis). C'est la règle du brouillard de guerre : le tireur doit voir lui-même sa cible.
- Le mode visée l'indique (« portée : 14 cases la nuit »), ainsi que la fenêtre de détail F1 (« Vue : 14 cases (nuit) », « portée 20 cases (14 cases la nuit) »).
- Les braseros, le foyer du camp jaffa et la lave éclairent leurs abords : ils donnent des repères la nuit. La lumière ne change pas la distance de vue.

**Brume** : une carte « brumeuse » a une brume environ deux fois plus épaisse, limitée pour que la carte reste lisible. Elle est décorative : la distance de vue ne change pas.

- La carte de test (TEST) et les missions des anciennes sauvegardes restent en forêt, de jour.
- Décisions prises par le développeur, à valider :
  - les proportions et les effets des particularités (tableau ci-dessus) ;
  - l'eau et la lave ne blessent pas (on ne peut pas y entrer) ;
  - la mer suit un bord sur le côté de la porte, jamais derrière elle ni en face ;
  - la lumière des feux ne révèle pas les ennemis dans le noir ;
  - la nuit limite aussi la portée des tirs à 14 cases, pour les deux camps ;
  - dans un canyon, les hauteurs isolées reçoivent une rampe au lieu d'être aplanies.

### Types de missions (étape 40d, mise en place le 2026-12-24 ; à valider)

Étape faite pendant la session de travail autonome : les choix ci-dessous ont été pris par le développeur, sur le modèle de XCOM et de Stargate, à partir des réponses du Game Director du 2026-12-24.

| Type | But | Limite de tours | Récompense |
|---|---|---|---|
| **Élimination** | éliminer tous les ennemis | non | les armes des ennemis |
| **Récupération** | prendre l'artefact et le rapporter par la porte | non | une nouvelle adresse et 40 000 $ |
| **Sauvetage** | libérer le prisonnier et le ramener par la porte | oui, jusqu'à sa libération | le prisonnier rejoint la base |
| **Sabotage** | détruire le générateur ennemi : une charge, ou deux grenades (étape 76) | oui, jusqu'à la pose de la charge ou la destruction | 50 000 $ et +3 de confiance |
| **Défense** (étape 49) | protéger le générateur d'un village allié | non : le bouclier se lève au bout de 8 ou 11 tours | voir « Missions de défense et appels à l'aide » |

**Quelle mission à quelle adresse**
- Chaque adresse propose un type de mission, toujours le même tant qu'elle n'a pas été visitée. Après chaque mission, un autre tirage est fait. Chances : élimination 4 sur 10, les trois autres 2 sur 10 chacune.
- Premières missions des destinations de départ : **G3X-219** élimination, **G5C-118** récupération, **G2R-604** sauvetage. La destination TEST reste une élimination.
- La fenêtre de la porte et la préparation de l'équipe indiquent le type de mission, son but et l'environnement (« Forêt (mares, brume) »), jamais la difficulté.
- Le site dépend aussi de la mission : l'artefact est plus souvent dans un temple, le prisonnier dans un camp jaffa, le générateur dans un camp jaffa ou un temple.

**Interagir (touche 0, bouton bleu au-dessus de FIN DE TOUR)**
- **Ouvrir une porte** (étape 50) : à côté d'une porte fermée, touche 0 « OUVRIR LA PORTE », sans dépenser de point et sans entrer. On peut ainsi regarder et tirer à l'intérieur, comme dans XCOM, mais les gardes de la pièce peuvent alors voir l'équipe. Un ennemi alerté fait de même quand un soldat est juste derrière une porte. Toute autre action possible passe avant celle-ci.
- Le bouton n'apparaît que si le soldat sélectionné est à côté de quelque chose (8 cases autour ; pas à travers un mur, une fenêtre ou une porte fermée). Il coûte **1 point d'action**, sauf pour ouvrir une porte.
- PRENDRE L'ARTEFACT, LIBÉRER LE PRISONNIER, POSER LA CHARGE, COMPOSER LA PORTE (à côté du DHD), PASSER LA PORTE (dans la zone d'arrivée, porte ouverte).

**Repartir par la porte**
- La porte se ferme au début de la mission. Un soldat la rouvre au DHD ; elle reste ouverte ensuite, et la zone d'arrivée est affichée en bleu.
- Chaque soldat passe la porte un par un. Il quitte la carte et ne revient pas (vignette « RENTRÉ »).
- On peut repartir à tout moment, dans toutes les missions. Sans l'objectif, c'est un **repli** : la mission est perdue, mais la baisse de confiance est deux fois plus faible que pour une défaite.
- Un soldat à terre est sauvé s'il est dans la zone d'arrivée quand le dernier soldat part. Ailleurs, il est laissé derrière : l'ennemi l'emmène (étape 63) ou, si la règle est coupée, il est perdu.

**Récupération** : l'artefact est sur un socle (couverture partielle), le plus souvent dans un bâtiment du site. Son porteur se bat normalement. S'il tombe, l'artefact reste sur sa case et un autre soldat peut le reprendre.

**Sauvetage** : le prisonnier est enfermé dans une cage. Avant sa libération, il n'est ni visé ni blessé. Ensuite le joueur le commande comme un soldat (arme de poing, pas de grenade). Environ une fois sur deux, c'est un Jaffa rebelle. S'il meurt, la mission est perdue ; depuis l'étape 76, les ennemis ne lui tirent dessus que s'ils n'ont pas d'autre cible. S'il rentre, il s'ajoute au personnel de la base, gratuitement.

**Sabotage** : le générateur est une couverture totale. La charge explose à la fin du tour suivant : 6 dégâts, 3 cases autour, pour tout le monde. Depuis l'étape 76, deux grenades le détruisent aussi, à distance.

**Limite de tours** : 9 tours, plus 1 par tranche de 6 cases entre l'arrivée et l'objectif ; de 11 à 19 tours (3 tours de plus depuis l'étape 76). Une fois la limite passée, le prisonnier est emmené ou le générateur évacué : l'objectif est perdu, il ne reste qu'à rentrer.

**Fin de mission**
- **Victoire** : tous les soldats encore debout sont rentrés avec l'objectif, ou tous les ennemis sont éliminés (l'objectif est alors acquis, sauf s'il était déjà perdu).
- **Repli** : tous les soldats debout sont rentrés sans l'objectif.
- **Défaite** : plus aucun soldat debout, ou objectif perdu.
- Les armes des ennemis ne sont récupérées que si la zone est sécurisée (tous les ennemis éliminés).

**Affichage** : un panneau en haut à droite rappelle la mission, l'objectif et les tours restants (« DERNIER TOUR » en rouge). Un repère à l'écran indique l'objectif et, quand elle sert, la porte ; il reste au bord de l'écran quand sa cible est hors de vue.

- Limites : l'artefact, le générateur et la cage sont des formes simples ; on ne peut pas porter un soldat à terre ; la composition au DHD n'est pas animée.

### Missions de défense et appels à l'aide (étape 49, mis en place le 2026-12-25 ; à valider)

Demandé le 2026-12-24 (« à inscrire pour plus tard »). Règles choisies par le développeur pendant sa session autonome, sur le modèle des missions d'urgence de XCOM.

**L'appel à l'aide**

- De temps en temps, un village allié attaqué par Montu appelle la base : premier appel après 14 à 20 jours, puis tous les 25 à 40 jours. Une fenêtre l'annonce et arrête le temps.
- L'adresse apparaît en tête de la liste de la porte avec la mention **APPEL À L'AIDE**. Le temps restant s'affiche aussi dans le panneau CHANTIERS. Il y a **5 jours** pour répondre.

| Résultat | Effet |
|---|---|
| Village sauvé | confiance +3 (en plus d'une victoire), 8 naquadah, 4 trinium, invasion −1 cran |
| Mission perdue ou appel sans réponse | confiance −5, invasion +1 cran |

**La mission**

- L'escouade se déploie autour du **générateur de bouclier** du village, à 6 cases au plus. Aucun ennemi n'est présent au départ : on a un tour pour prendre position.
- Les ennemis arrivent par **vagues**, par des anneaux de transport posés à une douzaine de cases du générateur. Les anneaux sont visibles un tour avant.

| Niveau de menace | Vagues | Bouclier prêt à la fin du tour |
|---|---|---|
| 1 et 2 | 3 | 11 |
| 3 à 5 | 4, sans répit entre elles | 11 |
| 6 à 8 | 5, sans répit entre elles | 13 |

- Dans chaque vague, **un ennemi sur deux** ne s'occupe que du générateur : il court vers lui et le frappe. Les autres se battent contre l'escouade.
- Le générateur a 12 PV + le niveau de menace. Un soldat à côté de lui peut le **réparer** (touche 0, 1 point, +4 PV), 3 fois dans la mission.
- **Bouclier levé** : la mission est gagnée tout de suite, même s'il reste des ennemis. Les soldats à terre sont sauvés. Les armes des ennemis ne sont récupérées que si toutes les vagues ont été battues.
- **Toutes les vagues battues** avant la fin : la mission est gagnée aussi.
- **Générateur détruit** : il explose (3 dégâts à 2 cases), les vagues suivantes n'arrivent plus et il ne reste qu'à rentrer par la porte, comme après tout objectif perdu.

### Attaque de la base (étape 56, mise en place le 2026-12-25 ; à valider)

Règles choisies par le développeur pendant sa session autonome, sur le modèle de la défense de la base de XCOM et des « activations non programmées » de Stargate.

**L'alerte, puis l'attaque**

- Quand l'invasion avance (**5 crans**, puis **9 crans**), Montu décide d'attaquer la base elle-même : deux attaques au plus par campagne. La première est annoncée au plus tard le 60e jour, même si l'invasion est bien retardée.
- Une **alerte** prévient : l'attaque aura lieu **dans les dix prochains jours** (de 5 à 9 jours, la date exacte n'est pas donnée). Le panneau CHANTIERS le rappelle.
- L'attaque ne commence jamais pendant une mission. Elle attend aussi qu'il y ait au moins **3 soldats en bonne santé**.
- Le jour venu, la fenêtre **ACTIVATION NON PROGRAMMÉE DE LA PORTE** s'ouvre, puis le choix de l'équipe. Le temps reste arrêté jusqu'au combat, mais les fenêtres de la base (armurerie, personnel…) restent utilisables. Le bouton COMPOSER LA PORTE devient **DÉFENDRE LA BASE**.

**La mission**

- La carte est la base : salle de la porte, salle de contrôle derrière sa vitre, couloirs, salles et générateur. Le plan est toujours le même (parfois en miroir), le mobilier change.
- L'équipe se bat avec **deux gardes** de la base, commandés par le joueur. Ils ne font pas partie du personnel.
- Les ennemis passent par **notre porte des étoiles**, en 3 vagues (4 à partir du niveau de menace 6). Les **chevrons s'allument un tour avant** chaque vague.
- Avant de passer, ils lancent une **grenade incapacitante** : tout défenseur à 5 cases ou moins de la zone d'arrivée perd son tour. Il vaut mieux tenir la salle de contrôle, les côtés et les couloirs.
- Un ennemi sur deux ne pense qu'au **générateur** (14 PV + le niveau de menace, réparable 3 fois).
- La mission est gagnée quand toutes les vagues sont battues. Il n'y a pas de repli possible.

| Résultat | Effet |
|---|---|
| Attaque repoussée | confiance +5 (en plus d'une victoire), invasion −1 cran, armes et matériaux des ennemis |
| Attaque repoussée, générateur détruit | en plus : réparation de 150 000 $ et confiance −3 |
| Tous les défenseurs tombés | **campagne perdue**, comme dans XCOM |

Tout se règle dans `Assets/Data/Campaign/CampaignSettings.asset`, partie « Attaque de la base » (dont une case pour que la perte de la base ne termine pas la campagne).

**Ennemis et murs** : dans toutes les missions, les ennemis qui avancent font maintenant le tour des murs et passent par les portes. Avant, ils pouvaient rester collés derrière une vitre parce qu'ils visaient en ligne droite. Le robot de test n'a pas mesuré de différence de difficulté sur les missions ordinaires.

### Difficulté selon la campagne (étape 40e, mise en place le 2026-12-24 ; à valider)

Choix du Game Director (2026-12-24) : la difficulté suit la progression de la campagne, et le choix d'ennemis s'élargit au fur et à mesure. Elle n'est pas montrée au joueur. Le détail ci-dessous a été décidé par le développeur, sur le modèle du « force level » de XCOM 2.

- **Niveau de menace** de 1 à 8. Il monte de 1 tous les 45 jours et de 1 toutes les 5 missions gagnées (les deux progrès s'ajoutent : 18 jours et 3 victoires comptent ensemble pour un niveau). Avant l'étape 50 : 30 jours et 3 missions ; avant l'étape 57 : 40 jours et 4 missions. Une défaite ne le change pas. Il est fixé au départ de la mission : « Recommencer la mission » redonne les mêmes ennemis.
- Il décide des groupes d'ennemis possibles et de leur nombre, pas de la carte.

| Niveau | Nouveaux ennemis | Groupes | Ennemis en moyenne |
|---|---|---|---|
| 1 | guerriers jaffas, gardes au zat, un officier dans le site | 3 | 6 |
| 2 | Unas | 3 | 6 à 7 |
| 3 | groupes de 3, paire d'Unas | 3 | 7 |
| 4 | Goa'uld (dans le site, un seul par mission) | 3 | 8 |
| 5 | **Garde d'élite** | 3, ou 4 sur une grande carte (56 × 56) | 9 |
| 6 | super-soldat seul | 3 ou 4 | 9 |
| 7 | super-soldat avec une escorte, ou aux côtés d'un Goa'uld | 4 | 10 à 11 |
| 8 | paire de super-soldats | 4 | 11 (12 au plus) |

- Le premier groupe garde le site : un officier au début, un Goa'uld et sa garde plus tard.
- **Garde d'élite** (`elite`, 7e type d'ennemi, ajouté à cette étape) : jaffa de la garde personnelle d'un Goa'uld. 8 PV, visée 65, lance d'officier (2 à 3), armure de garde (2), 1 grenade, coup de lance 2 à 4 ; laisse une lance Jaffa. En attendant son modèle : celui du garde, teinté de vert.
- Réglages : `Assets/Data/Enemies/EnemyForces.asset` (chaque groupe possible, ses niveaux, ses chances) et `CampaignSettings` (jours et victoires par niveau).
- La carte de test (TEST) garde ses 6 ennemis, un de chaque type d'origine.

### Équilibrage et renfort du commandement (étape 50, mis en place le 2026-12-25 ; à valider)

Un robot de test, gardé hors du projet, a joué des missions et des campagnes entières pour mesurer la difficulté. Il joue prudemment, mais sans compétences et sans repli : un joueur fait mieux que lui.

- **Constat** : les niveaux de menace 1 à 3 étaient bien réglés (environ 9 missions gagnées sur 10), puis le niveau 4 arrivait dès le jour 25 à 30, avec des soldats encore débutants. Le robot perdait alors équipe sur équipe, puis la campagne. Avec les nouvelles valeurs, une campagne d'essai compte 12 victoires et 2 défaites au jour 56, niveau 5 atteint.
- **Menace plus lente** : 40 jours et 4 victoires par niveau (45 et 5 depuis l'étape 57), 4e groupe d'ennemis à partir du niveau 5 (tableau ci-dessus).
- **Renfort du commandement** : s'il reste moins de 4 soldats en vie (blessés et recrues en route compris), des volontaires gratuits partent pour la base et la ramènent à 4. Ils arrivent dans le délai habituel (3 jours) avec l'arme de leur classe, et un gilet tactique par volontaire est ajouté au stock. Une fenêtre l'annonce. Au plus une fois tous les 30 jours.
- Réglages : `CampaignSettings`, rubriques « Difficulté » et « Renfort du commandement ».

### Choix de la difficulté (étape 52, mis en place le 2026-12-25 ; à valider)

Comme dans XCOM 2, quatre difficultés au choix dans la fenêtre NOUVELLE CAMPAGNE, au-dessus du mode Ironman. Le choix est définitif pour la campagne et s'affiche dans la liste des sauvegardes. Une sauvegarde plus ancienne est en Vétéran.

| | Recrue | Vétéran | Commandant | Légende |
|---|---|---|---|---|
| Budget de départ | 1 200 000 $ | 1 000 000 $ | 900 000 $ | 800 000 $ |
| Financement mensuel | +15 % | normal | −10 % | −15 % |
| Un niveau de menace tous les | 59 jours, 7 victoires | 45 jours, 5 victoires | 36 jours, 4 victoires | 29 jours, 3 victoires |
| Un cran d'invasion tous les | 11 jours | 9 jours | 8 jours | 7 jours |
| Visée des ennemis | −10 | normale | +5 | +10 |
| Points de vie des ennemis | −1 | normaux | normaux | +1 |
| Renfort du commandement | jusqu'à 5 soldats | 4 | 3 | aucun |

- Essai avec le robot de test : en Recrue, 12 missions gagnées sur 12 et 3 morts en 47 jours ; en Légende, campagne perdue au jour 86 (3 victoires, 3 défaites, 14 morts).
- Réglages : `CampaignSettings`, rubrique « Difficultés proposées ».

### Deuxième équilibrage de la campagne (étape 57, mis en place le 2026-12-25 ; à valider)

Le robot de test a joué des campagnes entières, jusqu'à la fin. Il joue moins bien qu'un joueur : il reste souvent à découvert et ne contourne pas les couvertures. Ses chiffres servent à comparer un réglage à un autre, pas à prédire vos résultats.

- **Constat** : toutes ses campagnes se terminaient faute d'argent, entre les jours 59 et 151. Une ou deux équipes perdues faisaient chuter la confiance, le financement ne couvrait plus l'entretien de la base, et la partie était condamnée longtemps avant de se terminer.
- **Minimum garanti** : le gouvernement verse toujours au moins 40 % du financement de base. Le bilan mensuel l'indique : « minimum garanti : 40 % du financement de base ». La confiance, elle, ne remonte pas toute seule.
- **Volontaires expérimentés** : le renfort du commandement suit la menace. Débutants aux niveaux 1 et 2, une promotion aux niveaux 3 et 4, deux aux niveaux 5 et 6, trois ensuite. Leurs compétences restent à choisir.
- **Renforts ennemis plus petits** : 2 ennemis par vague jusqu'au niveau 5, et la seconde vague à partir du niveau 6. Les missions de défense ne changent pas.
- **Menace un peu plus lente** : 45 jours et 5 victoires par niveau.
- **Atelier moins cher** : prix en dollars divisés environ par deux. Le robot finissait avec beaucoup de naquadah et pas assez d'argent pour s'en servir.
- **Résultat** : dans les dernières campagnes d'essai, plus aucune défaite faute d'argent. Le robot perd maintenant par l'invasion, autour du jour 150, ou parce que la base tombe.
- Réglages : `CampaignSettings` (« Min Funding Percent », jours et victoires par niveau), fiches `Assets/Data/Workshop`.

## Interface

- Informations affichées : nom du soldat sélectionné, ses points d'action restants, numéro du tour, bouton « Fin de tour ».
- Disposition : « TOUR N » en haut au centre ; nom du soldat (dans sa couleur), « Points d'action : X/2 » et « Munitions : X/4 » en bas à gauche ; bouton « FIN DE TOUR (Entrée) » en bas à droite.
- Actions : une ligne de boutons en bas au centre, dans l'ordre de leurs touches : TIRER (1), VIGILANCE (2), ABRI (3), RECHARGER (4), GRENADE (5), puis la compétence de la classe (6), STABILISER (7) quand un soldat est à terre, la compétence de spécialisation (8) à partir du 4e grade (étape 37), et CORPS À CORPS (9) quand un ennemi visible est au contact (étape 38). STABILISER, CORPS À CORPS et l'action du moment (0 : prendre, libérer, composer la porte…, étape 40d) sont empilées au-dessus de FIN DE TOUR. Un bouton indisponible pour le soldat (RECHARGER avec la lance Jaffa) est caché sans laisser de trou. Texte réduit en attendant des icônes (validé le 2026-12-22). Les panneaux d'aide (visée, vigilance, grenade) s'affichent juste au-dessus.
- Liste des personnages (validé le 2026-12-22) : en haut à gauche, une vignette carrée par soldat, dans l'ordre de la touche Tab. Chaque vignette n'affiche qu'une icône : le portrait du soldat (à venir) ou, en attendant, l'initiale de son nom. Fond neutre ; contour cyan lumineux autour du soldat sélectionné. Un clic sélectionne le soldat (la caméra se centre sur lui), y compris pendant le tour ennemi et le déploiement. Un soldat éliminé garde sa vignette, grisée avec la mention « ÉLIMINÉ », et n'est plus cliquable. Pas de nouveau raccourci (Tab suffit).
- Fenêtre de détail (validé le 2026-12-22) : touche **F1**, fenêtre au milieu de l'écran.
  - Personnage affiché : la cible choisie en visée, sinon le garde sélectionné, sinon le soldat sélectionné. Disponible pendant le tour du joueur et le déploiement ; elle se ferme si la phase change.
  - Contenu, en deux colonnes. À gauche : état (points de vie, points d'action, munitions, grenades) et caractéristiques (visée finale, ligne « Bonus de visée » avec ses sources, déplacement, vue). À droite : toutes les armes portées (dégâts, portée, critique, chargeur, particularités ; grenades), compétences actives (touches 6 et 8 : prête, repos, utilisations), passif, arbre de compétences (spécialisation et compétences acquises, étape 37), effets en cours (vigilance, à l'abri, sous suppression, bonus des compétences avec leur durée). Les valeurs sont affichées finales ; seule la ligne « Bonus de visée » détaille les sources (arme, suppression, Discipline en tir de réaction…).
  - Fenêtre bloquante : un voile couvre le jeu et toutes les autres touches (actions, caméra) sont coupées, sauf **Tab** qui passe au soldat suivant et affiche sa fiche. F1 ou Échap la ferme.
  - Sélection d'un garde : un clic gauche sur un garde visible (hors visée) le sélectionne pour le consulter, avec un anneau rouge à ses pieds. Le joueur ne le contrôle pas : le soldat sélectionné garde ses actions. Le garde n'est plus sélectionné quand on choisit un soldat (clic, Tab), quand il disparaît dans le brouillard de guerre, quand il est éliminé ou quand la phase change. Les gardes n'ont ni compétence ni passif : ces sections ne s'affichent pas.
- L'interface s'adapte à la taille de l'écran (référence 1920 × 1080).
- Un clic ou un coup de molette sur l'interface n'agit pas sur le jeu situé derrière.
- Prototype : police par défaut de Unity et panneaux unis semi-transparents ; un style soigné viendra plus tard.
- Langue : français.

## À définir

- Univers et narration : première trame en place (étape 48) ; textes, noms et rythme à revoir avec le Game Director.
- Couvertures avancées, intelligence artificielle, base : étapes ultérieures.
- Modèles 3D des types d'ennemis (étape suivante, avec le guidage du développeur) ; valeurs des types d'ennemis après les essais de l'étape 38.
- Arbres des compétences : à revoir avec le Game Director (noms, valeurs, équilibrage) après les essais de l'étape 37 ; icônes des compétences et des bonus.

## Conseils en jeu et aide (étape 60, mis en place le 2026-12-26 ; à valider)

Le jeu a maintenant beaucoup de règles. Comme dans XCOM, il explique chaque situation **la première fois qu'elle se présente**, puis n'en parle plus.

- **En mission** : une petite carte à droite, sous l'objectif. Elle ne bloque pas le combat. 20 conseils : déploiement, déplacements, couvertures, effet de surprise, tir, grenades, vigilance, compétences, chargeur vide, objectif, caches ennemies, iris, défense, renforts, planeur, danger d'explosion, soldat à terre, moral, retour par la porte, repli.
- **À la base** : une fenêtre au centre, qui arrête le temps pendant la lecture. 17 conseils : accueil, chaque fenêtre à sa première ouverture (construire, personnel, porte, équipe, recherche, atelier, comptoir, expéditions), puis premier blessé, première promotion, premier soldat capturé, première opération ennemie, premier binôme, budget négatif, invasion à moitié prête, sauvegarde.
- **COMPRIS** ferme le conseil, qui ne revient plus, même dans une autre campagne. **NE PLUS EN MONTRER** les coupe tous. Au moins 3 secondes séparent deux conseils ; les plus urgents passent d'abord.
- **OPTIONS, onglet JEU** : « Conseils » Oui / Non. **Onglet AIDE** : tous les conseils à relire à tout moment, depuis le menu principal ou le menu pause ; **LES REVOIR EN JEU** les fait réapparaître.
- Les touches citées sont lues dans les vraies commandes du jeu.

## Surnoms, mémorial et historique (étape 61, mis en place le 2026-12-26 ; à valider)

Dans XCOM, on s'attache à ses soldats parce qu'ils ont une histoire. Cette étape garde la trace de tout ce qu'ils ont vécu.

- **Surnom** : gagné automatiquement au grade de **Sergent** (Maître d'armes pour les Jaffas), annoncé dans le rapport de mission ou au retour d'une expédition. Il est tiré dans une liste propre à la classe et dans une liste commune ; jamais deux fois le même dans une campagne. 14 caractères au plus.
- **Affichage** : « Ren « Faucon » Nakamura » dans les listes et sur la fiche ; seulement « Faucon » en combat et dans la ligne d'équipe de la base, plus court et plus parlant.
- **Changer ou retirer un surnom** : bouton **RENOMMER** ; le surnom s'écrit entre guillemets (`Ren "Faucon" Nakamura`). Sans guillemets, le soldat n'a plus de surnom. On peut donc en donner un avant le grade de Sergent.
- **Fenêtre PERSONNEL, onglet HISTORIQUE** :
  - résumé de la campagne : jour, missions et réussites, ennemis éliminés, morts, meilleur tireur ;
  - **MÉMORIAL** (auparavant sous la liste des soldats) : grade, nom, pays, classe, missions, date et lieu de la mort ;
  - **MISSIONS**, de la plus récente à la plus ancienne : date, adresse, type, résultat, nombre de tours, ennemis éliminés, équipe envoyée (les morts sont signalés).
- Les missions jouées avant cette étape ne sont pas dans la liste (elles n'étaient pas enregistrées) ; les morts, si.

## Touches modifiables (étape 62, mis en place le 2026-12-26 ; à valider)

- **OPTIONS, onglet COMMANDES** : un clic sur une touche, puis un appui sur la nouvelle. Échap garde l'ancienne.
- **Touche déjà prise** : les deux commandes échangent leurs touches, avec un message. Une touche ne fait donc jamais deux choses.
- **Se changent** : les 22 commandes du clavier (caméra, soldats, actions 0 à 9, fin de tour).
- **Ne se changent pas** : la souris, Échap (menu et annulation), F5 / F9 (sauvegarde et chargement rapides), Alt gauche (intérieurs).
- **Pavé numérique** : il double les chiffres et Entrée, quelle que soit la commande placée dessus.
- **VALEURS DE DÉPART**, dans cet onglet, ne remet que les touches. Dans les autres onglets, le bouton remet tout **sauf** les touches.
- Tous les textes du jeu suivent : boutons d'action, aides, conseils, fiches. Le choix vaut pour toutes les campagnes.

## Soldats capturés (étape 63, mis en place le 2026-12-26 ; à valider)

Dans Stargate, on n'abandonne personne. Dans XCOM 2, un soldat laissé sur place peut être retrouvé dans une prison ennemie. Le jeu fait maintenant les deux.

- **Capture** : un soldat encore à terre quand la mission s'arrête (repli, ou toute l'équipe à terre) n'est plus mort, il est **emmené par l'ennemi**. Deux soldats au plus par mission, les plus expérimentés ; les autres meurent. Son équipement est perdu. Pas de capture pendant la défense de la base.
- **À la base** : il reste dans la fenêtre PERSONNEL (« aux mains de l'ennemi »), sans lit ni solde. Le rapport de mission, la liste CHANTIERS et l'historique le signalent.
- **Sa trace est retrouvée** après 5 à 10 jours : nouvelle « SOLDAT RETROUVÉ » et adresse **SOLDAT CAPTURÉ** en tête de la liste de la porte. Il reste alors **8 jours** pour agir.
- **Mission de sauvetage** : mêmes règles que les autres sauvetages, mais le prisonnier est ce soldat, avec son nom, son grade et ses compétences. Une fois libéré, il combat avec une arme de poing.
- **Réussite** : il revient à la base avec 3 points de vie à soigner.
- **Échec ou délai dépassé** : l'ennemi l'emmène ailleurs, et les recherches recommencent. La seconde fois, il est **perdu pour toujours** : confiance −3 et mention « disparu aux mains de l'ennemi » au mémorial. S'il est tué pendant l'opération, il est mort.
- Réglages : `CampaignSettings`, rubrique « Soldats capturés » ; la case « Captivity » décochée rend l'ancienne règle (laissé derrière = mort). Essai rapide : « Captive Trace Days » à 1 et 1.

## Binômes (étape 64, mis en place le 2026-12-26 ; à valider)

Les équipes SG sont soudées, et XCOM 2 a ses liens entre soldats. Ici, deux soldats qui partent souvent ensemble finissent par former un **binôme**.

- **Cohésion** : chaque paire de soldats gagne 1 point par mission faite ensemble, 1 de plus si elle est gagnée, et 2 par expédition à deux.
- **Binôme** : à 4 points, le lien se forme tout seul et le rapport l'annonce. Un soldat n'a **qu'un seul binôme**, avec celui qu'il connaît le mieux.
- **Niveaux** : l'effet agit quand les deux sont à 6 cases ou moins l'un de l'autre.

| Niveau | Points | Visée | Défense |
|---|---|---|---|
| Coéquipiers | 4 | +5 | — |
| Compagnons d'armes | 12 | +5 | +5 |
| Inséparables | 24 | +10 | +10 |

- **Quand l'un tombe** : l'autre a +10 en visée pendant 2 tours (« Pour Boussole ! »), à n'importe quelle distance.
- **Fin du lien** : à la mort ou au renvoi de l'un des deux ; l'autre peut alors former un nouveau binôme. Un prisonnier garde le sien : son binôme peut venir le chercher, et le lien agit dès sa libération.
- **Où le voir** : FICHE du soldat (partenaire, points, effet), liste de la PRÉPARATION DE L'ÉQUIPE, mention **BINÔME** à côté du nom en combat quand le lien agit, détail du tir et fenêtre F1.
- Réglages : `CampaignSettings`, rubrique « Binômes ». Essai rapide : premier niveau à 1 point.

## Décisions du commandant (étape 65, mis en place le 2026-12-26 ; à valider)

Le commandant d'une base de la porte ne fait pas que tirer : il décide. De temps en temps, une situation se présente, le temps s'arrête, et le joueur choisit entre **deux réponses**.

- **Rythme** : la première entre les jours 8 et 12, puis une tous les 12 à 20 jours. Aucune pendant une alerte à la base. Chaque situation n'arrive qu'une fois, tant qu'il en reste d'autres.
- **Conséquences affichées avant le choix** : prix, effets, et chances quand le résultat n'est pas sûr (« 60 % : … ; 40 % : … »). Un choix trop cher est grisé ; l'autre est toujours gratuit.
- **Effets possibles** : argent, confiance, naquadah, trinium, préparatifs de l'invasion, volontaires, adresse, blessés, expérience, armes.
- **Les 14 situations** :

| Situation | Premier choix | Second choix |
|---|---|---|
| Des réfugiés à la porte | accueillir (cher, confiance, un volontaire) | renvoyer (confiance −4) |
| Un déserteur jaffa | faire confiance (un Jaffa, ou un espion) | refuser |
| Un Goa'uld dans une cage | interroger (invasion retardée, ou un blessé) | livrer aux Tok'ra (naquadah) |
| Le contrebandier | acheter deux zat (ou se faire voler) | raccompagner |
| Une visite officielle | ouvrir la base (confiance +8 ou −6) | reporter (−2) |
| Une journaliste trop curieuse | acheter son silence | laisser publier (une chance sur deux) |
| La fièvre | envoyer des médecins (confiance, naquadah) | fermer la porte (−3) |
| Un signal ancien | explorer (adresse et trinium, ou un blessé) | laisser dormir |
| Le trésor du sanctuaire | prendre le naquadah (confiance −5) | respecter le lieu (+3) |
| L'expérience | autoriser (140 000 $, ou une explosion) | trop dangereux |
| Une trêve secrète | accepter (invasion −2, confiance −8) | refuser (+3) |
| Le budget noir | accepter (150 000 $, confiance −6) | faire sortir (+2) |
| Un entraînement commun | relever le défi (+10 XP pour tous) | décliner |
| Une équipe ne répond plus | partir les chercher (une lance, ou deux blessés) | attendre (−4) |

- Textes et chiffres modifiables sans programmer : un fichier par situation dans `Assets/Data/Decisions`.
- Réglages : `CampaignSettings`, rubrique « Décisions ». Essai rapide : « Decision First Day » à 0 et 1, « Decision Delay Days » à 1 et 1.

## Moral (étape 66, mis en place le 2026-12-26 ; à valider)

Dans XCOM, voir tomber un camarade peut faire paniquer un soldat. Ici, la règle est plus douce et vaut **pour les deux camps** : le personnage est **secoué**, mais le joueur garde toujours le contrôle de ses soldats.

- **Quand** : un personnage tombe (à terre ou éliminé). Chacun des siens à 10 cases ou moins peut être secoué.

| Qui voit tomber un des siens | Chance |
|---|---|
| Soldat sans grade | 30 %, puis 10 points de moins par grade (0 % à partir du troisième) |
| Ennemi | 25 % |
| Ennemi, quand son **officier** tombe | 60 % |

- **Effet** : 1 point d'action de moins au début de son prochain tour, et −10 en visée jusqu'à la fin de ce tour. L'état ne se cumule pas.
- **Jamais secoués** : le super-soldat et Montu ; le binôme de celui qui tombe, qui se bat pour lui (étape 64).
- **Où le voir** : texte « SECOUÉ », losange violet au-dessus de la tête, mention à côté du nom, détail du tir, fenêtre F1. Un conseil l'explique la première fois.
- **Conséquence tactique** : éliminer l'officier en premier affaiblit tout son groupe ; mettre des gradés dans l'équipe la rend plus solide.
- Réglages : `Assets/Data/Soldiers/MoraleSettings.asset`. « Enabled In Game » décoché coupe tout le système. Essai rapide : chances à 100.

## Opérations ennemies (étape 67, mis en place le 2026-12-26 ; à valider)

L'ennemi n'attend pas : comme les événements sombres de XCOM 2, Montu prépare des **opérations** qui changent les règles pendant un mois. Nos informateurs les découvrent à temps ; au joueur de décider laquelle mérite une mission.

- **Rythme** : la première est découverte entre les jours 26 et 32. Ensuite, 16 à 26 jours passent entre la fin d'une opération et la suivante. Une seule à la fois, et jamais deux fois la même avant de les avoir toutes vues.
- **L'empêcher** : la nouvelle donne l'adresse du relais qui la dirige. Une mission de **sabotage** réussie là-bas, dans les **8 jours**, l'annule (confiance +2, et l'invasion recule d'un cran comme après tout sabotage). Mission ratée : on peut réessayer jusqu'à la date prévue.
- **Sinon** : ses effets durent **31 jours**.

| Opération | Effet |
|---|---|
| Alliage de guerre | points de vie des ennemis +1 |
| Les camps d'entraînement | visée des ennemis +10 |
| La garde du temple | ennemis plus dangereux (un niveau de menace de plus) |
| Fuites dans la presse | financement du mois −25 % |
| Les chantiers forcés | préparatifs de l'invasion 50 % plus rapides |
| Les lames empoisonnées | blessures deux fois plus longues à soigner |
| Le grand brouillage | plus de sonde, recherche d'adresses deux fois plus lente |
| Le blocus des marchands | comptoir fermé, risque des expéditions +20 % |

- **Où le voir** : fenêtre de la nouvelle, première ligne de CHANTIERS, étiquette « OPÉRATION ENNEMIE » dans la fenêtre de la porte, rapport de mission, bilan mensuel. Un conseil l'explique la première fois.
- Réglages : `CampaignSettings`, rubrique « Opérations ennemies » (liste, textes et chiffres modifiables). Essai rapide : « Operation First Day » à 1 et 1.

## Planeur de la mort (étape 68, mis en place le 2026-12-26 ; à valider)

Un planeur goa'uld patrouille au-dessus de certaines missions. Il oblige l'escouade à bouger, au lieu de tenir une bonne position jusqu'à la fin.

- **Quand** : à partir du **niveau de menace 3**, dans environ **30 %** des missions. Jamais pendant une défense de village ni une attaque de la base. Il ne vient qu'une fois l'alerte donnée : une approche discrète l'évite.
- **Déroulement** :
  1. au début du tour ennemi, une **bande rouge de 12 × 3 cases** est marquée là où elle touche le plus de soldats ;
  2. le joueur a tout son tour pour en sortir ;
  3. au tour ennemi suivant, le planeur la mitraille.
- **Effet** : 3 dégâts à chaque soldat resté dans la bande (4 à partir du niveau de menace 6), et les couvertures touchées sont détruites. Le planeur épargne ses propres troupes.
- **S'abriter** : l'intérieur des bâtiments protège. Un toit plat ne protège pas (corrigé à l'étape 151). Si aucun soldat n'est à découvert, le planeur attend.
- **Rythme** : 3 passages au plus, avec 2 tours de répit entre deux passages. Depuis l'étape 99, on peut l'abattre.
- **Où le voir** : annonce au centre de l'écran, zone rouge au sol, avertissement sous l'objectif. Un conseil l'explique la première fois.
- Le modèle du planeur est provisoire (formes simples), à remplacer par un vrai modèle 3D.
- Réglages : `Assets/Data/Enemies/EnemyForces.asset`, rubrique « Glider ». Essai rapide : « Chance » à 100 et « Min Level » à 1.

## Couvertures explosives (étape 69, mis en place le 2026-12-26 ; à valider)

Comme les voitures de XCOM, certaines couvertures protègent… jusqu'à ce qu'elles explosent.

| Objet | Où | Dégâts | Zone |
|---|---|---|---|
| Fût de carburant (rouge) | avant-poste terrien, couloirs de notre base attaquée | 3 | 3 × 3 cases |
| Conteneur de naquadah (métal sombre, lueur orange) | camps jaffas et temples : environ une caisse sur trois | 4 | 5 × 5 cases |

- **Ce qui les fait sauter** :
  - toute explosion qui les touche : grenade, charge de sabotage, planeur, autre conteneur ;
  - un **tir raté** sur quelqu'un qui se cache derrière : **une chance sur deux**.
- **Réaction en chaîne** : un conteneur en fait sauter un autre s'il est dans sa zone.
- L'explosion blesse **les deux camps**, sans tenir compte des couvertures. Les victimes comptent pour celui qui l'a provoquée.
- **Le joueur est prévenu** :
  - bouclier **orange** au lieu de bleu quand la couverture d'une case peut exploser ;
  - ligne orange dans le panneau de visée quand la cible se cache derrière ;
  - aperçu de grenade : la zone et les victimes comprennent les réactions en chaîne ;
  - un conseil la première fois.
- Les ennemis ne s'en méfient pas : c'est une occasion pour le joueur. Depuis l'étape 102, ils peuvent aussi tirer dessus.
- Depuis l'étape 87, on peut viser un conteneur directement.
- Réglages : prefabs `FuelDrum` et `Container_Naquadah` (dossier `Assets/Prefabs/Structures`), composant « Explosive Cover ». Part de conteneurs : `StructureKit.asset`, « Container Share ».

## Équilibrage (étape 70, mis en place le 2026-12-26 ; à valider)

Un robot (hors du projet) joue des missions et des campagnes entières ; ses résultats montrent ce qui est trop facile ou trop dur. Il joue moins bien qu'un humain : seules les différences entre les types de missions comptent.

| Constat | Réglage changé |
|---|---|
| Sauvetages et sabotages perdus surtout faute de temps | **2 tours de plus** (de 8 à 16 ; de 11 à 19 depuis l'étape 76) |
| Défenses de village toujours gagnées | **une vague de plus**, sans répit entre elles à partir du niveau de menace 3 |
| Invasion plus rapide que les progrès de l'escouade | un cran tous les **9 jours** au lieu de 8 |
| Opérations ennemies trop rapprochées | première entre les jours 26 et 32, puis 16 à 26 jours d'attente |

**Résultats du robot après ces réglages** (difficulté Vétéran, huit campagnes, 192 missions, 61 % gagnées ; quatre campagnes avec les caches de l'étape 71, puis quatre avec le poste de sécurité de l'étape 72) :

| Mission | Gagnées |
|---|---|
| Défense de village | 22 sur 25 |
| Élimination | 24 sur 29 |
| Attaque de la base | 9 sur 12 |
| Récupération | 14 sur 25 |
| Sauvetage | 20 sur 45 |
| Sabotage | 29 sur 56 |

- Une campagne gagnée au jour 103, sept perdues entre les jours 126 et 223 : quatre par l'invasion, trois par la perte de la base. Comme dans XCOM, de mauvais débuts se rattrapent difficilement.
- Dans les quatre premières campagnes, 7 missions n'ont pas été terminées par le robot en 45 tours ; elles comptent comme perdues. C'était un défaut du robot, corrigé pour les quatre suivantes.
- Un défaut du robot, corrigé depuis, avait faussé les mesures des étapes précédentes : il abandonnait des missions déjà gagnées. Les réglages plus faciles faits alors (étapes 50 et 57) sont gardés.

## Caches ennemies (étape 71, mis en place le 2026-12-26 ; à valider)

Comme le « Meld » de XCOM, deux coffres de matériaux récompensent l'escouade qui prend des risques. Ils sont **facultatifs**.

- **Où** : dehors, loin de l'objectif. Le premier à 12-22 cases de marche de l'arrivée, le second à 24-44 cases. Un losange lumineux tourne au-dessus, et un repère à l'écran donne son contenu et les tours restants : orange pour le naquadah, bleu pour le trinium.
- **Contenu** : 4 naquadah dans le premier, 4 trinium dans le second, plus 1 tous les 2 niveaux de menace.
- **Prendre un coffre** : un soldat placé à côté, 1 point d'action (touche 0).
- **Temps limité** : l'ennemi les évacue après 6 à 12 tours selon la distance. Le nombre de tours restants est affiché sous l'objectif et sur chaque repère.
- **Retour** : les matériaux rentrent avec l'escouade, même après un repli ou un objectif raté. Ils sont perdus si personne ne rentre. Si la zone est sécurisée avant l'évacuation, les coffres restants sont ramassés aussi.
- **Pas de coffre** dans les défenses de village, les attaques de la base et la mission TEST.
- Un coffre ne bloque ni les déplacements ni les tirs, et ne sert pas de couverture.
- Réglages : `Assets/Data/Enemies/EnemyForces.asset`, rubrique « Caches ennemies ».

## Poste de sécurité et iris (étape 72, mis en place le 2026-12-26 ; à valider)

Dans Stargate, l'iris protège la porte de la Terre. Une nouvelle salle permet de s'en servir quand Montu attaque la base.

| Salle | Prix | Durée | Énergie | Entretien mensuel |
|---|---|---|---|---|
| Poste de sécurité | 120 000 $ | 5 jours | −1 | 10 000 $ |

- **Avant l'attaque** : le panneau CHANTIERS donne le nombre de jours exact, au lieu de « dans les dix prochains jours ».
- **Pendant l'attaque** :
  - **quatre gardes** au lieu de deux ;
  - l'**iris** peut être fermé **une fois**. Quand les chevrons s'allument, un soldat placé à côté de la console (salle de contrôle, contre la vitre) choisit **FERMER L'IRIS** (1 point d'action, touche 0). Toute la vague annoncée s'écrase dessus.
- Fermer l'iris sur la dernière vague gagne la mission si plus aucun ennemi n'est debout.
- La vague suivante garde son horaire : fermer l'iris fait gagner du répit, il n'accélère pas l'attaque.
- Sans énergie, la salle ne donne ni gardes ni iris.
- Une seule salle suffit : en construire deux ne change rien.
- Essai rapide sans campagne : scène `CombatTest`, objet qui porte `MissionMapBuilder`, « Off Campaign Mission » sur **Défense de la base** ; le poste de sécurité y est toujours présent.

## Feuillages qui s'effacent (étape 73, mis en place le 2026-12-26 ; à valider)

En forêt et dans la neige, les arbres cachaient souvent les soldats et les cases. Un feuillage disparaît maintenant quand il gêne.

- **Ce qui l'efface** : un soldat de l'escouade, un ennemi repéré ou la case sous la souris, quand le feuillage se trouve entre la caméra et lui.
- **Ce qui reste** : le tronc et l'ombre. On voit donc toujours où est la couverture.
- **Un ennemi que l'escouade ne voit pas n'efface rien**, pour ne pas trahir sa position.
- Maintenir **Alt gauche** garde tous les feuillages affichés, comme les toits.
- C'est seulement de l'affichage : les lignes de vue, les couvertures et les tirs ne changent pas.
- Les cactus et les rochers restent affichés : ils sont trop étroits ou trop bas pour cacher un personnage.

## Pistes (étape 74, mis en place le 2026-12-26 ; à valider)

Demandé le 2026-12-23 (« des adresses données en récompense de certaines missions, comme un chemin de quête »). Les règles et les histoires sont proposées par le développeur.

- **Premier indice** : à partir du jour 8, une mission ordinaire réussie a **40 % de chances** d'en donner un. Une nouvelle raconte ce que l'équipe a trouvé et donne une adresse.
- **Étapes** : 2 ou 3 adresses qui se suivent. Chaque mission réussie donne la suivante. La dernière est mieux gardée (un niveau de menace en plus).
- **Récompense** au bout, connue dès le début.
- **Aucune limite de temps** : après un échec, l'adresse reste ouverte et on peut réessayer.
- Une seule piste à la fois, puis **12 jours** d'attente. Une piste ne revient pas tant que les autres n'ont pas été suivies.
- L'adresse est marquée **PISTE** dans la fenêtre de la porte ; le panneau CHANTIERS rappelle l'étape en cours.
- Pas d'indice après une mission de l'histoire, une défense, le sauvetage d'un de nos soldats, une opération ennemie ou la mission TEST.

| Piste | Dès le jour | Missions | Au bout |
|---|---|---|---|
| Le trésor du roi oublié | 8 | récupération, élimination, récupération | 100 000 $, 14 naquadah, 12 trinium |
| Le monastère des maîtres d'armes | 8 | sauvetage, élimination | +30 XP pour chaque soldat disponible, confiance +2 |
| L'atlas de pierre | 8 | récupération, récupération | 3 adresses, 6 naquadah, 60 000 $ |
| Le peuple sans porte | 8 | récupération, sauvetage | 2 volontaires jaffas, confiance +3 |
| Le projet fantôme | 12 | récupération, élimination | 2 fusils d'assaut au naquadah |
| Les plans de la flotte | 20 | récupération, sabotage, sabotage | invasion −3 crans, confiance +4 |

- Réglages : `Assets/Data/Campaign/CampaignSettings.asset`, rubrique « Pistes » ; une piste par fichier dans `Assets/Data/Trails`, modifiable dans l'Inspector.
- Essai rapide : mettre « Trail Chance » à 100 et « Trail Days » à 0 et 0, puis réussir une mission sur G3X-219 (pas la mission de l'histoire, ni TEST).

## Chacun son poste (étape 75, mis en place le 2026-12-26 ; à valider)

Piste notée le 2026-12-23 (« des Scientifiques affectés aux super-ordinateurs pourraient accélérer le calcul »). Le laboratoire avait déjà cette règle ; elle s'étend à deux autres salles.

| Salle | Qui aide | Effet |
|---|---|---|
| Laboratoire (depuis l'étape 46) | Scientifiques | +10 % de vitesse chacun |
| Super-ordinateurs | Scientifiques et Archéologues | +10 % de vitesse chacun |
| Centre d'entraînement | Jaffas | +10 % de vitesse chacun |

- **Rien à régler** : les soldats de la base aident tout seuls. Un blessé, un prisonnier ou un soldat en expédition n'aide pas.
- 5 soldats comptés au plus par type de salle. Un même Scientifique aide le laboratoire et les super-ordinateurs.
- Avec l'équipe de départ (2 Scientifiques, 1 Archéologue, 1 Jaffa) : une adresse tous les 7 à 8 jours au lieu de 10, et un entraînement 10 % plus rapide.
- La fiche du super-ordinateur et celle des projets montrent ce bonus.
- Choix du développeur : pas d'affectation à la main, pour ne pas ajouter une corvée à chaque départ en mission. À changer si vous préférez choisir vous-même.
- Réglages : `CampaignSettings.asset`, rubrique « Recherche et entraînement ».

## Sauvetages et sabotages plus jouables (étape 76, mis en place le 2026-12-26 ; à valider)

Le robot perdait trois sauvetages sur quatre dès le niveau de menace 2, et la moitié des sabotages. Trois changements :

- **3 tours de plus** pour atteindre le prisonnier ou le générateur (de 11 à 19 tours selon la distance).
- **L'ennemi veut le prisonnier vivant** : une fois libéré, on ne lui tire dessus que s'il est la seule cible en vue. Les grenades et les explosions le blessent toujours. C'est aussi vrai pour un de nos soldats capturés.
- **Le générateur se détruit aussi à distance** :
  - il a 6 points de solidité, et une grenade en retire 3 ; un fût ou un conteneur qui explose à côté compte aussi ;
  - à zéro, il saute **aussitôt** : 6 dégâts à 3 cases autour, pour tout le monde ;
  - la charge reste possible : elle demande d'aller au contact, mais elle garde les grenades et laisse un tour pour s'éloigner ;
  - le panneau de la grenade annonce l'effet, le panneau de l'objectif montre la solidité restante ;
  - une grenade paralysante et le planeur ennemi ne lui font rien.

Mesures du robot, sur les mêmes 24 missions de chaque type (quatre soldats, niveaux de menace 2 et 4) :

| Mission | Avant | Après |
|---|---|---|
| Sauvetage | 4 sur 24 | 9 à 11 sur 24 |
| Sabotage | 4 sur 24 | 9 sur 24 |

En campagne entière (quatre campagnes avant, quatre après, donc des chiffres à prendre avec prudence) :

| Mission | Avant (étape 74) | Après |
|---|---|---|
| Sauvetage | 12 sur 29 | 12 sur 29 |
| Sabotage | 13 sur 23 | 14 sur 18 |

- **Le sauvetage n'a pas progressé en campagne.** Les échecs n'y viennent presque plus du temps (2 sur 17) mais d'escouades entièrement perdues (13 sur 17), surtout après le jour 40, quand le robot n'envoie plus que 3 ou 4 soldats peu expérimentés.
- **À décider plus tard** : le robot n'a gagné aucune de ces huit campagnes. Une mauvaise série se rattrape difficilement, comme dans XCOM ; il faut des parties jouées par un humain avant d'adoucir davantage.

- Réglages : `MissionTypeRules` (tours) et `SabotageObjective` (solidité), dans le code.
- Essai rapide : scène `CombatTest`, objet qui porte `MissionMapBuilder`, « Off Campaign Mission » sur **Sabotage** ou **Sauvetage**.

## Monter sur les toits (étape 77, mis en place le 2026-12-26 ; à valider)

**Bug signalé par le Game Director** : impossible de monter sur un bâtiment. Le toit s'effaçait dès que la souris passait dessus, et le clic partait vers l'intérieur. Il fallait maintenir Alt gauche, ce que rien n'indiquait.

- **Le jeu montre l'étage le plus proche du soldat sélectionné** quand la souris est sur un bâtiment :
  - soldat près de l'échelle : le toit reste affiché et on peut cliquer dessus ;
  - soldat près de la porte, ou toit hors d'atteinte : l'intérieur s'ouvre, comme avant ;
  - soldat déjà sur le toit : le toit reste affiché.
- **L'échelle se clique** : clic droit dessus et le soldat monte ; depuis le toit, il redescend. En passant par l'échelle, le toit reste affiché tant que la souris ne quitte pas le bâtiment.
- **Alt gauche** montre toujours l'autre étage. Un petit texte sous la souris le rappelle quand le soldat peut aller aux deux.
- Un conseil « MONTER SUR UN TOIT » apparaît la première fois qu'une échelle est à portée.
- Rappels : tirer d'en haut donne +10 de visée. Seuls les toits plats avec une échelle se montent (pas les tentes). Un bâtiment n'a qu'un rez-de-chaussée et un toit.

## Murs et feuillages selon la caméra (étape 78, mis en place le 2026-12-26 ; à valider)

**Demande du Game Director** : que les arbres et les murs des bâtiments disparaissent selon la caméra, pour mieux voir. Le résultat suit la caméra : en tournant autour d'un bâtiment, ce sont toujours les murs du côté du joueur qui s'abaissent.

- **Murs** : un mur gênant s'abaisse et laisse un pied de 35 cm. On voit donc toujours où il est, où sont ses fenêtres (pied de la couleur du cadre) et sa porte (pied de la couleur de la porte).
  - Bâtiment ouvert (toit effacé, base attaquée, ruine) : les murs et cloisons tournés vers la caméra s'abaissent.
  - Partout ailleurs : seulement les morceaux de mur placés devant un soldat, un ennemi repéré ou la case sous la souris.
- **Bâtiment entre la caméra et un personnage** : son toit s'efface aussi, sauf si quelqu'un est dessus.
- **Feuillages** : en plus des soldats et des ennemis repérés (étape 73), ils s'effacent devant toutes les cases accessibles et autour du centre de l'écran.
- **Rien ne change dans les règles** : un mur abaissé arrête toujours les tirs, les regards et les déplacements, et garde son ombre.
- Un ennemi pas encore repéré ne fait jamais disparaître un mur : l'affichage ne trahit personne.
- **Alt gauche** maintenu réaffiche tout, sauf les murs du bâtiment dont on regarde l'intérieur.

## Approche discrète et embuscade (étape 79, mis en place le 2026-12-26 ; à valider)

Comme dans XCOM 2, et comme une équipe SG qui sort de la porte : au début de la mission, l'ennemi ne sait pas que l'escouade est là. Avant cette étape, un garde donnait l'alerte dès qu'un soldat était visible à 20 cases, donc toujours en même temps que le joueur le découvrait.

- **Dissimulée** : tant qu'aucun groupe n'est en alerte, un ennemi au repos ne remarque un soldat qu'à **10 cases** (14 pour les sentinelles ; 7 et 10 la nuit), avec une ligne de vue. La mention « APPROCHE DISCRÈTE » s'affiche sous le numéro du tour.
- **Cases surveillées** : un **œil rouge** marque les cases accessibles où un ennemi visible remarquerait le soldat. Il suffit d'y passer pour être aperçu. La souris l'annonce : « VOUS SEREZ REPÉRÉ ».
- **Embuscade** : la première attaque donne **+10 de visée** et **+20 % de critique**. Les soldats en vigilance profitent du même bonus, sans malus de tir de réaction, pendant que le groupe attaqué court se mettre à couvert.
- **Fin de la dissimulation** : un groupe passe en alerte, parce qu'il a vu un soldat ou parce qu'il est attaqué. C'est définitif pour la mission. Ensuite, les règles d'avant s'appliquent : les autres groupes au repos voient à 20 cases.
- Une patrouille qui entre dans une zone de vigilance déclenche toujours les tirs (décision du 2026-12-22), avec le bonus d'embuscade.
- Pas d'approche discrète pendant une défense de village ou une attaque de la base : c'est l'ennemi qui vient.
- Un conseil « APPROCHE DISCRÈTE » l'explique la première fois.
- Réglages : `Assets/Data/Enemies/EnemyBehavior_Guard.asset`, rubrique « Approche discrète ». Mettre « Concealed Vision Factor » à 1 rend l'ancienne règle.

## Capturer un ennemi et l'interroger (étape 80, mis en place le 2026-12-26 ; à valider)

Comme dans XCOM, un ennemi vaut plus cher vivant que mort. Le zat'nik'tel et la grenade étourdissante trouvent ici leur vraie utilité : un second tir tue, un soldat à côté capture.

**En mission**
- Un ennemi **assommé** et visible, sur une des 8 cases autour du soldat, peut être capturé : touche 0, bouton « CAPTURER L'ENNEMI », **1 point d'action**. Il se réveille au tour suivant : il faut donc deux soldats qui travaillent ensemble.
- Il quitte le combat. La capture compte comme un ennemi éliminé pour l'expérience du soldat, l'arme, les matériaux et la fin de mission.
- Les super-soldats et Montu ne peuvent pas être assommés, donc pas capturés.
- **Zone sécurisée** : tous les prisonniers sont ramenés. **Départ par la porte** : un prisonnier suit le soldat qui l'a pris, et rentre avec lui.

**À la base**
- Il faut un **poste de sécurité** actif : **2 cellules** chacun. Sans cellule libre, le prisonnier est remis au commandement : **+20 000 $ et +1 de confiance**.
- Les interrogatoires ont lieu l'un après l'autre. Une fenêtre annonce ce que le prisonnier a dit ou décidé.

| Prisonnier | Durée | Ce qu'il peut apporter |
|---|---|---|
| Guerrier jaffa | 3 j | une adresse (45 %), naquadah +4 et trinium +3 (30 %), il rejoint la base (25 %) |
| Garde au zat | 3 j | naquadah +5 et trinium +4 (45 %), une adresse (30 %), il rejoint la base (25 %) |
| Officier jaffa | 5 j | invasion −1 cran (40 %), +10 XP pour chaque soldat disponible (35 %), deux adresses (25 %) |
| Garde d'élite | 5 j | invasion −1 cran (40 %), naquadah +8 et trinium +4 (30 %), il rejoint la base (30 %) |
| Unas | 4 j | naquadah +8 (60 %), trinium +9 (40 %) |
| Goa'uld | 8 j | invasion −2 crans (50 %), naquadah +15 et trinium +8 (30 %), invasion −1 cran et deux adresses (20 %) ; confiance +3 dans tous les cas |

- Le prisonnier en cours d'interrogatoire est affiché dans la liste des travaux et dans la fiche du poste de sécurité.
- Réglages : `CampaignSettings`, rubrique « Ennemis capturés ».

## Mission de capture d'un chef ennemi (étape 81, mis en place le 2026-12-26 ; à valider)

Un nouveau type de mission, sur le modèle des cibles prioritaires de XCOM : un chef (officier jaffa ou goa'uld) inspecte les troupes du site et repart bientôt par les anneaux de transport.

- **Objectif** : le capturer vivant avant son départ, ou à défaut l'éliminer.
- **Capturer** : un soldat sur une des 8 cases autour de lui, touche 0, 1 point d'action. Il faut qu'il soit **assommé**, ou à **2 PV ou moins** : à bout de forces, il se rend. Cette seconde règle ne vaut que pour la cible de la mission ; elle permet de réussir sans zat'nik'tel.
- **Limite de tours** : 11 à 19 tours selon la distance, comptés comme pour le sauvetage et le sabotage. À la fin du dernier tour, il part dans l'éclair des anneaux et l'objectif est perdu.
- Le chef reste à son poste avec sa garde. Un repère **CIBLE** le suit tant qu'il est en vue ; « CIBLE ? » marque l'endroit où il a été vu en dernier.
- Une fois l'objectif atteint : rentrer par la porte avec le soldat qui l'a pris, ou sécuriser la zone.

| Résultat | Argent | Confiance | En plus |
|---|---|---|---|
| Chef ramené vivant | 60 000 $ | +3 | un prisonnier à interroger (étape 80) |
| Chef éliminé | 30 000 $ | 0 | son arme et ses matériaux |
| Chef parti | 0 | 0 | |

- **Répartition des missions** proposées par la porte : 3 éliminations sur 10 (4 avant), 2 récupérations, 2 sauvetages, 2 sabotages, 1 capture. Elle se déroule plus souvent dans un camp jaffa ou un temple.
- **Difficulté mesurée** par le joueur automatique sur 20 cartes : 9 victoires, contre 11 pour le sabotage sur les mêmes cartes.
- Réglages : `CampaignSettings`, « Capture Reward » et « Capture Confidence ».
- Essai rapide : scène `CombatTest`, objet qui porte `MissionMapBuilder`, « Off Campaign Mission » sur **Capture**.

## Seconde arme (étape 82, mis en place le 2026-12-26 ; à valider)

Comme dans XCOM, chaque soldat porte une arme de poing en plus de son arme principale. Dans l'univers Stargate, c'est aussi la place naturelle du zat'nik'tel.

**En mission**
- **Touche X**, ou le bouton au-dessus du panneau du soldat : prendre l'autre arme. C'est **gratuit**, tant qu'il reste un point d'action. Pendant la visée, la visée reprend avec l'autre arme.
- L'arme en main sert à tout : tir, vigilance, compétences, coup de crosse.
- Chaque arme garde ses munitions. La seconde arme n'a **qu'un chargeur pour toute la mission** : 6 tirs pour l'arme de poing, 3 pour le zat'nik'tel. Vide, elle ne peut plus être reprise.
- Utilité : tirer encore quand le chargeur est vide et qu'il ne reste qu'un point ; assommer un ennemi au zat pour le capturer (étape 80), quel que soit le soldat.

**À la base** (préparation de l'équipe, ligne « Seconde arme »)

| Classe | Seconde arme de départ |
|---|---|
| Soldat, Scientifique, Jaffa | Arme de poing (2–3 dégâts, portée 12), offerte |
| Archéologue | aucune : son arme principale est déjà une arme de poing |

- Toutes les classes peuvent porter n'importe quelle arme de poing en seconde arme : arme de poing, zat'nik'tel (fabriqué à l'atelier après la recherche), arme de poing au naquadah.
- Les soldats des parties déjà commencées reçoivent leur arme de poing au retour à la base.
- Un prisonnier libéré en mission n'a que l'arme qu'on lui apporte.
- **Difficulté mesurée** par le joueur automatique sur 40 missions : 22 victoires, contre 20 avant ; l'écart n'est pas significatif.
- Réglage : champ « Sidearm » de chaque classe (`Assets/Data/Classes/`).

## Alliances (étape 83, mis en place le 2026-12-26 ; à valider)

Trois peuples de Stargate observent nos missions : les **Tok'ra**, les **Jaffas libres** et les **Asgard**. Rien ne s'achète : c'est la façon de jouer qui les rapproche de nous. Le bouton ALLIANCES, à droite d'EXPÉDITIONS, montre où nous en sommes.

**Ce qui plaît à chacun**

| Peuple | Points |
|---|---|
| Tok'ra | sabotage réussi +2 ; chef capturé +3, éliminé +1 ; prisonnier interrogé +1 |
| Jaffas libres | sauvetage +2 ; village défendu +3, perdu −2 ; prisonnier rallié +1 ; leur guerrier est mort −2 |
| Asgard | artefact rapporté +2 ; super-soldat détruit +1 (deux au plus par mission) ; base défendue +2 |

- Certaines décisions et la fin de certaines pistes donnent ou retirent aussi des points. Les points sont écrits dans le texte du choix.
- Deux nouvelles décisions : « L'observateur » (Asgard) et « L'agent en fuite » (Tok'ra).

**Paliers** (à 4, 10 et 18 points)

| | Palier 1 | Palier 2 | Palier 3 |
|---|---|---|---|
| Tok'ra | Interrogatoires deux fois plus courts, une adresse | Les gardes du site sont signalés au début de chaque mission | Invasion −1 cran tous les 30 jours |
| Jaffas libres | Un guerrier jaffa rejoint la base | Un guerrier accompagne l'équipe, puis se repose 12 jours | +20 % d'expérience, et 6 jours de repos au lieu de 12 |
| Asgard | Soins 25 % plus rapides | Adresses 25 % plus vite, matériaux +25 % | Une fois par mission, un soldat à terre qui va mourir est ramené à l'infirmerie |

- Un palier atteint reste acquis, même si des points sont perdus ensuite. Il est annoncé par une nouvelle.
- **Le guerrier allié** s'ajoute à l'équipe et se joue comme un soldat (lance jaffa, zat'nik'tel). Sa vie et sa précision suivent le niveau de menace. Il ne fait pas partie de l'effectif : pas de lit, pas de solde, pas d'expérience. S'il meurt, les Jaffas libres nous en veulent.
- **Le rayon des Asgard** agit au moment où le compte à rebours d'un soldat à terre se termine. Le soldat rentre gravement blessé.
- Les gardes signalés sont montrés par des silhouettes grises, même à l'intérieur d'un bâtiment. Ils peuvent bouger ensuite.
- Dans la défense de la base, seul le rayon des Asgard agit : ni guerrier, ni gardes signalés.
- **Outil de test provisoire**, à retirer à la fin : le bouton violet « +5 POINTS (TEST) » sous chaque peuple.
- Réglages : `Assets/Data/Campaign/CampaignSettings.asset`, partie « Alliances ».

## Abordage d'un ha'tak (étape 84, mis en place le 2026-12-26 ; à valider)

Comme les ovnis posés de XCOM, un vaisseau de la flotte de Montu s'arrête de temps en temps au-dessus d'une planète. Il transporte une porte des étoiles : une équipe peut arriver directement à bord.

**À la base**

- Le premier vaisseau est repéré entre le jour 30 et le jour 38, puis un autre tous les 28 à 42 jours. Une nouvelle l'annonce, et le panneau CHANTIERS compte le temps qui reste.
- Il reste 8 jours. L'adresse est marquée HA'TAK (en doré) dans la fenêtre de la porte.
- Mission réussie : 12 naquadah et 12 trinium pris à bord, en plus du butin ordinaire, et invasion −1 cran.
- C'est une occasion, pas une urgence : s'il repart, la base ne perd rien.

**À bord**

- La carte est un intérieur : la soute de la porte, deux coursives, un pont central, la salle du trône. Le pont central a trois formes (nef à colonnes, hangar, deux coursives). Des portes et des caisses changent à chaque mission.
- Tous les types de mission ordinaires y sont possibles. L'objectif et ses gardes sont dans la salle du trône ; aucun ennemi n'attend sur le pont d'arrivée.
- Les portes fermées et les murs cachent l'escouade : on avance salle par salle. Les renforts arrivent par les anneaux du vaisseau.
- Pas de nuit, pas de météo, pas de planeur. Les caisses sont goa'uld, et certaines explosent.

**Dernier chapitre** : Montu ne se cache plus dans une forteresse. Le combat final a lieu à bord de son vaisseau amiral, comme le vaisseau-temple de XCOM. Pour revenir en arrière : `Destination_G8Z-711.asset` (description) et `Chapter_7_Montu.asset` (texte, site).

**Réglages** : `Assets/Data/Campaign/CampaignSettings.asset`, partie « Vaisseaux goa'uld à aborder ».

## Réplicateurs (étape 85, mis en place le 2026-12-26 ; à valider)

Une troisième force, ennemie de tout le monde : des araignées faites de petits blocs de métal, qui démontent les machines pour en fabriquer d'autres comme elles. C'est l'équivalent des « Perdus » de XCOM 2 : un ennemi qui change les règles d'une mission entière.

**En combat**
- Pas un seul Goa'uld sur ces cartes : une **Mère** garde le site, et de petits groupes courent sur le terrain.
- **Aucune arme à énergie ne leur fait de mal** (lances, zat'nik'tels, disrupteur). La fenêtre de visée le dit et rappelle la touche pour changer d'arme. Les balles, les grenades, les charges et les coups fonctionnent.
- Un petit Réplicateur est fragile (4 points de vie). **En détruire un d'un tir rend le point d'action** : un soldat bien placé peut en abattre plusieurs de suite, jusqu'au premier raté ou au chargeur vide.
- Ils courent vite (10 cases) et frappent au contact, une fois par tour chacun (2 à 3 dégâts). Ils ne tirent pas : s'éloigner vaut mieux que se couvrir.
- **Pensée commune** : si un groupe a repéré l'escouade et qu'il en reste un debout à la fin du tour, tout l'essaim sait où elle est. Un groupe entièrement détruit dans le tour n'a pas le temps de prévenir.
- La **Mère** (16 points de vie) assemble deux ou trois petits de plus tous les deux tours, dès que l'alerte est donnée et tant qu'elle est debout. La détruire arrête tout, même une série déjà commencée.
- Une Mère ou un Réplicateur ne s'assomme pas et ne se capture pas. Deux petits comptent pour un ennemi éliminé dans l'expérience.

**Dans la campagne**
- Vers le jour 48 à 58, les Asgard signalent un premier monde envahi (parfois un ha'tak à la dérive). Il reste **12 jours** pour intervenir, mission d'élimination ou de sabotage. Un autre monde suit environ 34 à 48 jours plus tard.
- **Monde nettoyé** : 10 trinium de plus, trois points de confiance des Asgard, et l'essaim diminue d'un niveau.
- **Monde abandonné** : l'essaim gagne un niveau (de 0 à 3). Les groupes et les séries sont plus grands, et le monde suivant arrive plus tôt.
- Une mission ratée n'est pas perdue : l'adresse reste jusqu'à la fin des 12 jours.

**Réglages** : fichier CampaignSettings, partie « Réplicateurs (étape 85) » ; fiches EnemyType_Replicateur et EnemyType_Mere ; tailles de l'essaim dans InfestationRules.

**Difficulté mesurée** (joueur automatique, 20 parties par ligne) : 10 victoires sur 20 à la menace 3 et 13 sur 20 à la menace 5, contre 11 et 4 sur 20 pour une mission ordinaire. À la menace 6 : 7 sur 20.

**Limites** : le corps est provisoire (des blocs assemblés par le code, en attendant de vrais modèles). Les Réplicateurs n'attaquent pas encore la base et n'affrontent pas les Goa'uld sur une même carte.

## Fatigue des soldats (étape 86, mis en place le 2026-12-26 ; à valider)

Comme la « volonté » de XCOM 2 : une équipe ne peut pas partir tous les jours sans en payer le prix.

- Chaque mission donne à ceux qui y vont **7 jours de repos à prendre**, et 3 de plus si un camarade n'est pas revenu. Chaque jour passé à la base en retire un.
- Au-delà de **8 jours** de repos à prendre, un soldat est **fatigué** : précision −5, et il est plus facilement secoué quand un camarade tombe (+10 %).
- Au-delà de **16 jours**, il est **épuisé** : précision −10, et +25 % de risque d'être secoué.
- **Il peut toujours partir** : le jeu n'interdit rien, il prévient. Une seule mission ne fatigue personne ; c'est l'enchaînement qui coûte.
- On ne se repose pas en expédition ni chez l'ennemi. Un blessé se repose pendant ses soins. Un soldat libéré de captivité rentre épuisé.

**Où le voir** : préparation de l'équipe (sur chaque emplacement et dans la liste), fenêtre PERSONNEL, fiche du soldat, rapport de mission, fenêtre de visée et fiche du personnage en combat. Un conseil l'explique la première fois.

**Pourquoi** : les remplaçants servent enfin à quelque chose, et une deuxième équipe se forme naturellement.

**Réglages** : fichier CampaignSettings, partie « Fatigue (étape 86) ». « Fatigue Mission Days » à 0 supprime toute fatigue.

## Tirer sur les conteneurs explosifs (étape 87, mis en place le 2026-12-26 ; à valider)

Les fûts de carburant et les conteneurs de naquadah explosaient déjà quand une grenade ou un tir raté les touchait (étape 69). On peut maintenant **les viser exprès**.

- En visée (touche 1), la case de chaque fût ou conteneur à portée et en vue s'éclaire. Un **clic** dessus montre toute la zone de l'explosion, réactions en chaîne comprises. Un second clic (ou Entrée) tire.
- **Le tir touche toujours** : un fût ne bouge pas. Il coûte un tir normal (1 point d'action, 1 balle).
- Le panneau de visée annonce les dégâts, la taille de la zone, les ennemis visibles qui seront touchés, et prévient en rouge si un soldat est dans la zone. Un ennemi caché par le brouillard n'est pas annoncé.
- La couverture disparaît avec l'explosion : ceux qui survivent se retrouvent à découvert.
- Les ennemis éliminés ainsi comptent pour le tireur. Une explosion qui touche un groupe au repos est une embuscade.

**Limites** : une compétence de tir (Tir ajusté, Assaut éclair) ne peut pas viser un fût.

## Se relever d'un désastre (étape 88, mis en place le 2026-12-26 ; à valider)

Les campagnes jouées par le joueur automatique montraient toujours la même fin : une équipe anéantie vers le jour 90, puis de longs mois sans soldats ni argent, face à un ennemi de plus en plus fort. XCOM laisse toujours une chance de revenir ; le jeu en a maintenant une aussi.

- **Répit** : après une défaite où au moins la moitié de l'équipe est morte ou capturée (3 soldats partis au minimum), l'ennemi nous croit vaincus et envoie ses meilleures troupes ailleurs. La menace des missions baisse de **2 niveaux pendant 30 jours**. Un nouveau désastre ajoute 2 niveaux et fait repartir le mois.
- Le maximum dépend de la difficulté : 5 niveaux en Recrue, 4 en Vétéran, 2 en Commandant, **aucun répit en Légende**.
- Le rapport de mission l'annonce en bleu.
- **Fonds d'urgence** : quand le commandement envoie des volontaires (moins de 4 soldats, étape 50), il ramène aussi le budget à 100 000 $ s'il était plus bas.
- **L'invasion ne ralentit pas** : perdre exprès ne sert à rien, le temps continue de jouer contre nous.
- Une victoire coûteuse ne donne pas de répit. Les volontaires gardent le grade de la menace réelle.

**Réglages** : fichier CampaignSettings, parties « Répit après un désastre » et « Renfort du commandement » (Support Budget), et « Respite Levels » dans chaque difficulté.

## L'Ashrak (étape 89, mis en place le 2026-12-26 ; à valider)

XCOM 2 a ses Élus : un adversaire unique qui revient de mission en mission. Stargate a les Ashraks, les assassins invisibles des Goa'uld. À partir du jour 36 à 46, Montu en paie un.

**Dans la campagne**

- Une nouvelle l'annonce, et une ligne rouge reste dans le suivi des projets : « Un Ashrak suit nos équipes ».
- À chaque mission, il a **35 % de chances** de venir, et 25 % de plus après chaque mission tranquille. Il ne vient jamais dans une mission de l'histoire gardée par une troupe imposée, une défense, un vaisseau ou un monde de Réplicateurs.
- Il vise **le soldat le plus gradé** de l'équipe.
- Il revient jusqu'à ce qu'il soit **tué ou capturé** : confiance +5, invasion −1 cran, et 6 naquadah et 4 trinium si la zone est sécurisée. Capturé, il a beaucoup à dire (interrogatoire de 8 jours).
- Montu en paie un autre 35 à 55 jours plus tard, trois au plus dans une campagne. Ils ont plus de points de vie quand la menace monte.

**Au combat** : 8 PV (jusqu'à 11), bouclier de 4 points, déplacement de 10 cases, lame de 3 à 5 dégâts, une frappe par tour.

- Il attend que l'alerte soit donnée. Un bandeau annonce alors « UN ASHRAK EST ICI, INVISIBLE — il vient pour Charlie ».
- **Invisible** : on ne peut ni le voir ni le viser, et il ne déclenche pas la vigilance. Il approche sans se montrer, puis frappe d'un coup, jusqu'à 10 cases de distance.
- **Deviné de près** : à 4 cases ou moins et en ligne de vue, il apparaît. Une équipe groupée et en vigilance lui tire dessus avant qu'il frappe.
- **Visible après avoir frappé**, pendant tout le tour du joueur.
- **Touché, il ne disparaît pas** à son tour suivant. Une grenade lancée au bon endroit suffit.
- Un zat'nik'tel l'assomme : il peut alors être capturé (étape 80).

**Réglages** : fichier CampaignSettings, partie « Ashrak », et la fiche `Assets/Data/Enemies/EnemyType_Ashrak`. Décocher « Ashrak Hunts » le retire du jeu.

## Fumigène, leurre et balise (étape 90, mis en place le 2026-12-26 ; à valider)

Trois nouveaux objets, qui prennent la place de la grenade et se lancent comme elle (touche 5, 1 point d'action). Ils n'explosent pas : ils ne blessent personne, **ne font pas de bruit** et ne donnent donc pas l'alerte.

| Objet | Effet | Durée | Comment l'avoir |
|---|---|---|---|
| **Grenade fumigène** | nuage de 5 × 5 cases : **−20 pour toucher** quiconque s'y trouve, ami ou ennemi. La vue n'est pas coupée | 2 tours | 4 000 $ à l'armurerie, 2 en stock au départ |
| **Leurre holographique** | l'image du soldat : les ennemis armés à distance qui la voient à portée **tirent dessus d'abord**, jusqu'à 4 tirs | 2 tours | atelier, 12 000 $, 2 naquadah, 1 trinium, 3 jours, après l'étude du zat'nik'tel |
| **Balise de détection** | **montre tout** à 8 cases à la ronde, même derrière les murs et dans les bâtiments, Ashrak camouflé compris | 2 tours | 8 000 $ à l'armurerie |

- Le tour du lancer compte : « 2 tours » couvre deux tours ennemis.
- Deux nuages de fumée ne s'ajoutent pas.
- Le leurre se pose sur une case libre. Les ennemis qui se battent au contact (Unas, Ashrak) et les Réplicateurs ne s'y trompent pas.
- La balise montre un ennemi, mais un soldat doit toujours le voir lui-même pour tirer.
- Comme une grenade, l'objet lancé est perdu. Le Scientifique (Gadgets) en emporte deux.
- Un texte au-dessus de l'objet donne les tours restants ; le bouton d'action prend son nom (FUMIGÈNE, LEURRE, BALISE).

**Réglages** : fichiers `Assets/Data/Items/Device_…` (rayon, portée, force, durée) et prix dans `ArmoryCatalog`.

## Le gène des Anciens (étape 91, mis en place le 2026-12-26 ; à valider)

L'équivalent des pouvoirs psioniques de XCOM : quelques soldats descendent des Anciens et peuvent éveiller un pouvoir.

### Trouver les porteurs

- Nouvelle recherche au laboratoire, **Le gène des Anciens** : 60 000 $, 6 naquadah, 9 jours, après la Médecine goa'uld.
- À la fin, **tous les soldats sont testés** : 30 % des humains portent le gène, et il y a toujours au moins un porteur. Une nouvelle donne leurs noms. Chaque recrue est ensuite testée à son arrivée.
- Les **Jaffas** ne portent jamais le gène : il est resté sur Terre. Ils ont déjà leur symbiote.
- Dans la fenêtre PERSONNEL, la ligne d'un porteur rappelle « gène des Anciens à éveiller ».

### Éveiller un pouvoir

Fiche du soldat, bouton **GÈNE DES ANCIENS** : les trois pouvoirs prennent la place de l'arbre de la classe. L'éveil coûte **30 000 $** et **8 jours dans un lit d'infirmerie** (deux fois plus sans lit). **Un seul pouvoir par soldat, et le choix est définitif.**

| Pouvoir (1 point d'action) | Niveau 1 | Niveau 2 | Niveau 3 |
|---|---|---|---|
| **Onde de force** : frappe un ennemi en vue à 10 cases ou moins, sans jamais manquer, à travers couverture et armure, et **l'assomme** | 2 dégâts, repos 4 tours | 3, repos 3 | 4, repos 2 |
| **Bouclier des Anciens** : soi-même ou un allié en vue à 8 cases ; il arrête tirs et explosions jusqu'à épuisement, pas les coups au contact | 4 points, 2 par mission | 5, 3 par mission | 6, 4 par mission |
| **Guérison des Anciens** : soi-même ou un allié en vue à 8 cases ; **relève aussi un soldat à terre** | 3 points de vie, 2 par mission | 4, 3 par mission | 5, 4 par mission |

- Le pouvoir gagne un niveau toutes les **3 missions** dont le soldat revient, jusqu'au niveau 3 ; le rapport de mission l'annonce.
- En mission : **touche F** (modifiable dans les options) ou le bouton bleu de la barre d'actions. Il s'ajoute à la compétence de la classe et à celle de la spécialisation.
- L'Onde de force ne fait pas de bruit d'arme mais reste une attaque : elle donne l'alerte. Un **bouclier goa'uld** l'arrête, un **super-soldat** reste debout. Un ennemi assommé peut être capturé.
- Un bouclier ne s'ajoute pas à celui qui reste : il est remis à neuf.
- La barre d'actions rétrécit quand un soldat a huit boutons, pour ne plus passer sous le bouton FIN DE TOUR.

**Réglages** : `CampaignSettings`, partie « Gène des Anciens (étape 91) » ; chaque pouvoir est un fichier `Assets/Data/Skills/Skill_Ancient…`.

## Préparer l'équipe en deux clics (étape 92, mis en place le 2026-12-26 ; à valider)

Avec la fatigue, l'équipe change à chaque mission. Deux boutons, en haut de la fenêtre PRÉPARATION DE L'ÉQUIPE, évitent les manipulations répétées.

- **COMPLÉTER L'ÉQUIPE** remplit les emplacements libres : les soldats reposés d'abord, puis le grade, une classe qui manque à l'équipe, un binôme déjà choisi. Un soldat épuisé n'est jamais pris, sauf pour défendre la base.
- Quand l'équipe est pleine et que certains sont fatigués, le même bouton devient **RELEVER LES FATIGUÉS** : des soldats reposés prennent leur place.
- **MEILLEUR ÉQUIPEMENT** donne à chaque membre de l'équipe une meilleure arme de la même catégorie, une meilleure armure, et une grenade à celui qui n'a aucun objet. Les objets viennent du stock, puis des soldats qui restent à la base : ils reçoivent l'ancien en échange. **Rien n'est acheté**, et une arme particulière (zat, perturbateur) n'est jamais remplacée.
- Un message dit ce qui a changé ; un bouton gris n'a rien à améliorer. Tout reste modifiable à la main.

## Météo et conditions de mission (étape 93, mis en place le 2026-12-26 ; à valider)

Comme les « sitreps » de XCOM 2, une mission sur deux environ a **une condition particulière**, jamais la première de la campagne. Chacune a un seul effet marquant, **le même pour les deux camps**.

| Condition | Où | Effet |
|---|---|---|
| **Pluie battante** | forêt | un garde au repos remarque l'équipe à 7 cases au lieu de 10 |
| **Brouillard épais** | forêt, neige, surtout les mondes « brumeux » | personne ne voit à plus de 12 cases |
| **Tempête de sable** | désert | vue à 15 cases, −15 pour toucher au-delà de 8 cases |
| **Blizzard** | neige | vue à 15 cases, chaque déplacement perd 1 case |
| **Faible gravité** | partout, rare | +2 cases par déplacement, +4 cases pour les grenades et objets lancés |
| **Éruption solaire** | missions où l'ennemi a des renforts | transmissions coupées : ni renforts, ni planeur, ni sentinelle qui prévient les autres, mais pas de téléportation des Asgard |
| **Dépôt de munitions** | partout | des tas de caisses en plus, et la plupart des caisses et des fûts explosent |
| **Convoi de ravitaillement** | partout | les caches contiennent deux fois plus de naquadah et de trinium |
| **Garnison renforcée** | menace 2 ou plus | 2 ou 3 ennemis de plus, prime de 40 000 $ en cas de victoire |

- **La sonde annonce la condition** avant le départ, dans la fenêtre de la porte et dans la préparation de l'équipe. Sans sonde, l'équipe la découvre en arrivant.
- En mission, elle est écrite en bleu sous l'objectif, avec son effet. Dans le panneau de visée, la tempête de sable a sa ligne.
- Une nuit de tempête ne réduit jamais la vue à moins de 10 cases.
- Jamais de météo dans la base ou à bord d'un vaisseau. Une mission de l'histoire garde ses propres gardes.
- **Aspect provisoire**, fait par le code : pluie, neige, sable, brume plus épaisse, bruit de pluie.

**Réglages** : `CampaignSettings`, partie « Conditions de mission (étape 93) » : `Condition Chance` (50 ; 0 pour n'en avoir jamais) et `Garrison Reward`.

## Canon de défense goa'uld (étape 94, mis en place le 2026-12-26 ; à valider)

Comme les tourelles de XCOM 2 : une machine fixée au sol garde les abords du site, et l'équipe peut la **retourner contre l'ennemi**.

- **Le canon** : 6 points de vie, 2 d'armure, 2 à 3 dégâts, portée 18 cases. Il ne bouge jamais, **tire une fois par tour, puis surveille** (tir de réaction). Il craint les balles et les explosions, pas le zat'nik'tel ni la peur.
- **Quand** : à partir du niveau de menace 3, environ une mission sur trois ; deux canons à partir du niveau 6. Il **remplace un garde**, jamais un chef : la mission n'a pas plus d'ennemis. Jamais en défense, à bord d'un vaisseau, chez les Réplicateurs ou dans une mission de l'histoire. La sonde le compte parmi les ennemis.
- **Pirater (touche 0, 1 point d'action)** : réservé au **Scientifique**. Jusqu'à **8 cases** en ligne de vue, 65 % de chances ; **au contact, toujours réussi**. Raté : le point est perdu et le canon passe en alerte, l'approche discrète est finie.
- **Canon piraté** : son cristal devient bleu, l'ennemi ne le vise plus, et il **tire une fois à la fin de chaque tour du joueur** sur l'ennemi qu'il a le plus de chances de toucher. Il ne vise que des ennemis vus et déjà en alerte (il ne trahit pas l'approche discrète), et laisse à l'escouade le chef à capturer. Le canon et ses victimes comptent pour le Scientifique.
- **Saboter (touche 0, 1 point d'action)** : tout autre soldat, au contact, le met hors service, toujours et sans bruit.
- **Aspect provisoire**, fait par le code : socle doré, deux tubes, cristal rouge.

**Réglages** : `CampaignSettings`, « Canons de défense goa'uld (étape 94) » : `Cannon Chance` (35 ; 0 : jamais). Fiche : `Assets/Data/Enemies/EnemyType_Canon`, arme `Weapon_DefenseCannon`.

## Liste « À FAIRE » de la base (étape 95, mise en place le 2026-12-26 ; à valider)

La base a maintenant beaucoup de fenêtres. À droite de l'écran, une liste rappelle **ce qui attend une décision et peut être fait tout de suite** ; un clic ouvre la bonne fenêtre.

- **En rouge, d'abord** : une adresse provisoire qui disparaît dans **trois jours ou moins** (soldat prisonnier, appel à l'aide, opération ennemie, ha'tak, Réplicateurs). Le clic ouvre la porte, déjà réglée sur cette adresse.
- **Ensuite** : promotions à choisir, moins de quatre soldats prêts (si une recrue peut être payée et logée), porteurs du gène à éveiller, laboratoire sans recherche, aucun programme d'entraînement, atelier à l'arrêt, aucune expédition en cours.
- Une salle à l'arrêt n'est signalée que si elle a **vraiment** quelque chose à faire : assez d'argent, de matériaux et de grade.
- Huit lignes au plus. La liste laisse sa place à la fiche d'une salle sélectionnée, et se cache quand la base est attaquée.

## Séquelles des soldats (étape 96, mises en place le 2026-12-26 ; à valider)

Comme les traits négatifs de XCOM 2 : une mission qui tourne mal peut marquer un soldat. La séquelle est un **petit malus connu**, avec lequel on peut jouer, et qui se soigne.

- **Qui** : un soldat revenu **à terre** (35 %), qui a perdu **au moins la moitié** de ses points de vie (12 %), ou **libéré** de l'ennemi (50 %) ; 10 % de plus s'il est parti épuisé. **Une au plus par mission** pour toute l'équipe, et une seule par soldat.
- **Lesquelles** (au hasard) :

| Séquelle | Effet |
| --- | --- |
| Vieille blessure | 1 case de moins par déplacement |
| Main qui tremble | précision −10 au-delà de 10 cases |
| Nerfs à vif | 25 % de chances en plus d'être secoué |
| Peur du noir | précision −10 la nuit |

- **Soigner** : fiche du soldat, bouton SOIGNER LA SÉQUELLE : 10 000 $ et 6 jours dans un lit d'infirmerie (12 sans lit).
- **Endurci** : un soldat soigné n'aura **plus jamais** de séquelle, et il a 10 % de chances en moins d'être secoué. L'épreuve finit par servir.
- La séquelle est écrite dans le rapport de mission, la liste du personnel, la préparation de l'équipe, la fiche, la fenêtre de visée et la fenêtre F1. La liste « À FAIRE » la rappelle.

**Réglages** : `CampaignSettings`, « Séquelles (étape 96) ». Tout à 0 : jamais de séquelle.

## Anneaux de transport sur la carte (étape 97, mis en place le 2026-12-26 ; à valider)

Comme dans la série : deux **plateformes d'anneaux** reliées entre elles, que l'escouade peut utiliser. L'ennemi s'en sert pour ses renforts, nous pour le prendre à revers.

- **Où** : une plateforme de 3 × 3 cases à une huitaine de cases de l'arrivée, l'autre à l'écart du site ennemi, le plus souvent derrière ou sur le côté. Elles sont dorées, avec le mot ANNEAUX au-dessus, et visibles dès le début.
- **S'en servir** : un soldat posté dessus, touche 0, 1 point d'action. **Tout ce qui se trouve sur les deux plateformes est échangé**, amis comme ennemis, chacun gardant sa place. Se regrouper d'abord fait passer toute l'équipe d'un coup.
- **Repos** : deux tours avant de pouvoir recommencer. Un soldat resté derrière devra marcher ou attendre.
- **Discrétion** : le transport n'alerte personne par son bruit (comme les grenades), mais un ennemi emporté est en alerte, et ceux qui voient l'équipe arriver aussi.
- **Quand** : 30 % des missions à partir du niveau de menace 2, 60 % à bord d'un vaisseau goa'uld ; jamais en défense, chez les Réplicateurs ou à la première mission. Une carte sans deux places dégagées n'en a pas.

**Réglage** : `CampaignSettings`, « Anneaux de transport sur la carte (étape 97) » : `Ring Chance` (30 ; 0 : jamais).

## Directives du mois (étape 98, mises en place le 2026-12-26 ; à valider)

Comme les ordres de la résistance de XCOM 2 : après chaque bilan mensuel, le commandant choisit une politique parmi trois tirées au hasard. Elle dure jusqu'au bilan suivant.

| Directive | Effet |
| --- | --- |
| Priorité à la recherche | laboratoire +30 % |
| Économie de guerre | atelier +40 % |
| Renfort médical | soins +40 % |
| Instruction intensive | expérience +30 % |
| Audition au Sénat | prochain financement +15 % |
| Calcul prioritaire | recherche d'adresses +40 % |
| Équipes de récupération | naquadah et trinium rapportés +40 % |
| Permissions élargies | 3 jours de repos en moins par mission |
| Désinformation | l'invasion se prépare 25 % moins vite |
| Campagne de recrutement | recrues à moitié prix |

- **Gratuite et sans piège** : aucune directive n'a de mauvais côté ; le choix est de renoncer aux deux autres.
- **Quand** : le premier choix vient avec le premier bilan. La fenêtre s'ouvre une fois les nouvelles lues ; PLUS TARD la ferme, et la liste À FAIRE rappelle qu'un choix attend. Une fois faite, la directive ne change plus jusqu'au bilan suivant.
- **Variété** : celle du mois précédent n'est pas proposée ; « Priorité à la recherche » et « Économie de guerre » attendent que le laboratoire et l'atelier existent.
- La directive en vigueur est écrite dans la liste CHANTIERS, et dans le bilan pour l'audition au Sénat.

**Réglage** : `CampaignSettings`, « Directives du mois (étape 98) » : `Enabled`, `Choices`, puis le texte et la valeur de chaque directive.

## Abattre le planeur (étape 99, mis en place le 2026-12-26 ; à valider)

Le planeur de la mort n'était qu'un danger à fuir. On peut maintenant lui répondre, en prenant un risque.

- **Comment** : mettre des soldats en **vigilance à ciel ouvert** (un toit praticable convient aussi). Ils tirent chacun une fois quand il passe, **avant qu'il n'ouvre le feu**. La direction du cône ne compte pas.
- **Coque** : 8 points, 12 à partir du niveau de menace 6. Les dégâts restent d'un passage à l'autre.
- **Chances** : la précision du soldat et de son arme, moins 20 (tir de réaction) et 5 (cible rapide). La Discipline du Soldat enlève le malus de réaction : c'est le meilleur tireur contre un planeur. Un zat'nik'tel ne peut rien contre lui.
- **Portée** : la bande rouge doit être à portée de tir du soldat ; la nuit et le brouillard la réduisent.
- **Prix** : une munition, et la vigilance est terminée : elle ne servira plus contre les ennemis au sol pendant ce tour.
- **Abattu** : il ne mitraille pas la bande, il s'écrase plus loin et ne revient plus. Si la zone est sécurisée, son **épave** donne 3 naquadah et 4 trinium.

**Réglages** : `Assets/Data/Enemies/EnemyForces.asset`, « Glider » : `Hull`, `Heavy Hull`, `Aim Penalty`, `Wreck`.

## Pièces d'armes (étape 100, mis en place le 2026-12-26 ; à valider)

Comme les accessoires d'armes de XCOM 2 : des pièces trouvées sur le terrain, à monter sur l'arme d'un soldat.

- **Une pièce par soldat**, montée sur son **arme principale**. Elle ne sert pas quand l'arme de poing est en main. À la base, elle se démonte et passe à un autre soldat quand on veut.
- **Où en trouver** : sur un **officier** éliminé (35 %), dans une **cache** prise (15 % chacune), et toujours sur un **Ashrak**. Une au plus par mission, si la zone est sécurisée. La base trouve d'abord les sortes qu'elle a le moins.
- **Pas en vente à l'armurerie**, mais le Comptoir peut en vendre ou en racheter (valeur : 15 000 $).
- **Perdue** avec un soldat mort ou capturé, comme le reste de son équipement.

| Pièce | Effet |
|-------|-------|
| Lunette de précision | +10 % pour toucher à plus de 10 cases |
| Cristal de focalisation | +15 % de coup critique |
| Crosse de tir | un tir raté blesse quand même : 1 dégât, malgré l'armure (« Éraflure ») |
| Détente sensible | 15 % de chances qu'un tir ne coûte pas de point d'action |
| Chargeurs jumelés | 2 rechargements gratuits par mission (il faut garder un point d'action) |
| Surcharge au naquadah | 8 % de chances qu'un tir réussi élimine la cible ; jamais un chef, un super-soldat, un Ashrak, la Mère des Réplicateurs ni un canon |

**À l'écran** : ligne « Pièce d'arme » de PRÉPARATION DE L'ÉQUIPE, de la fiche du soldat et de la fiche F1. MEILLEUR ÉQUIPEMENT monte les pièces libres. Le bouton RECHARGER indique « gratuit ».

**Réglages** : `CampaignSettings.asset`, « Pièces d'armes » (`Module Officer Chance`, `Module Cache Chance`, `Module Value`) ; la force de chaque pièce dans `Assets/Data/Items/Module_….asset`.

## Trajet sous surveillance (étape 101, mis en place le 2026-12-26 ; à valider)

Comme dans XCOM 2, le jeu prévient avant un déplacement dangereux.

- Quand le trajet proposé passe devant un ennemi **repéré** et en **vigilance**, un **losange rouge** marque la case où il tirerait.
- Au-dessus de la souris : « TIR DE RÉACTION : Jaffa 2 (35 %) », ou « 2 TIRS DE RÉACTION (35 et 20 %) » s'ils sont plusieurs. La chance affichée est celle du tir qui part si le soldat y va.
- Un ennemi que l'escouade ne voit pas n'est **jamais** annoncé : pas d'avertissement ne veut pas dire pas de danger.
- Un nouveau conseil explique la vigilance ennemie la première fois qu'on en voit une.

## L'ennemi vise les conteneurs explosifs (étape 102, mis en place le 2026-12-26 ; à valider)

Jusqu'ici, seul le joueur pouvait tirer exprès sur un fût ou un conteneur de naquadah (étape 87). L'ennemi sait maintenant le faire.

- **Quand** : dans les mêmes conditions que pour sa grenade. L'explosion toucherait au moins deux soldats, ou un seul qu'il a moins de 40 % de chances de toucher à l'arme, et aucun des siens. Réactions en chaîne comprises.
- **Il ne triche pas** : il ne compte que les soldats dont son groupe connaît la position.
- **Limites** : 60 % de chances qu'il y pense, et **un seul tir de ce genre par tour** pour tout le camp ennemi. Ni le canon de défense, ni les ennemis de corps à corps ne le font.
- **À l'écran** : « Jaffa A vise : fût de carburant », puis la caméra montre le conteneur avant l'explosion.
- **Pour le joueur** : le bouclier orange prévient qu'une couverture peut exploser ; ne pas y laisser deux soldats.

**Réglage** : `EnemyBehavior_Guard.asset`, « Conteneurs explosifs » : `Explosive Shot Chance` (0 : jamais).

## Guetteur sur un toit (étape 103, mis en place le 2026-12-26 ; à valider)

Les toits servaient surtout au joueur. L'ennemi y poste maintenant un guetteur.

- **Quand** : une fois sur deux à partir du niveau de menace 2, si le site a un toit plat avec une échelle (villages et avant-postes surtout). Jamais dans les défenses, les vaisseaux, les mondes envahis par les Réplicateurs, ni les missions d'histoire qui choisissent leurs gardes.
- **Qui** : un guerrier jaffa, un garde au zat ou un garde d'élite du groupe qui garde le site. Le chef reste en bas. **Ce n'est pas un ennemi de plus.**
- **Où** : de préférence au bord du toit, du côté de l'arrivée, à 14 cases ou plus de l'escouade.
- **Ses avantages** : la hauteur (+10 de visée), le rebord comme couverture, et une vue qui passe par-dessus les murs.
- **Pour l'avoir** : grenade sur le toit, tir depuis un autre toit, ou échelle.

**Réglage** : `CampaignSettings.asset`, « Guetteur sur un toit » : `Lookout Chance`. Hors campagne : `Off Campaign Lookout` sur le constructeur de carte de la scène CombatTest.

## Confort en combat (étape 104, mis en place le 2026-12-26 ; à valider)

Trois habitudes de XCOM, chacune réglable dans **Options > JEU**.

- **Soldat suivant automatique** (activé) : quand le soldat choisi n'a plus de point d'action, la sélection passe au suivant qui peut agir, juste après l'effet de son action. Choisir exprès un soldat épuisé reste possible : la sélection ne repart pas.
- **Prévenir si un soldat n'a pas joué** (activé) : si un soldat a encore tous ses points, FIN DE TOUR devient rouge et le nomme (« BRAVO N'A PAS JOUÉ »). Un second appui dans les 5 secondes termine le tour.
- **Fin de tour automatique** (désactivée) : le tour se termine seul quand plus personne ne peut agir.
- **Le bouton FIN DE TOUR devient doré** quand plus personne ne peut agir.
- **Tab** saute les soldats qui n'ont plus de point. S'ils sont tous épuisés, il les parcourt comme avant. Un clic sur un soldat ou sur sa vignette marche toujours.

## Évacuation d'un village (étape 105, mis en place le 2026-12-26 ; à valider)

La mission signature de XCOM (terreur, représailles), à la façon de Stargate : les Jaffas encerclent un village allié et emmènent ses habitants par les anneaux.

- **Quand** : un **appel à l'aide** sur deux est maintenant une rafle, au lieu d'une défense du générateur. Même délai pour répondre (5 jours), et mêmes conséquences si personne ne répond.
- **But** : sauver **5 villageois sur 12**. Quatre fuient déjà entre la porte et le village, les autres sont dans le village.
- **Sauver un villageois** : passer à côté de lui suffit, même pendant un déplacement. Cela ne coûte rien. Il court alors vers la porte.
- **La rafle** : à partir de la fin du tour 3, un ennemi va prendre l'habitant le plus proche. Aux niveaux de menace 1 à 4, l'ennemi souffle un tour sur trois. Les ennemis qui n'ont pas encore vu l'escouade y vont d'abord ; ceux qui se battent n'y vont que si un habitant est tout près. La caméra montre chaque enlèvement.
- **Explosions** : une grenade ou un conteneur qui explose à côté d'un villageois le tue, quel que soit le camp.
- **Pas d'approche discrète**, ni cache, ni canon, ni planeur, ni Ashrak dans cette mission.
- **Réussie** à 5 villageois sauvés : on peut rentrer, ou continuer pour les autres. Tous les ennemis battus : les habitants restants sont sauvés aussi.
- **Ratée** quand il n'en reste plus assez (8 perdus).
- **Récompense** : celle d'une défense réussie (confiance, 8 naquadah, 4 trinium, invasion retardée, Jaffas libres), plus **1 naquadah par villageois au-delà de 5**, et **+2 de confiance** à partir de 10 sauvés.
- **Difficulté mesurée** par le robot : 7 réussites sur 10 au niveau 1, 6 sur 10 au niveau 3, comme les autres missions.
- **Apparence provisoire** : le modèle du soldat sans arme, d'une couleur unie. De vrais modèles de villageois viendront avec les graphismes.

**Réglages** : `CampaignSettings.asset`, « Appels à l'aide » : `Evacuation Chance` (0 : jamais de rafle). Les nombres (12 habitants, 5 à sauver, premier tour) sont dans `EvacuationRules.cs`.

## M.A.L.P. armé (étape 106, mis en place le 2026-12-26 ; à valider)

L'équivalent des robots de XCOM (SHIV, SPARK) : le véhicule que la base envoie toujours devant, blindé et armé.

- **Construction** : à l'atelier, après la recherche Alliages de trinium. 60 000 $, 4 naquadah, 10 trinium, 6 jours. **Un seul à la fois.**
- **Place** : il prend la place d'un soldat. Il faut donc un emplacement libre dans l'équipe. Dans PRÉPARATION DE L'ÉQUIPE, un bouton l'emmène ou le laisse à la base.
- **Fiche** : 8 points de vie, blindage 2, mitrailleuses jumelées (3 à 5 dégâts, portée 18, 5 tirs), 5 cases par déplacement (6 pour un soldat). Les recherches qui aident les soldats l'aident aussi.
- **Ce qu'il fait** : rouler, tirer, surveiller, recharger, et rentrer par la porte.
- **Ce qu'il ne fait pas** : s'abriter, monter à l'échelle, frapper, lancer, ouvrir, porter un blessé, prendre un objectif.
- **Abri mobile** : rien ne le protège, mais un personnage arrêté **juste derrière lui** a une demi-couverture. Elle disparaît quand il repart.
- **Machine** : le zat ne l'assomme pas, la peur ne l'atteint pas, les soins et les ordres non plus. Un bouclier personnel, lui, le protège.
- **Réparation en mission** : un **Scientifique** à côté de lui, 1 point d'action, touche 0 : +3 points de vie, 2 fois par mission.
- **Après la mission** : 1 jour de réparation par point de vie perdu.
- **Perdu** s'il est détruit, ou laissé sur place quand l'équipe se replie. Zone sécurisée : son épave rend 4 trinium. Il faut alors en construire un autre.
- **Pas un soldat** : si tous les soldats tombent, la mission est perdue, même s'il roule encore.
- **Apparence provisoire**, faite de blocs par le programme : six roues, un mât avec sa caméra, une tourelle.

**Réglages** : `CampaignSettings.asset`, « M.A.L.P. armé » ; prix et durée dans `Recipe_Malp.asset`, points de vie dans `Class_Malp.asset`, arme dans `Weapon_Malp.asset`.

## Percées et inspirations (étape 107, mis en place le 2026-12-26 ; à valider)

Comme dans XCOM 2 : La Guerre des élus, une recherche terminée au laboratoire peut donner une idée.

- **Percée** (35 % des cas) : une petite recherche inattendue, avec un bonus définitif. Elle est proposée **10 jours** ; si elle n'est pas lancée à temps, elle est perdue. Une fois lancée, elle reste, même mise de côté.
- **Inspiration** (40 % des cas) : une autre recherche demandera **deux fois moins de temps**, si elle est lancée dans les 10 jours.
- Jamais à la première recherche de la partie, jamais après une percée ou un programme d'entraînement. Une seule percée et une seule inspiration à la fois.
- Une fenêtre l'annonce, la liste du laboratoire les met en haut, en bleu clair, et la liste À FAIRE rappelle la percée (en rouge les trois derniers jours).
- Recharger une sauvegarde donne la même idée : le tirage dépend de la partie.

| Percée | Après | Prix | Durée | Effet |
|---|---|---|---|---|
| Optiques de cristal | Étude du zat'nik'tel | 25 000 $ | 3 j | +3 de précision pour tous |
| Balles de précision | Étude de la lance jaffa | 25 000 $ | 3 j | +5 % de critique pour tous |
| Chargeurs allégés | Étude du trinium | 25 000 $, 4 trinium | 3 j | +1 tir par chargeur |
| Pansements au tretonin | Médecine goa'uld | 20 000 $ | 3 j | un soldat à terre tient 1 tour de plus |
| Sangles en trinium | Alliages de trinium | 35 000 $, 6 trinium | 4 j | +1 point de vie pour tous |
| Tri des épaves | Étude du naquadah | 20 000 $, 2 naquadah | 3 j | +15 % de matériaux récupérés |
| Triangulation stellaire | Dérive stellaire | 25 000 $ | 3 j | adresses trouvées 20 % plus vite |
| Câbles supraconducteurs | Réacteur au naquadah | 30 000 $, 3 naquadah, 2 trinium | 4 j | +3 d'énergie par générateur |

**Réglages** : `CampaignSettings.asset`, « Percées et inspirations du laboratoire ». Une percée est un fichier de recherche ordinaire (`Assets/Data/Research/Breakthrough_…`) dont la case `Breakthrough` est cochée.

## Spécialistes civils (étape 108, mis en place le 2026-12-26 ; à valider)

Comme les scientifiques et les ingénieurs de XCOM 2 : peu de monde, beaucoup de salles, il faut choisir.

- **Un spécialiste est là dès le début** (aussi dans une partie déjà commencée). La base en garde 8 au plus.
- Cliquer sur une salle, puis **AFFECTER UN SPÉCIALISTE**. Le même bouton le retire. Un seul par salle, sans délai et sans frais.

| Salle | Avec un spécialiste |
|---|---|
| Laboratoire, centre d'entraînement, atelier, super-ordinateur, poste de sécurité (interrogatoires) | +25 % de vitesse |
| Infirmerie | soins au lit 25 % plus rapides (partagé entre les infirmeries) |
| Générateur | +3 énergie |

- **En avoir plus** : en engager un par mois (50 000 $, bouton de la fiche quand personne n'est libre) ; en recevoir un à chaque bilan du mois si la confiance du gouvernement atteint **70 %** ; sauver **8 villageois ou plus** pendant une évacuation.
- La liste À FAIRE rappelle un spécialiste sans poste ; un clic montre la salle où il serait le plus utile.
- Une salle désactivée faute d'énergie n'en profite pas. Une salle démolie libère son spécialiste.
- Ils ne se battent pas et ne coûtent pas de solde.

**Réglages** : `CampaignSettings.asset`, « Spécialistes civils ».

## Fin de mission sans fouille (étape 109, mis en place le 2026-12-26 ; à valider)

- **Derniers ennemis** : un ennemi en alerte qui avait perdu l'équipe de vue restait dans son coin, et il fallait fouiller toute la carte. Maintenant, quand il reste **3 ennemis ou moins** et qu'ils n'ont plus aucune trace de l'équipe depuis **2 tours**, ils partent à sa recherche, même un groupe qui gardait un poste.
- Le bandeau **DERNIERS ENNEMIS : ils viennent vers vous** l'annonce : c'est le moment de se mettre en vigilance.
- L'Ashrak et les canons de défense ne changent pas.
- **Évacuation** : l'aperçu d'une grenade ou d'un tir sur un conteneur prévient si un villageois serait tué. Une grenade étourdissante ne tue plus les villageois (défaut corrigé).
- **Échelles** : un soldat en haut d'une échelle et un ennemi juste en dessous se barraient la route sans se voir, et la mission pouvait rester bloquée. Les deux bouts d'une échelle se voient maintenant toujours, et on peut y frapper au contact.

## Caméra d'action (étape 110, mise en place le 2026-12-26 ; à valider)

Comme dans XCOM : pendant un tir important, la vue passe derrière l'épaule du tireur, entre deux bandes noires, puis revient d'elle-même.

- **Options, onglet CAMÉRA, « Caméra d'action »** : Jamais ; **Moments forts** (au départ : coup critique, ou cible mise hors de combat) ; Toujours (chaque tir visible).
- Les tirs ennemis et les tirs de réaction sont montrés aussi. Un tireur ou une cible que le joueur ne voit pas ne déclenche rien : la caméra ne trahit personne.
- Le plan dure 1,3 seconde (moins en ×2 et ×4). **Un clic ou une touche le passe** ; ce clic n'agit pas sur la carte.
- Cases accessibles, éventails, barres de vie et bandeaux sont cachés pendant le plan ; la barre de vie de la cible reste, avec les dégâts.
- Si un mur, un tronc ou le relief gêne, la caméra essaie l'autre épaule, puis plus haut. Si aucune place ne convient, la vue tactique reste.
- Les règles du combat ne changent pas.

## Bilan de fin de campagne (étape 111, mis en place le 2026-12-26 ; à valider)

La fenêtre CAMPAGNE GAGNÉE (ou PERDUE) a maintenant un bouton **BILAN COMPLET**, comme l'écran final de XCOM. Trois colonnes :

- **LA CAMPAGNE** : difficulté, durée, missions réussies en tout et par type, mondes visités, recherches, villageois évacués, Ashraks vaincus, mondes repris aux Réplicateurs, ennemis éliminés et les types les plus fréquents.
- **DISTINCTIONS** : meilleur tireur, soldat le plus aguerri, soldat qui a surmonté sa séquelle, binôme le plus soudé, plus belle série de réussites, mission la plus longue, jour le plus sombre.
- **MÉMORIAL** : les morts, le plus haut grade d'abord, avec leur dernière mission, puis les soldats encore aux mains de l'ennemi. Au-delà de 13 noms, seul leur nombre est donné.

Au-delà de 6 morts, la fenêtre de fin n'écrit plus tous les noms : la liste débordait.

## Un Goa'uld parmi les villageois (étape 112, mis en place le 2026-12-26 ; à valider)

Dans une évacuation, à partir du niveau de menace 3, l'un des villageois est parfois un hôte goa'uld, comme les « sans-visage » de XCOM 2 (65 % des évacuations ; deux possibles à partir du niveau 6). Ce n'est jamais un des quatre villageois qui fuient déjà.

- **Le piège** : quand un soldat vient le chercher, il se démasque : « UN GOA'ULD PARMI EUX ! ». Il apparaît à sa place et agit au tour ennemi suivant.
- **L'ennemi** : 8 points de vie, seulement au corps à corps (3 à 4 dégâts), 8 cases par déplacement, et son symbiote lui rend 2 points de vie par tour. Mieux vaut l'abattre vite.
- **Le sentir avant** : un soldat qui porte un symbiote (Jaffa) le sent à 6 cases, et une balise de détection le révèle aussi. Son étiquette devient rouge : « SYMBIOTE ! ».
- **Une explosion** le démasque et le blesse, sans compter de victime.
- **Les ennemis** ne l'emmènent jamais. S'il ne reste que lui à « sauver », il se montre de lui-même.
- Une fois connu, il ne compte plus parmi les villageois. Il peut être capturé et interrogé comme un Goa'uld.

Réglage : `Infiltrator Chance` dans les réglages de campagne (0 = jamais).

## Options avancées de campagne (étape 113, mis en place le 2026-12-26 ; à valider)

Au lancement d'une campagne, le bouton **OPTIONS AVANCÉES** ouvre une fenêtre inspirée de celle de XCOM 2. Les six options sont facultatives, se cumulent, et ne changent plus une fois la campagne commencée. Sans elles, rien ne change.

| Option | Effet |
|---|---|
| Combats longs | 50 % de points de vie en plus pour tous, soldats comme ennemis (les séjours à l'infirmerie ne s'allongent pas) |
| Chronos allongés | moitié plus de tours pour les missions à durée limitée et les caches |
| Invasion lente | les préparatifs de l'invasion prennent moitié plus de temps |
| Soldats inégaux | chaque soldat a des qualités et des défauts : précision de −10 à +10, 1 point de vie, 1 case. Les tirages s'équilibrent, et ils sont connus avant de recruter |
| Brouillard rouge | un blessé vise moins bien, −5 par quart de ses points de vie perdu (20 au plus), soldat ou ennemi ; pas les machines |
| Mort immédiate | un soldat à 0 point de vie meurt aussitôt ; seul le rayon des Asgard peut encore le sauver |

Le nombre d'options est écrit dans la liste des sauvegardes et le menu pause ; leur nom, dans le bilan de fin de campagne.

## Faits d'armes et points de tactique (étape 114, mis en place le 2026-12-26 ; à valider)

Comme les points de compétence de XCOM 2, les belles actions servent à toute l'équipe. **Éliminer un ennemi** de l'une de ces façons est un fait d'armes, qui rapporte **1 point de tactique** :

- en embuscade, de flanc, d'en haut, par un tir de réaction, au corps à corps ;
- au retour : ramener un prisonnier ennemi ; gagner sans qu'aucun soldat (3 au moins) ait perdu un point de vie.

Chaque fait d'armes ne compte **qu'une fois par mission** : il faut varier les attaques. Le texte doré au-dessus du soldat l'annonce, et le rapport de mission en donne la liste.

Les points se dépensent dans la **fiche d'un soldat**, bouton **APPRENDRE** : il acquiert tout de suite une compétence laissée de côté à une promotion déjà faite (case verte), du tronc commun ou de sa spécialisation. Prix : 6 points au premier grade, 2 de plus à chaque grade suivant (14 au dernier). Il faut un **centre d'entraînement** en service. L'autre spécialisation reste fermée.

La liste À FAIRE le rappelle quand l'équipe peut s'offrir n'importe quelle compétence. Bouton de test provisoire : « +5 TACTIQUE (TEST) » dans la fiche.

## Le sarcophage goa'uld (étape 115, mis en place le 2026-12-26 ; à valider)

Un butin unique, propre à Stargate. Une mission gagnée peut le rapporter : **60 %** après l'abordage d'un ha'tak, **25 %** après avoir vaincu un seigneur goa'uld (zone sécurisée). Il est installé à l'infirmerie, et une nouvelle l'annonce.

- **Bouton SARCOPHAGE** dans la fiche d'un blessé : il est guéri et reposé tout de suite. La machine se recharge ensuite pendant **10 jours**.
- **Dépendance** : le premier passage est sans danger. Ensuite, le même soldat risque une séquelle, la **Dépendance au sarcophage** (précision −10) : 40 % au deuxième passage, 80 % au troisième. Même un soldat endurci peut la subir. Le risque est écrit sur le bouton.
- **La cure** : la soigner à l'infirmerie, comme une autre séquelle, remet le compteur à zéro.
- Il ne ramène pas les morts : la mort reste définitive.

La liste À FAIRE le signale quand il est prêt et qu'un soldat blessé pour plus de 3 jours peut l'utiliser sans risque. Réglages : « Sarcophage goa'uld » dans les réglages de campagne.

## Le journal : fiches des ennemis et bilan (étape 116, mis en place le 2026-12-26 ; à valider)

Le JOURNAL de la base a maintenant trois onglets.

- **HISTOIRE** : les chapitres, comme avant.
- **ENNEMIS** : une fiche par type d'ennemi déjà vaincu (zone sécurisée), avec ses valeurs, ses capacités, son butin et un **conseil** de combat. Les types jamais vaincus restent « inconnus ». Quand une recherche demandait d'avoir vaincu cet ennemi, la fiche l'indique et un bouton ouvre le laboratoire.
- **BILAN** : les chiffres de la campagne, les distinctions et le mémorial, à tout moment (avant, seulement à la fin de la partie).

Le bouton du bandeau montre les fiches pas encore lues : « JOURNAL (2) ». Le conseil est aussi écrit dans la fenêtre F1 en mission, même contre un ennemi jamais vaincu.

Les grandes fenêtres de la base sont devenues tout à fait opaques : on ne lit plus les textes de derrière à travers.

## Outils d'essai (étape 117, mis en place le 2026-12-26 ; provisoires)

Bouton violet **ESSAIS (TEST)** à la base. La fenêtre a quatre colonnes : la prochaine mission sur mesure (type, menace, décor, moment, condition, canon, anneaux, guetteur, planeur, Ashrak, infiltré), les ressources, les soldats et les événements. En mission, le menu pause a quatre boutons d'essai : gagner, perdre, ne laisser qu'un ennemi, remettre l'équipe à neuf.

Les actions passent par les règles du jeu : ce qu'on voit est ce qui arriverait en vraie partie. Les missions de l'histoire et les appels à l'aide ne sont jamais changés.

**À retirer à la fin du développement**, avec les autres boutons « (TEST) ».

## Le voile de l'Ashrak (étape 118, mis en place le 2026-12-26 ; à valider)

Comme l'arme d'un Élu dans XCOM 2, vaincre un Ashrak rapporte son objet le plus précieux : son **voile**. On l'obtient en le tuant puis en sécurisant la zone, ou en le capturant. Il va à l'armurerie. Chaque Ashrak vaincu en laisse un (trois au plus dans une campagne).

- Il se porte **à la place d'une grenade**. Il n'est pas consommé : il sert une fois par mission, puis se recharge à la base.
- **Touche 5** (bouton VOILE), 1 point d'action, sans viser et sans bruit. Le soldat est invisible pendant **2 tours**, tours ennemis compris.
- À plus de **4 cases**, aucun ennemi ne le voit : ni tir, ni vigilance, ni alerte, ni passage de planeur. À 4 cases ou moins, on le devine. C'est la même règle que pour l'Ashrak.
- Un Ashrak n'est pas trompé par sa propre technologie.
- Le voile s'éteint dès que le soldat **attaque** ou qu'il est **blessé**. Son premier tir compte comme une **embuscade** (+10 de visée, +20 % de critique).
- Un soldat voilé peut se déplacer, ouvrir une porte, soigner un camarade ou s'occuper de l'objectif sans perdre son voile.

Le modèle du soldat devient une silhouette bleutée (provisoire), avec l'étiquette « VOILÉ · 2 tours ».

## Le prêtre goa'uld et son Nish'ta (étape 119, mis en place le 2026-12-26 ; à valider)

L'équivalent du contrôle mental de XCOM, avec un gaz bien connu de la série. Le **prêtre goa'uld** remplace un garde ordinaire dans certaines missions : à partir du niveau de menace 4 (35 missions sur 100), plus souvent à partir du niveau 6 (60 sur 100). Il n'y en a jamais plus d'un, et jamais dans une défense, une évacuation, un monde de Réplicateurs ou une mission de l'histoire. Il a 6 points de vie, pas d'armure, et un zat'nik'tel.

- Son **Nish'ta** prend le contrôle du soldat humain le plus gradé qu'il voit à 10 cases ou moins. Chance : 80 %, moins 5 par grade. Deux essais par mission, un seul soldat à la fois.
- Le soldat contrôlé n'obéit plus. Il **tire une fois par tour ennemi** sur ses camarades, pendant 2 tours. Le joueur a toujours un tour pour réagir avant le premier tir.
- Pour le **libérer** : le secouer (touche 0, à côté de lui, 1 point d'action), le toucher au **zat** jusqu'à 8 cases (touche 0, sans le blesser, comme dans la série), ou abattre ou capturer le prêtre. Libéré pendant le tour du joueur, il lui reste une action.
- Un soldat libéré est **immunisé** pour le reste de la mission. Un **Jaffa** l'est toujours, grâce à son symbiote ; le M.A.L.P. aussi.
- Le prêtre ne prend personne s'il ne reste que deux soldats debout. Si tous les autres tombent, le soldat contrôlé revient à lui.
- Les ennemis ne tirent pas sur lui, et l'escouade ne peut pas le viser ; une explosion le blesse.

Réglage : `Priest Chance` dans CampaignSettings (0 : jamais). La fiche du prêtre et celle du Nish'ta sont dans `Assets/Data`. Son corps est celui d'un garde teinté en violet (provisoire).

## Munitions spéciales, protections et trousse de secours (étape 120, mis en place le 2026-12-26 ; à valider)

Comme les objets d'utilité de XCOM 2 : cinq nouveaux objets, portés **à la place d'une grenade**. Aucun n'est consommé.

| Objet | Effet | Comment l'obtenir |
|---|---|---|
| **Munitions perforantes** | les balles détruisent l'armure : 1 point par dégât arrêté, comme une lance jaffa (au lieu de 1 point pour 3 dégâts) | atelier, après « Munitions à pointe de trinium » : 10 000 $, 6 trinium, 3 jours |
| **Munitions à fragmentation** | +2 dégâts contre un Réplicateur ou un canon | atelier, après « Explosifs au naquadah » : 12 000 $, 2 naquadah, 3 jours |
| **Antidote au Nish'ta** | insensible au Nish'ta, et jamais secoué par la chute d'un camarade | atelier, après « Médecine goa'uld » : 10 000 $, 1 naquadah, 3 jours |
| **Doublure isolante** | ne peut pas être assommé (zat'nik'tel, grenade étourdissante, onde de choc) | atelier, après l'étude du zat : 10 000 $, 4 trinium, 3 jours |
| **Trousse de secours** | rend 4 points de vie au soldat ou à un voisin, une fois par mission | armurerie : 6 000 $ ; une en stock au début de la campagne |

- Les deux sortes de munitions n'agissent qu'avec une **arme à balles** : ni lance, ni zat, ni perturbateur.
- La **trousse de secours** s'utilise avec la touche des grenades (5), pour 1 point d'action, sans rien viser : elle va à celui qui en a le plus besoin, et son nom est écrit sur le bouton. Un soldat à terre passe en premier : il se relève avec 4 points de vie. N'importe quel soldat peut donc soigner, mais le Scientifique soigne deux fois et garde sa grenade.
- La fiche F1 montre l'accessoire porté et son effet.

## Ouvrir les murs, et la charge de C4 (étape 121, mis en place le 2026-12-27 ; à valider)

Comme dans XCOM, le décor des bâtiments se détruit. Une explosion **assez forte** ouvre un mur : on passe et on tire par la brèche.

| Morceau de bâtiment | Explosion nécessaire |
|---|---|
| porte, fenêtre, toile de tente | 3 dégâts : une grenade ordinaire suffit |
| mur de pierre, de terre, de bois ou de métal, palissade | 4 dégâts : conteneur de naquadah (4), grenade au naquadah (5), charge de C4 (6) |

- Il faut viser **au pied du mur** : un morceau ne s'ouvre que si l'explosion a une case de chaque côté dans sa zone. Une grenade au milieu d'une pièce n'en rase pas les quatre murs. La brèche fait 3 mètres au plus pour une zone de 3 × 3.
- Le panneau de visée annonce la longueur de la brèche, et une croix marque chaque morceau.
- La règle vaut pour les deux camps, et pour les réactions en chaîne.
- Les murs de la **base** et des **vaisseaux** ne s'ouvrent jamais. Un toit reste en place même si ses murs tombent.
- **Charge de C4** : nouvel objet d'armurerie, 8 000 $, une en stock au début de la campagne. 6 dégâts, zone 3 × 3, mais lancer de 4 cases seulement. Consommée, comme une grenade.

## Embuscade d'une expédition, jouable (étape 122, mis en place le 2026-12-27 ; à valider)

Comme les embuscades des opérations secrètes de XCOM 2. Une expédition garde le même risque d'embuscade qu'avant, mais l'embuscade n'est plus une simple ligne dans une nouvelle : **le temps s'arrête et le commandant choisit**.

| Choix | Conséquence |
|---|---|
| **COMBATTRE** | petite mission avec les **deux soldats de l'expédition**, avec l'équipement qu'ils portaient au départ |
| **TOUT ABANDONNER** | ils rentrent sans ce qu'ils étaient allés chercher, et l'un des deux est blessé |

Le combat :

- L'équipe commence à 22 à 30 cases de la porte, qui est fermée. Elle a **vu le piège à temps** : elle est dissimulée. Il faut **atteindre le DHD, ouvrir la porte et partir**. Il n'est pas nécessaire de battre tout le monde.
- Une patrouille de deux ennemis la cherche sur le chemin. Un autre ennemi garde la porte (deux à partir du niveau 6).
- On peut se faufiler ou frapper le premier (bonus d'embuscade). **L'ouverture de la porte alerte tout le monde.** Une fois l'alerte donnée, des renforts arrivent derrière l'équipe : une vague d'un ennemi, deux vagues à partir du niveau 3, de deux ennemis à partir du niveau 6.
- Un seul soldat rentré suffit pour rapporter la récompense de l'expédition. Un soldat laissé sur place est perdu ou capturé, comme en mission.
- Pas de cache, de canon, de planeur, d'Ashrak, de prêtre, d'anneaux, de guerrier allié ni de M.A.L.P. dans ces combats. Le rayon asgard fonctionne.
- Le combat ne prend pas de journée au calendrier.
- Réglage : `Expedition Ambush` dans CampaignSettings. Décoché, l'ancienne règle revient (un soldat blessé, récompense gardée).

## Site Alpha et reconquête de la base (étape 123, mis en place le 2026-12-27 ; à valider)

Jusqu'ici, une défense de la base perdue terminait la campagne. Comme dans l'univers de Stargate, on peut maintenant préparer une **base de repli** sur un monde inoccupé.

- **Fonder le Site Alpha** : fenêtre EXPÉDITIONS, ligne « Site Alpha », bouton FONDER LE SITE. 120 000 $, 4 naquadah, 8 trinium, 10 jours de travaux, sans envoyer de soldats.
- **Sans lui**, rien ne change : si la base tombe, la campagne est perdue.
- **Avec lui**, si tous les défenseurs tombent :
  1. Le personnel est évacué. La confiance baisse de 15 %.
  2. Des volontaires du site complètent l'effectif jusqu'à **4 soldats disponibles**.
  3. Le temps reste arrêté. Une seule mission est possible : **REPRENDRE LA BASE**.
- **La reconquête** se joue sur le plan de notre base. L'équipe arrive par la porte, dissimulée. Les ennemis tiennent le générateur, le couloir et les salles du nord. Deux niveaux de menace de moins que d'habitude (ils ont subi des pertes), aucun renfort. **Deux gardes de la base** évacués avec le personnel se battent avec l'équipe, comme pendant une défense.
- **Base reprise** : confiance +5 % en plus de la victoire, réparations 150 000 $, invasion −1 cran. Le Site Alpha reste en place et peut resservir.
- **Échec** : on peut recommencer tant qu'il reste un soldat disponible. Sinon, la campagne est perdue.
- Le guerrier des Jaffas libres et le M.A.L.P. armé peuvent accompagner l'équipe.
- Réglages : CampaignSettings, rubrique « Site Alpha ». Décocher `Enabled` rend l'ancienne règle.

## Grenade incendiaire (étape 124, mis en place le 2026-12-27 ; à valider)

L'équivalent des grenades incendiaires de XCOM 2, avec un usage tactique de plus : **barrer un passage**.

- **Où la trouver** : à l'armurerie, 7 000 $, une dans le stock de départ. Elle prend la place de la grenade du soldat et disparaît une fois lancée.
- **À l'impact** : 2 dégâts sur 3 × 3 cases (l'armure encaisse d'abord). Aucune couverture n'est détruite, mais les fûts et les conteneurs pris dans le feu **explosent**.
- **Ensuite, la zone brûle deux tours** :
  - **Personne n'entre dans les flammes**, dans aucun camp. Les cases en feu disparaissent de la zone de déplacement. Une porte ou un couloir est donc fermé jusqu'à la fin du feu.
  - Celui qui commence son tour dans les flammes perd **2 points de vie**. Ni l'armure ni le bouclier personnel ne l'en protègent.
  - On peut toujours sortir du feu, même en traversant d'autres cases en feu.
- **Les ennemis en sortent d'abord**, avec leur premier point d'action, vers la case la mieux protégée. Un ennemi assommé ou sous suppression y reste et brûle : c'est l'association à chercher.
- **Les machines ne brûlent pas** : Réplicateurs, canons de défense, M.A.L.P.
- Le lancer donne l'alerte, comme une grenade. Les villageois pris dans l'explosion sont perdus.
- Réglages : `Assets/Data/Items/Grenade_Incendiary` (Damage : impact, Device Power : dégâts par tour, Device Turns : durée).

## Exploration : les dalles des Anciens (étape 125, mis en place le 2026-12-27 ; à valider)

Un nouveau type de mission, où l'on ne vient pas se battre mais **lire**. Il donne enfin à l'Archéologue un rôle que personne d'autre ne tient.

- **Objectif** : trois dalles gravées par les Anciens sont sur la carte, une dans le site ennemi, deux isolées dans la nature. Il faut en déchiffrer **deux** et rentrer par la porte. La troisième est facultative.
- **Déchiffrer** : se placer sur la dalle ou à côté, touche 0. L'**Archéologue** en lit une en **une action**, un autre soldat en **deux** (deux soldats peuvent se relayer).
- **Pas de limite de tours**, mais des renforts à partir du niveau de menace 2, comme dans les autres missions à objectif. L'escouade commence sans être vue : tout peut se faire en silence.
- **Pas de caches ennemies** dans ces missions : les dalles éloignent déjà l'équipe de son chemin.
- **Récompense, par dalle** : 15 000 $ et **2 jours de travail offerts au laboratoire**. Cette avance va au projet en cours. Ce qui dépasse, ou tout si le laboratoire ne fait rien, attend le projet suivant.
- Une zone sécurisée donne les trois dalles : l'équipe a le temps de tout lire. Après un repli, les dalles déjà lues sont quand même payées, sauf si personne n'est rentré.
- Une exploration réussie compte pour l'alliance avec les Asgards, comme une récupération.
- **Répartition des missions** proposées par la porte : 2 éliminations sur 10 (3 avant), 2 récupérations, 2 sauvetages, 2 sabotages, 1 capture, 1 exploration. Jamais d'exploration à bord d'un vaisseau ni chez les Réplicateurs.
- Réglages : `CampaignSettings`, partie « Exploration » (Money Per Slab, Lab Days Per Slab). La classe qui lit vite : case « Can Decipher » de `Class_Archeologue`.
- Image provisoire : une pierre plate et des lignes lumineuses, bleues puis vertes.

## Équipes SG (étape 126, mis en place le 2026-12-27 ; à valider)

Comme les équipes SG de la série : la fatigue oblige à faire tourner les soldats, et deux équipes qui se relaient évitent de tout recomposer à chaque départ.

- **Où** : PRÉPARATION DE L'ÉQUIPE, bouton **ÉQUIPES SG** au-dessus de la liste des soldats. SG-1 à SG-4 s'affichent à la place de l'équipement.
- **ENREGISTRER** : les soldats choisis en haut deviennent cette équipe. Un soldat n'appartient qu'à une équipe : il quitte la précédente.
- **APPELER** : ses membres disponibles prennent les emplacements. La liste annonce les fatigués et les absents (blessé, en expédition, prisonnier). Les places libres se remplissent avec COMPLÉTER L'ÉQUIPE.
- **Au premier départ de la campagne**, l'équipe choisie devient SG-1 toute seule. Ensuite, rien n'est automatique.
- **Le nom de l'équipe** apparaît devant chaque soldat dans la liste, dans PERSONNEL, dans le titre du rapport de mission et dans l'HISTORIQUE. Il faut que plus de la moitié des soldats partis (deux au moins) en fassent partie.
- **Palmarès** : chaque équipe garde son nombre de missions et de victoires.
- Un mort ou un soldat renvoyé quitte son équipe ; un prisonnier y garde sa place.
- **Aucun bonus de combat** : c'est un confort. Les liens entre soldats qui partent ensemble existent déjà (binômes).

## Formats d'écran (étape 127, mis en place le 2026-12-27 ; à valider)

L'interface est dessinée pour un écran 16:9. Sur un autre format, des panneaux pouvaient se toucher ou sortir de l'écran.

- **Écran large (21:9)** : les panneaux des bords restent aux bords, les fenêtres restent au centre, à leur taille.
- **Écran moins large (16:10, 4:3)** : toute l'interface est un peu plus petite et rien ne dépasse.
- **En 16:9, rien ne change.**

## Journal du combat (étape 128, mis en place le 2026-12-27 ; à valider)

Pendant le tour ennemi, tout va vite : le journal permet de relire ce qui s'est passé.

- **Où** : en mission, bouton **JOURNAL** à gauche de MENU, ou touche **J** (modifiable dans OPTIONS). Le jeu continue derrière la fenêtre ; molette pour remonter, J ou Échap pour fermer.
- **Ce qu'on y lit** : un titre par tour où il s'est passé quelque chose, puis chaque tir (qui, sur qui, chance, résultat), les blessures, les états, les annonces ennemies et les pertes. Nos soldats sont en bleu, les ennemis en rouge.
- **Seulement ce que vous avez vu** : un ennemi caché dans le brouillard n'y apparaît pas.
- Il garde les 160 dernières lignes de la mission. Il n'est pas sauvegardé : après un chargement, il repart d'une page blanche.
- Nouvelle astuce à partir du tour 3.

## Les Réplicateurs attaquent la base (étape 129, mis en place le 2026-12-27 ; à valider)

Abandonner un monde envahi avait peu de conséquences : l'essaim grandissait, sans jamais venir à nous. Comme dans la série, il finit par trouver la porte de la Terre.

- **Quand** : au deuxième monde abandonné (essaim de taille 2). La nouvelle du monde envahi prévient avant : « l'essaim trouvera le chemin de la Terre ». Ensuite, une alerte est donnée 5 à 9 jours avant l'attaque.
- **Le combat** : c'est une défense de la base, avec les deux gardes, le générateur et l'iris (poste de sécurité). Mais ce sont des Réplicateurs qui passent la porte : 4 à 6 par vague, au contact, sans grenade assommante. **La Mère vient avec la dernière vague.** Les armes à énergie sont sans effet, et détruire un petit Réplicateur d'un tir rend le point d'action.
- **Repoussés** : l'essaim entier est détruit (taille 0), confiance +5, estime des Asgard, trinium tiré des blocs. L'invasion de Montu ne recule pas : ce n'étaient pas ses troupes.
- **Base perdue** : comme pour une attaque de Montu, la campagne est terminée, sauf avec un Site Alpha. La base est alors à reprendre aux Réplicateurs, la Mère à l'intérieur.
- Les attaques de Montu passent en premier et sont comptées à part.
- **Réglage** : `Replicator Base Swarm` dans CampaignSettings (2 ; 0 : ils ne viennent jamais).

## Points de passage (étape 130, mis en place le 2026-12-27 ; à valider)

Un soldat prend toujours le chemin le plus court, même s'il passe devant un ennemi en vigilance. Comme dans XCOM 2, le joueur peut maintenant choisir le trajet.

- **Maj + clic droit** sur une case accessible : un point de passage est posé (6 au plus). Le soldat ne bouge pas encore.
- La zone bleue et jaune repart du dernier point, avec les pas qui restent : on voit tout de suite ce que coûte le détour.
- **Clic droit** seul : le soldat part et passe par tous les points. On peut aussi s'arrêter sur le dernier point.
- **Maj + clic droit sur le dernier point**, ou **Échap** : le point, ou tout le trajet, est retiré.
- Les avertissements (tir de réaction, approche remarquée) suivent le trajet choisi : on peut chercher un passage sûr avant de partir.
- La touche est modifiable dans OPTIONS. Nouvelle astuce à partir du tour 4.

## Dégâts prévus (étape 131, mis en place le 2026-12-27 ; à valider)

L'armure et le bouclier obligeaient à calculer de tête ce qu'un tir ferait vraiment. Comme dans XCOM 2, la barre de vie de la cible le montre.

- **Pendant la visée**, les points de vie que l'attaque ferait perdre clignotent en jaune sur la barre de la cible. En jaune sombre : seulement avec les meilleurs dégâts.
- **Panneau de visée**, après « Dégâts : 3 à 5 » : **MORTEL**, « peut suffire », « −1 à −3 PV » quand l'armure en arrête une partie, ou « arrêtés, sauf critique ».
- **Grenades et conteneurs** : chaque personnage touché est annoncé avec sa perte (« −2 PV », « éliminé », « à terre » pour un soldat).
- Le bouclier, l'armure déjà usée, les munitions perforantes et le second tir de zat sont comptés. Le coup critique et les pièces d'arme ne le sont pas.

## Une arme par rôle (étape 132, mis en place le 2026-12-27 ; à valider)

L'escouade n'avait que trois armes terrestres, presque semblables. Comme dans XCOM 2, chaque nouvelle arme demande maintenant une façon de jouer. Le P90 est l'arme des équipes SG.

| Arme | Dégâts | Portée | Chargeur | Critique | Particularité | Prix | Pour |
|---|---|---|---|---|---|---|---|
| **P90** | 3 à 4 | 16 | 6 | 15 % | +10 % à 6 cases ou moins ; **+1 case par déplacement** | 35 000 $ (1 en stock) | Soldat, Scientifique, Archéologue |
| **Fusil de précision** | 6 à 8 | **30** | 3 | 30 % (+3) | **Un tir prend les 2 points d'action** ; −20 % à 6 cases ou moins | 60 000 $ | Soldat |
| **Fusil à pompe** | 5 à 7 | 10 | 4 | 20 % | +15 % à 4 cases ou moins | 30 000 $ | Soldat |
| **Mitrailleuse M249** | 3 à 4 | 18 | 8 | 5 % | **Use les armures** comme une lance ; −5 % ; **−1 case par déplacement** | 50 000 $ | Soldat, Jaffa |

- **La lunette** : le tireur au fusil de précision voit 1,5 fois plus loin quand il vise (30 cases le jour, 21 la nuit), mais seulement les ennemis déjà en vue de l'escouade. Un camarade avancé lui sert donc d'éclaireur.
- **Tir posé** : avec un seul point d'action, il ne tire pas. Il peut prendre son arme de poing, comme le tireur d'élite de XCOM 2. La vigilance demande aussi ses 2 points, et ne surveille que ce qu'il voit à l'œil nu (20 cases). Tir ajusté et Tir de suppression coûtent alors 2 points ; Assaut éclair est impossible.
- **Poids** : le bonus ou le malus de déplacement vient de l'arme principale, même rangée dans le dos.
- **Versions au naquadah** (atelier, après « Armes au naquadah ») : chacune se fabrique à partir de l'arme achetée, qui est utilisée. P90 : 4 à 5 ; précision : 7 à 10 ; pompe : 6 à 9 ; M249 : 4 à 5.
- MEILLEUR ÉQUIPEMENT ne change jamais de catégorie : il ne remplacera pas un fusil d'assaut par un fusil de précision.
- Nouvelle astuce après la deuxième mission.
- La fiche d'un soldat (F1) et le panneau de visée disent maintenant pourquoi la vue est courte : nuit, brouillard, tempête de sable ou blizzard. Avant, ils disaient toujours « la nuit ».
- Provisoire : l'apparence des soldats et les sons sont ceux des armes existantes.

## Chances de tir depuis la case survolée (étape 133, mis en place le 2026-12-27 ; à valider)

Au survol d'une case, des traits blancs montraient déjà les ennemis visibles de là-bas. Il fallait encore y aller pour connaître ses chances de toucher.

- **Au-dessus de chaque ennemi** relié par un trait : la chance de le toucher depuis la case survolée. Couverture, hauteur, portée courte, pièces d'arme, binôme et météo sont comptés, comme dans le panneau de visée.
- **En jaune, « 80 % · flanc »** : de cette case, sa couverture ne le protège plus.
- **En gris** : le soldat n'aura plus de quoi tirer en arrivant (zone jaune, chargeur vide, fusil de précision après un déplacement).
- **« sans effet »** : arme à énergie contre un Réplicateur.
- Seuls les ennemis déjà en vue de l'escouade sont indiqués. Si le trajet passe sur une case remarquée (l'œil rouge), le bonus d'embuscade n'est pas compté : l'escouade serait repérée avant de tirer.

## Vignettes complètes (étape 134, mis en place le 2026-12-27 ; à valider)

La colonne de gauche dit maintenant l'état de toute l'escouade, sans sélectionner chaque soldat :

- en haut à gauche, les **points d'action** (carré doré : disponible ; gris : dépensé), puis les **munitions** de l'arme en main, en rouge à la dernière balle ; rien pour une arme sans munitions ;
- en bas, la **vie** (verte, jaune sous la moitié, rouge sous le quart) et, en bleu, les points d'un bouclier ;
- au milieu, le **nom** du soldat, remplacé par ce qui lui arrive. Du plus urgent au moins urgent : ASSOMMÉ, SECOUÉ, SOUS LE FEU, ARME VIDE, INVISIBLE, VIGILANCE, À L'ABRI.

Le voile « ÉLIMINÉ », « À TERRE », « PRISONNIER », « RENTRÉ » ou « NISH'TA » prend toujours toute la vignette. Quand les portraits existeront, ils prendront la place de l'initiale.

## Répliques des soldats (étape 135, mis en place le 2026-12-27 ; à valider)

Pendant une mission, les soldats commentent ce qui arrive. La phrase s'affiche environ trois secondes à droite de la vignette de celui qui parle, sans voix enregistrée pour l'instant.

- **Quand** : à l'arrivée (selon le paysage : « Encore des arbres. Toujours des arbres. »), devant un type d'ennemi pour la première fois de la mission, à la fin de l'approche discrète, après un tir réussi, raté alors qu'il était facile, ou réussi alors qu'il était presque impossible, chargeur vide, blessure, peur, camarade à terre, mort ou relevé, prisonnier libéré, emprise du Nish'ta, renforts, planeur, et quand il faut repartir.
- **Trois façons de parler** : militaire terrien, savant (Scientifique et Archéologue), Jaffa. Environ cent vingt phrases en tout.
- **Utile aussi** : la première rencontre d'un ennemi rare donne souvent un conseil (« Réplicateurs ! L'énergie ne leur fait rien. »).
- **Jamais gênant** : une seule phrase à la fois, un silence entre deux ; un camarade qui tombe coupe la parole aux autres. Les soldats ne disent rien que le joueur ne voie déjà. Un soldat assommé, à terre ou sous l'emprise de l'ennemi se tait, le M.A.L.P. aussi.
- **Réglage** : OPTIONS, onglet JEU, « Répliques des soldats » (activé au départ).

Des voix pourront être ajoutées plus tard : chaque moment a déjà son nom.

## Ordres de groupe (étape 136, mis en place le 2026-12-27 ; à valider)

Traverser une carte vide soldat par soldat demandait beaucoup de clics. Deux boutons sous les vignettes de l'escouade, chacun avec sa touche :

**GROUPE (G)** : un clic droit envoie toute l'escouade autour de la case visée.

- Possible **seulement si aucun ennemi n'est en vue** : dès qu'il y a un combat, chaque soldat se commande à part, comme dans XCOM.
- Avant de cliquer, un repère avec l'initiale de chaque soldat montre sa place : bleu pour un point d'action, jaune pour deux. Chacun s'approche le plus possible, préfère une case à couvert, garde une case d'écart avec les autres, et ne dépense son second point que s'il y gagne plus de trois cases.
- Les soldats partent l'un après l'autre, un peu plus vite qu'à l'ordinaire. Si un ennemi apparaît ou si l'alerte est donnée, ceux qui ne sont pas partis restent où ils sont, avec leurs points.
- Le mode reste actif au tour suivant jusqu'à ce qu'on l'arrête (G ou Échap) ou qu'un ennemi soit en vue. Les autres actions restent possibles en même temps.

**VIGILANCE POUR TOUS (V)** : tous ceux qui le peuvent se mettent en vigilance, chacun vers l'ennemi en vue le plus proche ou, si personne n'est en vue, vers l'avant de la caméra. Comme cela dépense tous leurs points, il faut appuyer deux fois.

Aucune règle ne change : mêmes coûts, mêmes tirs de réaction, même approche discrète.

## Tireur d'élite (étape 137, mis en place le 2026-12-27 ; à valider)

Équivalent du tir préparé du Chasseur de XCOM 2, avec un Jaffa armé d'une lance réglée pour le tir lointain.

- **Quand** : à partir du niveau de menace 3, environ 35 missions sur 100 (55 à partir du niveau 6), quand l'ennemi tient un terrain ouvert (ni défense, ni vaisseau, ni monde des Réplicateurs, ni mission de l'histoire). Un seul par mission. Avant le niveau 6, jamais avec un prêtre.
- **Où** : il remplace un garde ordinaire du site (pas un ennemi de plus) et monte sur un toit plat s'il y en a un.
- **Fiche** : 5 PV, armure de jaffa, visée 60, lance de précision 4 à 6 dégâts, portée 30 cases, vue 1,5 fois plus longue, −20 à moins de 7 cases.
- **Son tir** : il vise un soldat pendant tout son tour (trait rouge, « VISÉ · 90 % »). Au début du tour ennemi suivant, il tire avec +30 de visée, puis recommence.
- **Comment y échapper** : sortir de sa ligne de vue ou de sa portée, le blesser, l'assommer, le mettre sous suppression, ou s'approcher (à moins de 7 cases il ne vise plus). L'abri et la fumée réduisent sa chance de toucher. Le voile d'invisibilité lui fait aussi perdre sa cible.
- **Aides à l'écran** : au survol d'une case, un texte près de la souris dit « TOUJOURS VISÉ (45 %) » ou « HORS DE VUE DU TIREUR » ; « VISÉ » sur la vignette du soldat, bandeau, réplique et conseil.
- Capturé, il s'interroge comme un guerrier jaffa.

Réglage : `Sniper Chance` (CampaignSettings, 0 : jamais). Apparence provisoire : garde teinté de rouge sombre.

## Interception d'un al'kesh (étape 138, mis en place le 2026-12-27 ; à valider)

Équivalent des ovnis de XCOM, avec les F-302 de l'univers Stargate.

- **L'événement** : entre le 44e et le 54e jour, puis tous les 26 à 40 jours, un al'kesh vient photographier nos défenses pendant 10 jours. Le temps s'arrête à son arrivée.
- **INTERCEPTER** (au moins un F-302 prêt) : tous les F-302 prêts l'attaquent. **PLUS TARD** (étape 174) : l'interception reste possible jusqu'à son départ, depuis la liste À FAIRE. S'il repart avec ses images : confiance −4. Le tout premier ne coûte rien à une base sans F-302.
- **Le combat** : 5 passes au plus, puis l'al'kesh saute en hyperespace. À chaque passe, une manœuvre pour toute l'escadrille :

| Manœuvre | Chacun de nos tirs | Tir de l'al'kesh |
|---|---|---|
| À distance | 35 % | 20 % |
| Attaque | 60 % | 45 % |
| Passe serrée | 85 % | 70 % |
| Missile (une fois, 2 naquadah) | 90 %, 6 dégâts, puis une attaque normale | 45 % |

- **Les appareils** : F-302 coque 6, 2 à 3 dégâts. Al'kesh coque 10, 17 ou 23 selon la menace (1 à 3, 4 à 6, 7 et plus), 2 à 4 dégâts, deux tirs par passe à partir de 7.
- **ROMPRE LE COMBAT** ramène les F-302 ; l'al'kesh repart avec ses images.
- **Obtenir des F-302** : recherche « Chasseur F-302 » (45 000 $, 6 naquadah, 6 trinium, 8 jours, après les Alliages de trinium), puis l'atelier (70 000 $, 5 naquadah, 12 trinium, 7 jours). Trois au plus.
- **Dégâts** : 2 jours de réparation par point de coque. Un F-302 détruit est perdu, son pilote est toujours récupéré.
- **Al'kesh abattu** : confiance +3, et il s'écrase sur un monde qui a une porte. Son épave est à fouiller pendant 9 jours : mission de récupération sur une nouvelle carte (coque brisée en deux, feux, caisses de naquadah). Réussie : 8 naquadah, 14 trinium et 3 jours de travail pour le laboratoire, en plus du reste.
- Recharger une sauvegarde ne change pas la chance d'un combat : elle est tirée à l'arrivée de l'al'kesh.

Réglages : partie « Espace aérien » de CampaignSettings (`Enemy Scouts` décoché : aucun al'kesh).

## Sommation (étape 139, mis en place le 2026-12-27 ; à valider)

Dans l'univers de Stargate, un Jaffa peut renier son dieu ; dans XCOM Chimera Squad, un ennemi peut se rendre.

- **Quand** : l'ennemi est en alerte, en vue, à 8 cases ou moins, et il a une raison de céder. Touche 0, 1 point d'action. L'action n'est proposée que s'il n'y a rien d'autre à faire avec cette touche.
- **Les chances** s'additionnent :

| Raison ou circonstance | Points |
|---|---|
| Un officier, un Goa'uld ou un prêtre est tombé pendant la mission | +30 |
| Il a la moitié de ses points de vie ou moins | +25 |
| Aucun camarade visible à 8 cases ou moins de lui | +20 |
| Il est secoué | +10 |
| C'est un Jaffa qui lui parle | +20 |
| C'est un Archéologue qui lui parle | +10 |
| Garde d'élite ou officier | −20 |

- Il faut au moins une des quatre premières raisons. En dessous de 20 %, rien n'est proposé ; 90 % au plus. Le pourcentage est écrit sur le bouton et au-dessus de l'ennemi désigné (celui qui a le plus de chances d'accepter).
- **Il accepte** : il est capturé, comme un ennemi assommé (il compte pour le soldat, et on l'interroge à la base).
- **Il refuse** : on ne peut plus le lui demander de toute la mission.
- **Qui peut se rendre** : guerrier jaffa, garde au zat, tireur d'élite, garde d'élite, officier. Jamais les Goa'uld, prêtres, Unas, super-soldats, Ashraks, machines et Réplicateurs.
- « Aucun camarade » ne compte que ceux que l'escouade voit : le pourcentage n'apprend rien sur les ennemis cachés.

## Appui aérien d'un F-302 (étape 140, mis en place le 2026-12-27 ; à valider)

Second usage des F-302 de l'étape 138 : les envoyer en mission, au risque de ne plus en avoir pour le prochain al'kesh.

- **Condition** : au départ de la mission, au moins un F-302 est prêt au hangar. L'appui sert une fois par mission.
- **Commande** : touche B (modifiable) ou bouton APPUI F-302, à droite de VIGILANCE POUR TOUS. Une bande dorée de 12 × 3 cases suit la souris ; B la tourne ; clic gauche la désigne ; Échap ou clic droit annule sans rien dépenser.
- **Désigner** coûte 1 point d'action au soldat sélectionné, qui doit voir le milieu de la bande (30 cases au plus).
- **Le passage** a lieu à FIN DE TOUR, avant que l'ennemi ne joue : 4 dégâts à tous ceux qui se trouvent dans la bande, **les nôtres aussi**. L'armure en absorbe une partie. Les couvertures fragiles sont détruites et les conteneurs explosent. Un toit protège ceux qui sont dessous, pas ceux qui sont dessus. Pendant la visée, un texte prévient si des villageois sont dans la bande.
- Les victimes comptent pour le soldat qui a désigné la bande. Pendant la visée, un texte compte les ennemis en vue et les nôtres dans la bande.
- **Après la mission**, l'appareil part en révision 6 jours : il ne peut ni intercepter un al'kesh, ni revenir en appui.
- **Pas d'appui** à bord d'un vaisseau, dans la base, sous une tempête de sable ou un blizzard, ni pendant une éruption solaire (la radio ne passe plus).

Réglages : `Air Support Damage` (0 : pas d'appui) et `Air Support Rest Days`, partie « Espace aérien » de CampaignSettings.

## Salles voisines (étape 141, mis en place le 2026-12-27 ; à valider)

Comme dans XCOM, l'emplacement d'une salle compte : à côté de la salle qui lui est utile, elle travaille un peu mieux. « À côté » veut dire par un côté (pas un coin), au même étage. Une salle mal placée ne perd rien.

| Salle | Voisine utile | Avantage |
|---|---|---|
| Laboratoire | Super-ordinateur | +10 % de vitesse |
| Super-ordinateur | Générateur | +10 % de vitesse |
| Atelier | Armurerie | +10 % de vitesse |
| Entraînement | Caserne | +10 % de vitesse |
| Infirmerie | Caserne | +10 % de soins au lit |
| Poste de sécurité | Salle de commandement | +10 % de vitesse des interrogatoires |
| Générateur | Générateur | +2 énergie pour chacun |

- La voisine doit fonctionner : éteinte faute d'énergie, elle n'aide personne. Plusieurs voisines utiles ne s'ajoutent pas.
- L'avantage s'ajoute à celui d'un spécialiste civil (étape 108).
- Dans la base de départ, le super-ordinateur touche déjà le générateur : il a donc son avantage dès le premier jour, aussi dans les parties en cours.
- **Pendant la pose d'une salle**, un « + » vert marque les bons emplacements déjà creusés de l'étage. Le texte sous la souris dit ce que la salle, ou sa voisine, y gagnerait.
- La fiche d'une salle montre sa voisine utile, en vert si elle est là.

Réglages : `Neighbor Percent` et `Neighbor Energy` (0 : aucun avantage), partie « Salles voisines » de CampaignSettings.

## Le vortex de la porte (étape 142, mis en place le 2026-12-27 ; à valider)

Dans la série, une porte qui s'ouvre crache un vortex instable qui détruit tout devant elle. C'est maintenant une règle du jeu.

- **Zone** : les 3 × 3 cases devant l'anneau, montrées en orange quand le soldat sélectionné peut composer l'adresse, et quand l'ennemi compose la nôtre.
- **Effet** : tout personnage qui s'y trouve est emporté, quels que soient sa vie, son armure ou son bouclier.
- **Quand nous ouvrons la porte** (DHD) :
  - impossible tant qu'un des nôtres, debout ou à terre, est devant. Le bouton devient DÉGAGEZ LA PORTE et rien n'est dépensé ;
  - les ennemis emportés comptent pour le soldat qui compose, et le premier rapporte un fait d'armes (« Par le vortex », 1 point de tactique) ;
  - une fois la porte ouverte, il n'y a plus de danger.
- **Quand l'ennemi ouvre notre porte** (défense de la base) :
  - les chevrons s'allument un tour avant, et la zone orange apparaît ;
  - un soldat resté devant est perdu, sans secours possible. FIN DE TOUR prévient d'abord : « BRAVO : VORTEX ! » ;
  - l'iris fermé (étape 72) empêche le vortex, comme le passage de la vague ;
  - un ennemi d'une vague précédente resté devant est emporté aussi.
- La porte ouverte pendant le déploiement ne fait de mal à personne.

Réglage : `Gate Vortex` sur MissionMapBuilder (décoché : la règle disparaît).

## Trois nouveaux lieux (étape 143, mis en place le 2026-12-27 ; à valider)

Quatre missions sur dix, là où l'ennemi tient le terrain, se passent maintenant dans un de ces lieux au lieu d'un village, d'un temple, d'un camp ou d'un avant-poste.

- **Mine de naquadah** : une carrière en U, ouverte vers nous. On tire du bord vers le fond, où six caisses sur dix explosent. On monte par l'intérieur, ou par l'extérieur sur les flancs. Plus fréquente pour un sabotage.
- **Pyramide à degrés** : deux terrasses de pierre et un sanctuaire au sommet, où se trouve l'objectif. Grand escalier de face, accès plus étroits sur les autres côtés. Plus fréquente pour une récupération ou une exploration.
- **Forteresse** : une enceinte de pierre, une grande porte, une poterne, trois ou quatre tours où l'on monte, un donjon. Une charge de C4 ou une grenade au naquadah ouvre le mur. Plus fréquente pour une capture.

Un prisonnier est plus souvent dans une mine ou une forteresse que sur une pyramide.

- La sonde annonce ces trois lieux : « Lieu : forteresse goa'uld. »
- Le premier soldat qui approche du lieu en dit un mot, dans tous les lieux du jeu.
- Pas de changement pour l'histoire, les défenses, les vaisseaux, les mondes envahis et les embuscades. Une mission déjà commencée garde sa carte.

Réglage : `New Site Chance` (40) dans CampaignSettings ; 0 : jamais.

## Les décorations (étape 144, mises en place le 2026-12-27 ; à valider)

Comme les médailles de XCOM : Enemy Within, avec de vraies décorations américaines. C'est le pendant heureux des séquelles : un exploit marque aussi un soldat pour toujours.

| Décoration | Exploit | Premier effet au choix | Second effet au choix |
| --- | --- | --- | --- |
| Médaille de l'Air | 10 missions | 1 case de plus par déplacement | +10 % en tir de réaction |
| Étoile de bronze | 3 ennemis vaincus dans la même mission | +10 % de coup critique | +5 % de précision |
| Étoile d'argent | a relevé un camarade à terre | jamais secoué, insensible au Nish'ta | 5 % plus dur à toucher |
| Cœur violet | revenu après être tombé, ou avec la moitié de ses points de vie en moins | 1 point de vie de plus | 3 tours de plus pour être secouru |
| Croix de l'Air Force | a vaincu un Goa'uld, l'Ashrak, la Mère, Montu ou un super-soldat | +10 % de précision | 1 dégât de plus par tir réussi |
| Médaille d'honneur | victoire avec la moitié de l'équipe tombée, sans être tombé lui-même et avec au moins un ennemi vaincu (équipe de 3 ou plus) | récupère 1 point de vie par tour | 2 points de vie de plus |

- **Remise** : au retour, une fenêtre annonce la décoration. Le commandant choisit l'effet parmi deux ; il est définitif.
- **Limites** : deux décorations par mission au plus, une par soldat et par mission, trois par soldat, jamais deux fois la même. Quand un soldat en mérite plusieurs, il reçoit la plus rare.
- **À titre posthume** : un mort reçoit la sienne sans choix ; elle est écrite au mémorial.
- **Où les voir** : fiche du soldat, liste du personnel, rapport de mission, bilan de campagne (« Le plus décoré »).
- **Parties en cours** : les exploits passés ne comptent pas, sauf les 10 missions de la Médaille de l'Air.

## Le Trust (étape 145, mis en place le 2026-12-27 ; à valider)

Dans la série, des hommes puissants volent en secret la technologie rapportée par la porte, avec une seconde porte et des bases hors de la Terre. C'est aussi le rôle d'EXALT dans XCOM : Enemy Within : un ennemi humain, qui frappe la base pendant qu'on regarde ailleurs.

- **Il frappe** une première fois entre le 24e et le 30e jour, puis tous les 22 à 30 jours. Un vol au hasard :
  - de l'argent : 8 % du budget, de 20 000 $ à 120 000 $ (toujours le premier vol) ;
  - un quart du naquadah et du trinium ;
  - trois jours de travail du laboratoire ;
  - 5 points de confiance, quand la presse reçoit un dossier.
- **L'enquête** : la nouvelle propose ENQUÊTER (30 000 $) ou NE RIEN FAIRE. La réponse arrive en 5 jours, 3 avec un poste de sécurité. Elle donne l'adresse d'une base du Trust, pendant 10 jours.
- **Trois missions en tout** :
  1. première cellule : une récupération ;
  2. deuxième cellule : la capture de son chef ;
  3. quartier général : éliminer tout le monde, dont le directeur. Le Trust n'existe plus ensuite.
- **Ce qu'on y gagne** : par cellule, l'argent volé, 40 000 $ et 3 points de confiance. Au quartier général, 150 000 $ et 8 points. Une mission perdue fait partir la cellule ; il faudra une autre enquête.
- **Ses hommes** sont des humains, avec nos armes. Ni canon, ni prêtre, ni planeur, ni Ashrak chez eux. Leurs renforts arrivent par des anneaux volés.

| Ennemi | PV | Armure | Particularité |
| --- | --- | --- | --- |
| Agent | 5 | 1 | P90 (2 à 3 dégâts, +10 de près), une grenade, 8 cases par déplacement |
| Commando | 7 | 2 | fusil d'assaut (2 à 4), tir de suppression, dès la menace 3 |
| Chef de cellule | 7 | 1 | rend ses hommes plus précis, désigne une cible |
| Directeur | 9 | — | un Goa'uld : bouclier de 8 points, onde de choc |

Ils ont 1 point de vie de plus à partir de la menace 5, et 2 à partir de la menace 7.

- **Prisonniers** : un homme du Trust interrogé donne de l'argent, de l'expérience ou de la confiance, et l'adresse d'une autre base sans payer d'enquête. Ils peuvent se rendre comme les Jaffas, mais ni le Jaffa ni l'archéologue ne les convainquent mieux.
- **Alliés** : ces missions ne changent pas les alliances. C'est une affaire entre humains.

## Maisons à étage (étape 146, mis en place le 2026-12-27 ; à valider)

Dans XCOM, la hauteur se prend aussi dans les maisons : on tient une fenêtre de l'étage. Nos bâtiments n'avaient qu'un rez-de-chaussée et un toit plat.

- **Où** : la moitié des maisons qui s'y prêtent (toit plat, échelle dehors, de 4 à 8 cases de côté), dans les villages, autour des temples et dans les forteresses. Au moins une par carte quand c'est possible, quatre au plus.
- **Deux accès** : l'échelle du dehors, qui arrive dans une ouverture du mur, et une échelle intérieure sous une trappe.
- **L'étage** : des murs, une ou deux fenêtres par façade, une ou deux caisses, et un vrai toit au-dessus. On ne monte pas sur ce toit.
- **Règles** : les mêmes que partout. Une fenêtre donne une demi-couverture, le plancher arrête la vue, une charge de C4 ouvre un mur de l'étage. L'étage est à l'abri du planeur et de l'appui aérien, un toit plat ne l'est pas.
- **Le guetteur** peut attendre à l'étage. Il se tient alors à une fenêtre.
- **À l'écran** :
  - la maison s'ouvre à l'étage du soldat choisi ;
  - sous la souris, elle montre l'étage le plus proche de ce soldat ;
  - **Alt gauche** montre l'autre étage ;
  - si elle cache quelqu'un derrière elle, elle s'efface.
- **Corrigé au passage** : un soldat sur un toit voyait à travers le toit l'ennemi placé juste au-dessous de lui, et l'inverse.

## L'avant-poste des Anciens (étape 147, mis en place le 2026-12-27 ; à valider)

- **Les dalles** : chaque dalle lue en mission d'exploration compte, même après un repli. Le rapport de mission et les CHANTIERS donnent le compte (« 3 sur 4 »).
- **L'adresse** : à la quatrième dalle, elles mènent à un avant-poste des Anciens pris dans la glace, pendant 14 jours. Perdu ou laissé passer, il faut lire deux dalles de plus pour trouver une autre adresse.
- **La mission** : une récupération, dans des ruines sous la neige. Un Goa'uld, un officier et deux gardes tiennent la place (des gardes d'élite à partir du niveau de menace 5). Difficulté mesurée avec le robot : celle d'une mission ordinaire dans des ruines.
- **L'E2PZ** : rapporté à la base, il donne 10 points de confiance. Il n'y en a qu'un, et le commandant choisit son usage pour toujours :
  - **ALIMENTER LA BASE** : +20 énergie, et 15 % de vitesse en plus au laboratoire, à l'atelier, à l'entraînement, aux super-ordinateurs et à l'infirmerie ;
  - **ALIMENTER LE FAUTEUIL** : l'invasion recule de 3 crans, puis se prépare 25 % moins vite. Les drones abattent chaque al'kesh sans combat : confiance, et une épave à fouiller.
- **Pourquoi** : dans XCOM, une grande découverte change la fin de partie. Ici, les missions d'exploration gagnent un but à long terme, avec un vrai dilemme : une base plus forte, ou plus de temps.

## Réentraînement et tri du personnel (étape 148, mis en place le 2026-12-27 ; à valider)

- **RÉENTRAÎNER** (fiche d'un soldat, à la place de CHOISIR) : il oublie toutes les compétences choisies à ses promotions, et les choisit de nouveau, spécialisation comprise. Le bouton demande une confirmation.
- **Le prix** : 20 000 $ et 5 jours de repos à prendre ensuite. Il faut un centre d'entraînement en service, et un soldat ni blessé ni en expédition.
- **Ce qui reste** : grade, expérience, décorations, pouvoir des Anciens, séquelles. Les points de tactique dépensés pour lui sont rendus à l'équipe.
- **TRI** (fenêtre PERSONNEL) : arrivée, grade, classe ou état (les plus reposés d'abord). La préparation de l'équipe suit le même ordre.
- **Pourquoi** : XCOM 2 permet aussi de réentraîner un soldat. Un mauvais choix de promotion ne gâche plus un vétéran, et avec un effectif nombreux, la liste devenait longue à lire.

## Les habitants (étape 149, mis en place le 2026-12-27 ; à valider)

- **Où** : quand une mission ordinaire se passe dans un village, trois habitants se cachent dans les maisons, un par maison. Dans une mine de naquadah, ce sont des mineurs captifs, au fond de la carrière. Ni à la première mission, ni en défense, en évacuation, à bord d'un vaisseau, chez le Trust ou sur un monde envahi.
- **Les trouver** : ils se montrent quand un soldat voit leur case. Le panneau de l'objectif compte ceux à qui parler et ceux à trouver.
- **Leur parler** : touche 0, à côté, 1 point d'action. Chacun donne ce qui manque le plus à l'équipe, sans tirage au sort :
  - il **soigne** (+3 PV) celui qui lui parle et les soldats à côté, si l'un d'eux a perdu au moins 2 PV ;
  - il **montre** par une silhouette tous les ennemis que l'équipe ne voit pas (sauf un Ashrak camouflé) ;
  - il **connaît une adresse** de la porte, ajoutée au retour ;
  - ces trois aides servent une fois par mission ; ensuite, il **donne** 3 trinium (2 naquadah pour un mineur).
- **L'Archéologue** parle leur langue : deux aides au lieu d'une.
- **Explosions** : elles tuent les habitants déjà trouvés. L'aperçu d'une grenade ou d'un fût prévient. Chaque habitant tué par nous coûte 2 de confiance ; tué par l'ennemi, il ne coûte rien.
- **Zone sécurisée** : ceux qui restent sortent de leur cachette et aident aussi. Si personne n'a été tué par nous, le lieu est libéré : confiance +2.
- **Pourquoi** : dans la série, l'équipe parle aux gens avant de tirer. Dans XCOM 2, un détour rapporte aussi quelque chose, au prix de quelques points d'action.

## Les mondes alliés (étape 150, mis en place le 2026-12-27 ; à valider)

- **Signer un traité** : un monde signe quand on répond à son appel à l'aide, ou quand on libère son village ou sa mine (zone sécurisée, aucun habitant tué par nous). Six traités au plus.
- **Ce qu'il apporte** dépend du monde, et commence par ce qu'aucun autre allié n'apporte encore. Une mine donne toujours du naquadah :

| Habitants | Apport |
| --- | --- |
| Mineurs | 3 naquadah par mois |
| Forgerons | 5 trinium par mois |
| Guérisseurs | soins à l'infirmerie +8 % |
| Érudits | chaque laboratoire +5 % |
| Guetteurs | invasion ralentie de 5 % |

- **L'ennemi s'en prend à nos alliés** : 60 % des appels à l'aide viennent d'un monde allié, s'il y en a. Le défendre scelle l'alliance et **double** son apport. Perdre la mission ou ne pas répondre rompt le traité, en plus des pertes habituelles.
- **Où le voir** : fenêtre ALLIANCES, bouton MONDES ALLIÉS. Les matériaux reçus sont dans le bilan mensuel, et le rapport de mission dit si un traité est signé, scellé ou rompu.
- **Pourquoi** : c'est le rôle des régions dans XCOM (chacune rapporte, et l'ennemi peut la reprendre), avec les traités que l'équipe négocie dans la série.
- **Provisoire** : le bouton violet « +1 TRAITÉ (TEST) ».

## Explosions et étages (étape 151, mis en place le 2026-12-27 ; à valider)

- **Une explosion reste à son étage** : ni un plancher ni un toit ne la laissent passer. Une grenade au rez-de-chaussée ne touche plus l'étage, et l'inverse non plus. Même règle pour la fumée et les flammes.
- **La balise de détection** voit toujours à travers les planchers.
- **Depuis le ciel** (planeur, F-302), un tir touche ce qui est au grand air : le sol dégagé et les toits plats. Un tireur posté sur un toit devient une bonne cible pour l'appui aérien, et un soldat sur un toit n'est plus à l'abri du planeur.
- **Villageois et habitants** : un toit les protège des tirs venus du ciel. Ceux que tue le planeur ennemi ne nous sont pas reprochés.

## Info-bulles (étape 152, mis en place le 2026-12-27 ; à valider)

La souris s'arrête une demi-seconde sur un bouton : une petite bulle l'explique. En passant au bouton voisin, la bulle suit aussitôt.

- **En mission** : chaque action dit ce qu'elle fait, sa touche et son coût. Si le bouton est grisé, la dernière ligne, en orange, dit pourquoi (« le chargeur est plein », « il est sous le feu, il ne peut pas se déplacer »…).
- **Vignettes de l'escouade et panneau du soldat** : vie, armure, arme, objet, et ce que veut dire son état (SECOUÉ, VISÉ, SOUS LE FEU…), sans le sélectionner.
- **À la base** : à quoi sert chaque bouton du bas, la porte, le menu et les vitesses du temps.
- **Budget** : le prochain bilan comme s'il tombait aujourd'hui (financement, entretien, solde des soldats, total).
- **Énergie, lits, matériaux, confiance** : une ligne chacun, avec ce que vaut un point de confiance.

## Ennemis en vue (étape 153, mis en place le 2026-12-27 ; à valider)

Comme dans XCOM, on sait d'un coup d'œil qui est là et ce que le soldat choisi peut faire, sans ouvrir la visée.

- **Rangée d'icônes** au-dessus de la barre d'actions, pendant le tour du joueur : une par ennemi que voit l'escouade (10 au plus). Sous chaque icône, la chance de toucher **depuis la case du soldat**, en jaune si l'ennemi est pris de flanc. Les ennemis hors d'atteinte sont estompés : « caché » (ce soldat ne le voit pas), « loin » (hors de portée), « 0 dégât » (arme sans effet).
- **Ordre** : d'abord les meilleurs tirs, puis les autres, du plus proche au plus loin.
- **Clic** : ouvre la visée sur cet ennemi (le tir reste à confirmer). S'il est hors d'atteinte, ou si le soldat n'a plus de point d'action, la caméra va simplement le montrer.
- **Survol** : une bulle donne sa vie, son armure, son bouclier, sa distance et son état ; une flèche jaune le désigne sur le terrain.
- **Flèches au bord de l'écran** : rouges vers les ennemis vus qui sont hors de l'image, orange vers un camarade à terre.
- Rien de nouveau n'est révélé : seuls les ennemis déjà visibles apparaissent.

## Escorte (étape 154, mis en place le 2026-12-27 ; à valider)

L'équivalent des missions d'escorte de XCOM, avec les anneaux de transport de Stargate.

- **La mission** : un émissaire allié traverse la porte avec l'escouade. Il faut le conduire à une plateforme d'anneaux, de l'autre côté de la carte, avant qu'elle ne s'éteigne (14 à 22 tours selon la distance, trois de plus que pour un sauvetage).
- **L'émissaire** est un cinquième personnage que l'on dirige comme un soldat, avec une arme légère, l'armure de sa tenue et sans grenade. C'est un agent de la Tok'ra, un chef des Jaffas libres, ou l'émissaire du monde visité.
- **Prendre les anneaux** : sur la plateforme, touche 0, 1 point d'action. S'il est à terre, un camarade peut le porter jusque-là et partir avec lui.
- **Ensuite** : l'escouade rentre par les mêmes anneaux, un soldat à la fois, ou par la porte.
- **Échec** si l'émissaire meurt, si les anneaux s'éteignent, ou s'il repart par la porte. L'escouade doit toujours rentrer.
- **Récompense** : 60 000 $, et 3 points d'alliance avec la Tok'ra ou les Jaffas libres. L'émissaire d'un monde nous apporte à la place le traité de son monde, s'il n'en a pas déjà un avec nous.
- **Fréquence** : environ une mission ordinaire sur dix, prise sur les éliminations, récupérations, sauvetages et sabotages. Jamais à bord d'un vaisseau, ni sur un monde infesté par les Réplicateurs.
- L'émissaire ne compte ni parmi nos soldats, ni parmi nos pertes.
- **Réglage** : `Escort Reward` dans CampaignSettings.

## Simulation d'entraînement (étape 155, mis en place le 2026-12-27 ; à valider)

L'équivalent du mode Escarmouche de XCOM 2 : une mission libre, lancée du menu principal, sans campagne à gérer.

- **Bouton SIMULATION** au menu principal, sous CHARGER. Neuf choix : mission, décor, moment, conditions, niveau de l'ennemi (1 à 8), ennemis rares, places dans l'équipe (2 à 6), expérience et appui.
- **Missions** : toutes les missions ordinaires, plus la défense d'un village, son évacuation et la défense de la base. Le décor limite le choix : pas d'escorte à bord d'un vaisseau, par exemple.
- **Équipe** créée pour l'occasion : Soldat, Scientifique, Archéologue, Jaffa, puis un second Soldat (tireur de précision dès le niveau « aguerris ») et un second Jaffa.
- **Expérience** : recrues (équipement de départ), aguerris (deux promotions, gilets en trinium), vétérans (quatre promotions, armes au naquadah), élite (dernier grade, toutes les recherches). Les compétences sont tirées au sort.
- **Appui** : le M.A.L.P. armé prend une place ; le F-302 vient une fois.
- **EXERCICE DU JOUR** : une mission choisie d'après la date, la même toute la journée. **TOUT AU HASARD** en propose une autre à chaque clic.
- **Fin** : RECOMMENCER relance exactement la même mission ; MENU PRINCIPAL rouvre la fenêtre avec le résultat.
- **Rien n'est sauvegardé**, ni la mission, ni les soldats, et aucune campagne n'est touchée. Pas de caches ennemies : elles ne rapporteraient rien.

## Statistiques de combat (étape 156, mis en place le 2026-12-27 ; à valider)

Comme à la fin des missions de XCOM 2 : on voit qui s'est distingué, et chaque soldat garde ses chiffres.

- **Écran de fin de mission** : jusqu'à quatre distinctions sous les boutons. Le plus de dégâts, le plus précis (trois tirs au moins), le plus visé par l'ennemi, le plus mobile. À égalité, c'est le premier de l'escouade.
- **Fiche du soldat** : « Précision : 64 % sur 41 tirs — 87 dégâts », pour toute sa carrière.
- **Bilan de campagne** : « Le plus précis », à partir de 15 tirs.
- Ces chiffres ne changent aucune règle : ni l'expérience, ni les décorations.
- Les soldats d'une campagne déjà commencée partent de zéro : leurs anciens tirs n'avaient pas été comptés.

## Objectif du mois (étape 157, mis en place le 2026-12-27 ; à valider)

Comme les demandes du Conseil dans XCOM : avec chaque bilan mensuel, le gouvernement demande une chose précise.

- **Un seul objectif à la fois**, donné avec le premier bilan (1er février) puis avec chacun des suivants. Jamais deux fois de suite le même.
- **Huit objectifs** : réussir 3 missions ; en réussir 2 sans perdre personne ; ramener 1 ennemi vivant ; envoyer une équipe sur 2 mondes nouveaux ; terminer 2 projets de recherche ou d'entraînement ; mettre 15 ennemis hors de combat ; vaincre 2 chefs ennemis ; rapporter 15 naquadah ou trinium de mission.
- **La prime est annoncée d'avance** et versée dès que c'est fait : 80 000 $ (une fois sur deux), 8 naquadah et 12 trinium, ou un spécialiste civil s'il reste de la place. Toujours avec +3 de confiance.
- **Ne pas y arriver ne coûte rien** : une ligne grise dans le bilan suivant, et un autre objectif.
- Une mission compte dans le mois où elle a commencé, même si l'équipe rentre après le bilan.
- Où le voir : dans le BILAN MENSUEL, dans la liste CHANTIERS (avec l'avancement), dans le rapport de mission quand il avance, et dans le bilan de campagne (« Objectifs du mois atteints : 3 sur 5 »).
- Le bilan mensuel a été resserré au passage : son texte passait sous le bouton CONTINUER dès que la base était grande.

## Textes qui débordent (étape 158, mis en place le 2026-12-27 ; à valider)

Dans une campagne avancée, certains textes devenaient trop longs pour leur place.

- **Bilan mensuel et rapport de mission** : le texte rapetisse un peu au lieu de passer sous le bouton CONTINUER.
- **Préparation de l'équipe** : la case d'un soldat épuisé avec une séquelle ne déborde plus. La nationalité n'y est plus écrite (elle reste dans la liste de gauche).
- **Porte des étoiles** : « OPÉRATION ENNEMIE » ou « HA'TAK EN ORBITE » tient sur une ligne ; le bouton CHOISIR est plus étroit.
- **Chantiers** : une longue liste rapetisse ; avant, ses dernières lignes disparaissaient.
- **Toutes les listes** : une ligne à trois étages de texte reste dans son cadre.
- **En mission** : les annonces longues (« LA PORTE S'ACTIVE… ») tiennent dans leur bandeau, comme le nom d'une arme longue sur PRENDRE et celui d'un soldat sur FIN DE TOUR.
- **Sauvegarder / charger** : fenêtre tout à fait opaque ; les textes de la base se lisaient au travers.

## Comparer l'équipement (étape 159, mis en place le 2026-12-27 ; à valider)

Dans PRÉPARATION DE L'ÉQUIPE, en choisissant une arme ou une armure, une ligne de plus dit ce qu'elle change par rapport à celle que le soldat porte.

- « Différence : +3 dégâts, portée +10, critique +10 %, chargeur −1, un seul tir par tour ».
- **En vert** ce que le soldat gagne, **en rouge** ce qu'il perd.
- Les dégâts sont comparés en moyenne (3–4 contre 2–4 : +0,5 dégât).
- Valable pour l'arme principale, la seconde arme et l'armure. Les grenades, accessoires et pièces d'arme ne se comparent pas en chiffres.

## Tableau d'honneur (étape 160, mis en place le 2026-12-27 ; à valider)

- Le menu principal a un bouton **TABLEAU D'HONNEUR**, en bas à gauche : toutes les campagnes terminées, gagnées ou perdues, la plus récente d'abord.
- Chaque ligne donne l'issue (et la cause d'une défaite), la date et la durée, la difficulté, le mode Ironman, le nombre d'options avancées, les missions, les morts et le meilleur tireur.
- Un clic sur une ligne rouvre le **bilan complet** de cette campagne : chiffres, distinctions et mémorial. Il reste lisible même si les sauvegardes de la campagne ont été effacées.
- En haut, le nombre de campagnes gagnées et la victoire la plus rapide.
- Une campagne n'a qu'une ligne : la finir une seconde fois depuis une ancienne sauvegarde remplace la première fin. Les simulations ne comptent pas. Les cinquante dernières campagnes sont gardées.
- Aucun avantage dans les campagnes suivantes : c'est un souvenir, pas un bonus.

## La vie de la base (étape 161, mis en place le 2026-12-27 ; à valider)

- Neuf nouvelles **décisions du commandant** (25 en tout). Six parlent d'un soldat précis, choisi quand la décision arrive et nommé dans les textes ; elles n'arrivent pas si personne ne convient.
- Décisions personnelles :
  - *Une lettre de la maison* (le Terrien le plus fatigué) : permission à 10 000 $, 14 jours de repos rattrapés ; ou 3 jours de repos en plus à prendre.
  - *Des nuits trop courtes* (au moins 4 missions, pas encore endurci) : spécialiste à 20 000 $, le soldat est **endurci** (plus jamais de séquelle) ; ou 6 jours de repos rattrapés.
  - *Le maître d'armes* (un soldat qui a déjà combattu) : +40 XP, ou 30 % de risque : +15 XP et une blessure.
  - *Le frère d'armes* (un Jaffa) : un volontaire jaffa et +1 point avec les Jaffas libres, ou 35 % de risque d'une blessure ; refuser : 2 jours de repos en plus à prendre.
  - *Le cours du soir* (le plus aguerri, au moins 6 missions) : +12 XP pour tous les disponibles, 8 jours de repos en plus à prendre pour lui ; ou 2 jours de repos rattrapés pour tous.
  - *Le passager clandestin* (un soldat qui a déjà combattu) : 4 jours de repos rattrapés pour tous, ou 25 % de risque : −20 000 $ ; ou confiance +1.
- Décisions générales : *Un soir sans alerte* (15 000 $, 4 jours de repos rattrapés pour tous), *Une série télévisée* (+50 000 $ et confiance +2, ou 30 % de risque : confiance −5), *De l'eau contre du métal* (20 000 $ contre 9 trinium et confiance +1).
- Comme avant : la seconde option est toujours gratuite, les effets sont écrits avant le choix, et une décision n'arrive qu'une fois tant qu'il en reste d'autres.

## L'hôte de la Tok'ra (étape 162, mis en place le 2026-12-27 ; à valider)

- Au **palier 2** de l'alliance avec la Tok'ra, une décision passe avant les autres : *Un corps pour deux*. Un symbiote allié a perdu son hôte, et le Terrien le plus aguerri de la base (au moins 3 missions) se porte volontaire. Un Jaffa ne peut pas : il porte déjà un symbiote.
- **Accepter** : le soldat devient hôte pour toute la campagne. +2 points de vie, 1 point de vie récupéré par tour, insensible au Nish'ta et jamais secoué, sent un Goa'uld caché parmi des villageois à 6 cases (comme un Jaffa), et ses blessures se soignent deux fois plus vite à la base. En échange : 10 jours de repos à prendre, confiance −3. La Tok'ra gagne 2 points.
- **Refuser** : la Tok'ra perd 1 point.
- Un hôte refuse le sarcophage goa'uld.
- Si l'hôte meurt, son symbiote meurt avec lui : −2 points avec la Tok'ra.
- Un seul hôte par campagne. Son nom de symbiote est écrit sur sa fiche, dans la liste du personnel et dans le bilan de campagne.

## Tenues spéciales et lance-roquettes (étape 163, mis en place le 2026-12-27 ; à valider)

Jusqu'ici, une armure ne faisait que protéger de plus en plus : la plus chère était toujours la bonne. Comme dans XCOM 2, deux tenues
demandent maintenant un choix. Elles se fabriquent à l'atelier, après la recherche des alliages de trinium.

| Tenue | Armure | Ce qu'elle apporte | Ce qu'elle coûte |
|---|---|---|---|
| Tenue d'éclaireur | 1 | +1 case de déplacement ; en approche discrète, les gardes remarquent ce soldat 3 cases plus tard (7 cases au lieu de 10) | peu de protection |
| Armure d'assaut | 4 (la plus épaisse) | une grenade ou une roquette de plus | −1 case de déplacement |

- Personne ne passe à moins de 4 cases d'un garde sans être vu, même en tenue d'éclaireur. Les cases rouges, qui montrent où l'on serait
  remarqué, tiennent compte de la tenue du soldat sélectionné.
- **MEILLEUR ÉQUIPEMENT ne touche jamais à une tenue spéciale** : il n'en donne pas et n'en remplace pas. C'est au joueur de choisir.
- Le **lance-roquettes** se vend à l'armurerie (18 000 $) et prend la place de l'objet. Une seule roquette : 5 dégâts, zone de 3 × 3 cases,
  portée de 18 cases, et elle ouvre les murs. Elle file tout droit, alors qu'une grenade vole en cloche. Elle suit sinon toutes les règles
  des grenades : il faut voir la case visée, et elle blesse aussi les amis.
- La fiche des grenades écrit maintenant leur portée quand elle sort de l'ordinaire (C4 : 4 cases, roquette : 18).

## Le Prométhée (étape 164, mis en place le 2026-12-27 ; à valider)

Le grand projet de la fin de campagne : le premier vaisseau terrien. Il se construit à l'atelier en trois étapes, et chacune sert déjà.

| Étape | Prix | Durée (un atelier) | Il faut | Ce qu'elle change |
|---|---|---|---|---|
| La coque | 80 000 $, 24 trinium | 8 j | recherches F-302 et alliages de trinium | confiance +5 |
| Les moteurs | 70 000 $, 24 naquadah, 8 trinium | 7 j | réacteur au naquadah, et **l'hyperpropulsion d'un ha'tak abordé** | confiance +5 ; expéditions 25 % plus courtes ; 4 jours de plus pour aborder un ha'tak |
| L'armement | 90 000 $, 18 naquadah, 16 trinium | 8 j | explosifs au naquadah | confiance +5 ; aucun renfort à bord des vaisseaux que nous abordons, celui du dernier chapitre compris ; **il peut repousser la flotte d'invasion** |

- L'atelier ne montre que l'étape à faire. Une seule est commandée à la fois.
- L'hyperpropulsion est récupérée au premier abordage réussi d'un ha'tak (étape 84), même si la coque n'est pas commencée.
- **L'invasion** : quand le compte à rebours arrive à zéro, la campagne était perdue. Avec le Prométhée armé, une bataille a lieu : la flotte repart,
  les préparatifs reviennent à la moitié et la confiance monte de 10. Le vaisseau perd son armement : cette étape est à refaire pour qu'il puisse
  recommencer.
- La porte annonce « Le Prométhée tient ce vaisseau sous son feu : aucun renfort n'arrivera » avant un abordage. Le bilan complet de la campagne en parle.
- Les prix sont faits pour deux à trois mois de campagne : c'est un choix face aux armes et aux armures, pas un passage obligé.

## Le dernier assaut (étape 165, mis en place le 2026-12-27 ; à valider)

La mission finale ne dépendait que de l'escouade. Elle dépend maintenant aussi de tout ce que le commandant a construit pendant la campagne, comme la dernière bataille des grands récits de Stargate où tous les alliés répondent à l'appel.

| Allié | Condition | Aide pendant la mission finale |
|---|---|---|
| Tok'ra | alliance au palier 2 | le bouclier personnel de Montu commence à moitié vide |
| Jaffas libres | alliance au palier 2 | un groupe d'ennemis en moins |
| Asgard | alliance au palier 2 | +1 point d'armure pour chaque soldat |
| Mondes alliés | 3 traités signés | +1 grenade pour chaque soldat |
| Prométhée | armement terminé | aucun renfort à bord (étape 164) |

- **Prix du Prométhée revus (étape 165)** : 240 000 $ au total au lieu de 360 000 $, mais plus de naquadah et de trinium (42 et 48). Pendant six campagnes automatiques, aucun robot n'a eu le temps ni l'argent de le commencer, alors que les minerais s'entassaient sans servir.
- Aucune aide n'est obligatoire : la mission reste possible sans allié, elle est seulement plus dure.
- Quand l'avant-dernier chapitre est accompli, la nouvelle **LE DERNIER ASSAUT** montre la liste : en vert ce qui est acquis, en gris ce qui manque et combien il en faut. La liste reste visible dans le JOURNAL et dans la préparation de l'équipe.
- La porte prévient : « DERNIÈRE MISSION — réussie, elle termine la campagne ». Le joueur ne finit plus sa campagne par surprise.
- Les aides sont comptées au départ de la mission : une alliance qui progresse la veille compte.

## Le parcours des soldats (étape 166, mis en place le 2026-12-27 ; à valider)

Comme dans XCOM, perdre un soldat doit compter. Chaque soldat a maintenant une histoire, avant la base et depuis son arrivée.

- **Biographie** : trois phrases, d'où vient le soldat, ce qu'il faisait avant, un trait de caractère. Elles dépendent de sa nationalité et de sa classe ; un Jaffa parle du faux dieu qu'il a servi. Un soldat renommé garde sa biographie.
- **Parcours** : une ligne datée pour chaque moment important, écrite toute seule. Arrivée à la base, première mission, 10e, 25e, 50e et 100e ennemi éliminé, promotions, blessures, capture et retour, décorations, séquelles, pouvoir des Anciens, union avec un symbiote de la Tok'ra, binôme formé ou perdu, surnom, mort au combat. Le nom de la planète est noté.
- **Où le lire** : bouton **BIOGRAPHIE ET PARCOURS** en bas à gauche de la fiche d'un soldat ; bouton **PARCOURS** à côté de chaque nom du mémorial (PERSONNEL, onglet HISTORIQUE).
- Une partie commencée avant cette étape n'invente rien : le parcours s'écrit à partir du chargement.
- Aucun effet sur les règles du jeu.

## Le butin des ennemis (étape 167, mis en place le 2026-12-27 ; à valider)

Reprise d'une idée de XCOM 2 : un ennemi important peut laisser quelque chose derrière lui, et il faut aller le chercher vite.

- **Qui** : plus l'ennemi est important, plus il a de chances. Guerrier jaffa 6 %, garde au zat et agent du Trust 10 %, garde d'élite, tireur d'élite et commando 25 %, super-soldat et prêtre 40 %, officier jaffa et chef de cellule 50 %, Goa'uld 60 %, Ashrak et directeur du Trust 100 %. Jamais les Réplicateurs, les canons, les Unas ni Montu. Trois butins au plus par mission.
- **Quoi**, au hasard :

| Butin | Contenu |
|---|---|
| Minerais | 3 naquadah et 2 trinium, plus 1 de chaque tous les 2 niveaux de menace |
| Plans | 3 points de tactique |
| Objet de valeur | 15 000 $, plus 3 000 $ par niveau de menace |

- **Comment** : un soldat qui passe dessus ou juste à côté le ramasse, **sans point d'action**, même au milieu d'un déplacement. Un petit coffre et un repère à l'écran montrent le contenu et les tours restants.
- **Combien de temps** : trois tours, puis il est perdu. Si tous les ennemis sont éliminés avant, tout ce qui reste au sol est ramassé.
- Ce qui est ramassé rentre même après un repli, sauf si l'escouade entière est perdue. Le rapport de mission l'écrit.
- Un ennemi capturé vivant ne laisse rien. Le tirage dépend de la mission : recharger une sauvegarde ne le change pas.
- Pas de butin en simulation : rien n'y est rapporté.

## Ce que rapporte une mission, avant de partir (étape 168, mis en place le 2026-12-27 ; à valider)

La porte disait où l'on va et ce qu'il faut y faire, mais jamais ce qu'on y gagne. Comme dans XCOM, le choix d'une mission est aussi un choix de récompense : tout est maintenant écrit avant le départ.

**Dans la liste des destinations**, chaque monde a une deuxième ligne :

- un monde ordinaire : la mission et le décor (« Récupération · Désert ») ;
- une destination à part : son étiquette et la mission (« HISTOIRE · Sabotage », « PISTE · Récupération », « HA'TAK · Sauvetage ») ; en rouge quand quelqu'un nous attend ou que l'ennemi agit.

**Dans le détail**, une ligne verte « À gagner : » :

| Mission | Ce qui est annoncé |
|---|---|
| Récupération | une nouvelle adresse, 40 000 $ |
| Sauvetage | le prisonnier rejoint nos rangs (ou : notre soldat rentre à la base) |
| Sabotage | 50 000 $, confiance +3, l'invasion prend du retard |
| Capture | 60 000 $, confiance +3, la moitié de l'argent si le chef est tué |
| Escorte | 60 000 $, l'amitié du peuple de l'émissaire |
| Exploration | 15 000 $ et 2 j de laboratoire par dalle lue, même après un repli |
| Élimination | les armes et les minerais de tous les ennemis |

Les destinations à part ajoutent la leur : minerais et traité pour un appel à l'aide, minerais et hyperpropulseur à bord d'un ha'tak, argent volé repris au Trust, E2PZ de l'avant-poste, suite de la piste ou de l'histoire… La mission finale n'annonce que « la fin de la guerre ».

Rien ne change dans les récompenses elles-mêmes : elles sont seulement montrées plus tôt. Les surprises restent des surprises (coffres, butin, sarcophage, premier indice d'une piste).

**Dans PERSONNEL**, la ligne d'un soldat sans promotion en attente utilise la place du bouton PROMOTION : les noms longs tiennent sur une ligne.

## Les conseils avant le départ (étape 169, mis en place le 2026-12-27 ; à valider)

Sous le budget et le rapport de la sonde, la fenêtre de préparation donne un conseil quand il manque quelque chose d'utile **pour cette mission-là** :

| Quand | Conseil |
|---|---|
| Une place vide et un soldat disponible | il reste une place |
| Capture, sans rien pour assommer | un zat'nik'tel ou une grenade étourdissante |
| Exploration, sans Archéologue | il déchiffre les dalles deux fois plus vite |
| La sonde a vu un super-soldat | le Perturbateur est fait pour lui |
| La sonde a vu un prêtre, et l'équipe n'a ni Jaffa ni antidote | l'antidote protège du Nish'ta |
| Ni Scientifique ni trousse de secours | personne ne peut soigner |

Un conseil n'apparaît que si on peut le suivre tout de suite : le soldat est libre, ou l'objet est en stock ou à vendre. Deux conseils au plus, le plus utile d'abord. Rien n'est obligatoire : on peut partir sans les suivre.

Le nom de la mission est aussi écrit à côté de la destination.

## Les demandes d'armes (étape 170, mis en place le 2026-12-27 ; à valider)

Dans XCOM, le Conseil réclame parfois des objets pris à l'ennemi. Ici, ce sont des **décisions du commandant** (étape 65) : cinq nouvelles, où l'on vient nous demander des lances jaffas ou des zat'nik'tel.

| Demande | On donne | On reçoit |
|---|---|---|
| La Zone 51 s'impatiente (dès le jour 12) | 2 zats | 45 000 $ et 3 jours de travail au laboratoire |
| Des lances pour un village (15) | 3 lances | 10 naquadah, Jaffas libres +2 |
| Une panoplie complète (20) | 2 lances | 75 % : Tok'ra +2 et l'invasion recule d'un cran ; 25 % : Tok'ra +1 |
| L'autre équipe (24) | 1 zat | confiance +3 et un volontaire |
| La forge du vieux Jaffa (28) | 4 lances | 12 naquadah, 8 trinium, Jaffas libres +1 |

- Les armes sortent de la **réserve de l'armurerie**, jamais des mains d'un soldat.
- La demande n'arrive que si la réserve en contient assez : on n'a jamais à regretter de ne pas pouvoir répondre.
- Refuser est toujours possible, et gratuit (parfois un peu de confiance en moins).
- Les armes récupérées ont donc un troisième usage, à côté de l'équipement des soldats et de la vente au comptoir.

## Quatre nouvelles pistes (étape 171, mises en place le 2026-12-27 ; à valider)

Une piste (étape 74) est une suite de missions ouverte par un indice, avec une grosse récompense au bout. Il y en avait six ; en voici quatre de plus, qui passent par les missions ajoutées depuis : exploration, capture, escorte, et un vaisseau à la dérive.

| Piste | Étapes | Au bout |
|---|---|---|
| La bibliothèque engloutie (dès le jour 18) | exploration, capture, exploration (bien gardée) | 10 jours de laboratoire, Asgard +2, confiance +2 |
| La récolte noire (14) | sauvetage, escorte, sabotage (bien gardé) | confiance +4, un volontaire, 8 naquadah, Jaffas libres +2 |
| Le vaisseau muet (26) | récupération, élimination à bord d'un ha'tak (bien gardé) | 14 naquadah, 14 trinium, 2 zats, l'invasion recule d'un cran |
| Le serviteur infidèle (22) | escorte, capture (bien gardée) | Tok'ra +3, l'invasion recule de deux crans, une adresse |

- Les règles ne changent pas : une piste à la fois, sans limite de temps, et on peut réessayer après un échec.
- L'adresse d'une piste est provisoire : son émissaire est toujours un agent de la Tok'ra ou un chef des Jaffas libres, jamais l'envoyé d'un monde avec qui signer un traité.
- « La récolte noire » s'inspire d'un thème de la série : un maïs qui rend dépendant. L'histoire est inventée pour ce jeu.

## Bilan du tour ennemi (étape 172, mis en place le 2026-12-27 ; à valider)

Pendant le tour ennemi, les annonces se suivent vite, et il fallait ensuite passer chaque soldat en revue pour savoir qui avait été touché. Une
ligne le dit maintenant au moment où l'on reprend la main : « TOUR ENNEMI : Moreau à terre, Sato −3 PV ; 1 ennemi éliminé ».

- **Le plus grave d'abord** : mort, à terre, assommé, puis les blessures de la plus forte à la plus faible.
- **Trois noms au plus**, les autres soldats touchés sont comptés : la ligne se lit d'un coup d'œil. Le détail reste dans le journal du combat (J).
- **Un ennemi tombé hors de notre vue n'est pas annoncé** : la ligne n'en sait pas plus que le joueur.
- **Rien après un tour calme.** La ligne s'efface seule après 7 secondes.
- **Les annonces faites pendant notre tour** (butin repéré, cache ouverte…) s'effacent maintenant après 4 secondes. Avant, elles restaient
  affichées jusqu'à la fin du tour.

## À découvert (étape 173, mis en place le 2026-12-27 ; à valider)

Les boucliers montrent de quels côtés une case protège, mais il fallait vérifier soi-même où se trouvait chaque ennemi. Le jeu le fait maintenant
et prévient avant l'erreur.

- **En survolant une case de destination**, « À DÉCOUVERT » s'affiche au-dessus d'elle si un ennemi repéré pourrait y tirer sur le soldat sans
  qu'aucune couverture le protège de ce côté ; « À DÉCOUVERT : 3 ennemis » s'ils sont plusieurs.
- **Sur la vignette du soldat**, les mêmes mots prennent la place de son nom tant qu'il reste exposé et n'a rien de plus urgent à signaler. Survoler
  la vignette l'explique en une phrase.
- **Avant de finir le tour**, survoler FIN DE TOUR dit combien de soldats sont encore à découvert.
- **Mêmes règles que le vrai tir** : ligne de vue, portée de l'arme ennemie, couverture de face et de flanc.
- **L'aide ne trahit personne** : seuls les ennemis que l'on voit comptent. Un ennemi caché peut toujours surprendre.
- **Rien pendant l'approche discrète**, sauf si le trajet ferait repérer l'équipe. Ennemis assommés, canons piratés et soldats voilés ne comptent pas.
- **Un conseil l'explique** la première fois qu'un soldat choisi se trouve à découvert (à partir du tour 2).
- Au passage, à la base : la ligne de l'expédition en cours est plus courte (elle débordait de quelques pixels).

## L'al'kesh reste à portée (étape 174, mis en place le 2026-12-27 ; à valider)

Deux problèmes signalés par le Game Director.

- **Éveiller un pouvoir des Anciens** : dans la fiche d'un soldat, RÉENTRAÎNER (étape 148) et APPRENDRE (étape 114) restaient affichés par-dessus
  ÉVEILLER. Ils sont maintenant cachés tant que la fiche montre les pouvoirs, et reviennent avec l'arbre de la classe.
- **Envoyer des F-302 construits après l'arrivée de l'al'kesh** : il repartait dès que la nouvelle était fermée, donc c'était impossible.
  - Il reste maintenant **10 jours** au-dessus de la Terre. Un F-302 demande 7 jours d'atelier, une fois la recherche faite.
  - **PLUS TARD** remplace LAISSER PASSER : la nouvelle se ferme, l'al'kesh reste, rien n'est perdu.
  - **Quand un premier F-302 est prêt** (sorti de l'atelier ou réparé), le temps s'arrête et la question INTERCEPTER est posée de nouveau.
  - **Liste À FAIRE** : « Al'kesh à intercepter : encore 6 j », en rouge, ouvre le combat. Sans F-302, la ligne propose d'en construire un s'il peut
    être fini à temps.
  - **À la fin des 10 jours**, une nouvelle dit qu'il est reparti et ce que cela coûte (confiance −4 ; rien pour le tout premier s'il est arrivé
    au-dessus d'une base sans F-302).
- **Al'kesh et ha'tak ne sont pas la même menace.** L'al'kesh vient au-dessus de la Terre : ce sont les F-302 qui l'arrêtent. Le ha'tak est en orbite
  d'un autre monde : c'est une équipe qui l'aborde, par COMPOSER LA PORTE. La recherche « Chasseur F-302 » laissait croire le contraire ; son texte
  et la nouvelle du ha'tak (« HA'TAK À ABORDER ») sont corrigés.

Réglage : `Scout Stay Days` (10) dans CampaignSettings, partie « Espace aérien ».
