# Guide de validation : étapes 47 et suivantes

Ces étapes ont été faites pendant les sessions autonomes des 25, 26 et 27 décembre 2026. Ce guide sert à les essayer dans l'ordre le plus rapide et à noter ce qui est à changer. Les règles complètes sont dans [GameDesign.md](GameDesign.md).

Cochez une case en remplaçant `[ ]` par `[x]`, ou envoyez simplement les numéros à revoir.

## Par où commencer : trois séances d'essai

Le tableau plus bas est complet, donc long. Ces trois séances suffisent pour juger l'essentiel ; le reste peut attendre.

1. **Le combat (environ 30 minutes).** Menu principal, SIMULATION, Décor « Village », LANCER. À regarder :
   - vos deux demandes : les murs et les arbres s'effacent devant la caméra, et les soldats montent à l'étage par l'échelle (étapes 77 et 78) ;
   - l'approche discrète et l'embuscade du premier tir (79) ;
   - les aides à la décision : chances de tir et « À DÉCOUVERT » sur la case survolée (133, 173), dégâts prévus (131), bilan du tour ennemi (172).
2. **La base (environ 45 minutes).** NOUVELLE CAMPAGNE, puis un ou deux mois de jeu normal. À regarder : la liste À FAIRE (95), la porte qui annonce la récompense (168),
   les conseils avant le départ (169), les décisions du commandant (161, 170), les alliances (83), l'atelier et la comparaison de l'équipement (159).
3. **Les grands moments (avec la fenêtre ESSAIS).** Ha'tak en orbite (84), attaque de la base (56), puis les chapitres de l'histoire jusqu'au dernier assaut (165)
   et le BILAN COMPLET (111).

Pour chaque point, une réponse courte suffit : « garder », « retirer », ou ce qui est à changer, avec le numéro de l'étape.

## Avant de commencer

- **Pour jouer une vraie partie** : ouvrir `Assets/Scenes/MainMenu/MainMenu.unity`, puis Lecture. Une partie lancée depuis la scène `Base` n'est pas sauvegardée.
- **Pour jouer une seule mission sans campagne** : ouvrir `Assets/Scenes/CombatTest/CombatTest.unity`, sélectionner l'objet qui porte le composant `MissionMapBuilder`, choisir « Off Campaign Mission » dans l'Inspector, puis Lecture.
- **Pour faire arriver un événement plus tôt** : la fenêtre ESSAIS ci-dessous. Sinon, sélectionner `Assets/Data/Campaign/CampaignSettings.asset` et changer la valeur indiquée ci-dessous. Il faut ensuite commencer une **nouvelle** campagne.
- **Après l'essai, remettre la valeur d'origine.** Elles sont toutes dans le tableau en bas de page.

## Le plus rapide : la fenêtre ESSAIS (étape 117)

Dans une partie (nouvelle campagne, ou scène `Base` lancée seule), le bouton violet **ESSAIS (TEST)**, en bas à gauche de la base, remplace presque tous les réglages à changer à la main.

- **Colonne PROCHAINE MISSION** : chaque clic passe au choix suivant. Ensuite, COMPOSER LA PORTE, choisir une adresse ordinaire, et partir. Les choix servent une seule fois. Une option impossible pour ce type de mission est ignorée.
- **Les autres colonnes** agissent tout de suite.
- **En mission, menu pause (Échap)** : quatre boutons violets pour gagner, perdre, ne laisser qu'un ennemi, ou remettre l'équipe à neuf.

