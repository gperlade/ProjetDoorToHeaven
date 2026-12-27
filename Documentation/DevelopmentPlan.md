# Plan de développement — Project Door to Heaven

## Phase 1 — Prototype tactique

| # | Fonctionnalité | État |
|---|---|---|
| 1 | Terrain de jeu 3D | Fait : carte ForestTest, relief en blocs construit depuis un plan texte |
| 2 | Grille tactique invisible | Fait : scan, règle de marche, contrôle visuel |
| 3 | Caméra libre | Fait : déplacement, zoom, rotation par paliers, limites, suivi du relief |
| 4 | Obstacles et bâtiments | Fait : arbres et rochers (pas de bâtiments sur les cartes forêt) |
| 5 | Sélection des soldats | Fait : 4 soldats, occupation des cases, clic et Tab, cercle lumineux, recentrage caméra |
| 6 | Déplacements tactiques | Fait : recherche de chemin (BFS), clic droit, glissement case par case ; déplacements gratuits jusqu'à l'étape 8 |
| 7 | Visualisation des cases accessibles | Fait : zones bleue et jaune, aperçu du trajet au survol |
| 8 | Points d'action | Fait : 2 points par soldat, coût des déplacements, tours et rechargement, interface (tour, soldat, points, bouton « Fin de tour ») |

## Phase 2 — Combat (règles dans GameDesign.md, section « Combat »)

| # | Livraison | État |
|---|---|---|
| 9a | Ennemis et tours : 4 gardes dans la forteresse, points de vie, barres de vie, tour ennemi vide | Fait |
| 9b | Visée : ligne de vue, couverture, chance de toucher, mode visée et panneau | Fait |
| 9c | Tir et fin de mission : tir, dégâts, retours visuels, élimination, victoire, Recommencer | Fait |

## Phase 3 — Intelligence artificielle ennemie (règles dans GameDesign.md, section « Intelligence artificielle ennemie »)

| # | Livraison | État |
|---|---|---|
| 10a | Alerte collective et riposte sur place : 2 tirs par garde, fusil de garde (1 à 3), caméra qui suit, mort des soldats, défaite | Fait |
| 10b | Couvert puis tir : déplacements, règles de couverture, avancée vers les soldats | Fait |
| 10c | Finitions : annonce des tirs, réglages d'équilibrage, documentation | Fait |

## Phase 4 — Vigilance (règles dans GameDesign.md, section « Vigilance »)

| # | Livraison | État |
|---|---|---|
| 11a | Mécanique : activation, choix du cône, déclenchement pendant le déplacement des gardes, tir de réaction | Fait |
| 11b | Présentation : marqueur, mention dans le panneau, annonce et caméra, réglages dans un fichier de données | Fait |

## Phase 5 — Couverture avancée et coups critiques (règles dans GameDesign.md)

| # | Livraison | État |
|---|---|---|
| 12a | Règles : coups critiques, se mettre à l'abri, panneau de visée, retours visuels des critiques | Fait |
| 12b | Aperçu tactique : boucliers de couverture, réglages de l'abri | Fait |

## Phase 6 — Arsenal : rechargement et grenades (règles dans GameDesign.md, section « Arsenal »)

| # | Livraison | État |
|---|---|---|
| 13a | Rechargement : munitions des soldats et des gardes, touche et bouton, affichage, IA qui recharge | Fait |
| 13b | Grenades du joueur : mode visée, zone, dégâts, tir ami, destruction des rochers, trajectoire et explosion | Fait |
| 13c | Grenades des gardes : décision de l'IA, annonce et caméra, réglages | Fait |

## Phase 7 — Classes et compétences (règles dans GameDesign.md, section « Classes et compétences »)

| # | Livraison | État |
|---|---|---|
| 14a | Classes, armes, points de vie, affichage de la classe dans le panneau du soldat | Fait |
| 14b | Compétences actives (boutons propres à chaque classe, repos en tours, Soins limités à 2) | Fait |
| 14c | Compétences passives, fenêtre de détail (F1), suppression qui empêche de se déplacer, réglages de l'animation de suppression | Fait |

## Confort de jeu

| # | Livraison | État |
|---|---|---|
| 15 | Vitesse du jeu : boutons ×1, ×2, ×4 (règles dans GameDesign.md, section « Vitesse du jeu ») | Fait |
| 16 | Prévisualisation des lignes de vue pendant les déplacements (règles dans GameDesign.md, section « Prévisualisation des lignes de vue ») | Fait |
| 17a | Brouillard de guerre : vision partagée, gardes cachés hors de vue (règles dans GameDesign.md, section « Brouillard de guerre ») | Fait |
| 17b | Brouillard de guerre : sol assombri hors de vue, silhouettes à la dernière position connue | Fait |
| 18 | Phase de déploiement : placement des soldats dans la zone de la carte avant le tour 1 (règles dans GameDesign.md, section « Phase de déploiement ») | Fait |
| 19 | Liste des personnages en haut à gauche (règles dans GameDesign.md, section « Interface ») | Fait |
| 20 | Groupes d'ennemis : alerte par groupe, dernière position connue des soldats (règles dans GameDesign.md, section « Intelligence artificielle ennemie ») | Fait |
| 21 | Ciblage rapide : icônes des cibles au-dessus des boutons d'action, chance de toucher, touche W (règles dans GameDesign.md, section « Combat ») | Fait |
| 22 | Fenêtre de détail (F1) : fiche complète au centre de l'écran, fenêtre bloquante (sauf Tab), sélection des gardes pour les consulter (règles dans GameDesign.md, section « Interface ») | Fait |
| 23 | Armures : points d'armure, usure par les armes classiques, lance et grenades destructrices, critique qui ignore l'armure, barre d'armure (règles dans GameDesign.md, section « Classes et compétences ») | Fait |
| 24 | Réaction à l'alerte : déplacement gratuit vers une couverture (4 cases) qui interrompt le tour du joueur, annonce « ENNEMIS REPÉRÉS », tirs de vigilance (règles dans GameDesign.md, section « Intelligence artificielle ennemie ») | Fait |
| 25 | Rendu des personnages : modèles 3D réalistes (Mixamo) pour les soldats et les gardes, animations (attente, marche, course, tir, accroupi à couvert, blessure, mort) (règles dans GameDesign.md, section « Rendu des personnages ») | Fait |

## Phase 8 — Base, campagne et départ en mission (demandé le 2026-12-22, à valider étape par étape)

Vision du Game Director : comme dans XCOM, une gestion de la base entre les missions.
- Base souterraine vue en 3D isométrique, sur plusieurs étages : 3 étages pour commencer.
- Construction de nouvelles salles et agrandissement de la base.
- Salles de départ : caserne (logement des soldats), armurerie, infirmerie, salle de la porte, générateur, salle de commandement.
- Recrutement de soldats, limité par la place disponible (lits de la caserne).
- Argent et budget : le financement dépend des résultats des missions.
- Départ en mission : le joueur compose une adresse de porte, choisit les membres de l'équipe et gère leur équipement.
- Une mission lance la scène CombatTest. Depuis l'étape 40, la carte y est générée au lancement de la mission.
- Plus tard : envoi d'une sonde à travers la porte avant la mission.

