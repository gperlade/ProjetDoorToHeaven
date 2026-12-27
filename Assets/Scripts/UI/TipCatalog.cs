using System.Collections.Generic;
using System.Text.RegularExpressions;
using DoorToHeaven.Core;
using UnityEngine.InputSystem;

namespace DoorToHeaven.UI
{
    /// <summary>Endroit où un conseil s'affiche.</summary>
    public enum TipPlace
    {
        Mission,
        Base
    }

    /// <summary>Un conseil : son identifiant (gardé dans les préférences une fois lu), son titre et son texte.</summary>
    public sealed class TipData
    {
        public TipData(string id, TipPlace place, string title, string body)
        {
            Id = id;
            Place = place;
            Title = title;
            Body = body;
        }

        /// <summary>Ne jamais le changer : il est écrit dans le fichier des préférences du joueur.</summary>
        public string Id { get; }
        public TipPlace Place { get; }
        public string Title { get; }
        /// <summary>Texte avec les touches entre accolades (« {Tactical/Reload} ») : voir TipCatalog.FormatBody.</summary>
        public string Body { get; }
    }

    /// <summary>
    /// Textes des conseils (étape 60), montrés la première fois que la situation se présente et relus dans l'onglet AIDE des options.
    /// Ajouter un conseil : une ligne ici, et sa condition dans MissionTips ou BaseTips.
    /// </summary>
    public static class TipCatalog
    {
        public static readonly IReadOnlyList<TipData> All = new[]
        {
            // En mission, dans l'ordre où on les rencontre.
            Mission("mission.deploy", "DÉPLOIEMENT",
                "Placez vos soldats sur les cases vertes, si possible à côté d'un obstacle.\n"
                + "Caméra : {Camera/Move} pour avancer, {Camera/RotateLeft} et {Camera/RotateRight} pour tourner, molette pour zoomer."),
            Mission("mission.move", "DÉPLACEMENTS",
                "Chaque soldat a 2 points d'action par tour. {Tactical/MoveOrder} sur une case bleue : 1 point. Sur une case jaune : 2 points. "
                + "Un tir coûte 1 point : on peut avancer puis tirer, ou tirer deux fois."),
            Mission("mission.cover", "COUVERTURES",
                "Les boucliers montrent les côtés protégés. Demi-bouclier : l'ennemi a 20 % de chances en moins de toucher. Bouclier plein : 40 %. "
                + "Finissez toujours un déplacement derrière une couverture."),
            Mission("mission.exposed", "À DÉCOUVERT", // étape 173
                "Un ennemi en vue peut tirer sur ce soldat, et aucune couverture ne le protège de ce côté. "
                + "Avant de le déplacer, survolez une case : « À DÉCOUVERT » s'affiche au-dessus d'elle si elle a le même défaut."),
            Mission("mission.roof", "MONTER SUR UN TOIT",
                "Cette échelle mène au toit. {Tactical/MoveOrder} sur l'échelle, ou sur une case du toit : le soldat grimpe.\n"
                + "Quand la souris est sur le bâtiment, Alt gauche passe du toit à l'intérieur."),
            Mission("mission.upper", "MAISONS À ÉTAGE",
                "Cette maison a un étage. On y monte par l'échelle du dehors ou par celle du dedans. Des fenêtres, on voit et on tire loin.\n"
                + "Quand la souris est sur la maison, Alt gauche passe de l'étage au rez-de-chaussée."),
            Mission("mission.concealed", "APPROCHE DISCRÈTE",
                "L'ennemi ne sait pas que vous êtes là. Évitez les cases marquées d'un œil rouge, même au passage.\n"
                + "Mettez des soldats en vigilance ({Tactical/Overwatch}), puis tirez. L'embuscade donne +10 de visée et +20 % de critique, "
                + "aussi aux tirs de réaction."),
            Mission("mission.capture", "CAPTURER UN ENNEMI",
                "Cet ennemi est assommé : il se réveille au prochain tour. Amenez un soldat à côté de lui et appuyez sur {Tactical/Interact} : "
                + "il est capturé, pour 1 point d'action.\n"
                + "À la base, un poste de sécurité permet de l'interroger."),
            Mission("mission.surrender", "SOMMATION",
                "Un Jaffa blessé, isolé, secoué ou privé de son chef peut se rendre. À 8 cases ou moins, {Tactical/Interact} : ses chances sont "
                + "écrites au-dessus de lui. Il ne répond qu'une fois ; un Jaffa ou un Archéologue saura mieux lui parler."),
            Mission("mission.vortex", "LE VORTEX",
                "Une porte qui s'ouvre crache un vortex qui détruit tout devant elle : ce sont les cases orange. Gardez vos soldats à l'écart. Un ennemi qui "
                + "s'y tient est emporté, quelles que soient son armure et sa vie."),
            Mission("mission.leader", "CHEF ENNEMI",
                "La cible attend dans ce site et partira par les anneaux de transport. Assommez-la, ou blessez-la jusqu'à 2 points de vie, puis "
                + "amenez un soldat à côté d'elle : {Tactical/Interact}.\nVivante, elle rapporte le double, et elle peut être interrogée."),
            Mission("mission.unaware", "EFFET DE SURPRISE",
                "Ces ennemis ne vous ont pas vus. Placez d'abord toute l'équipe à couvert : un tir, ou un soldat aperçu, "
                + "alerte tout leur groupe."),
            Mission("mission.shoot", "TIRER",
                "Le pourcentage affiché est la vraie chance de toucher. Contournez l'ennemi : sa couverture ne protège que du côté où elle se trouve.\n"
                + "{Tactical/NextTarget} : cible suivante. Échap : annuler."),
            Mission("mission.condition", "CONDITIONS DE LA MISSION",
                "Cette mission a une condition particulière, écrite en bleu sous l'objectif : une météo, une gravité faible, un dépôt de munitions… "
                + "Elle vaut pour les deux camps. Une sonde envoyée avant le départ l'annonce."),
            Mission("mission.veil", "VOILE DE L'ASHRAK",
                "{Tactical/Grenade} rend ce soldat invisible pendant 2 tours, une fois par mission. Un ennemi ne le devine qu'à 4 cases ou moins. "
                + "Son premier tir compte comme une embuscade, puis le voile tombe. Une blessure l'éteint aussi."),
            Mission("mission.device", "OBJETS À LANCER",
                "Ils se lancent comme une grenade ({Tactical/Grenade}), sans bruit. La fumée gêne tous ceux qui tirent sur quelqu'un dedans. "
                + "Les ennemis tirent d'abord sur le leurre. La balise montre tout autour d'elle, même derrière les murs."),
            Mission("mission.medkit", "TROUSSE DE SECOURS",
                "{Tactical/Grenade} soigne tout de suite le soldat ou un voisin, une fois par mission : son nom est écrit sur le bouton. "
                + "Un soldat à terre passe en premier, et il se relève. La trousse revient à l'armurerie après la mission."),
            Mission("mission.breach", "OUVRIR UN MUR",
                "L'explosif de ce soldat est assez puissant pour percer les murs. Visez une case contre le mur ({Tactical/Grenade}) : la longueur de la "
                + "brèche est annoncée. Une grenade ordinaire n'emporte que les portes, les fenêtres et la toile."),
            Mission("mission.fire", "GRENADE INCENDIAIRE",
                "Elle met le feu à 3 × 3 cases ({Tactical/Grenade}). Personne n'entre dans les flammes : de quoi barrer un couloir ou une porte pendant "
                + "deux tours. Qui commence son tour dedans perd des points de vie, même en armure."),
            Mission("mission.log", "JOURNAL DU COMBAT",
                "Un tir est passé trop vite ? {Tactical/CombatLog} rouvre tout ce que vous avez vu, tour par tour : qui a tiré sur qui, avec quelle chance "
                + "et avec quel résultat. Le jeu continue derrière la fenêtre."),
            Mission("mission.grenade", "GRENADES",
                "Une grenade ({Tactical/Grenade}) touche toujours, ignore les couvertures et détruit les rochers, dans un carré de 3 cases sur 3. "
                + "Attention : elle blesse aussi vos soldats."),
            Mission("mission.overwatch", "VIGILANCE",
                "Personne en vue ? En vigilance ({Tactical/Overwatch}), un soldat tire sur un ennemi qui bouge dans la zone qu'il surveille. "
                + "Cela dépense tous ses points d'action restants."),
            Mission("mission.watched", "ENNEMI EN VIGILANCE",
                "Le signe au-dessus de sa tête l'annonce : il tirera sur le premier soldat qui passe devant lui, une seule fois. "
                + "Un losange rouge sur votre trajet marque la case où il tirerait. Contournez-le, ou envoyez d'abord un soldat en bonne santé."),
            Mission("mission.waypoint", "CHOISIR SON TRAJET",
                "Le soldat prend toujours le chemin le plus court. Pour l'obliger à faire un détour, maintenez {Tactical/Waypoint} et faites "
                + "{Tactical/MoveOrder} sur une case : il passera par là. Répétez au besoin, puis {Tactical/MoveOrder} seul sur la destination."),
            Mission("mission.group", "AVANCER ENSEMBLE",
                "Tant qu'aucun ennemi n'est en vue, GROUPE ({Tactical/GroupMove}) envoie toute l'escouade vers une case d'un seul {Tactical/MoveOrder}. "
                + "Les repères montrent la place de chacun. VIGILANCE POUR TOUS ({Tactical/WatchAll}, deux fois) couvre ensuite l'arrivée."),
            Mission("mission.evacuation", "VILLAGEOIS EN DANGER",
                "Presque à chaque tour, un ennemi va prendre l'habitant le plus proche. Un soldat qui passe à côté d'un villageois le sauve, sans dépenser de "
                + "point. Écartez-vous les uns des autres pour en atteindre plusieurs, et pas d'explosion à côté d'eux."),
            Mission("mission.ambush", "PRIS AU PIÈGE",
                "L'équipe a vu l'embuscade à temps : personne ne sait encore où elle est. Contournez la patrouille ou frappez la première. Il suffit "
                + "d'atteindre le DHD et de passer la porte, mais son ouverture attire tout le monde, et l'alerte fait venir des renforts."),
            Mission("mission.feat", "FAIT D'ARMES",
                "Éliminer un ennemi en embuscade, de flanc, d'en haut, en réaction ou au contact rapporte un point de tactique. Chaque fait d'armes compte "
                + "une fois par mission : variez les attaques."),
            Mission("mission.infiltrator", "UN GOA'ULD PARMI EUX",
                "Un villageois peut porter un symbiote. Il attaque dès qu'un soldat vient le chercher : au contact seulement, et ses blessures se referment. "
                + "Un Jaffa le sent à 6 cases, une balise de détection aussi."),
            Mission("mission.skill", "COMPÉTENCES",
                "Chaque classe a sa compétence ({Tactical/Skill}), utilisable de nouveau après quelques tours. Les promotions en ajoutent d'autres.\n"
                + "{Tactical/UnitDetails} : fiche complète du soldat, ou de l'ennemi sous la souris."),
            Mission("mission.reload", "CHARGEUR VIDE",
                "Recharger ({Tactical/Reload}) coûte 1 point d'action : faites-le à couvert. Prendre la seconde arme ({Tactical/SwapWeapon}) "
                + "ne coûte rien : de quoi tirer encore ce tour-ci. Elle n'a qu'un chargeur pour toute la mission."),
            Mission("mission.objective", "L'OBJECTIF",
                "Le repère doré montre l'objectif, même hors de l'écran. Un soldat placé à côté peut interagir ({Tactical/Interact}). "
                + "Les tours restants sont affichés en haut à droite."),
            Mission("mission.escort", "L'ESCORTE",
                "L'émissaire se dirige comme un soldat, mais il est fragile : gardez-le derrière les autres. Amenez-le sur la plateforme (repère ANNEAUX) avant la "
                + "fin des tours ({Tactical/Interact}). L'escouade peut ensuite partir par là, elle aussi."),
            Mission("mission.study", "LANGUE DES ANCIENS",
                "Trois dalles gravées, deux suffisent. Placez un soldat à côté ({Tactical/Interact}) : un Archéologue en déchiffre une en une action, un "
                + "autre soldat en deux. Chaque dalle de plus fait avancer le laboratoire : la troisième vaut le détour."),
            Mission("mission.defense", "TENIR LA POSITION",
                "Les ennemis visent le générateur (repère doré). Un soldat placé à côté peut le réparer ({Tactical/Interact}), trois fois au plus."),
            Mission("mission.rings", "RENFORTS",
                "Les anneaux s'allument : des ennemis arriveront là à la fin de ce tour. Écartez-vous, et gardez des soldats en vigilance "
                + "({Tactical/Overwatch}) de ce côté."),
            Mission("mission.ashrak", "UN ASHRAK INVISIBLE",
                "On ne le devine qu'à 4 cases ou moins. Restez groupés, et gardez des soldats en vigilance ({Tactical/Overwatch}). Dès qu'il frappe, il "
                + "apparaît : tirez, car touché, il ne disparaît pas au tour suivant."),
            Mission("mission.sniper", "TIREUR D'ÉLITE",
                "Il vise le soldat relié par un trait rouge, et tirera au début du prochain tour ennemi. Mettez ce soldat hors de sa vue : au survol d'une "
                + "case, le texte près de la souris le dit. Blesser le tireur lui fait aussi perdre sa visée."),
            Mission("mission.nishta", "NISH'TA",
                "Un prêtre goa'uld a pris le contrôle d'un de vos soldats, qui va tirer sur les vôtres. Allez le secouer ({Tactical/Interact}), touchez-le au "
                + "zat, ou abattez le prêtre. Il sera ensuite immunisé. Un Jaffa y est insensible."),
            Mission("mission.cannon", "CANON DE DÉFENSE",
                "Fixé au sol, il tire une fois par tour, puis surveille. Le Scientifique peut le pirater à 8 cases ({Tactical/Interact}), ou à coup sûr au "
                + "contact : il tire alors pour vous. Un autre soldat, au contact, peut le mettre hors service."),
            Mission("mission.airsupport", "APPUI D'UN F-302",
                "Un appareil est prêt : {Tactical/AirSupport} (ou le bouton APPUI) montre une bande dorée. Un soldat qui en voit le milieu la désigne, pour 1 "
                + "action. En fin de tour, tous ceux qui s'y trouvent sont touchés, les vôtres aussi. Une fois par mission."),
            Mission("mission.vehicle", "M.A.L.P. ARMÉ",
                "Il roule, tire et surveille. Rien ne le protège, mais vos soldats peuvent s'abriter derrière lui. Le Scientifique le répare au contact "
                + "({Tactical/Interact}). Ramenez-le par la porte : laissé sur place, il est perdu."),
            Mission("mission.ringpads", "ANNEAUX DE TRANSPORT",
                "Deux plateformes dorées sont reliées. Un soldat posté sur l'une les active ({Tactical/Interact}, 1 point d'action) : tous ceux qui s'y "
                + "trouvent, amis ou ennemis, changent de place avec ceux de l'autre. Elles se rechargent ensuite pendant deux tours."),
            Mission("mission.replicators", "RÉPLICATEURS",
                "Lances et zat'nik'tels ne leur font rien : passez à l'arme de poing ({Tactical/SwapWeapon}). Détruire un petit Réplicateur d'un tir "
                + "rend le point d'action. Leur Mère en fabrique d'autres : c'est elle qu'il faut trouver."),
            Mission("mission.glider", "PLANEUR DE LA MORT",
                "La zone rouge sera mitraillée à la fin de ce tour : sortez-en, ou entrez dans un bâtiment.\n\n"
                + "Les soldats en vigilance ({Tactical/Overwatch}) à ciel ouvert tireront sur lui à son passage. Abattu, il ne revient plus et son épave se récupère."),
            Mission("mission.iris", "FERMER L'IRIS",
                "Les chevrons s'allument : une vague arrive au prochain tour ennemi. Un soldat à côté de la console de la salle de contrôle peut fermer "
                + "l'iris ({Tactical/Interact}) : toute la vague s'écrase dessus. La commande ne sert qu'une fois, gardez-la pour le bon moment."),
            Mission("mission.cache", "CACHES ENNEMIES",
                "Deux coffres de matériaux sont dans la zone, sous un repère qui tourne. Un soldat placé à côté peut en prendre un ({Tactical/Interact}). "
                + "L'ennemi les évacue après quelques tours : à vous de voir si le détour vaut le risque."),
            Mission("mission.loot", "BUTIN AU SOL",
                "Un ennemi important laisse parfois quelque chose derrière lui. Passez dessus ou juste à côté : c'est ramassé, sans point d'action. "
                + "Au bout de trois tours il est perdu, sauf si tous les ennemis sont éliminés avant."),
            Mission("mission.inhabitant", "LES HABITANTS",
                "Des gens se cachent ici. Placez un soldat à côté de l'un d'eux et parlez-lui ({Tactical/Interact}, 1 point) : il soigne, montre l'ennemi, "
                + "donne une adresse ou des matériaux. Un Archéologue reçoit deux aides. Attention à vos explosions."),
            Mission("mission.explosive", "DANGER D'EXPLOSION",
                "Un bouclier orange signale une couverture qui peut exploser. N'y restez pas : l'ennemi peut tirer dessus. "
                + "S'il s'y cache, visez ({Tactical/AimMode}) puis cliquez sur le fût : le tir touche toujours."),
            Mission("mission.downed", "SOLDAT À TERRE",
                "Il mourra dans quelques tours si personne ne l'aide. Un soldat placé à côté peut le stabiliser ({Tactical/Stabilize}), "
                + "ou le porter jusqu'à la porte ({Tactical/Interact})."),
            Mission("mission.morale", "SECOUÉ",
                "Voir tomber un camarade peut secouer un soldat : 1 point d'action de moins à son prochain tour, et il vise moins bien. "
                + "Les gradés résistent mieux. Les ennemis aussi peuvent l'être, surtout quand leur officier tombe."),
            Mission("mission.leave", "RENTRER PAR LA PORTE",
                "Un soldat placé à côté du DHD rouvre la porte ({Tactical/Interact}). Chacun la passe ensuite depuis la zone bleue. "
                + "Éliminer d'abord tous les ennemis permet de récupérer leurs armes."),
            Mission("mission.retreat", "SE REPLIER",
                "La mission tourne mal ? On peut repartir par la porte à tout moment. Un repli coûte deux fois moins de confiance qu'une défaite, "
                + "et les soldats qui rentrent sont sauvés."),

            // À la base.
            Base("base.welcome", "BIENVENUE À LA BASE",
                "PAUSE, ×1, ×6 et ×24 font passer le temps : les chantiers, les soins et les recherches avancent.\n\n"
                + "Le bandeau du haut montre l'objectif de l'histoire et les préparatifs de l'invasion. S'il se remplit, la Terre est attaquée.\n\n"
                + "Quand l'équipe est prête, COMPOSER LA PORTE lance une mission."),
            Base("base.build", "CONSTRUIRE",
                "Une salle demande une place déjà creusée, reliée à un couloir. Survolez la roche pour creuser.\n\n"
                + "Elle coûte de l'argent, du temps et de l'énergie, puis un entretien chaque mois. Sans énergie, des salles s'éteignent : "
                + "construisez un générateur."),
            Base("base.personnel", "LE PERSONNEL",
                "Recrutez en avance : un blessé manque plusieurs jours, et un mort ne revient pas. Les lits de la caserne limitent le nombre de soldats.\n\n"
                + "Le bouton FICHE montre les caractéristiques et les compétences de chacun."),
            Base("base.gate", "LA PORTE DES ÉTOILES",
                "Chaque adresse propose une mission. La menace augmente avec le temps et avec vos victoires.\n\n"
                + "Une sonde montre le nombre et le type des ennemis avant de partir. Les missions de l'histoire font avancer la campagne ; "
                + "les sabotages ralentissent l'invasion."),
            Base("base.squad", "PRÉPARER L'ÉQUIPE",
                "Équipez chaque soldat avant le départ : arme, gilet et objet. Mélangez les classes : elles se complètent.\n\n"
                + "Un soldat qui ne part pas peut se reposer, ou partir en expédition."),
            Base("base.weapons", "UNE ARME PAR RÔLE",
                "L'armurerie vend d'autres armes. Le P90 est léger : une case de plus par déplacement. Le fusil à pompe est terrible à quatre cases. "
                + "La mitrailleuse use les armures, mais elle pèse.\n\nLe fusil de précision tire à 30 cases sur une cible en vue de l'escouade. "
                + "Un tir prend tout le tour : postez-le en hauteur, et laissez-le là."),
            Base("base.teams", "ÉQUIPES SG",
                "La base a maintenant assez de soldats pour deux équipes. ÉQUIPES SG, au-dessus de la liste, garde quatre compositions : ENREGISTRER une "
                + "équipe, puis l'APPELER d'un clic avant un départ.\n\nPendant que SG-1 se repose, SG-2 peut partir."),
            Base("base.technology", "RECHERCHE ET ENTRAÎNEMENT",
                "Le laboratoire étudie les technologies récupérées en mission et ouvre de meilleures armes. Le centre d'entraînement améliore toute l'équipe.\n\n"
                + "Chaque salle mène un seul projet à la fois. On peut en changer : le travail déjà fait est gardé."),
            Base("base.workshop", "L'ATELIER",
                "L'atelier fabrique ce que la recherche a découvert, avec le naquadah et le trinium rapportés de mission.\n\n"
                + "Les commandes se paient d'avance et se font l'une après l'autre."),
            Base("base.trade", "LE COMPTOIR",
                "Vendez ici les matériaux et les armes dont vous n'avez pas besoin. L'objet demandé ce mois-ci est payé plus cher.\n\n"
                + "Les offres changent le premier jour de chaque mois."),
            Base("base.expedition", "LES EXPÉDITIONS",
                "Deux soldats partent quelques jours, sans combat, et rapportent toujours quelque chose.\n\n"
                + "Un soldat de la classe adaptée divise le risque d'embuscade par deux."),
            Base("base.alliances", "LES ALLIANCES",
                "Les Tok'ra, les Jaffas libres et les Asgard jugent nos actes. Chaque type de mission réussie plaît à l'un d'eux.\n\n"
                + "À 4, 10 et 18 points, un peuple nous apporte une aide qui dure toute la campagne."),
            Base("base.trauma", "SÉQUELLE",
                "Un soldat revenu gravement blessé peut garder une séquelle : un petit malus, écrit sur sa fiche, avec lequel il peut toujours partir.\n\n"
                + "Le bouton SOIGNER de sa fiche l'envoie à l'infirmerie. Il en revient endurci : il n'en aura plus."),
            Base("base.trust", "LE TRUST",
                "Des hommes de la Terre volent la base : argent, minerai, travaux du laboratoire. Une enquête trouve une de leurs cellules, et une "
                + "équipe peut la prendre par la porte.\n\nAprès deux cellules, l'enquête mène à leur quartier général. Un de leurs hommes, capturé et "
                + "interrogé, fait gagner une enquête."),
            Base("base.outpost", "LES DALLES DES ANCIENS",
                "Les dalles lues en mission d'exploration se répondent : quand l'équipe en a lu assez, elles donnent l'adresse d'un avant-poste "
                + "des Anciens.\n\nUn E2PZ y fonctionne encore. Le compte des dalles est dans CHANTIERS, et chacune compte, même après un repli."),
            Base("base.treaty", "NOS MONDES ALLIÉS",
                "Un monde que l'on sauve signe un traité : il envoie du minerai, soigne nos blessés, aide nos laboratoires ou gêne l'invasion.\n\n"
                + "L'ennemi s'en prendra à lui. Répondre à son appel double son apport, l'ignorer rompt le traité. La liste est dans ALLIANCES, "
                + "bouton MONDES ALLIÉS."),
            Base("base.medal", "LES DÉCORATIONS",
                "Un exploit en mission vaut une décoration : trois ennemis vaincus d'un coup, un camarade relevé, un ennemi d'exception battu…\n\n"
                + "Vous choisissez son effet parmi deux, et il est définitif. Un soldat en porte trois au plus ; sa fiche les rappelle."),
            Base("base.module", "PIÈCE D'ARME",
                "Une pièce trouvée en mission attend à l'armurerie. Dans PRÉPARATION DE L'ÉQUIPE, montez-la sur l'arme d'un soldat, à la ligne « Pièce d'arme ».\n\n"
                + "Une seule pièce par soldat. Elle se démonte quand vous voulez à la base."),
            Base("base.tactics", "POINTS DE TACTIQUE",
                "Les faits d'armes de l'équipe rapportent des points de tactique. Dans la fiche d'un soldat, ils servent à apprendre une compétence laissée "
                + "de côté à une promotion.\n\n"
                + "Il faut un centre d'entraînement. Plus la compétence est avancée, plus elle coûte."),
            Base("base.directive", "DIRECTIVE DU MOIS",
                "Après chaque bilan mensuel, choisissez une politique parmi trois : recherche, soins, financement…\n\n"
                + "Elle est gratuite et dure jusqu'au bilan suivant. Elle ne sera pas proposée deux mois de suite."),
            Base("base.staff", "SPÉCIALISTES CIVILS",
                "Un spécialiste civil fait travailler plus vite la salle où il est affecté : laboratoire, atelier, infirmerie, super-ordinateur… Cliquez sur une "
                + "salle, puis sur AFFECTER UN SPÉCIALISTE.\n\nIl y en a peu : une grande confiance du gouvernement, un village évacué ou de l'argent en font venir d'autres."),
            Base("base.neighbors", "LES SALLES VOISINES",
                "Une salle travaille mieux à côté de celle qui lui est utile : laboratoire et super-ordinateur, atelier et armurerie, infirmerie ou "
                + "entraînement et caserne, deux générateurs…\n\nPendant la pose, un + vert montre les bons emplacements de l'étage. Une salle mal placée "
                + "ne perd rien."),
            Base("base.agenda", "LA LISTE À FAIRE",
                "À droite, la base rappelle ce qui attend votre décision : promotion, laboratoire à l'arrêt, recrue à engager…\n\n"
                + "Un clic ouvre la bonne fenêtre. En rouge : ce qui presse, comme une adresse qui va disparaître ou un al'kesh à intercepter."),
            Base("base.hangar", "LES F-302",
                "Vos F-302 attendent au hangar. Tant qu'un al'kesh est au-dessus de la Terre, la liste À FAIRE permet de l'INTERCEPTER : à chaque passe, choisissez de "
                + "tirer de loin, d'attaquer ou de passer au plus près.\n\nUn appareil touché reste quelques jours en réparation. Un F-302 prêt peut aussi appuyer une mission. Il ne va pas jusqu'aux ha'tak : on les aborde par la porte."),
            Base("base.prometheus", "LE PROMÉTHÉE",
                "L'atelier peut construire le premier vaisseau terrien, en trois étapes : la coque, les moteurs, l'armement. C'est long et cher, mais chaque étape "
                + "sert déjà.\n\nPour les moteurs, il faudra copier ceux d'un ha'tak : abordez-en un en orbite. Une fois armé, le Prométhée peut repousser la flotte d'invasion."),
            Base("base.wounded", "SOLDAT BLESSÉ",
                "Un blessé ne peut pas partir en mission. Il guérit deux fois plus vite dans un lit de l'infirmerie, et chaque infirmerie n'a que quelques lits.\n\n"
                + "Le temps doit passer pour qu'il se remette."),
            Base("base.fatigue", "SOLDATS FATIGUÉS",
                "Un soldat qui enchaîne les missions se fatigue : il vise moins bien et se laisse plus facilement secouer. Quelques jours à la base "
                + "suffisent.\n\nFaites tourner l'équipe : les remplaçants gagnent aussi de l'expérience."),
            Base("base.captured", "SOLDAT CAPTURÉ",
                "L'ennemi a emmené un soldat resté à terre. Il n'est pas mort : dans quelques jours, un informateur retrouvera sa trace.\n\n"
                + "La porte proposera alors une mission pour le libérer. Il revient avec son grade et ses compétences, mais sans son équipement."),
            Base("base.operation", "OPÉRATION ENNEMIE",
                "Nos informateurs ont appris ce que l'ennemi prépare. Une mission sur le relais indiqué, avant la date prévue, l'empêche.\n\n"
                + "Sinon ses effets durent un mois. La liste CHANTIERS, à gauche, rappelle le temps qui reste."),
            Base("base.bond", "UN BINÔME",
                "Deux soldats partis plusieurs fois ensemble forment maintenant un binôme. Côte à côte en mission, ils visent mieux ; si l'un tombe, l'autre se bat pour lui.\n\n"
                + "Leur lien grandit à chaque mission et expédition faites ensemble. La FICHE d'un soldat le montre."),
            Base("base.promotion", "PROMOTION",
                "Un soldat a gagné un grade et peut apprendre une compétence.\n\n"
                + "Ouvrez PERSONNEL, puis PROMOTION sur sa ligne. Le choix est définitif."),
            Base("base.debt", "BUDGET NÉGATIF",
                "Si le budget est encore négatif à plusieurs bilans mensuels d'affilée, le gouvernement arrête le programme.\n\n"
                + "Vendez au comptoir, réduisez l'entretien, ou réussissez des missions : la confiance du gouvernement augmente le financement."),
            Base("base.invasion", "L'INVASION APPROCHE",
                "Les préparatifs de l'ennemi sont à moitié terminés.\n\n"
                + "Les missions de sabotage, les appels à l'aide des alliés et l'espionnage les font reculer. L'histoire donne le moyen de les arrêter pour de bon."),
            Base("base.save", "SAUVEGARDER",
                "Une sauvegarde est faite au départ et au retour de chaque mission, mais pas après vos choix à la base.\n\n"
                + "F5 sauvegarde tout de suite, F9 recharge cette sauvegarde.")
        };

        private static TipData Mission(string id, string title, string body) => new TipData(id, TipPlace.Mission, title, body);
        private static TipData Base(string id, string title, string body) => new TipData(id, TipPlace.Base, title, body);

        public static TipData Find(string id)
        {
            foreach (TipData tip in All)
            {
                if (tip.Id == id)
                {
                    return tip;
                }
            }
            return null;
        }

        /// <summary>Texte affiché : les touches sont lues dans les actions du projet, elles suivent donc toujours les vraies commandes.</summary>
        public static string FormatBody(TipData tip, InputActionAsset actions)
        {
            return tip == null ? string.Empty
                : ControlsCatalog.Format(tip.Body, actions, bold: true);
        }

        /// <summary>Nombre de conseils déjà lus (un conseil retiré du jeu depuis n'est pas compté).</summary>
        public static int CountSeen(GameOptions options)
        {
            int count = 0;
            foreach (TipData tip in All)
            {
                count += options.IsTipSeen(tip.Id) ? 1 : 0;
            }
            return count;
        }
    }
}