| Étape | Boutons | À regarder ensuite |
|---|---|---|
| **49** Défense d'un village | Village à défendre | la nouvelle, puis l'adresse en haut de la fenêtre de la porte |
| **105** Évacuation | Village à évacuer | passer à côté des villageois |
| **112** Infiltré | Type : Évacuation + Goa'uld infiltré | l'un des villageois se démasque |
| **84** Ha'tak | Ha'tak en orbite | l'intérieur du vaisseau |
| **85** Réplicateurs | Monde des Réplicateurs | l'essaim et la Mère |
| **89** Ashrak | Ashrak, ou Ashrak à nos trousses | l'assassin invisible, après le premier coup de feu |
| **56**, **72** Attaque de la base | Attaque de la base | le choix des défenseurs |
| **93** Conditions | Condition | une ligne bleue sous l'objectif |
| **94**, **97**, **99**, **103** | Canon, Anneaux, Planeur, Guetteur | tous à la fois dans une mission d'élimination |
| **58** Comptoir | Ouvrir le comptoir | bouton COMPTOIR |
| **63** Soldat capturé | Faire capturer un soldat | son adresse dans la fenêtre de la porte |
| **64** Binôme | Former un binôme | fiche des deux soldats |
| **65**, **67**, **74**, **107** | Décision, Opération ennemie, Piste, Percée | la nouvelle qui s'ouvre |
| **80** Interrogatoire | construire un poste de sécurité, puis Un prisonnier à interroger | ce qu'il révèle |
| **86** Fatigue | Épuiser l'équipe | préparation de l'équipe, bouton RELEVER LES FATIGUÉS |
| **88** Répit | en mission : PERDRE (TEST) | le rapport de mission |
| **90**, **100** Objets et pièces d'armes | Objets : 3 de chaque | préparation de l'équipe |
| **91** Gène des Anciens | Toutes les recherches, puis Tous porteurs du gène | fiche d'un soldat, puis le pouvoir en mission (touche F) |
| **96** Séquelles | Donner une séquelle | fiche du soldat |
| **106** M.A.L.P. | M.A.L.P. armé, avec une place libre dans l'équipe | il part avec l'équipe |
| **108** Spécialiste | +1 spécialiste civil | fiche d'une salle |
| **114** Tactique | Un grade de plus pour tous, +10 points de tactique | fiche d'un soldat, cases vertes (centre d'entraînement construit) |
| **115** Sarcophage | Blesser un soldat, puis Sarcophage chargé | fiche du blessé |
| **116** Fiches d'ennemis | Toutes les fiches d'ennemis | JOURNAL, onglet ENNEMIS |
| **118** Voile de l'Ashrak | Objets : 3 de chaque | l'équiper à la place d'une grenade, touche 5 en mission |
| **119** Prêtre goa'uld | Prêtre goa'uld (Nish'ta) | se laisser voir par le garde violet |
| **120** Trousse de secours et accessoires | Objets : 3 de chaque | équiper un soldat à la place de sa grenade, puis touche 5 près d'un blessé |
| **121** Ouvrir un mur | Objets : 3 de chaque | équiper une charge de C4, viser une case contre un mur, à 4 cases ou moins |
| **122** Embuscade d'expédition | Embuscade d'expédition | lire la nouvelle EMBUSCADE, puis COMBATTRE ou TOUT ABANDONNER |
| **123** Site Alpha, base perdue | Base perdue (Site Alpha) | lire la nouvelle, choisir l'équipe, REPRENDRE LA BASE |
| **124** Grenade incendiaire | Objets : 3 de chaque | équiper une grenade incendiaire, viser un groupe ennemi ou une porte (touche 5) |
| **125** Exploration | Prochaine mission : Exploration | amener l'Archéologue à côté d'une dalle, touche 0 ; deux dalles sur trois, puis rentrer |
| **126** Équipes SG | (aucun) | PRÉPARATION DE L'ÉQUIPE, bouton ÉQUIPES SG : ENREGISTRER puis APPELER |
| **127** Formats d'écran | (aucun) | fenêtre Game de Unity, menu du format : 16:10 puis 21:9 |
| **128** Journal du combat | (aucun) | en mission, touche J |
| **129** Réplicateurs dans la base | « Réplicateurs dans la base » | choisir l'équipe et défendre |
| **130** Points de passage | (aucun) | en mission, Maj + clic droit sur une case, puis clic droit sur la destination |
| **131** Dégâts prévus | (aucun) | viser un ennemi en armure |
| **132** Une arme par rôle | « Armes, armures : 2 de chaque » (Ressources) | ou les acheter à l'armurerie |
| **133** Chances de tir au survol | (aucun) | survoler une case d'où l'on voit un ennemi |
| **134** Vignettes complètes | (aucun) | tirer, passer en vigilance, et regarder la colonne de gauche |
| **135** Répliques des soldats | (aucun) | attendre trois secondes au début de la mission, puis se battre : les phrases sont à droite des vignettes |
| **136** Ordres de groupe | (aucun) | G puis clic droit au début de la mission ; V deux fois pour la vigilance |
| **137** Tireur d'élite | Sur un toit : tireur d'élite | rester en vue un tour : trait rouge et VISÉ ; survoler une case cachée : HORS DE VUE DU TIREUR |
| **138** Interception | « Al'kesh, et deux F-302 prêts » (Soldats) | choisir INTERCEPTER ; abattu, son épave est proposée par la porte |
| **139** Sommation | (aucun) | blesser un Jaffa à la moitié de sa vie, s'approcher à 8 cases, en vue, puis touche 0 |
| **140** Appui d'un F-302 | « Al'kesh, et deux F-302 prêts » (Soldats) | LAISSER PASSER, partir en mission, puis B avec un ennemi en vue |
| **141** Salles voisines | +500 000 $, puis « Finir ce qui est en cours » après avoir creusé (Ressources) | étage 2 : creuser à droite du super-ordinateur, puis poser un laboratoire |
| **142** Vortex de la porte | mission « Défense de la base » (colonne des missions) | laisser un soldat devant la porte quand les chevrons s'allument, puis FIN DE TOUR |
| **143** Trois nouveaux lieux | bouton « Décor » (colonne des missions) | choisir mine de naquadah, pyramide ou forteresse, puis partir |
| **144** Décorations | « Une décoration à remettre » (Soldats) | choisir un effet, puis ouvrir la fiche du soldat |
| **145** Le Trust | « Le Trust : étape suivante » (Événements) | premier clic : un vol ; clics suivants : une cellule, puis le quartier général |
| **146** Maisons à étage | décor « Village » (mission personnalisée) | toutes les maisons possibles ont un étage |
| **147** L'avant-poste des Anciens | « Avant-poste des Anciens » (Ressources) | premier clic : l'adresse ; second clic : l'E2PZ et son choix |
| **149** Les habitants | décor « village » ou « mine de naquadah » (mission personnalisée) | entrer dans les maisons, puis touche 0 à côté d'un habitant |
| **150** Les mondes alliés | « Village à défendre » (Événements) ; bouton « +1 TRAITÉ (TEST) » dans ALLIANCES > MONDES ALLIÉS | la liste des traités s'allonge, puis les alliances sont scellées |
| **154** Escorte | « Type : Escorte » (colonne mission) | la prochaine mission ordinaire est une escorte |

Les réglages à la main, plus bas, restent utiles pour voir un événement arriver au fil d'une vraie campagne.

## 1. Une campagne normale, sans rien régler (environ une heure)

- [ ] **52** Choix de la difficulté : Recrue, Vétéran, Commandant ou Légende.
- [ ] **48** Histoire : nouvelle d'ouverture, chapitre 1 à l'adresse G6S-204, jauge d'invasion en haut de l'écran.
- [ ] **60** Conseils : une carte explique chaque nouveauté la première fois. On les relit dans OPTIONS > AIDE.
- [ ] **51** Sonde : bouton dans la fenêtre de la porte, 20 000 $, annonce les ennemis de la mission.
- [ ] **53** Composition de la porte au départ. Un clic ou Espace la passe.
- [ ] **54** Sons : armes, pas, porte, interface. **À écouter vraiment** : les niveaux ont été mesurés, jamais écoutés.
- [ ] **71** Caches ennemies : deux coffres, orange (naquadah) et bleu (trinium), à prendre avant leur évacuation.
- [ ] **66** Moral : un personnage qui voit tomber un des siens peut être « secoué ».
- [ ] **55** Sauvegarde en plein combat : F5 puis F9 pendant votre tour.
- [ ] **59** Expéditions, à partir du jour 6 : deux soldats partent quelques jours.
- [ ] **65** Décisions du commandant : la première entre les jours 8 et 12.
- [ ] **47** Atelier : construire la salle, puis fabriquer un objet.
- [ ] **75** Chacun son poste : la fiche du super-ordinateur montre le bonus de vos Scientifiques et Archéologues.
- [ ] **61** Surnoms, mémorial et historique : fenêtre PERSONNEL, onglet HISTORIQUE.
- [ ] **62** Touches modifiables : OPTIONS > COMMANDES, clic sur une touche.

## 2. Missions à lancer directement (scène CombatTest)

| Étape | « Off Campaign Mission » | À regarder |
|---|---|---|
| **49** | Défense | le générateur du village, les vagues d'ennemis, la réparation, le bouclier qui se lève |
| **56**, **72** | Défense de la base | les chevrons qui annoncent une vague, les quatre gardes, l'iris à fermer depuis la console (touche 0) |
| **76** | Sabotage | deux grenades détruisent le générateur ; le panneau de la grenade l'annonce |
| **76** | Sauvetage | une fois libéré, le prisonnier n'est visé que s'il est seul en vue |
| **69** | Sabotage ou Sauvetage | les conteneurs de naquadah (bouclier orange) qui sautent à la grenade |
| **73**, **78** | Élimination, plusieurs fois jusqu'à tomber sur une forêt | les feuillages s'effacent devant vos soldats et les cases accessibles ; Alt gauche les garde affichés |
| **77** | Mission dans un village ou un avant-poste | monter sur un toit plat par l'échelle (clic droit sur l'échelle, ou sur le toit), redescendre |
| **79** | Élimination, de jour | « APPROCHE DISCRÈTE » sous le tour, yeux rouges sur les cases surveillées ; mettre trois soldats en vigilance, puis tirer avec le dernier : embuscade |
| **80** | Élimination, « Off Campaign Threat » à 2 ou plus | assommer un ennemi (zat'nik'tel, grenade étourdissante), placer un soldat à côté, touche 0 : CAPTURER L'ENNEMI |
| **81** | Capture | repère « CIBLE », tours restants ; blesser le chef jusqu'à 2 PV ou l'assommer, puis touche 0 à côté de lui : CAPTURER L'ENNEMI. Laisser passer les tours : il part par les anneaux |
| **82** | Élimination | touche X, ou bouton au-dessus du panneau du soldat : prendre l'arme de poing (gratuit), tirer, revenir à l'arme principale. À la base : préparation de l'équipe, ligne « Seconde arme » |
| **84** | Celle de votre choix, et « Off Campaign Description » : `Vaisseau goa'uld en orbite.` | l'intérieur du vaisseau : soute de la porte, coursives, salle du trône ; avancer porte par porte. Remettre la description vide ensuite |
| **85** | Élimination ou Sabotage, et « Off Campaign Description » : `Forêt tempérée. Réplicateurs.` (ou `Vaisseau goa'uld à la dérive. Réplicateurs à bord.`) | passer à l'arme de poing (X) avec un Jaffa ; enchaîner les tirs sur les petits ; trouver et détruire la Mère. Remettre la description vide ensuite |
| **87** | Celle de votre choix, « Off Campaign Description » vide | touche 1 (TIRER), puis clic sur un fût rouge ou un conteneur éclairé : la zone de l'explosion et ses victimes s'affichent ; second clic pour tirer |
| **89** | N'importe laquelle sauf Défense, « Off Campaign Ashrak » coché, « Off Campaign Threat » 4 | au premier coup de feu, un bandeau annonce l'Ashrak ; grouper l'équipe et la mettre en vigilance : il apparaît à 4 cases, ou après avoir frappé. Décocher la case ensuite |
| **90** | Depuis la base : préparation de l'équipe, Objet d'un soldat : « Grenade fumigène » (2 en stock dans une nouvelle partie, sinon 4 000 $ l'unité), « Balise de détection » (8 000 $) | touche 5 puis clic : la fumée apparaît sans donner l'alerte, son nombre de tours s'affiche au-dessus, et viser un ennemi dedans montre « Fumée −20 ». La balise montre les ennemis derrière les murs |
| **91** | N'importe laquelle, « Off Campaign Ancients » coché | les trois premiers soldats ont chacun un pouvoir (bouton bleu, touche F) : Onde de force sur un ennemi à 10 cases, Bouclier et Guérison sur soi ou un allié. Décocher la case ensuite |
| **93** | N'importe laquelle, « Off Campaign Condition » + une description qui va avec : « Désert » → Tempête de sable, « Toundra glacée » → Blizzard, « Forêt » → Pluie ou Brouillard | une ligne bleue sous l'objectif donne la condition et son effet ; le temps change (sable, neige, pluie et son bruit, brume). Remettre sur « None » ensuite |
| **94** | N'importe laquelle sauf Défense, « Off Campaign Cannons » : 1 ; un Scientifique dans l'équipe | un canon doré à cristal rouge près du site. Scientifique à 8 cases ou moins, en vue : touche 0, « PIRATER LE CANON (65 %) », toujours réussi au contact ; un autre soldat au contact : « SABOTER LE CANON ». Piraté, son cristal est bleu et il tire à la fin de votre tour. Remettre 0 ensuite |
| **83** | À la base, bouton ALLIANCES, puis une mission de campagne | bouton violet « +5 POINTS (TEST) » sous chaque peuple : l'annonce du palier. À 10 points chez les Tok'ra et les Jaffas libres, partir en mission : un guerrier jaffa en plus dans l'équipe, et des silhouettes grises à l'emplacement des gardes du site. À 18 points chez les Asgard : laisser un soldat à terre jusqu'au bout du compte à rebours |
| **78** | La même, soldat dans un bâtiment | tourner la caméra : les murs de votre côté s'abaissent, les autres se relèvent |
| **97** | N'importe laquelle sauf Défense, « Off Campaign Rings » coché | deux cercles dorés au sol, avec le mot ANNEAUX. Poster un soldat sur l'un, un second à côté de lui, touche 0 : les deux changent de plateforme, avec tout ennemi qui se trouve sur l'autre. Il faut ensuite deux tours avant de recommencer. Décocher ensuite |
| **105** Évacuation d'un village | Répondre à un appel à l'aide de type rafle : passer à côté d'un villageois | il court vers la porte, le compte « Sauvés » augmente, aucun point dépensé |
| **106** M.A.L.P. armé | Le construire à l'atelier, laisser une place libre dans l'équipe, partir en mission | il est à la fin de la liste de l'équipe ; un soldat placé juste derrière lui a un demi-bouclier |
| **109** Derniers ennemis | mission d'élimination, 3 ennemis ou moins en vie, s'éloigner et se cacher 2 tours | bandeau DERNIERS ENNEMIS, puis ils arrivent |
| **110** Caméra d'action | Options, CAMÉRA, « Caméra d'action » : Toujours ; tirer | vue derrière l'épaule du tireur, puis retour ; un clic la passe |
| **112** Goa'uld parmi les villageois | évacuation au niveau de menace 3 ou plus : approcher les villageois, puis refaire avec un Jaffa ou une balise | l'un d'eux peut se démasquer et attaquer ; le Jaffa ou la balise l'affiche en rouge « SYMBIOTE ! » avant |
| **114** Faits d'armes | éliminer un ennemi de flanc, en embuscade, d'en haut, en réaction ou au contact | texte doré « PRISE DE FLANC +1 » ; le même ne revient pas dans la mission ; le rapport en fait la liste |
| **118** Voile de l'Ashrak | vaincre un Ashrak et sécuriser la zone, ou le capturer (pour le voir vite : fenêtre ESSAIS, « Objets : 3 de chaque ») ; l'équiper à la place d'une grenade, puis touche 5 en mission | silhouette bleutée, « VOILÉ · 2 tours » ; les ennemis à plus de 4 cases ne le voient plus ; son premier tir affiche « Embuscade », puis le voile s'éteint |
| **119** Prêtre goa'uld | mission de menace 4 ou plus (pour le voir vite : fenêtre ESSAIS, « Prêtre goa'uld (Nish'ta) ») ; se laisser voir par le garde violet | « Nish'ta sur Bravo (80 %) » ; le soldat n'est plus sélectionnable, étiquette « SOUS NISH'TA » ; il tire sur les siens au tour ennemi suivant ; touche 0 à côté de lui pour le libérer |
| **120** Trousse de secours et accessoires | armurerie : acheter une trousse de secours (6 000 $), ou fenêtre ESSAIS, « Objets : 3 de chaque » ; équiper un soldat, puis touche 5 à côté d'un blessé | bouton « TROUSSE ×1 (5) Bravo », « +4 PV » au-dessus de Bravo ; pour un accessoire (munitions perforantes, antidote…), la fiche F1 montre son nom et son effet |
| **121** Ouvrir un mur | équiper une charge de C4 (armurerie, 8 000 $, ou fenêtre ESSAIS, « Objets : 3 de chaque ») ; carte avec des bâtiments ; touche 5, viser une case contre un mur, à 4 cases ou moins | « Brèche dans le bâtiment : 3 m » avant le lancer ; le mur disparaît, on passe et on tire au travers |
| **122** Embuscade d'une expédition | fenêtre ESSAIS, colonne des soldats, « Embuscade d'expédition » ; lire la nouvelle EMBUSCADE, cliquer COMBATTRE ; poser les deux soldats, avancer vers la porte, ouvrir au DHD (touche 0) et partir | deux soldats seulement, loin de la porte et dissimulés ; ouvrir la porte alerte tous les ennemis, puis un renfort arrive derrière l'équipe ; un seul soldat rentré suffit pour la récompense, annoncée dans la nouvelle suivante |
| **122** Abandonner une expédition | même bouton, mais cliquer TOUT ABANDONNER | les deux soldats rentrent sans rien, l'un d'eux est à l'infirmerie |
| **123** Reprendre la base | fenêtre ESSAIS, colonne ÉVÉNEMENTS, « Base perdue (Site Alpha) » ; lire la nouvelle, choisir l'équipe, partir | le bouton du bas devient REPRENDRE LA BASE ; combat dans notre base, l'équipe sort de la porte sans être vue ; victoire : la partie continue, réparations 150 000 $ |
| **124** Grenade incendiaire | équiper une grenade incendiaire (armurerie, 7 000 $, ou fenêtre ESSAIS, « Objets : 3 de chaque ») ; touche 5, viser un groupe ennemi ou un passage étroit | « Puis feu 2 tours : 2 par tour, armure ignorée » pendant la visée ; « FEU · 2 tours » au-dessus des flammes ; les cases en feu ne sont plus accessibles ; les ennemis en sortent à leur tour, « FEU −2 » au-dessus d'eux |
| **125** Exploration | fenêtre ESSAIS, mission « Exploration », puis partir ; amener l'Archéologue à côté d'une dalle, touche 0 ; recommencer avec un autre soldat | un repère bleu « DALLE » sur chacune des trois ; une action pour l'Archéologue, deux pour les autres (« DALLE 1/2 ») ; après deux dalles, l'objectif demande de rentrer ; le rapport annonce la prime et les jours d'avance au laboratoire |
| **126** Équipes SG | PRÉPARATION DE L'ÉQUIPE, ÉQUIPES SG ; ENREGISTRER sur SG-2 avec quelques soldats, en choisir d'autres, puis APPELER SG-2 ; faire une mission | les soldats de SG-2 reviennent dans les emplacements ; « SG-2 » devant leur nom, dans le titre du rapport et dans l'HISTORIQUE ; le palmarès de l'équipe augmente |
| **127** Formats d'écran | fenêtre Game de Unity : choisir 16:10, puis 21:9 (menu « Free Aspect ») ; ouvrir la base, la préparation et une mission | aucun panneau coupé, aucun bouton l'un sur l'autre |
| **128** Journal du combat | en mission, tirer, finir le tour, puis J (ou JOURNAL à gauche de MENU) | un titre par tour, chaque tir avec les deux noms, la chance et le résultat ; J ou Échap ferme ; la fenêtre se ferme à la fin de la mission |
| **129** Réplicateurs dans la base | ESSAIS, ÉVÉNEMENTS, « Réplicateurs dans la base » ; choisir l'équipe et défendre | la nouvelle parle des Réplicateurs ; ils passent la porte sans grenade assommante, la Mère vient en dernier ; après la victoire, « L'essaim entier est détruit » dans le rapport |
| **130** Points de passage | en mission, tenir Maj et faire un clic droit sur une case, déplacer la souris, puis clic droit seul | un petit repère sur le point, la zone repart de lui ; le soldat passe par le point ; Échap annule sans ouvrir le menu |
| **131** Dégâts prévus | viser un ennemi en armure, puis viser avec une grenade | des segments jaunes clignotent sur sa barre de vie ; le panneau dit « peut suffire », « MORTEL » ou « arrêtés, sauf critique » ; la perte annoncée est celle du tir (hors critique) |
| **132** Une arme par rôle | ESSAIS, « Armes, armures : 2 de chaque » ; donner un fusil de précision et un P90 à deux Soldats, partir en mission | le porteur du P90 va une case plus loin ; le fusil de précision vise jusqu'à 30 cases ce que l'escouade voit, un tir prend les 2 points ; après un déplacement, TIRER est grisé mais X prend le pistolet |
| **133** Chances de tir au survol | survoler des cases d'où l'on voit un ennemi, dans la zone bleue puis la zone jaune | un pourcentage au-dessus de l'ennemi, gris dans la zone jaune ; « flanc » en jaune quand sa couverture ne le protège plus ; après le déplacement, le panneau de visée donne le même chiffre |
| **134** Vignettes complètes | jouer un tour : tirer avec l'un, mettre l'autre en vigilance, recharger le troisième | chaque vignette de gauche suit son soldat : carrés dorés (points d'action), munitions, vie, et VIGILANCE à la place du nom |
| **135** Répliques des soldats | jouer deux ou trois tours, se faire repérer, éliminer un ennemi | une phrase apparaît à droite de la vignette du soldat qui parle, jamais deux à la fois ; OPTIONS, onglet JEU, « Répliques des soldats » les coupe |
| **136** Ordres de groupe | au début d'une mission, appuyer sur G, survoler le terrain, puis clic droit ; ensuite V deux fois | un repère par soldat (bleu ou jaune), tous avancent l'un après l'autre, puis tous sont en vigilance ; dès qu'un ennemi est en vue, GROUPE devient gris |
| **137** Tireur d'élite | mission d'essai avec ESSAIS > Sur un toit : tireur d'élite ; se laisser voir, finir le tour, puis survoler des cases avec le soldat visé | trait rouge et VISÉ sur un soldat ; le texte près de la souris dit si la case est hors de sa vue ; resté en vue, le soldat subit le tir au début du tour ennemi | 
| **139** Sommation | Blesser un Jaffa à la moitié de ses points de vie ou moins, puis se placer à 8 cases ou moins de lui, en vue. Appuyer sur 0. | « SE RENDRE ? 25 % » au-dessus de lui (45 % pour un soldat jaffa, 20 de plus s'il est isolé) et le bouton SOMMER L'ENNEMI. Il accepte : « CAPTURÉ ». Il refuse : « REFUSE DE SE RENDRE », et le bouton ne revient plus pour lui. |
| **140** Appui d'un F-302 | À la base, ESSAIS, « Al'kesh, et deux F-302 prêts », puis LAISSER PASSER et partir vers une adresse ordinaire. En mission, appuyer sur B avec un ennemi en vue, viser, cliquer, puis FIN DE TOUR. | Une bande dorée suit la souris et tourne avec B ; un texte compte ceux qui s'y trouvent. En fin de tour, le F-302 passe et mitraille la bande. Le bouton indique ensuite F-302 RENTRÉ, et la liste des chantiers montre l'appareil en révision 6 jours. |
| **142** Vortex : nous ouvrons la porte | Laisser un soldat devant l'anneau et en placer un autre à côté du DHD. Puis dégager la porte et composer (touche 0). | Cases orange devant la porte. Bouton DÉGAGEZ LA PORTE tant que quelqu'un y est, puis COMPOSER LA PORTE ; à l'ouverture, un vortex bleu jaillit et emporte les ennemis qui s'y trouvent. |
| **142** Vortex : l'ennemi ouvre la nôtre | ESSAIS, mission « Défense de la base ». Quand les chevrons s'allument, laisser un soldat devant la porte et finir le tour. | Cases orange, puis « VORTEX ! » sur le bouton FIN DE TOUR au premier appui. Au second, le soldat est perdu. |
| **143** Trois nouveaux lieux | ESSAIS, bouton « Décor » : mine de naquadah, pyramide, puis forteresse. Une mission chaque fois. | Mine : terrasses autour d'un fond en terre, beaucoup de caisses qui explosent. Pyramide : deux étages de pierre et un sanctuaire en haut. Forteresse : enceinte, tours avec échelles, donjon ; une charge de C4 au pied du mur ouvre une brèche. |
| **144** Une décoration | ESSAIS, colonne Soldats : « Une décoration à remettre ». Choisir un effet, puis ouvrir la fiche du soldat. | Fenêtre DÉCORATION avec deux boutons, sans CONTINUER. L'effet choisi est écrit en doré sur la fiche ; la liste du personnel dit « 1 décoration ». |
| **144** Un exploit en mission | Avec un seul soldat, vaincre trois ennemis, ou relever un camarade à terre, puis gagner la mission. | Le rapport de mission nomme la décoration ; la remise s'ouvre au retour à la base. |
| **145** Le Trust à la base | ESSAIS, colonne Événements : « Le Trust : étape suivante ». Choisir ENQUÊTER. Cliquer encore une fois sur le même bouton. | Fenêtre LE TRUST A FRAPPÉ avec deux boutons, puis UNE CELLULE DU TRUST. L'adresse est en tête de la liste de la porte, marquée LE TRUST. |
| **145** Une cellule | Partir vers cette adresse. | Une base d'humains en préfabriqués. Agents, commandos et chef de cellule ; aucun Jaffa, même dans les renforts. |
| **145** Le quartier général | Le bouton d'essai compte la cellule trouvée comme détruite : cliquer jusqu'à lire « Quartier général trouvé », puis partir. | Le directeur a un bouclier bleu. Mission gagnée : LE TRUST EST TOMBÉ au retour. |
| **146** Maisons à étage | ESSAIS, décor « Village » et partir (dans ces missions, toutes les maisons possibles ont un étage). Monter par l'échelle du dehors, ou entrer et monter par la trappe. | La maison s'ouvre à l'étage du soldat choisi : le toit et les murs devant la caméra s'effacent. |
| **146** Alt gauche | Souris sur la maison, soldat près de l'échelle. Maintenir Alt gauche. | L'autre étage s'affiche, et le texte sous la souris le nomme. |
| **147** Les dalles | Réussir une mission d'exploration (ESSAIS, mission personnalisée : type Exploration). | Le rapport dit « Dalles des Anciens déjà lues : 3 sur 4 ». Le même compte est dans CHANTIERS. |
| **147** L'avant-poste | ESSAIS, colonne Ressources : « Avant-poste des Anciens ». Fermer la fenêtre, puis COMPOSER LA PORTE. | Une nouvelle annonce l'adresse et ses 14 jours. Elle est en tête de la liste, marquée AVANT-POSTE DES ANCIENS. Sur place : des ruines sous la neige, un Goa'uld, un officier et deux gardes. |
| **147** L'E2PZ | Gagner la mission, ou cliquer une seconde fois sur le bouton d'essai. | Fenêtre UN E2PZ avec deux boutons. ALIMENTER LA BASE : l'énergie monte de 20 tout de suite. ALIMENTER LE FAUTEUIL : l'invasion recule de 3 crans. |
| **147** Les drones | Après ALIMENTER LE FAUTEUIL : ESSAIS, « Al'kesh, et deux F-302 prêts ». | Nouvelle LES DRONES : al'kesh abattu, et l'adresse de son épave. |
| **148** Tri | PERSONNEL, bouton « TRI : ARRIVÉE » en haut à droite. Cliquer plusieurs fois. | L'ordre change : grade, classe, état, puis arrivée. PRÉPARATION DE L'ÉQUIPE suit le même ordre. |
| **148** Réentraînement | Avec un centre d'entraînement : fiche d'un soldat promu dont toutes les compétences sont choisies. RÉENTRAÎNER, puis CONFIRMER. | 20 000 $ de moins. Toutes ses promotions sont à refaire, l'autre spécialisation est possible, et il est plus fatigué. |
| **149** Les habitants | Partir dans un village (ESSAIS, décor « village »), entrer dans une maison, puis touche 0 à côté de l'habitant | Le repère HABITANT, le texte de son aide, et le compte dans le panneau de l'objectif |
| **149** Avec un Archéologue | Le faire parler à un habitant | Deux aides d'un coup |
| **149** Explosion | Viser avec une grenade la case d'un habitant déjà trouvé | « ATTENTION : 1 habitant serait tué » |
| **149** Fin de mission | Éliminer tous les ennemis sans tuer d'habitant | « Village libéré : 3 habitants nous ont aidés… confiance +2 » dans le rapport |
| **150** Signer | ESSAIS « Village à défendre » ou « Village à évacuer », puis réussir la mission | « Traité signé avec… » dans le rapport, et ce que ce monde apporte |
| **150** Mondes alliés | ALLIANCES, puis MONDES ALLIÉS ; « +1 TRAITÉ (TEST) » plusieurs fois | La liste s'allonge jusqu'à 6, puis les alliances sont scellées (apport doublé) |
| **150** Bilan du mois | Avec des mineurs ou des forgerons, avancer jusqu'au 1er du mois | Ligne verte « Mondes alliés » dans le bilan |
| **150** Allié attaqué | Avec des traités, ESSAIS « Village à défendre » (six fois sur dix, c'est un allié) | La nouvelle prévient que ce monde est notre allié ; dans la liste, ATTAQUÉ en rouge |
| **151** Étages | Décor « village » : une grenade au rez-de-chaussée d'une maison à étage, un soldat à l'étage | Les cases orange ne couvrent que le rez-de-chaussée, l'étage n'est pas touché |
| **151** Toit et F-302 | ESSAIS « Sur un toit : tireur d'élite », avec un F-302 prêt : appui aérien sur lui | La bande dorée passe sur le toit plat, et il est touché |
| **152** Info-bulles en mission | Laisser la souris une demi-seconde sur RECHARGER, chargeur plein, puis sur les boutons voisins | Une bulle dit ce que fait le bouton, son coût et pourquoi il est grisé |
| **152** Vignettes | Souris sur la vignette d'un soldat | Vie, arme, objet et sens de son état, à droite de la vignette |
| **152** Budget | À la base, souris sur la ligne « Budget » | Le prochain bilan : financement, entretien, solde, total |
| **153** Ennemis en vue | En mission, approcher un ennemi, puis changer de soldat avec Tab | Une icône par ennemi au-dessus des boutons ; la chance change avec le soldat ; « caché » ou « loin » s'il ne peut pas l'atteindre |
| **153** Clic sur une icône | Cliquer sur l'icône d'un ennemi | La visée s'ouvre sur lui ; le tir reste à confirmer |
| **153** Flèches | Déplacer la caméra jusqu'à ne plus voir l'ennemi | Une flèche rouge au bord de l'écran montre de quel côté il est |
| **154** Départ d'une escorte | Fenêtre ESSAIS, colonne mission : « Type : Escorte », puis partir en mission | Un cinquième personnage, l'émissaire, a sa vignette ; l'objectif annonce les tours restants ; une plateforme bleue attend au loin |
| **154** Prendre les anneaux | Mener l'émissaire sur la plateforme, puis touche 0 | Il disparaît dans les anneaux ; l'objectif devient « Rentrer par les anneaux, ou par la porte » |
| **154** Porter l'émissaire | S'il est à terre, le porter jusqu'à la plateforme, puis touche 0 | Le porteur et lui partent ensemble, l'objectif est réussi |
| **155** Simulation | Menu principal > SIMULATION, changer quelques lignes avec les flèches, puis LANCER | La mission demandée se charge avec une équipe toute prête |
| **155** Recommencer | Finir la mission (victoire ou défaite), puis RECOMMENCER | La même carte et la même équipe |
| **155** Retour au menu | À la fin de la mission, MENU PRINCIPAL | La fenêtre SIMULATION s'ouvre avec le résultat en jaune ; aucune sauvegarde n'a été ajoutée dans CHARGER |
| **155** Exercice du jour | Cliquer deux fois sur EXERCICE DU JOUR | Les mêmes choix à chaque fois, et la date à droite |
| **156** Fin de mission | Jouer une mission jusqu'au bout (une simulation suffit) | Sous les boutons, jusqu'à quatre noms en jaune avec leurs chiffres |
| **156** Fiche du soldat | Après une mission de campagne, PERSONNEL puis un soldat qui a tiré | Une ligne « Précision : … % sur … tirs — … dégâts » |
| **160** Tableau d'honneur | Finir une campagne (fenêtre ESSAIS, ou une partie perdue), revenir au menu principal, TABLEAU D'HONNEUR, puis cliquer sur la ligne | L'issue, la date, la durée, la difficulté, les morts et le meilleur tireur ; le bilan complet s'ouvre et Échap revient à la liste |
| **161** Décisions personnelles | ESSAIS, « Décision du commandant » plusieurs fois (après une ou deux missions) | Certaines nomment un soldat de la base ; l'effet annoncé avant le choix est bien celui qui arrive (repos, expérience, blessure) |
| **162** Hôte de la Tok'ra | ESSAIS : « +10 points » d'alliance, puis « Décision du commandant » avec un soldat d'au moins 3 missions | « Un corps pour deux » arrive en premier ; après l'accord, la fiche du soldat et la liste du personnel le disent, et il a 2 points de vie de plus en mission |
| **163** Tenues spéciales et lance-roquettes | À la base, ESSAIS (TEST) : donnez-vous du budget et toutes les recherches, puis ATELIER : fabriquez une tenue d'éclaireur et une armure d'assaut. Préparez une équipe, CHANGER en face de « Armure », puis achetez un lance-roquettes en face de « Objet ». Lancez une mission | Sous chaque tenue, la ligne « Différence : » montre en vert ce qui est gagné et en rouge ce qui est perdu. En mission, l'éclaireur a moins de cases rouges autour des gardes que les autres ; le soldat en armure d'assaut a deux roquettes, qui partent tout droit et ouvrent les murs |
| **164** Le Prométhée | À la base, ESSAIS (TEST) : +500 000 $, +30 naquadah et trinium, « Toutes les recherches ». ATELIER : la coque est tout en bas de la liste. Puis ESSAIS, « Prométhée : étape suivante », trois fois, et « Ha'tak en orbite » | Une nouvelle à chaque étape. Les moteurs demandent l'hyperpropulsion d'un ha'tak. Une fois armé, la porte annonce qu'aucun renfort n'arrivera à bord du ha'tak, et c'est vrai pendant la mission |
| **165** Le dernier assaut | À la base, ouvrir ESSAIS et accomplir les chapitres jusqu'au dernier. Lire la nouvelle, ouvrir le JOURNAL, puis COMPOSER LA PORTE et choisir la destination HISTOIRE | La nouvelle « LE DERNIER ASSAUT » liste les cinq alliés, en vert ou en gris avec ce qui manque ; la même liste est dans le JOURNAL ; la porte prévient que la mission termine la campagne |
| **165** Aides en mission | Avec ESSAIS, monter une alliance au palier 2 avant de partir pour la mission finale | L'aide choisie se voit : bouclier de Montu à moitié vide, un groupe en moins, une armure ou une grenade de plus |
| **166** Parcours d'un soldat | À la base : PERSONNEL, FICHE, puis BIOGRAPHIE ET PARCOURS. Jouer une mission et rouvrir la fenêtre | Une biographie à gauche, des lignes datées à droite ; la première mission, une blessure ou une promotion s'ajoutent toutes seules avec le nom de la planète |
| **166** Mémorial | PERSONNEL, onglet HISTORIQUE, bouton PARCOURS à côté d'un soldat tombé ; appuyer sur Échap | Son histoire s'ouvre et finit par « Mort au combat » ; Échap ferme seulement cette fenêtre |
| **167** Butin au sol | En mission, éliminer un officier jaffa, un garde d'élite ou un Goa'uld (une fois sur deux à une fois sur quatre) | « BUTIN AU SOL » est annoncé, un petit coffre apparaît avec son contenu et « 3 tours » |
| **167** Ramasser | Faire passer un soldat sur le coffre ou juste à côté ; laisser un autre butin trois tours | Le premier est ramassé sans point d'action et le gain s'affiche ; l'autre disparaît avec une annonce ; le rapport de mission écrit « Butin ramassé » |
| **168** Récompense annoncée par la porte | Base → COMPOSER LA PORTE ; lire la deuxième ligne de chaque monde, puis en choisir plusieurs | chaque ligne donne la mission et le décor ; le détail écrit « À gagner : » en vert, sans passer sur les symboles ; au retour, le rapport donne les mêmes montants |
| **168** Lignes du personnel | Base → PERSONNEL | le nom d'un soldat sans PROMOTION va jusqu'au bouton FICHE |
| **169** Conseils avant le départ | Base → COMPOSER LA PORTE → PRÉPARER L'ÉQUIPE ; retirer un soldat, puis le Scientifique ; essayer une mission de capture ou d'exploration | une ligne bleue « Conseil : … » en bas, qui disparaît quand on suit le conseil |
| **170** Demandes d'armes | partie avec au moins 4 lances jaffas et 2 zats en réserve ; laisser passer le temps à la base (une décision tous les 12 à 20 jours) | la fenêtre propose de donner des armes, avec le nombre et la récompense ; la réserve de l'armurerie baisse d'autant |
| **171** Nouvelles pistes | gagner des missions ordinaires (4 chances sur 10 d'un indice, à partir du jour 8) ; suivre une piste nouvelle | la porte marque l'adresse PISTE, avec le type de mission, l'étape et la récompense au bout |
| **172** Bilan du tour ennemi | En mission, laisser l'ennemi blesser un soldat pendant son tour | En reprenant la main, une ligne en haut dit qui a été touché, puis s'efface ; rien après un tour calme |
| **173** À découvert | En mission, survoler une case face à un ennemi en vue, puis une case derrière un muret | « À DÉCOUVERT » au-dessus de la première, rien au-dessus de la seconde ; la vignette du soldat le dit aussi une fois sur place |
| **174** Éveiller un pouvoir | Base, ESSAIS : « Tous porteurs du gène », « +500 000 $ » ; fiche d'un soldat qui a déjà des compétences, GÈNE DES ANCIENS, choisir un pouvoir | ÉVEILLER est seul à sa place et répond ; RÉENTRAÎNER revient avec l'arbre de la classe |
| **174** F-302 après l'arrivée | Base, ESSAIS : « Al'kesh, aucun F-302 prêt » ; fermer, CONTINUER ; ESSAIS : « Al'kesh, et deux F-302 prêts » | la question INTERCEPTER revient d'elle-même ; après PLUS TARD, la ligne rouge « Al'kesh à intercepter » de la liste À FAIRE ouvre le combat |

## 3. Événements à faire venir plus vite

| Étape | Réglage de `CampaignSettings` | Valeur d'essai | Ce qui doit arriver |
|---|---|---|---|
| **49** Appel à l'aide | First Distress Days | 1 et 1 | un village allié demande une défense |
| **56** Attaque de la base | First Base Attack Day / Base Attack Days | 1 / 1 et 1 | une alerte, puis le bouton DÉFENDRE LA BASE |
| **58** Comptoir | Trade Opening Day | 0 | bouton COMPTOIR : ventes et offres du mois |
| **63** Soldat capturé | Captive Trace Days | 1 et 1 | laisser un soldat à terre et repartir ; sa trace arrive le lendemain |
| **64** Binômes | Bond Levels, points du premier niveau | 1 | deux soldats partis ensemble forment un binôme |
| **65** Décisions | Decision First Day / Decision Delay Days | 0 et 1 / 1 et 1 | une situation presque chaque jour |
| **67** Opération ennemie | Operation First Day | 1 et 1 | une opération annoncée, à empêcher par un sabotage |
| **85** Réplicateurs | First Replicator Days | 1 et 1 | les Asgard signalent un monde envahi (étiquette RÉPLICATEURS dans la fenêtre de la porte) |
| **86** Fatigue | Fatigue Tired Days | 1 | après une mission, l'équipe est fatiguée : la préparation de l'équipe et la visée l'indiquent |
| **88** Répit | Respite Loss Percent | 25 | une défaite avec un seul soldat perdu sur trois ou quatre suffit : le rapport annonce en bleu le répit, et la mission suivante a une menace plus basse (console Unity : « menace … ») |
| **89** Ashrak | First Ashrak Days et Ashrak Chance | 1 et 1, puis 100 | une nouvelle annonce l'Ashrak, une ligne rouge reste dans le suivi des projets, et il vient à la mission suivante |
| **91** Gène des Anciens | Dans `Assets/Data/Research/Research_AncientGene` : Days, Cost et Naquadah ; dans CampaignSettings : Awakening Days | 1, 0 et 0 ; 1 | une nouvelle donne les porteurs ; dans PERSONNEL, la fiche d'un porteur a le bouton GÈNE DES ANCIENS. La Médecine goa'uld doit être terminée |
| **92** Préparation rapide | Rien à régler : ouvrir la porte, choisir une destination, PRÉPARER L'ÉQUIPE, retirer un ou deux soldats | — | COMPLÉTER L'ÉQUIPE remplit les places ; MEILLEUR ÉQUIPEMENT sort du stock les meilleures armes et armures ; le message du bas dit ce qui a changé. Après deux missions de suite, le premier bouton devient RELEVER LES FATIGUÉS |
| **93** Conditions de mission | CampaignSettings : Condition Chance | 100 | à partir de la deuxième mission, chaque départ a une condition ; une sonde envoyée avant la donne dans la fenêtre de la porte |
| **94** Canon de défense | CampaignSettings : Cannon Chance | 100 | à partir du niveau de menace 3, chaque mission ordinaire a un canon (deux à partir du niveau 6) |
| **74** Pistes | Trail Chance / Trail Days | 100 / 0 et 0 | gagner sur G3X-219 (ni l'histoire, ni TEST) donne un indice |
| **96** Séquelles | CampaignSettings : Trauma Downed Chance et Trauma Wounded Chance | 100 | un soldat blessé garde une séquelle, écrite dans le rapport. Sa fiche a un bouton SOIGNER LA SÉQUELLE (10 000 $, 6 jours dans un lit) ; ensuite il est « Endurci » |
| **97** Anneaux de transport | CampaignSettings : Ring Chance | 100 | à partir du niveau de menace 2, chaque mission ordinaire a ses deux plateformes |
| **98** Directives du mois | rien à régler : passer le premier du mois en vitesse ×24 | — | après le bilan mensuel, une fenêtre propose trois politiques. PLUS TARD la referme, et la liste À FAIRE la rappelle. La directive choisie est écrite dans CHANTIERS |
| **99** Abattre le planeur | EnemyForces.asset, « Glider » : Chance et Min Level | 100 et 1 | une fois l'alerte donnée, une bande rouge est annoncée. Mettre deux ou trois soldats en vigilance à ciel ouvert, puis finir le tour : ils tirent avant lui. À 0 point de coque, « PLANEUR ABATTU » |
| **100** Trouver une pièce d'arme | Module Officer Chance et Module Cache Chance | 100 et 100 | gagner une mission en prenant une cache ou en éliminant un officier : la pièce est dans le rapport, puis dans PRÉPARATION DE L'ÉQUIPE, ligne « Pièce d'arme » |
| **102** L'ennemi vise un conteneur | EnemyBehavior_Guard.asset : Explosive Shot Chance | 100 | sur un site avec des fûts ou des conteneurs, laisser deux soldats à côté de l'un d'eux face à un ennemi en alerte : « … vise : fût de carburant » |
| **103** Guetteur sur un toit | Lookout Chance | 100 | mission dans un village ou un avant-poste à partir du niveau de menace 2 : un garde est debout sur un toit plat |
| **105** Évacuation d'un village | Evacuation Chance ; First Distress Days | 100 ; 1 et 2 | après un ou deux jours, un appel à l'aide propose une mission ÉVACUATION |
| **106** M.A.L.P. armé | Recipe_Malp.asset : Cost, Naquadah, Trinium, Days, Required Research | 0 ; 0 ; 0 ; 1 ; liste vide | il se construit en un jour dès qu'un atelier fonctionne |
| **107** Percées et inspirations | Breakthrough Chance ; Inspiration Chance | 100 ; 0 | à la fin de la 2e recherche du laboratoire, une fenêtre PERCÉE SCIENTIFIQUE s'ouvre ; le projet est en haut de la liste |
| **108** Spécialiste envoyé par le gouvernement | Staff Report Confidence | 0 | au bilan du mois suivant, fenêtre UN SPÉCIALISTE EN RENFORT |
| **111** Bilan de campagne | finir une campagne (ou charger une partie gagnée ou perdue), BILAN COMPLET | — | trois colonnes : chiffres, distinctions, mémorial ; RETOUR ou Échap y met fin |
| **113** Options avancées | menu principal, NOUVELLE CAMPAGNE, OPTIONS AVANCÉES : en cocher une ou deux, puis COMMENCER | — | le bouton affiche leur nombre ; la liste des sauvegardes et le menu pause aussi ; avec Soldats inégaux, la fiche d'un soldat donne sa ligne « De nature » |
| **114** Points de tactique | base, PERSONNEL, FICHE d'un soldat promu, « +5 TACTIQUE (TEST) » deux fois, cliquer une case verte | — | bouton APPRENDRE ; la case devient dorée et les points baissent ; sans centre d'entraînement, le bouton est grisé et dit pourquoi |
| **115** Sarcophage goa'uld | aborder un ha'tak, ou vaincre un seigneur goa'uld et sécuriser la zone (pour le voir vite : `Sarcophagus Lord Chance` à 100) ; puis PERSONNEL, FICHE d'un blessé | — | nouvelle « LE SARCOPHAGE » ; bouton doré : le soldat est disponible aussitôt, puis la machine se recharge 10 jours |
| **116** Fiches des ennemis | gagner une mission en sécurisant la zone, puis bouton JOURNAL (n) du bandeau | — | onglet ENNEMIS : une fiche avec CONSEIL par type vaincu, « inconnus » pour les autres ; onglet BILAN |
| **123** Site Alpha | fenêtre EXPÉDITIONS (à partir du 8e jour), ligne « Site Alpha », FONDER LE SITE ; puis fenêtre ESSAIS, « Finir ce qui est en cours » | — | 120 000 $ et des matériaux en moins, « Site Alpha : prêt dans 10 j » dans CHANTIERS, puis la nouvelle LE SITE ALPHA EST PRÊT |
| **138** Interception d'un al'kesh | base, ESSAIS, « Al'kesh, et deux F-302 prêts » (Soldats) ; fermer ESSAIS, puis INTERCEPTER ; ou CampaignSettings : First Scout Days | 1 et 2 | une fenêtre de combat : quatre manœuvres avec leurs chances, puis le résultat ; si l'al'kesh est abattu, COMPOSER LA PORTE propose ÉPAVE D'AL'KESH |
| **141** Salles voisines | base, étage 2 : creuser l'emplacement à droite du super-ordinateur, puis CONSTRUIRE, Laboratoire (il faut un second générateur) ; CampaignSettings : Neighbor Percent | 10 | un « + » vert sur cet emplacement ; sous la souris « +10 % de vitesse à côté d'un super-ordinateur » ; la fiche du super-ordinateur indique en vert « Salle voisine : générateur (+10 %) » |
| **154** Récompense de l'escorte | `Escort Reward` (CampaignSettings) | 60000 | Dollars reçus quand l'émissaire est parti |
| **157** Objectif du mois | Campaign Settings, « Objectif du mois » > Enabled, et les nombres de « Profiles » | Décoché : le gouvernement ne demande rien | Au premier bilan (1er février) : deux lignes jaunes, l'objectif et sa prime ; puis la même demande dans CHANTIERS |
| **158** Textes longs | Fenêtre ESSAIS (TEST) à la base : « Épuiser l'équipe », « Donner une séquelle », « Ha'tak en orbite », « Opération ennemie » | — | PRÉPARATION DE L'ÉQUIPE et COMPOSER LA PORTE : chaque texte reste dans sa case |
| **159** Comparer l'équipement | Fenêtre ESSAIS (TEST) : « Armes, armures : 2 de chaque », puis PRÉPARATION DE L'ÉQUIPE, un soldat, CHANGER sur son arme | — | Sous chaque arme : « Différence : +2 dégâts, portée −10 », en vert ce qui est mieux, en rouge ce qui l'est moins |
| Tenues spéciales | `Assets/Data/Armors/Armor_Scout.asset` et `Armor_Assault.asset`, listes « Modifiers » | éclaireur : 1 armure, +1 case, 3 cases plus discret ; assaut : 4 armure, −1 case, +1 grenade | Le choix est-il intéressant, ou l'une des deux est-elle toujours meilleure ? |
| Lance-roquettes | `Assets/Data/Items/Grenade_Rocket.asset`, prix dans `Assets/Data/Campaign/ArmoryCatalog.asset` | 5 dégâts, portée 18, 18 000 $ | Assez cher pour ne pas remplacer toutes les grenades ? |
| Le Prométhée | `CampaignSettings`, partie « Le Prométhée » ; prix et durées dans `Assets/Data/Workshop/Recipe_Prometheus1` à `3` | 360 000 $, 34 naquadah et 42 trinium en tout, 28 jours avec un atelier | Arrive-t-on à le finir avant l'invasion sans négliger l'équipe ? |
| **165** Condition des aides | Palier d'alliance et nombre de traités | palier 2, 3 traités | Aides trop faciles ou trop rares à obtenir |
| **167** Butin | `LootRules` : chances et contenu | 6 % à 100 %, 3 butins au plus | Trop fréquent ou trop rare |
| Bilan du tour ennemi : durée | 7 secondes, trois noms au plus | Assez pour le lire sans gêner la suite ? |

**80** Interrogatoire : construire un poste de sécurité, capturer un ennemi en mission, puis laisser passer 3 à 8 jours. Sans poste, le prisonnier est échangé contre 20 000 $ et 1 point de confiance.

**68** Planeur de la mort : dans `Assets/Data/Enemies/EnemyForces.asset`, rubrique « Glider », mettre « Chance » à 100 et « Min Level » à 1. Une bande rouge apparaît un tour avant le tir.

**50**, **57** et **70** sont des réglages d'équilibre : ils se jugent sur la campagne entière.

## 4. Décisions que j'ai prises et que vous devez trancher

1. **Difficulté générale.** En niveau Vétéran, le robot de test gagne environ 6 missions sur 10, et 5 de ses 6 dernières campagnes. Il joue moins bien qu'un humain : la deuxième moitié de la campagne est-elle assez difficile pour vous ?
2. **Perdre la base fait perdre la campagne** (étape 56), sauf si un Site Alpha a été fondé avant (étape 123). Réglages : « Base Loss Ends Campaign » et « Site Alpha ».
3. **Un soldat laissé à terre est capturé, pas tué** (étape 63). Réglage : « Captivity ».
4. **Moral sans perte de contrôle** (étape 66). XCOM peut faire paniquer un soldat ; ici il perd seulement un point d'action et de la visée. Seul le Nish'ta d'un prêtre goa'uld (étape 119) prend le contrôle d'un soldat, pour deux tours.
5. **Le planeur peut être abattu** par des soldats en vigilance à ciel ouvert (étape 99 ; avant, on ne pouvait que le fuir).
6. **Un tir volontaire sur un conteneur explosif touche toujours** (étape 87). Les ennemis peuvent en faire autant, une fois par tour et si cela vaut mieux qu'un tir ordinaire (étape 102).
7. **Aucune affectation à la main** des soldats aux salles (étape 75).
8. **L'histoire** : le Goa'uld Montu, les sept chapitres, les six pistes et les quatorze décisions sont inventés. Tous les textes se modifient dans `Assets/Data`.

## Valeurs d'origine

| Réglage | Valeur |
|---|---|
| First Distress Days | 14 et 20 |
| First Base Attack Day | 60 |
| Base Attack Days | 5 et 9 |
| Trade Opening Day | 20 |
| Captive Trace Days | 5 et 10 |
| Bond Levels, premier niveau | 4 points |
| Decision First Day | 8 et 12 |
| Decision Delay Days | 12 et 20 |
| Operation First Day | 26 et 32 |
| Trail Chance | 40 |
| Trail Days | 8 et 12 |
| Glider : Chance, Min Level | 30 et 3 |
| First Replicator Days | 48 et 58 |
| Fatigue Tired Days | 8 |
| Respite Loss Percent | 50 |
| First Ashrak Days | 36 et 46 |
| Ashrak Chance | 35 |
| Research_AncientGene : Days, Cost, Naquadah | 9, 60000 et 6 |
| Awakening Days | 8 |
| Condition Chance | 50 |
| Cannon Chance | 35 |
| Trauma Downed Chance / Trauma Wounded Chance | 35 / 12 |
| Ring Chance | 30 |
| Module Officer Chance / Module Cache Chance | 35 / 15 |
| Explosive Shot Chance | 60 |
| Lookout Chance | 50 |
| Evacuation Chance ; First Distress Days | 50 ; 14 et 20 |
| Recipe_Malp : Cost ; Naquadah ; Trinium ; Days ; Required Research | 60000 ; 4 ; 10 ; 6 ; Research_TriniumAlloys |
| Breakthrough Chance ; Inspiration Chance | 35 ; 40 |
| Staff Report Confidence | 70 |
| Infiltrator Chance | 65 |
| Sarcophagus Lord Chance ; Ship Chance ; Recharge Days ; Addiction Chance | 25 ; 60 ; 10 ; 40 |
| Priest Chance | 35 |
| Alpha Site : Enabled | coché |
| Alpha Site : Cost, Naquadah, Trinium, Days | 120000, 4, 8, 10 |
| Alpha Site : Garrison, Threat Reduction | 4, 2 |
| Grenade_Incendiary : Damage, Device Power, Device Turns | 2, 2, 2 |
| CampaignSettings, partie Exploration : Money Per Slab, Lab Days Per Slab | 15000, 2 |
| Replicator Base Swarm | 2 |
| Sniper Chance | 35 |
| First Scout Days ; Scout Days | 44 et 54 ; 26 et 40 |
| Air Support Damage ; Air Support Rest Days | 4 ; 6 |
| Neighbor Percent ; Neighbor Energy | 10 ; 2 |
| Gate Vortex (MissionMapBuilder, scène de mission) | coché |
| New Site Chance (CampaignSettings) | 40 |
| Medals Per Mission (CampaignSettings) | 2 |
| Trust (CampaignSettings) | coché |
| Upper Floor Share (CampaignSettings) | 50 |
| Ancient Outpost (CampaignSettings) | coché |
| Outpost Slabs (CampaignSettings) | 4, puis 2 |
| Outpost Stay Days (CampaignSettings) | 14 |
| Outpost Energy, Outpost Speed Percent (CampaignSettings) | 20 et 15 |
| Outpost Invasion Drop, Outpost Invasion Percent (CampaignSettings) | 3 et 25 |
| Retrain Cost (CampaignSettings) | 20000 |
| Retrain Rest Days (CampaignSettings) | 5 |
| `Inhabitants` (CampaignSettings, « Habitants cachés ») | 3 ; 0 : aucun |
| Treaty Max Worlds (CampaignSettings, « Traités ») | 6 ; 0 : aucun traité |
| Treaty Materials | 3 naquadah, 5 trinium |
| Treaty Healing / Research / Watch Percent | 8 / 5 / 5 |
| Treaty Attack Chance | 60 |
| `Escort Reward` | 60000 |
| Objectif du mois > Money, Naquadah, Trinium, Confidence | 80 000 ; 8 ; 12 ; 3 |
| Scout Stay Days | 10 |

## Si quelque chose ne va pas

- **Un événement n'arrive pas** : la campagne avait commencé avant le changement du réglage. Commencer une nouvelle campagne.
- **« Aucune partie chargée » dans la console** : le jeu a été lancé depuis la scène `Base`. Le lancer depuis `MainMenu`.
- **Revenir à une étape précédente** : chaque étape est un commit. Donnez son numéro et elle pourra être annulée sans toucher au reste, quand c'est possible.