Inspiration (recherches du 2026-12-22, base de la série dans la montagne de Cheyenne) :
- Base très profonde (28 sous-niveaux dans la série). Administration en haut, production d'énergie à des niveaux intermédiaires.
- Au niveau le plus bas : la salle de la porte (embarquement), avec la salle de contrôle qui la surplombe.
- Juste au-dessus : la salle de briefing et le bureau du commandant.
- Pour le jeu : une base originale qui reprend cet esprit (porte au fond, commandement à côté de la porte, base qui s'agrandit en profondeur), sans copier les plans de la série.

Porte des étoiles (recherches du 2026-12-22) :
- 39 symboles sur l'anneau, inspirés de constellations.
- Une adresse de 7 symboles : les 6 premiers désignent la destination, le 7e est le point d'origine (propre à la planète de départ).
- Les icônes des symboles sont dessinées pour le jeu (étoiles des constellations reliées par des traits). Les 39 symboles et leur ordre sont ceux de la série (établis à l'étape 32).

Étapes proposées (ordre recommandé, chacune validée avant d'être commencée) :

| # | Livraison | État |
|---|---|---|
| 26 | Socle de la campagne : données de campagne conservées entre les scènes (argent, soldats, salles, date), scène « Base » minimale, aller-retour Base → mission CombatTest → Base avec le résultat (victoire, défaite, soldats perdus), sauvegarde à décider | Fait (écran provisoire de la base) |
| 27 | Vue de la base : scène 3D isométrique, 3 étages en grille de salles, caméra isométrique (rotation, zoom, changement d'étage), les 6 salles de départ, fiche d'une salle au clic | Fait |
| 28 | Construction : creuser et construire de nouvelles salles (coût, durée, emplacement, accès), énergie fournie par le générateur, agrandissement de la base | Fait (3 étages ; nouveaux étages plus tard) |
| 29 | Budget : argent, financement périodique selon les résultats des missions, dépenses (construction, recrutement, entretien), écran de bilan | Fait (dépenses de recrutement à l'étape 30) |
| 30 | Recrutement : capacité de la caserne, recrutement de soldats (coût, classe, nom), liste des soldats de la base | Fait |
| 31 | Préparation de l'équipe : choix des soldats qui partent (nombre maximum), équipement depuis l'armurerie (armes, armures, grenades), soldats blessés indisponibles | Fait |
| 32 | Composer une adresse : écran de la porte avec les 39 symboles, adresses connues ou découvertes, choix de la mission, lancement vers la scène de combat | Fait (3 destinations fixes, composition automatique, sans animation) |
| 33 | Retour de mission : bilan, blessés envoyés à l'infirmerie (durée de soins), soldats perdus, effets sur le financement | Fait (soldats à terre et STABILISER, rapport de mission, blessures et lits d'infirmerie ; pas d'évacuation) |
| 34 | Progression des soldats : expérience, 6 grades (terriens et jaffas), améliorations par classe, choix d'une compétence à chaque promotion | Fait (compétences provisoires sans effet ; arbre complet plus tard) |
| 35 | Découverte des adresses : super-ordinateur constructible (1 au départ), calcul d'une adresse tous les 10 jours par super-ordinateur, adresses créées au hasard et ajoutées à la porte | Fait (adresses de l'histoire et récompenses de mission plus tard) |
| 36 | Sauvegarde et chargement façon XCOM 2 : sauvegardes nommées illimitées par campagne, sauvegardes automatiques aux moments clés, sauvegarde rapide F5 / F9, mode Ironman, menu pause (base et mission), fenêtre des sauvegardes, recommencer la mission | Fait, à valider (pas de sauvegarde en plein combat ; options plus tard) |
| 37 | Arbres de compétences : un arbre de 5 rangs par classe (1 choix sur 2 à chaque promotion), spécialisation au 4e grade avec une nouvelle compétence active (touche 8), 8 compétences actives et des passifs inspirés de la série, fiche du soldat dans PERSONNEL avec l'arbre complet | Fait, à valider (noms et valeurs à revoir ; effets en mission vérifiés par les tests, pas encore en jeu) |
| 38 | Types d'ennemis : guerrier jaffa (ancien garde), officier jaffa (commandement), garde au zat (assomme puis neutralise), Unas (corps à corps), Goa'uld (bouclier personnel), super-soldat (insensible au zat) ; section [TYPES] du plan ; corps à corps pour tous (touche 9) ; armes récupérées après une victoire ; 5 XP par ennemi éliminé | Fait, à valider (valeurs à ajuster après les essais ; apparence provisoire : teinte et taille sur le modèle du garde) |
| 40 | Cartes de mission générées et types de missions (demandé le 2026-12-24) : **40a** carte de forêt générée au lancement (relief, rampes, arbres, rochers), porte des étoiles et DHD sur la carte, zone d'arrivée devant la porte, groupes d'ennemis loin de l'arrivée, taille comme XCOM (côtés de 48 ou 56 cases), graine gardée dans la partie, mission de test à la porte ; **40b** un site principal loin de la porte (village, temple en ruine, temple intact, camp jaffa ou avant-poste terrien), bâtiments où l'on entre (murs fins, portes, fenêtres, toits plats et échelles), éléments isolés (murets, caisses, colonnes) et chemins ; **40c** environnement selon la description de l'adresse (forêt, désert, neige ; canyon, jungle, plaine, mares, mer, lave, brume), moment de la journée et vue réduite la nuit ; **40d** types de missions (récupération, sauvetage, sabotage) : objectifs, fin de mission selon le type, limite de tours pour certains, retour à la porte, type et environnement affichés à la porte ; **40e** difficulté et choix des ennemis selon l'avancement de la campagne | Fait, à valider |
| 39 | Modèles 3D des personnages, construits par des scripts Blender : 6 ennemis (un par type) et 4 soldats (un par classe), au plus près des costumes de la série ; le type qui a son modèle n'est plus teinté ; animations de corps à corps et propres aux Unas | Fait pour le guerrier jaffa seulement (rendu stylisé jugé trop éloigné du réalisme attendu : les autres modèles attendront une méthode plus réaliste) |
| 41 | Comportements des groupes d'ennemis (demandé le 2026-12-22) : poste, patrouille, sentinelle, renforts, derniers ennemis qui cherchent l'escouade | Fait, à valider |
| 42 | Compétences des ennemis : vigilance, abri, désignation de l'officier, suppression du garde d'élite, onde de choc du Goa'uld | Fait, à valider |
| 43 | Renforts par anneaux de transport : vagues d'ennemis signalées un tour à l'avance, quand l'objectif est atteint ou l'alerte donnée | Fait, à valider |
| 44 | Menu des options (demandé le 2026-12-23) : jeu, caméra, affichage, son, liste des commandes | Fait, à valider |
| 45 | Porter un soldat à terre jusqu'à la porte | Fait, à valider |
| 46 | Recherche et entraînement : laboratoire et centre d'entraînement, naquadah et trinium récupérés en mission, 11 projets, équipes de 5 puis 6 soldats | Fait, à valider |
| 47 | Atelier : 11 fabrications avec le naquadah, le trinium et les armes récupérées, 7 recherches de plus, accessoires, grenade étourdissante, perturbateur contre les super-soldats | Fait, à valider |
| 48 | Histoire de la campagne : sept chapitres contre le Goa'uld Montu, adresses fixes, jauge d'invasion, journal, victoire et défaite | Fait, à valider |
| 49 | Missions de défense : appels à l'aide de villages alliés, générateur à protéger contre des vagues d'ennemis jusqu'à ce que le bouclier se lève | Fait, à valider |
| 50 | Équilibrage mesuré par un robot de test, renfort du commandement, portes ouvertes sans entrer, rochers corrigés | Fait, à valider |
| 51 | Sonde envoyée par la porte avant une mission : ennemis annoncés, silhouettes de ceux qui sont dehors | Fait, à valider |
| 52 | Choix de la difficulté au début d'une campagne : Recrue, Vétéran, Commandant, Légende | Fait, à valider |
| 53 | Composition de la porte au départ d'une mission ; menu pour construire le jeu en .exe | Fait, à valider |
| 54 | Sons : armes, impacts, pas, porte, interface, ambiances ; volumes séparés | Fait, à valider |
| 55 | Sauvegarde en plein combat, sauvegarde automatique à chaque tour, Ironman écrit après chaque action | Fait, à valider |
| 56 | Attaque de la base : alerte, vagues de Jaffas par notre porte, deux gardes, générateur à protéger, campagne perdue si la base tombe | Fait, à valider |
| 57 | Deuxième équilibrage de la campagne : financement minimum, volontaires expérimentés, renforts plus petits, menace plus lente, atelier moins cher | Fait, à valider |
| 58 | Comptoir d'échange : vendre les surplus et les armes récupérées, demande et offres qui changent chaque mois | Fait, à valider |
| 59 | Expéditions : deux soldats partent quelques jours sans combat à jouer (matériaux, adresse, confiance, invasion, argent, recrue) | Fait, à valider |
| 60 | Conseils en jeu : chaque situation expliquée la première fois, en mission et à la base ; onglet AIDE dans les options | Fait, à valider |
| 61 | Surnoms des soldats, mémorial et historique des missions (onglet HISTORIQUE de la fenêtre PERSONNEL) | Fait, à valider |
| 62 | Touches modifiables dans les options ; tous les textes du jeu suivent | Fait, à valider |
| 63 | Soldats capturés : un soldat laissé à terre est emmené ; sa trace est retrouvée, une mission de sauvetage le ramène | Fait, à valider |
| 64 | Binômes : deux soldats qui partent souvent ensemble combattent mieux côte à côte | Fait, à valider |
| 65 | Décisions du commandant : 14 situations à la base, deux choix et leurs conséquences | Fait, à valider |
| 66 | Moral : un personnage qui voit tomber un des siens peut être secoué (un point d'action et de la visée en moins) | Fait, à valider |
| 67 | Opérations ennemies : ce que l'ennemi prépare, et la mission qui l'empêche | Fait, à valider |
| 68 | Planeur de la mort : une zone rouge à quitter avant le tour ennemi suivant | Fait, à valider |
| 69 | Couvertures explosives : fûts de carburant et conteneurs de naquadah, réactions en chaîne | Fait, à valider |
| 70 | Équilibrage : sauvetages, sabotages, défenses, rythme de l'invasion et des opérations | Fait, à valider |
| 71 | Caches ennemies : deux coffres de matériaux à prendre avant leur évacuation | Fait, à valider |
| 72 | Poste de sécurité : gardes en plus, date de l'attaque de la base, iris à fermer une fois | Fait, à valider |
| 73 | Feuillages qui s'effacent devant les soldats, les ennemis repérés et la case sous la souris | Fait, à valider |
| 74 | Pistes : des indices trouvés en mission mènent à des adresses qui se suivent, avec une récompense au bout | Fait, à valider |
| 75 | Chacun son poste : Scientifiques et Archéologues aux super-ordinateurs, Jaffas à l'entraînement | Fait, à valider |
| 76 | Sauvetages et sabotages plus jouables : 3 tours de plus, prisonnier épargné, générateur destructible à la grenade | Fait, à valider |
| 77 | Monter sur les toits : bug du toit qui s'efface sous la souris, échelle cliquable, texte sous la souris | Fait, à valider |
| 78 | Murs et feuillages selon la caméra : les murs gênants s'abaissent, les arbres s'effacent devant les cases accessibles | Fait, à valider |
| 79 | Approche discrète et embuscade : l'ennemi au repos voit moins loin, cases surveillées marquées d'un œil, bonus d'embuscade | Fait, à valider |
| 80 | Capturer un ennemi assommé (touche 0) et l'interroger dans les cellules du poste de sécurité | Fait, à valider |
| 81 | Mission de capture d'un chef ennemi | Fait, à valider |
| 82 | Seconde arme (arme de poing, zat'nik'tel) | Fait, à valider |
| 83 | Alliances (Tok'ra, Jaffas libres, Asgard) | Fait, à valider |
| 84 | Abordage d'un ha'tak, combat final à bord du vaisseau amiral | Fait, à valider |
| 85 | Réplicateurs : essaim fragile et immunisé contre l'énergie, Mère à détruire, pensée commune, mondes envahis dans la campagne | Fait, à valider |
| 86 | Fatigue des soldats : repos à prendre après chaque mission, précision réduite si on enchaîne, équipe à faire tourner | Fait, à valider |
| 87 | Tirer sur les conteneurs explosifs : clic sur un fût pendant la visée, zone et victimes annoncées, le tir touche toujours | Fait, à valider |
| 88 | Se relever d'un désastre : répit de menace après une équipe anéantie, fonds d'urgence avec les volontaires | Fait, à valider |
| 89 | L'Ashrak : assassin invisible qui suit l'équipe de mission en mission, jusqu'à sa mort ou sa capture | Fait, à valider |
| 90 | Fumigène, leurre holographique et balise de détection : trois objets à lancer, sans bruit | Fait, à valider |
| 91 | Le gène des Anciens : soldats porteurs, éveil, Onde de force, Bouclier et Guérison des Anciens | Fait, à valider |
| 92 | Préparer l'équipe en deux clics : compléter ou relever l'équipe, meilleur équipement déjà possédé | Fait, à valider |
| 93 | Météo et conditions de mission : neuf conditions tirées au départ, annoncées par la sonde | Fait, à valider |
| 94 | Canon de défense goa'uld : tourelle fixe, à saboter au contact ou à pirater par le Scientifique | Fait, à valider |
| 95 | Liste « À FAIRE » de la base : ce qui attend une décision, un clic ouvre la bonne fenêtre | Fait, à valider |
| 96 | Séquelles des soldats : un petit malus après une grave blessure, soigné à l'infirmerie, puis un soldat endurci | Fait, à valider |
| 97 | Anneaux de transport sur la carte : deux plateformes reliées, qui échangent tout ce qui s'y trouve | Fait, à valider |
| 98 | Directives du mois : après chaque bilan, une politique à choisir parmi trois | Fait, à valider |
| 99 | Abattre le planeur : les soldats en vigilance à ciel ouvert lui tirent dessus avant qu'il n'ouvre le feu | Fait, à valider |
| 100 | Pièces d'armes : six pièces trouvées en mission, à monter sur l'arme principale d'un soldat | Fait, à valider |
| 101 | Trajet sous surveillance : losange rouge et chance de toucher quand un déplacement déclencherait un tir de réaction ennemi | Fait, à valider |
| 102 | L'ennemi vise les conteneurs explosifs : au plus un tir par tour, dans les mêmes conditions que sa grenade | Fait, à valider |
| 103 | Guetteur sur un toit | Fait, à valider |
| 104 | Confort en combat : soldat suivant, soldat oublié, fin de tour | Fait, à valider |
| 105 | Évacuation d'un village | Fait, à valider |
| 106 | M.A.L.P. armé | Fait, à valider |
| 107 | Percées et inspirations du laboratoire | Fait, à valider |
| 108 | Spécialistes civils affectés aux salles | Fait, à valider |
| 109 | Fin de mission sans fouille : les derniers ennemis cherchent l'équipe ; échelles ; villageois et grenades | Fait, à valider |
| 110 | Caméra d'action derrière l'épaule du tireur, réglable dans les options | Fait, à valider |
| 111 | Bilan complet de fin de campagne : chiffres, distinctions, mémorial | Fait, à valider |
| 112 | Un Goa'uld parmi les villageois : un infiltré se démasque quand on vient le sauver | Fait, à valider |
| 113 | Options avancées de campagne : six réglages facultatifs au départ | Fait, à valider |
| 114 | Faits d'armes et points de tactique | Fait, à valider |
| 115 | Sarcophage goa'uld | Fait, à valider |
| 116 | Journal : fiches des ennemis | Fait, à valider |
| 117 | Outils d'essai (provisoires) | Fait, à valider |
| 118 | Voile de l'Ashrak | Fait, à valider |
| 119 | Prêtre goa'uld et Nish'ta | Fait, à valider |
| 120 | Munitions spéciales, protections et trousse de secours | Fait, à valider |
| 121 | Ouvrir les murs, et la charge de C4 | Fait, à valider |
| 122 | Embuscade d'une expédition, jouable (à valider) | Fait, à valider |
| 123 | Site Alpha et reconquête de la base | Fait, à valider |
| 124 | Grenade incendiaire | Fait, à valider |
| 125 | Exploration : les dalles des Anciens | Fait, à valider |
| 126 | Équipes SG à rappeler avant un départ | Fait, à valider |
| 127 | Formats d'écran : l'interface tient entière en 21:9, 16:10 et 4:3 | Fait, à valider |
| 128 | Journal du combat : bouton JOURNAL et touche J, tout ce que le joueur a vu, tour par tour | Fait, à valider |
| 129 | Les Réplicateurs attaquent la base quand l'essaim a trouvé l'adresse de la Terre | Fait, à valider |
| 130 | Points de passage : Maj + clic droit pour choisir le trajet d'un soldat | Fait, à valider |
| 131 | Dégâts prévus : la barre de vie de la cible montre ce que l'attaque lui ferait perdre | Fait, à valider |
| 132 | Une arme par rôle : P90, fusil de précision, fusil à pompe, mitrailleuse M249, et leurs versions au naquadah | Fait, à valider |
| 133 | Chances de tir au survol : chaque ennemi montre la chance de le toucher depuis la case survolée | Fait, à valider |
| 134 | Vignettes complètes | Fait, à valider |
| 135 | Répliques des soldats | Fait, à valider |
| 136 | Ordres de groupe | Fait, à valider |
| 137 | Tireur d'élite ennemi : tir annoncé un tour à l'avance | Fait, à valider |
| 138 | Interception : des al'kesh à abattre avec des F-302, puis une épave à fouiller | Fait, à valider |
| 139 | Sommation : demander à un ennemi blessé, isolé ou sans chef de se rendre | Fait, à valider |
| 140 | Appui aérien : un F-302 mitraille une bande de terrain une fois par mission | Fait, à valider |
| 141 | Salles voisines : une salle bien placée travaille un peu mieux | Fait, à valider |
| 142 | Vortex de la porte : il emporte tout ce qui se tient devant l'anneau à l'ouverture | Fait, à valider |
| 143 | Mine de naquadah, pyramide à degrés et forteresse : trois nouveaux lieux de mission | Fait, à valider |
| 144 | Décorations : un exploit vaut une médaille, et un effet définitif au choix | Fait, à valider |
| 145 | Le Trust | Fait, à valider |
| 146 | Maisons à étage : fenêtres, trappe et échelle intérieure, vue étage par étage | Fait, à valider |
| 147 | L'avant-poste des Anciens : les dalles lues donnent une adresse, un E2PZ à prendre, puis un choix définitif entre la base et le fauteuil | Fait, à valider |
| 148 | Réentraînement d'un soldat (compétences à choisir de nouveau) et tri de la liste du personnel | Fait, à valider |
| 149 | Habitants cachés dans les villages et les mines | Fait, à valider |
| 150 | Traités avec les mondes sauvés | Fait, à valider |
| 151 | Explosions et étages | Fait, à valider |
| 152 | Info-bulles | Fait, à valider |
| 153 | Ennemis en vue | Fait, à valider |
| 154 | Escorte | Fait, à valider |
| 155 | Simulation d'entraînement | Fait, à valider |
| 156 | Statistiques de combat | Fait, à valider |
| 157 | Objectif du mois : une demande du gouvernement avec chaque bilan, une prime dès qu'elle est remplie, rien à perdre | Fait, à valider |
| 158 | Textes qui débordent : bilans, cases de l'équipe, adresses et listes tiennent dans leur cadre ; un test ouvre toutes les fenêtres | Fait, à valider |
| 159 | Comparer l'équipement : ce qu'une arme ou une armure change, en vert et en rouge, avant de la choisir | Fait, à valider |
| 160 | Tableau d'honneur : campagnes terminées dans le menu principal | Fait, à valider |
| 161 | Décisions personnelles : neuf événements de la vie de la base | Fait, à valider |
| 162 | Hôte de la Tok'ra : un soldat partage son corps avec un symbiote allié | Fait, à valider |
| 163 | Tenues spéciales (éclaireur, assaut) et lance-roquettes | Fait, à valider |
| 164 | Le Prométhée : premier vaisseau terrien, en trois étapes à l'atelier | Fait, à valider |
| 165 | Le dernier assaut : les alliés comptent dans la mission finale | Fait, à valider |
| 166 | Le parcours des soldats : biographie et moments datés | Fait, à valider |
| 167 | Le butin des ennemis, à ramasser en trois tours | Fait, à valider |
| 168 | Récompense annoncée par la porte | Fait, à valider |
| 169 | Conseils avant le départ | Fait, à valider |
| 170 | Demandes d'armes | Fait, à valider |
| 171 | Quatre nouvelles pistes | Fait, à valider |
| 172 | Bilan du tour ennemi | Fait, à valider |
| 173 | À découvert | Fait, à valider |
| 174 | Bouton ÉVEILLER dégagé ; l'al'kesh reste 10 jours et peut être intercepté par des F-302 construits après son arrivée ; contrôle des boutons superposés | Fait, à valider |

Questions de game design à trancher au fil des étapes :
- Le temps : jours qui passent (construction, soins, financement mensuel) ou rythme par mission ?
- La sauvegarde : une partie sauvegardée, plusieurs emplacements ? (Étape 36 : sauvegardes illimitées par campagne et mode Ironman, sur le modèle de XCOM 2.)
- L'énergie : une ressource limitante (générateur) ou décorative au début ?
- Les missions : proposées par la base (liste de planètes) ou trouvées en composant librement une adresse ?
- La défaite : ce qui se passe si le financement tombe à zéro ou si une mission échoue.

## Étapes ultérieures

Elles ne seront pas commencées sans validation du Game Director :

- Adresses de l'histoire (demandé le 2026-12-23) : faites à l'étape 48. Adresses données en récompense de missions, comme un chemin de quête : faites à l'étape 74 (pistes). Les super-ordinateurs (étape 35) trouvent déjà des adresses au hasard. Les transmissions du commandement ne sont pas retenues.
- Atelier (étape 47 faite le 2026-12-25) : équilibrage des prix et des durées après les essais ; modèles 3D propres pour les nouvelles armes (elles reprennent ceux des armes existantes).
- Recherche d'adresses et soldats (piste, 2026-12-23) : faite à l'étape 75, sans affectation à la main (à décider).
- Animation de composition de la porte (demandé le 2026-12-23) : faite à l'étape 53 (symboles, chevrons, vortex ; sons à l'étape 54). Reste, éventuellement : une petite cinématique.
- Menu des options, suite (fait à l'étape 44, volumes séparés à l'étape 54) : changer les touches, qualité graphique.
- Sons, suite (étape 54) : musique, voix, bruits propres à chaque salle de la base ; niveaux à ajuster à l'écoute.
- Évacuation en cours de mission (demandé le 2026-12-23) : faite à l'étape 40d (retour par la porte rouverte au DHD) et à l'étape 45 (porter un soldat à terre).
- Missions de défense (demandé le 2026-12-24) : faites à l'étape 49 (appels à l'aide). Attaque de la base par la porte : faite à l'étape 56.
- Retirer la mission de test (destination TEST de la porte, carte ForestTest, ajoutée le 2026-12-24) quand les cartes générées seront validées.
- Bâtiments, suite (pistes de l'étape 40b, faite le 2026-12-24) : décrire les murs et les bâtiments dans le plan texte des cartes (la carte ForestTest n'en a pas) ; fût explosif ; animation propre pour monter à l'échelle ; murs qui s'effacent quand ils cachent un soldat ; textures et modèles plus variés.
- Météo (demandé le 2026-12-24, à revoir peut-être plus tard) : pluie, neige qui tombe, tempête de sable… visuelle, ou avec des effets sur les règles (vue, précision, déplacement), à décider.
- Environnements, suite (pistes de l'étape 40c, faite le 2026-12-24) : autres environnements ; vrais modèles pour les cactus, pitons rocheux, sapins et rochers (formes simples pour l'instant) ; feuillage des arbres de la forêt trop brillant (taches de lumière à l'aube et au crépuscule).
- Missions des adresses (demandé le 2026-12-23) : une adresse reste disponible et sa carte change à chaque visite (fait à l'étape 40a) ; le type de mission dépend de l'adresse et de ses visites (fait à l'étape 40d).
- Modèles 3D réalistes (demandé le 2026-12-24 après le pilote de l'étape 39) : le guerrier jaffa construit par script est trop stylisé ; trouver une méthode plus réaliste (base humaine réaliste à habiller, modèles gratuits, outil de génération…) à choisir avec le Game Director, puis faire les 5 autres ennemis (officier jaffa, garde au zat, Unas, Goa'uld, super-soldat), les 4 soldats (un modèle par classe), l'animation de corps à corps et celles des Unas ; une arme tenue en main est une piste. Le branchement dans Unity (champ Modèle des types, prefab par type, réglage des métaux, photos de contrôle) est prêt et resservira.
- Types d'ennemis, suite (étape 38 faite le 2026-12-24 ; tirage selon la difficulté fait à l'étape 40e, compétences à l'étape 42) : équilibrage après les essais.
- Campagne : gestion des soldats (noms, choix de ceux qui partent en mission).
- Retirer l'outil de test « +5 POINTS (TEST) » de la fenêtre ALLIANCES (étape 83).
- Retirer l'outil de test « +10 XP (TEST) » de la fiche du soldat (ajouté le 2026-12-24 pour essayer les promotions) quand les arbres seront validés.
- Arbres des compétences, suite (étape 37 faite le 2026-12-23) : revoir les noms et les valeurs avec le Game Director après les essais ; icônes des compétences et des bonus en cours sur les personnages ; éventuellement une confirmation avant CHOISIR.
- Gestion de la base.
- Base et campagne : détaillées en Phase 8 (demandé le 2026-12-22).
- Sonde envoyée à travers la porte avant une mission (demandé le 2026-12-22) : faite à l'étape 51.


## Historique

| Date | Étape |
|---|---|
| 2026-12-21 | Initialisation du projet Unity, CLAUDE.md, arborescence et documentation |
| 2026-12-21 | Scène CombatTest : relief en blocs, rampes, arbres et rochers depuis le plan ForestTest |
| 2026-12-21 | Grille tactique : scan de la scène, règle de marche, affichage de contrôle |
| 2026-12-21 | Caméra libre : CameraController et carte de touches « Camera » |
| 2026-12-21 | Sélection des soldats : escouade de 4, occupation des cases, carte de touches « Tactical » |
| 2026-12-21 | Déplacements et cases accessibles : recherche de chemin, aperçu, glissement ; Test Framework et 13 tests automatiques |
| 2026-12-21 | Points d'action et tours : TurnManager, points par soldat, première interface (uGUI) ; 25 tests automatiques |
| 2026-12-21 | Combat 9a : ennemis (lettres du plan), points de vie, barres de vie, phase ennemie ; 32 tests automatiques |
| 2026-12-21 | Combat 9b : couverture dans la grille, ligne de vue, chance de toucher, mode visée et panneau ; 46 tests automatiques |
| 2026-12-21 | Combat 9c : résolution des tirs, dégâts, trait et texte flottant, élimination, victoire ou défaite, Recommencer ; 56 tests automatiques |
| 2026-12-21 | Tir à 1 point d'action (2 tirs par tour) ; IA 10a : alerte collective, riposte des gardes sur place (fusil de garde 1 à 3), mort des soldats, défaite possible ; 64 tests automatiques |
| 2026-12-22 | IA 10b : gardes qui se mettent à couvert puis tirent, sprint vers une couverture, avancée vers les soldats ; 73 tests automatiques |
| 2026-12-22 | IA 10c : annonce des tirs des gardes, fichier de réglages d'équilibrage EnemyBehavior_Guard ; 76 tests automatiques |
| 2026-12-22 | Vigilance 11a : touche 2 et bouton, choix du cône à la souris, tir de réaction pendant le déplacement des gardes (malus −15) ; 87 tests automatiques |
| 2026-12-22 | Vigilance 11b : losange au-dessus des soldats en vigilance, mention VIGILANCE, annonce et caméra pendant le tir de réaction, fichier de réglages OverwatchSettings ; 90 tests automatiques |
| 2026-12-22 | Couverture avancée 12a : coups critiques (10 %, +2 dégâts), se mettre à l'abri (touche 3), prise de flanc et critique dans le panneau de visée ; 99 tests automatiques |
| 2026-12-22 | Couverture avancée 12b : boucliers de couverture au survol d'une case, fichier de réglages HunkerSettings ; 102 tests automatiques |
| 2026-12-22 | Arsenal 13a : chargeur de 4 tirs, recharger (touche 4, 1 point), ligne Munitions, gardes qui rechargent ; 109 tests automatiques |
| 2026-12-22 | Arsenal 13b : grenade du joueur (touche 5), zone 3 × 3, tir ami, rochers détruits, trajectoire et explosion, alerte des gardes ; 117 tests automatiques |
| 2026-12-22 | Arsenal 13c : grenades des gardes (2 soldats, ou 1 difficile à toucher ; jamais sur un garde), annonce et caméra, réglages ; 120 tests automatiques |
| 2026-12-22 | Interface : actions en ligne en bas au centre (texte réduit), boucliers de couverture affichés sur la case du soldat sélectionné ; 120 tests automatiques |
| 2026-12-22 | Classes 14a : Soldat, Scientifique, Jaffa, Archéologue ; armes de classe (fusil d'assaut, fusil standard 2–4, lance Jaffa à munitions infinies, arme de poing), Charlie 7 PV, classe affichée dans le panneau ; 127 tests automatiques |
| 2026-12-22 | Classes 14b : compétences actives (touche 6) — Assaut éclair, Soins ×2, Tir de suppression (IA qui reste à couvert), Coordination gratuite à 5 cases ; repos en tours, cercles verts, losange de suppression ; 140 tests automatiques |
| 2026-12-22 | Vitesse du jeu : boutons ×1, ×2, ×4 en haut à droite, tout le jeu accéléré, annonces lisibles au moins 0,4 s, retour à ×1 à chaque lancement ; 144 tests automatiques |
| 2026-12-22 | Classes 14c : passifs Discipline, Gadgets, Symbiote, Observateur ; fenêtre de détail F1 (passif) ; personnage sous suppression qui ne peut plus se déplacer ; réglages de l'animation de suppression ; 152 tests automatiques |
| 2026-12-22 | Prévisualisation des lignes de vue : traits blancs de la case survolée vers les gardes visibles et à portée, pour tous les déplacements ; 154 tests automatiques |
| 2026-12-22 | Brouillard de guerre 17a : vision partagée à 20 cases, gardes cachés au départ, garde qui se trahit en tirant, tour ennemi caché, aperçus et marqueurs filtrés ; 158 tests automatiques |
| 2026-12-22 | Brouillard de guerre 17b : voile sombre sur les cases non vues, silhouettes grises à la dernière position connue ; 160 tests automatiques |
| 2026-12-22 | Phase de déploiement : zone D dans le plan (5 × 5 pour ForestTest), placement et échange des soldats, bouton COMMENCER LA MISSION, aucun garde révélé pendant le déploiement ; 162 tests automatiques |
| 2026-12-22 | Liste des personnages : vignettes en haut à gauche (initiale en attendant les portraits), sélection au clic, soldats éliminés grisés ; 164 tests automatiques |
| 2026-12-22 | Groupes d'ennemis : section [GROUPS] du plan (ForestTest : a-b et c-d), alerte par groupe, grenade qui alerte seulement les groupes touchés, avancée vers la dernière position connue ; 167 tests automatiques |
| 2026-12-22 | Ciblage rapide : icônes des cibles triées par chance de toucher au-dessus des boutons d'action, clic ou touche W pour choisir la cible, caméra tournée vers elle ; 171 tests automatiques |
| 2026-12-22 | Fenêtre de détail F1 : fiche complète (état, caractéristiques, bonus de visée, armes, compétence, passif, effets), fenêtre centrée bloquante sauf Tab, garde sélectionnable pour consultation (anneau rouge) ; 176 tests automatiques |
| 2026-12-22 | Armures : fichiers d'armure (Soldat et Jaffa 1 point, gardes 2), 3 dégâts classiques par point, lance Jaffa et grenades destructrices, critique qui ignore l'armure, « Absorbé », barre bleue, gardes qui visent le moins protégé ; 181 tests automatiques |
| 2026-12-22 | Réaction à l'alerte : groupe alerté pendant le tour du joueur qui court à couvert (4 cases, gratuit), annonce et caméra sur les gardes visibles, vigilance déclenchée, réactions en chaîne ; 185 tests automatiques |
| 2026-12-22 | Rendu des personnages : modèles Mixamo humanoïdes pour soldats et gardes, Animator commun, marche ou course selon le coût, accroupi face à la couverture, tir orienté vers la cible, blessure et mort animées ; 188 tests automatiques |
| 2026-12-22 | Planification de la Phase 8 : base isométrique à 3 étages, salles, construction, budget, recrutement, préparation de l'équipe, composition d'adresse, retour de mission |
| 2026-12-22 | Socle de la campagne : menu principal (Continuer, Nouvelle partie, Charger, Quitter), 3 emplacements de sauvegarde automatique, écran provisoire de la base (date, budget, soldats, rapport), 6 soldats de départ, mission CombatTest avec les soldats de la base, mort définitive, retour à la base ; 194 tests automatiques |
| 2026-12-22 | Vue de la base : 3 étages de 8 × 5 emplacements vus un par un en 3D, couloir central avec ascenseur et escalier, 6 salles meublées (porte 2 × 2, commandement 2 × 1), fiche des salles, énergie et lits, bouton « COMPOSER LA PORTE » en haut au milieu ; 200 tests automatiques |
| 2026-12-22 | Construction : creuser la roche (symbole de pioche sur la case au survol, validation), couloirs et salles sur les emplacements creusés (bouton CONSTRUIRE, aperçu vert ou rouge), énergie bloquante sauf générateur, salles uniques, démolition en 6 heures remboursée à 50 %, chantiers avec durée, horloge de la base (pause, ×1, ×6, ×24) ; 211 tests automatiques |
| 2026-12-22 | Construction, compléments : salles du même type accessibles entre elles sans couloir, salles désactivées et grisées en cas de manque d'énergie (infirmerie, armurerie, caserne, commandement, porte) ; 214 tests automatiques |
| 2026-12-22 | Budget : bilan le 1er de chaque mois (financement selon la confiance du gouvernement, entretien des salles, solde des soldats), fenêtre de bilan, confiance qui suit les missions, budget négatif qui bloque les constructions, campagne perdue après deux bilans négatifs ; 222 tests automatiques |
| 2026-12-22 | Personnel : fenêtre PERSONNEL à deux onglets (soldats à renommer ou renvoyer, recrues en route, mémorial ; recrutement parmi 4 candidats renouvelés chaque mois, 25 000 $, arrivée en 3 jours, lits des casernes), liste des soldats retirée de l'écran de la base ; noms et nationalités au hasard (13 pays ; pour le Jaffa, un nom jaffa et le dieu qu'il servait), aussi pour les soldats de départ ; 234 tests automatiques |
| 2026-12-22 | Préparation de l'équipe : COMPOSER LA PORTE ouvre la fenêtre PRÉPARATION DE L'ÉQUIPE (4 emplacements, 1 à 4 soldats, statut blessé grisé), équipement par soldat (arme d'une catégorie autorisée par sa classe, armure, objet), armurerie à stock limité et achats sur le budget, équipement gardé entre les missions, grenade lancée consommée ; 248 tests automatiques |
| 2026-12-23 | Porte des étoiles : COMPOSER LA PORTE ouvre la fenêtre PORTE DES ÉTOILES (3 destinations fixes au format « G3X-219 », adresse de 6 symboles et point d'origine composée automatiquement, 39 symboles de la série dessinés par le jeu), puis la préparation de l'équipe ; destination indiquée dans le bilan de mission ; 256 tests automatiques |
| 2026-12-23 | Retour de mission : soldats à terre (3 tours pour être secourus par les Soins ou STABILISER, touche 7, ignorés par les gardes), fenêtre RAPPORT DE MISSION (résultat, blessés et durée des soins, ennemis éliminés par soldat, confiance avant → après), blessures (2 jours par PV manquant, 2 lits par infirmerie, soins 2 fois plus lents sans lit) affichées dans PERSONNEL et les chantiers ; corps couché sur sa case (en diagonale, hors des obstacles), anneau rouge et compte à rebours au-dessus des soldats à terre ; 274 tests automatiques |
| 2026-12-23 | Progression des soldats : XP (10 par ennemi éliminé, 10 par mission, +5 en cas de victoire), 6 grades terriens (Recrue → Capitaine) et jaffas (Novice → Prima), améliorations automatiques selon la classe, choix d'une compétence provisoire (active ou passive) à chaque promotion, bouton PROMOTION dans PERSONNEL, grade abrégé devant les noms, insigne sur les vignettes de mission |
| 2026-12-23 | Équilibrage des gardes : précision 65 → 55, fusil de garde 1-3 → 1-2 dégâts, nouvelle Armure légère de garde (1 point au lieu de 2) portée par tous les gardes |
| 2026-12-23 | Découverte des adresses : salle Super-ordinateur (160 000 $, 5 jours, énergie −2, 1 au départ à côté du générateur, qui passe à +14), jauge commune de 240 heures de calcul par adresse, adresses au hasard (désignation, 6 symboles, description) ajoutées à la fenêtre de la porte, pause et message à la découverte, ligne « Recherche d'adresse » dans CHANTIERS, fiche de la salle, adresses trouvées pendant une mission dans le rapport |
| 2026-12-23 | Sauvegarde et chargement (modèle XCOM 2) : campagnes numérotées et sauvegardes nommées illimitées, sauvegardes automatiques (début de campagne, départ et retour de mission, bilan mensuel ; 3 gardées par campagne), sauvegarde rapide F5 / F9, mode Ironman (une sauvegarde réécrite après chaque action), menu pause par Échap ou MENU à la base et en mission (reprendre, sauvegarder, charger, recommencer la mission, menu principal, quitter), fenêtre des sauvegardes (charger, écraser, supprimer), menu principal CONTINUER / NOUVELLE CAMPAGNE / CHARGER / OPTIONS, anciennes sauvegardes converties ; 307 tests automatiques |
| 2026-12-23 | Arbres de compétences : 4 arbres de 5 rangs (rangs 1-2 communs, spécialisation au rang 3, 2 branches pour les rangs 4-5), spécialisations Tireur d'élite / Appui-feu, Médecin de combat / Technologie extraterrestre, Gardien / Chef de guerre, Érudit / Explorateur ; 8 compétences actives (Tir ajusté, Feu de couverture, Soins d'urgence, Bouclier personnel, Kel'no'reem, Cri de guerre, Analyse tactique, Second souffle) sur la touche 8 et un second bouton ; passifs (précision, PV, déplacement, critique, défense, armure, munitions, grenades, dégâts, régénération, améliorations des compétences) ; bonus temporaires (défense, précision, cible analysée) ; bouton FICHE dans PERSONNEL (arbre complet, compétences acquises en or, CHOISIR) ; fenêtre PROMOTION avec les noms des choix ; compétences provisoires des anciennes sauvegardes converties ; 319 tests automatiques |
| 2026-12-24 | Outil de test provisoire : bouton « +10 XP (TEST) » dans la fiche du soldat (promotion si un seuil est franchi) ; 320 tests automatiques |
| 2026-12-24 | Types d'ennemis : 6 types en fichiers de données (guerrier jaffa, officier jaffa, garde au zat, Unas, Goa'uld, super-soldat) avec teinte et taille provisoires, section [TYPES] du plan et carte de test à 6 ennemis (groupe 3 ajouté) ; corps à corps (touche 9, 1 point, toujours réussi, armure mais pas bouclier ; coup de crosse 1 à 2, coup de lance 3 à 4) pour les soldats et les ennemis ; zat'nik'tel (assomme : tour perdu ; second tir : neutralise) ; bouclier personnel de 8 points ; commandement +10 à 6 cases ; losanges bleu (assommé) et doré (bouclier) ; armes récupérées à l'armurerie après une victoire et dans le rapport ; zat au catalogue ; 5 XP par ennemi éliminé (au lieu de 10) ; correction : la précision des gardes venait du fichier d'équilibrage (60) au lieu de leur valeur (55) ; 335 tests automatiques |
| 2026-12-24 | Modèles 3D, pilote : guerrier jaffa construit par script Blender (`Tools/Blender/build_character.py`, squelette nommé comme Mixamo, armure en plaques, jupe de lames, emblème doré), importé en humanoïde, posé à 1,80 m, matériaux métalliques réglés à l'import ; champ Modèle des types d'ennemis (plus de teinte quand il est rempli) ; prefab par type (`Enemy_JaffaWarrior`) ; outil de photos de contrôle ; 336 tests automatiques |
| 2026-12-24 | Cartes de mission générées, étape 40a : carte de forêt construite au lancement d'après une graine gardée dans la partie (même carte en recommençant, nouvelle carte à chaque visite), côtés de 48 ou 56 cases, relief en blocs et rampes, bosquets et clairières, toutes les cases accessibles ; porte des étoiles (7 cases, ouverte pendant le déploiement) et DHD sur la carte, zone d'arrivée de 4 × 7 cases devant la porte ; 3 ou 4 groupes d'ennemis provisoires loin de l'arrivée ; mission de test TEST (carte ForestTest) à la porte ; tests en mode Play ; 345 tests automatiques et 3 tests en mode Play |
| 2026-12-24 | Bâtiments et structures, étape 40b : un site principal par carte générée, loin de la porte (village, temple en ruine, temple intact, camp jaffa ou avant-poste terrien), bâtiments inventés à chaque carte avec murs fins entre les cases, portes qui s'ouvrent au passage, fenêtres, toits plats où l'on marche (échelles) et toits qui s'effacent (soldat à l'intérieur, souris, Alt gauche pour tout afficher) ; murets et caisses détruits par les grenades ; éléments isolés et chemins ; premier groupe d'ennemis posté dans le site ; textures et modèles CC0 de Poly Haven ; sol de la forêt rendu mat (il brillait comme un miroir) ; 357 tests automatiques et 4 tests en mode Play |
| 2026-12-24 | Environnements et conditions, étape 40c : environnement choisi d'après la description de l'adresse (forêt, désert, neige) et particularités (canyon, végétation dense, terrain ouvert, mares, mer, lave, brume) ; eau profonde et lave infranchissables mais traversées par la vue et les tirs, carte toujours accessible (îlots noyés ou gués) ; décor en formes simples (cactus, pitons rocheux, sapins, rochers), chances des sites et matériaux des bâtiments selon l'environnement ; moment de la journée tiré au départ (jour, aube, crépuscule, nuit) avec lumière, ciel et brume propres à chaque environnement ; nuit : vue de 14 cases au lieu de 20 pour les deux camps, et aucun tir au-delà de la vue ; corrections : ennemi parfois placé sur une rampe (la carte de test remplaçait alors la carte générée) ; 393 tests automatiques et 7 tests en mode Play |
| 2026-12-24 | Suite de l'étape 40c : vraies textures de sol et de roche (Poly Haven, CC0) pour la forêt, le désert et la neige, alignées entre le terrain, les blocs et les rampes ; destinations de départ dans les trois environnements (G3X-219 forêt, G5C-118 désert, G2R-604 toundra brumeuse) ; 393 tests automatiques et 7 tests en mode Play |
| 2026-12-24 | Types de missions, étape 40d : récupération d'un artefact, sauvetage d'un prisonnier, sabotage d'un générateur, en plus de l'élimination ; action Interagir (touche 0), porte rouverte au DHD et retour soldat par soldat, repli possible, limite de tours pour le sauvetage et le sabotage ; type proposé par chaque adresse, récompenses, panneau et repères d'objectif ; 418 tests automatiques et 11 tests en mode Play |
| 2026-12-24 | Difficulté selon la campagne, étape 40e : niveau de menace de 1 à 8 (jours et victoires), groupes d'ennemis tirés dans un fichier réglable, Unas, Goa'uld et super-soldats au fil de la campagne, nouveau garde d'élite ; 432 tests automatiques et 12 tests en mode Play |
| 2026-12-24 | Comportements des groupes d'ennemis, étape 41 : poste, patrouille (déclenche la vigilance), sentinelle (alerte radio), renforts, derniers ennemis ; déplacements ennemis hors de vue accélérés ; 442 tests automatiques et 16 tests en mode Play |
| 2026-12-24 | Compétences des ennemis, étape 42 : vigilance et abri pour tous, désignation (officier), suppression (garde d'élite), onde de choc (Goa'uld) ; cases surveillées par l'ennemi en rouge ; 465 tests automatiques et 21 tests en mode Play |
| 2026-12-24 | Renforts par anneaux de transport, étape 43 : 0 à 2 vagues selon le type de mission et le niveau de menace, avertissement un tour avant, arrivée et course à couvert ; 473 tests automatiques et 23 tests en mode Play |
| 2026-12-24 | Menu des options, étape 44 : vitesse de départ des missions, pauses automatiques de la base, caméra, affichage, volume, liste des touches ; 481 tests automatiques et 26 tests en mode Play |
| 2026-12-24 | Porter un soldat à terre, étape 45 : touche 0 pour le prendre ou le poser, 2 cases de moins par action, pas de tir ; il passe la porte avec son porteur ; 484 tests automatiques et 28 tests en mode Play |
| 2026-12-25 | Recherche et entraînement, étape 46 : laboratoire, centre d'entraînement, naquadah et trinium, 5 recherches et 6 programmes, équipes de 5 puis 6 soldats ; 497 tests automatiques et 30 tests en mode Play |
| 2026-12-25 | Atelier, étape 47 : fabrication d'équipement (armes au naquadah, gilet et armure au trinium, grenades, accessoires, perturbateur), 7 recherches de plus, réacteur au naquadah ; 506 tests automatiques et 32 tests en mode Play |
| 2026-12-25 | Histoire de la campagne, étape 48 : 7 chapitres (5 missions à adresse fixe, 2 recherches), jauge d'invasion et compte à rebours, mission finale contre Montu, journal ; 517 tests automatiques et 34 tests en mode Play |
| 2026-12-25 | Missions de défense et appels à l'aide, étape 49 : générateur de village à protéger, vagues par les anneaux, réparation, bouclier, conséquences sur la confiance et l'invasion ; 527 tests automatiques et 38 tests en mode Play |
| 2026-12-25 | Équilibrage, étape 50 : menace plus lente (40 jours et 4 victoires par niveau), renfort de volontaires quand il reste moins de 4 soldats, touche 0 pour ouvrir une porte sans entrer, rochers qui bloquaient les cases voisines corrigés ; 532 tests automatiques et 40 tests en mode Play |
| 2026-12-25 | Sonde avant la mission, étape 51 : bouton dans la fenêtre de la porte (20 000 $), nombre et types d'ennemis, moment et taille de la carte, silhouettes des ennemis dehors au début de la mission ; 537 tests automatiques et 41 tests en mode Play |
| 2026-12-25 | Choix de la difficulté, étape 52 : quatre niveaux comme dans XCOM 2 (budget, financement, vitesse de la menace et de l'invasion, visée et points de vie des ennemis, renfort) ; 543 tests automatiques et 42 tests en mode Play |
| 2026-12-25 | Composition de la porte, étape 53 : anneau des symboles, sept chevrons, vortex et surface bleue au départ de chaque mission (à passer d'un clic, ou à couper dans les options) ; menu Construire le jeu (.exe), jeu compilé vérifié (menu, base, cinq types de missions) ; 546 tests automatiques et 44 tests en mode Play |
| 2026-12-25 | Sons, étape 54 : 52 sons libres de droits (CC0) pour les armes, les impacts, les pas, la porte, l'interface et les ambiances ; catalogue modifiable dans Unity, volumes séparés dans les options ; niveaux mesurés, à ajuster à l'écoute ; 558 tests automatiques et 45 tests en mode Play |
| 2026-12-25 | Sauvegarde en plein combat, étape 55 : manuelle, rapide (F5 / F9), automatique au début de chaque tour, Ironman après chaque action ; dés sauvegardés comme dans XCOM 2 ; correction de la vision d'un soldat à terre ; 560 tests automatiques et 49 tests en mode Play, plus de 450 sauvegardes et rechargements vérifiés par le robot de test |
| 2026-12-25 | Attaque de la base, étape 56 : alerte quand l'invasion avance, puis Jaffas en 3 ou 4 vagues par notre porte des étoiles, carte de la base, deux gardes, générateur à protéger ; campagne perdue si la base tombe ; les ennemis contournent les murs dans toutes les missions ; 576 tests automatiques et 54 tests en mode Play |
| 2026-12-25 | Deuxième équilibrage de la campagne, étape 57 : financement minimum garanti de 40 %, volontaires expérimentés quand la menace monte, vagues de renforts de 2 ennemis jusqu'au niveau 5, menace à 45 jours et 5 victoires par niveau, prix de l'atelier divisés par deux ; réglé avec des campagnes entières jouées par le robot de test ; 579 tests automatiques et 54 tests en mode Play |
| 2026-12-25 | Comptoir d'échange, étape 58 : un monde neutre achète le naquadah, le trinium et les armes prises à l'ennemi, avec une demande du mois mieux payée ; quatre offres par mois (matériaux, équipement, combattant expérimenté, adresse) ; 586 tests automatiques et 55 tests en mode Play |
| 2026-12-26 | Expéditions, étape 59 : huit buts possibles, trois propositions, une équipe de deux soldats absente quelques jours, risque d'embuscade réduit par la classe adaptée et les grades, compte rendu au retour ; le robot de test utilise le comptoir et les expéditions, et gagne une campagne entière sur quatre (jour 127) ; 595 tests automatiques et 56 tests en mode Play |
| 2026-12-26 | Conseils en jeu, étape 60 : 29 conseils montrés une seule fois, au bon moment, en mission (carte à droite, sans bloquer) et à la base (fenêtre, temps arrêté) ; onglet AIDE pour tout relire ; option pour les couper ; 598 tests automatiques et 59 tests en mode Play |
| 2026-12-26 | Surnoms, mémorial et historique, étape 61 : surnom gagné au grade de Sergent, modifiable entre guillemets ; onglet HISTORIQUE avec les chiffres de la campagne, les morts et toutes les missions passées ; 602 tests automatiques et 60 tests en mode Play |
| 2026-12-26 | Touches modifiables, étape 62 : onglet COMMANDES où chaque touche du clavier se change, échange automatique si elle est déjà prise, pavé numérique qui suit, textes du jeu à jour partout ; 609 tests automatiques et 61 tests en mode Play |
| 2026-12-26 | Soldats capturés, étape 63 : un soldat laissé à terre est emmené par l'ennemi (deux au plus par mission), sa trace est retrouvée après 5 à 10 jours, 8 jours pour mener une mission de sauvetage où le prisonnier est ce soldat ; transféré une fois, puis perdu ; un trentième conseil ; 615 tests automatiques et 62 tests en mode Play |
| 2026-12-26 | Binômes, étape 64 : cohésion gagnée à chaque mission et expédition faites ensemble, trois niveaux (visée, puis défense) quand les deux soldats sont proches, bonus de visée quand l'un tombe ; visible sur la fiche, à la préparation de l'équipe et en combat ; 620 tests automatiques et 63 tests en mode Play |
| 2026-12-26 | Décisions du commandant, étape 65 : 14 situations inventées, deux choix dont un toujours gratuit, conséquences et chances affichées avant de choisir ; un fichier par situation, modifiable dans l'Inspector ; 625 tests automatiques et 64 tests en mode Play |
| 2026-12-26 | Moral, étape 66 : dans les deux camps, voir tomber un des siens peut secouer (1 point d'action et 10 de visée en moins au tour suivant), les gradés résistent mieux, la chute d'un officier touche tout son groupe ; 627 tests automatiques et 65 tests en mode Play |
| 2026-12-26 | Opérations ennemies, étape 67 : huit opérations (ennemis plus résistants, financement réduit, invasion accélérée, comptoir fermé…), découvertes 8 jours à l'avance, empêchées par une mission de sabotage, sinon un mois d'effets ; 634 tests automatiques et 66 tests en mode Play |
| 2026-12-26 | Planeur de la mort, étape 68 : à partir du niveau de menace 3, dans environ 30 % des missions, il marque une bande de 12 × 3 cases puis la mitraille au tour suivant ; les bâtiments protègent, les couvertures sont détruites ; 640 tests automatiques et 67 tests en mode Play |
| 2026-12-26 | Couvertures explosives, étape 69 : fûts de carburant et conteneurs de naquadah sautent quand une explosion les touche, ou une fois sur deux quand un tir raté finit dedans ; réactions en chaîne, bouclier orange et aperçu pour prévenir ; 642 tests automatiques et 68 tests en mode Play |
| 2026-12-26 | Équilibrage, étape 70 : après des campagnes jouées par un robot, 2 tours de plus pour les sauvetages et sabotages, une vague de plus dans les défenses, invasion et opérations un peu plus lentes ; 642 tests automatiques et 68 tests en mode Play |
| 2026-12-26 | Caches ennemies, étape 71 : dans les missions où l'escouade avance, un coffre de naquadah et un de trinium, évacués par l'ennemi après 6 à 12 tours ; matériaux gardés même après un repli ; 653 tests automatiques et 71 tests en mode Play |
| 2026-12-26 | Poste de sécurité et iris, étape 72 : nouvelle salle (120 000 $) qui donne la date exacte de l'attaque de la base, deux gardes de plus et la commande de l'iris, à fermer une fois sur une vague annoncée ; 656 tests automatiques et 73 tests en mode Play |
| 2026-12-26 | Feuillages, étape 73 : les arbres qui cachent un soldat, un ennemi repéré ou la case sous la souris s'effacent, il reste le tronc et l'ombre ; 661 tests automatiques et 75 tests en mode Play |
| 2026-12-26 | Pistes, étape 74 : une mission réussie peut donner un indice, qui ouvre une suite de 2 ou 3 adresses et une grosse récompense ; six pistes, un fichier chacune ; 667 tests automatiques et 76 tests en mode Play |
| 2026-12-26 | Chacun son poste, étape 75 : les Scientifiques et les Archéologues disponibles accélèrent les super-ordinateurs, les Jaffas l'entraînement (+10 % chacun) ; 669 tests automatiques et 76 tests en mode Play |
| 2026-12-26 | Sauvetages et sabotages, étape 76 : 3 tours de plus, l'ennemi ne vise un prisonnier libéré que faute d'autre cible, le générateur saute aussi avec deux grenades ; 670 tests automatiques et 77 tests en mode Play |
| 2026-12-26 | Fin de la session autonome (étapes 47 à 76) : jeu construit en .exe et vérifié (0 erreur) ; `ValidationGuide.md` liste ce qui est à essayer et à trancher |
| 2026-12-26 | Toits, étape 77 (bug signalé) : le toit reste affiché sous la souris quand le soldat est près de l'échelle, l'échelle se clique, Alt gauche montre l'autre étage ; 680 tests automatiques et 79 tests en mode Play |
| 2026-12-26 | Murs et feuillages, étape 78 (demandé) : les murs du côté de la caméra s'abaissent et laissent un pied de 35 cm, un bâtiment qui cache quelqu'un s'ouvre, les feuillages s'effacent aussi devant les cases accessibles ; 683 tests automatiques et 81 tests en mode Play |
| 2026-12-26 | Approche discrète, étape 79 (comme XCOM 2) : l'ennemi au repos ne remarque l'escouade qu'à 10 cases (14 pour les sentinelles), un œil rouge marque les cases surveillées, la première attaque donne +10 de visée et +20 % de critique ; difficulté mesurée inchangée (20 victoires sur 40, contre 19 sur 40) ; 686 tests automatiques et 83 tests en mode Play |
| 2026-12-26 | Capture et interrogatoire, étape 80 (comme XCOM) : un ennemi assommé se capture pour 1 point d'action, le poste de sécurité a deux cellules, chaque type d'ennemi apporte des renseignements, des matériaux ou un volontaire ; 692 tests automatiques et 85 tests en mode Play |
| 2026-12-26 | Étape 81 : nouveau type de mission, capturer un chef ennemi avant son départ par les anneaux (assommé, ou à 2 PV ou moins), ou l'éliminer pour la moitié de la prime |
| 2026-12-26 | Étape 82 : chaque soldat porte une seconde arme (arme de poing, ou zat'nik'tel de l'atelier), prise en main gratuitement avec la touche X ; un seul chargeur par mission |
| 2026-12-26 | Étape 83 : trois peuples nous aident selon nos actes (paliers, guerrier allié, gardes signalés, rayon des Asgard), fenêtre ALLIANCES |
| 2026-12-26 | Étape 84 : abordage d'un ha'tak (carte intérieure, occasion de quelques jours), combat final contre Montu à bord de son vaisseau amiral |
| 2026-12-26 | Réplicateurs, étape 85 (les « Perdus » de XCOM 2) : mondes envahis signalés par les Asgard, armes à énergie sans effet, point d'action rendu à chaque petit détruit, Mère qui en fabrique d'autres ; 734 tests automatiques et 98 tests en mode Play |
| 2026-12-26 | Fatigue des soldats, étape 86 (la « volonté » de XCOM 2) : 7 jours de repos à prendre par mission, fatigué au-delà de 8 jours, épuisé au-delà de 16, visible dans toutes les fenêtres de l'équipe ; 739 tests automatiques et 100 tests en mode Play |
| 2026-12-26 | Tir volontaire sur les conteneurs explosifs, étape 87 : pendant la visée, un clic sur un fût ou un conteneur montre l'explosion prévue (réactions en chaîne comprises), un second la déclenche ; 739 tests automatiques et 101 tests en mode Play |
| 2026-12-26 | Étape 88 : répit après un désastre (menace −2 niveaux pendant 30 jours, selon la difficulté) et fonds d'urgence de 100 000 $ avec les volontaires. 743 tests EditMode et 101 tests en mode Play réussis. Quatre campagnes du joueur automatique : 1 gagnée, 3 perdues, mais elles durent plus longtemps et des équipes de débutants gagnent de nouveau après un désastre |
| 2026-12-26 | Étape 89 : l'Ashrak, assassin invisible unique (UnitCloak, EnemyTurnController.Hunter, CampaignAshrak). 753 tests EditMode et 105 tests en mode Play réussis |
| 2026-12-26 | Étape 90 : fumigène, leurre holographique et balise de détection (FieldDevice, FieldDevices, EnemyTurnController.Decoy). 761 tests EditMode et 108 tests en mode Play réussis |
| 2026-12-26 | Étape 91 : le gène des Anciens (CampaignAncients, UnitSkills.AncientSlot, UnitEnergyShield.Charge). 769 tests EditMode et 111 tests en mode Play réussis |
| 2026-12-26 | Étape 92 : préparation rapide de l'équipe (CampaignSquadSetup, ArmoryOffer.Power). 776 tests EditMode et 112 tests en mode Play réussis |
| 2026-12-26 | Étape 93 : une mission sur deux environ a une condition (pluie, brouillard, tempête de sable, blizzard, faible gravité, éruption solaire, dépôt de munitions, convoi, garnison renforcée), la même pour les deux camps. 788 tests EditMode et 116 tests PlayMode réussis ; robot : 2 campagnes gagnées sur 4, comme avant |
| 2026-12-26 | Étape 94 : canon de défense goa'uld et piratage. 794 tests EditMode et 124 tests en mode Play réussis ; robot sur 24 missions de menace 4 et 6 : 7 victoires sans canon, 6 avec (écart trop petit pour conclure, pas de hausse nette de la difficulté) |
| 2026-12-26 | Étape 95 : liste « À FAIRE » de la base. 800 tests EditMode et 125 tests en mode Play réussis |
| 2026-12-26 | Étape 96 : quatre séquelles possibles, une au plus par mission ; soin de 6 jours, puis le soldat est endurci (806 tests EditMode, 127 en mode Play ; robot : 3 campagnes gagnées sur 4) |
| 2026-12-26 | Étape 97 : deux plateformes d'anneaux dans 30 % des missions à partir de la menace 2 (810 tests EditMode, 130 en mode Play, photos) |
| 2026-12-26 | Étape 98 : dix directives, une par mois, comme les ordres de la résistance de XCOM 2 (820 tests EditMode, 131 en mode Play, photos) |
| 2026-12-26 | Étape 99 : le planeur de la mort a des points de coque et une épave à récupérer (821 tests EditMode, 132 en mode Play, photo) |
| 2026-12-26 | Étape 100 : pièces d'armes comme les accessoires de XCOM 2 (lunette, cristal, crosse, détente, chargeurs jumelés, surcharge), trouvées sur les officiers, les Ashrak et dans les caches |
| 2026-12-26 | Étape 101 : le trajet proposé prévient des tirs de réaction des ennemis repérés en vigilance, comme dans XCOM 2 |
| 2026-12-26 | Étape 102 : un ennemi peut tirer sur un fût ou un conteneur explosif quand des soldats sont dans la zone, une fois par tour |
| 2026-12-26 | Étape 103 : une fois sur deux à partir du niveau de menace 2, un garde du site est posté sur un toit plat (LookoutRules). Tests : LookoutTests, LookoutPlayModeTests. |
| 2026-12-26 | Étape 104 : passage automatique au soldat suivant, avertissement quand un soldat n'a pas joué, fin de tour automatique en option (TurnFlowHud). Les lignes des onglets longs du menu des options se resserrent. Tests : TurnFlowPlayModeTests. |
| 2026-12-26 | Étape 105 : évacuation d'un village (MissionType.Evacuation), un appel à l'aide sur deux. Douze habitants, l'ennemi les emmène un par un. Difficulté mesurée par le robot. Tests : EvacuationTests, EvacuationPlayModeTests. |
| 2026-12-26 | Étape 106 : M.A.L.P. armé (CampaignVehicles, UnitVehicle, MalpView), l'équivalent des robots de XCOM. Fabriqué à l'atelier, il prend la place d'un soldat et sert d'abri mobile. 842 tests EditMode et 148 tests en mode Play réussis. |
| 2026-12-26 | Étape 107 : percées (petite recherche bonus proposée 10 jours) et inspirations (recherche deux fois plus courte) après une recherche du laboratoire |
| 2026-12-26 | Étape 108 : spécialistes civils (un par salle, +25 % de vitesse ou +3 énergie), reçus au départ, par la confiance, par une évacuation ou engagés |
| 2026-12-26 | Étape 109 : fin de mission sans fouille, les deux bouts d'une échelle se voient, avertissement avant de tuer des villageois |
| 2026-12-26 | Étape 110 : caméra d'action (Jamais, Moments forts, Toujours) |
| 2026-12-26 | Étape 111 : bilan de fin de campagne |
| 2026-12-26 | Étape 112 : dans une évacuation, un hôte goa'uld peut se cacher parmi les villageois (comme les sans-visage de XCOM 2) |
| 2026-12-26 | Étape 113 : fenêtre OPTIONS AVANCÉES au lancement d'une campagne (combats longs, chronos allongés, invasion lente, soldats inégaux, brouillard rouge, mort immédiate) |
| 2026-12-26 | Étape 114 : faits d'armes en mission (embuscade, flanc, hauteur, réaction, corps à corps, capture, victoire sans blessure) qui donnent des points de tactique, dépensés sur la fiche d'un soldat pour apprendre une compétence laissée de côté. |
| 2026-12-26 | Étape 115 : sarcophage goa'uld, butin unique (abordage d'un ha'tak, seigneur vaincu) installé à l'infirmerie ; il guérit un blessé tout de suite, se recharge 10 jours, et peut rendre dépendant. |
| 2026-12-26 | Étape 116 : le JOURNAL a trois onglets (histoire, fiches des ennemis vaincus avec un conseil, bilan de la campagne) ; le conseil est aussi dans la fenêtre F1 ; les grandes fenêtres de la base sont opaques. |
| 2026-12-26 | Étape 117 : fenêtre ESSAIS (TEST) à la base et boutons d'essai dans le menu pause des missions, pour voir chaque nouveauté en un clic. |
| 2026-12-26 | Étape 118 : voile de l'Ashrak, pris sur lui après sa défaite ; un soldat devient invisible 2 tours, une fois par mission. |
| 2026-12-26 | Étape 119 : prêtre goa'uld, dont le Nish'ta retourne un soldat contre les siens ; on le libère au contact, au zat ou en abattant le prêtre. |
| 2026-12-26 | Étape 120 : munitions perforantes et à fragmentation, antidote au Nish'ta, doublure isolante et trousse de secours, portés à la place d'une grenade. |
| 2026-12-27 | Étape 121 : une explosion assez forte ouvre les murs, les portes et les fenêtres ; charge de C4 à l'armurerie. |
| 2026-12-27 | **Étape 122** : une expédition prise dans une embuscade se joue. Deux soldats dissimulés, loin de la porte, avec l'équipement emporté ; ou bien TOUT ABANDONNER (récompense perdue, un blessé). Difficulté mesurée avec le robot (une embuscade sur deux gagnée par deux débutants). |
| 2026-12-27 | Étape 123 : Site Alpha, une base de repli à fonder ; une base perdue peut être reprise au lieu de terminer la campagne |
| 2026-12-27 | Étape 124 : grenade incendiaire, qui barre un passage pendant deux tours et brûle ceux qui y restent |
| 2026-12-27 | Étape 125 (décidée seul, session autonome) : nouvelle mission Exploration (1 sur 10, à la place d'une élimination). Trois dalles des Anciens, deux à déchiffrer ; l'Archéologue va deux fois plus vite. Par dalle : 15 000 $ et 2 jours de travail offerts au laboratoire. |
| 2026-12-27 | Étape 126 (décidée seul, session autonome) : SG-1 à SG-4, à enregistrer et à rappeler dans la préparation de l'équipe ; nom dans le rapport et l'historique, palmarès par équipe ; pas de bonus de combat. |
| 2026-12-27 | Formats d'écran (étape 127) : le cadre de l'interface tient entier dans l'écran quel que soit son format ; inchangé en 16:9 |
| 2026-12-27 | Journal du combat (étape 128) : chaque tir avec ses noms, sa chance et son résultat, un titre par tour, 160 lignes |
| 2026-12-27 | Réplicateurs dans la base (étape 129) : au deuxième monde abandonné, l'essaim passe notre porte ; repoussé, il est détruit en entier |
| 2026-12-27 | Points de passage (étape 130) : le joueur choisit le trajet, case par case, avec le coût et les avertissements à jour |
| 2026-12-27 | Dégâts prévus (étape 131) : segments qui clignotent sur la barre de vie, MORTEL ou peut suffire dans le panneau de visée |
| 2026-12-27 | Étape 132 : quatre armes de plus à l'armurerie, chacune avec sa façon de jouer (P90 léger, fusil de précision à un tir par tour et 30 cases, fusil à pompe, mitrailleuse qui use les armures), et leurs versions au naquadah à l'atelier. Équilibrées en faisant jouer les mêmes missions à un robot : le P90 et le fusil à pompe, trop faibles, ont été renforcés |
| 2026-12-27 | Étape 133 : au survol d'une case, la chance de toucher chaque ennemi visible de là-bas s'affiche au-dessus de lui, en jaune s'il serait pris de flanc, en gris si le soldat n'aurait plus de quoi tirer |
| 2026-12-27 | Étape 134 : les vignettes de l'escouade montrent la vie, les points d'action, les munitions et l'état de chaque soldat |
| 2026-12-27 | Étape 135 : en mission, les soldats commentent ce qui arrive à côté de leur vignette ; trois façons de parler, réglage dans les options |
| 2026-12-27 | Étape 136 : ordres de groupe, déplacer toute l'escouade d'un clic tant qu'aucun ennemi n'est en vue, et mettre tout le monde en vigilance |
| 2026-12-27 | Étape 137 : tireur d'élite, un garde du site qui vise un soldat pendant un tour (trait rouge) et tire au suivant si le soldat est toujours en vue |
| 2026-12-27 | Étape 138 : interception d'un al'kesh par des F-302 (combat en cinq passes, manœuvres au choix), recherche et fabrication du F-302, épave à fouiller sur une nouvelle carte |
| 2026-12-27 | Étape 139 : sommation. Un soldat peut demander à un ennemi en mauvaise posture de se rendre (touche 0). |
| 2026-12-27 | Étape 140 : appui aérien. Un F-302 prêt au hangar peut mitrailler une bande de 12 × 3 cases, une fois par mission (touche B). |
| 2026-12-27 | Étape 141 : salles voisines. Une salle à côté de celle qui lui est utile travaille 10 % plus vite ; deux générateurs voisins donnent plus d'énergie. |
| 2026-12-27 | Étape 142 : le vortex de la porte emporte tout personnage qui se tient dans les 3 × 3 cases devant l'anneau quand elle s'ouvre, que ce soit nous ou l'ennemi qui compose l'adresse. |
| 2026-12-27 | Étape 143 : mine de naquadah, pyramide à degrés et forteresse goa'uld dans 40 % des missions où l'ennemi tient le terrain ; la sonde annonce le lieu, les soldats le commentent en approchant |
| 2026-12-27 | Étape 144 : six décorations américaines, comme les médailles de XCOM : Enemy Within ; deux par mission au plus, trois par soldat, le commandant choisit l'effet parmi deux |
| 2026-12-27 | Étape 145 : le Trust, une organisation humaine qui vole la base tous les 22 à 30 jours ; une enquête donne l'adresse de ses bases, trois missions suffisent à le faire disparaître |
| 2026-12-27 | Étape 146 : une partie des maisons a un étage, avec des fenêtres, une trappe et un vrai toit ; la maison s'ouvre à l'étage du soldat choisi, Alt gauche montre l'autre |
| 2026-12-27 | Étape 147 : l'avant-poste des Anciens. Quatre dalles lues donnent son adresse pendant 14 jours ; l'E2PZ rapporté alimente la base (énergie, vitesse) ou le fauteuil (invasion ralentie, al'kesh abattus) |
| 2026-12-27 | Étape 148 : au centre d'entraînement, un soldat oublie ses compétences et les choisit à nouveau (20 000 $, 5 jours de repos) ; la liste du personnel se trie par arrivée, grade, classe ou état |
| 2026-12-27 | Étape 149 : habitants cachés dans les villages et mineurs captifs dans les mines, à qui parler (touche 0). Ils soignent, montrent l'ennemi, donnent une adresse ou des matériaux ; nos explosions peuvent les tuer. |
| 2026-12-27 | Étape 150 : les mondes que l'on sauve signent un traité (six au plus) et apportent chaque mois du naquadah, du trinium, des soins, des recherches ou un ralentissement de l'invasion ; l'ennemi s'en prend à eux de préférence : les défendre double leur apport, les abandonner rompt le traité |
| 2026-12-27 | Étape 151 : une explosion, une fumée ou un feu restent à leur étage ; le planeur et le F-302 touchent les toits plats ; les villageois sous un toit sont à l'abri du ciel |
| 2026-12-27 | Étape 152 : au survol, une bulle explique chaque bouton, son coût et pourquoi il est grisé, décrit un soldat depuis sa vignette, et annonce le prochain bilan |
| 2026-12-27 | Étape 153 : une rangée d'icônes montre tous les ennemis vus et la chance de toucher de chacun, un clic les vise, et des flèches indiquent ceux qui sont hors de l'image |
| 2026-12-27 | Étape 154 : mission d'escorte. Un émissaire allié est conduit jusqu'à des anneaux de transport ; points d'alliance ou traité en récompense. |
| 2026-12-27 | Étape 155 : mission libre depuis le menu principal, avec exercice du jour ; rien n'est sauvegardé. |
| 2026-12-27 | Étape 156 : distinctions à la fin des missions, précision et dégâts sur la fiche des soldats. |
| 2026-12-27 | Étape 157 : objectif du mois (demandes du Conseil de XCOM), prime annoncée d'avance, sans pénalité ; bilan mensuel resserré |
| 2026-12-27 | Étape 158 : textes trop longs corrigés dans les fenêtres de la base, test permanent TextFitPlayModeTests |
| 2026-12-27 | Étape 159 : comparaison avec l'équipement porté dans la préparation de l'équipe |
| 2026-12-27 | Étape 160 : tableau d'honneur dans le menu principal, une ligne par campagne terminée, avec son bilan complet |
| 2026-12-27 | Étape 161 : neuf nouvelles décisions du commandant, dont six parlent d'un soldat précis |
| 2026-12-27 | Étape 162 : au palier 2 de la Tok'ra, un soldat volontaire peut accueillir un symbiote |
| 2026-12-27 | Étape 163 : tenue d'éclaireur (rapide, discrète), armure d'assaut (épaisse, lente, une grenade de plus) et lance-roquettes ; MEILLEUR ÉQUIPEMENT ne touche pas à ces tenues |
| 2026-12-27 | Étape 164 : le Prométhée, grand projet de fin de campagne ; il raccourcit les expéditions, coupe les renforts des vaisseaux abordés et peut repousser la flotte d'invasion |
| 2026-12-27 | Étape 165 : la mission finale reçoit l'aide des alliés gagnés pendant la campagne (Tok'ra, Jaffas libres, Asgard, mondes alliés, Prométhée) ; contrôle des textes étendu aux menus et à la mission. |
| 2026-12-27 | Étape 166 : chaque soldat a une biographie et un parcours daté, écrit tout seul, lisible depuis sa fiche et depuis le mémorial. |
| 2026-12-27 | Étape 167 : un ennemi important peut laisser un butin (minerais, plans ou objet de valeur), ramassé en passant à côté, perdu après trois tours. |
| 2026-12-27 | Étape 168 : la porte écrit le type de mission de chaque monde et ce que la mission rapporte |
| 2026-12-27 | Étape 169 : la préparation de l'équipe dit ce qui manque pour cette mission |
| 2026-12-27 | Étape 170 : cinq décisions où l'on nous demande des armes prises à l'ennemi |
| 2026-12-27 | Étape 171 : quatre pistes de plus, avec exploration, capture, escorte et vaisseau à la dérive |
| 2026-12-27 | Étape 172 : une ligne résume le tour ennemi quand on reprend la main ; les annonces de notre tour s'effacent seules ; test permanent de la fenêtre des sauvegardes |
| 2026-12-27 | Étape 173 : la case survolée et la vignette préviennent quand un ennemi repéré peut tirer sur le soldat sans couverture ; ligne de l'expédition en cours raccourcie |
| 2026-12-27 | Étape 174 : deux corrections demandées par le Game Director (ÉVEILLER caché par RÉENTRAÎNER ; al'kesh impossible à intercepter après coup) ; un test cherche maintenant les boutons superposés dans toutes les fenêtres |
