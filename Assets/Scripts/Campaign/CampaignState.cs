using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>État d'un soldat de la base.</summary>
    public enum SoldierStatus
    {
        /// <summary>Disponible pour partir en mission.</summary>
        Active = 0,
        /// <summary>Mort au combat : la mort est définitive (GameDesign, « Base et campagne »).</summary>
        Dead = 1,
        /// <summary>Blessé : vivant, mais indisponible pour les missions (étape 31 ; les blessures viendront à l'étape 33).</summary>
        Wounded = 2,
        /// <summary>Parti en expédition (étape 59) : vivant, de retour dans quelques jours.</summary>
        Away = 3,
        /// <summary>Aux mains de l'ennemi (étape 63) : vivant, mais il ne compte plus à la base tant qu'il n'est pas libéré.</summary>
        Captured = 4
    }

    /// <summary>
    /// Un soldat de la campagne, tel qu'il est sauvegardé. La classe est désignée par le nom de son fichier
    /// de données (ex. « Class_Soldat ») : CampaignSettings retrouve le fichier correspondant.
    /// </summary>
    [Serializable]
    public sealed class SoldierRecord
    {
        public int id;
        public string name;
        public string classId;
        /// <summary>Surnom (étape 61 ; vide : aucun), et vrai une fois qu'il a été gagné ou choisi : il n'est donné qu'une fois.</summary>
        public string nickname = string.Empty;
        public bool nicknameGiven;
        /// <summary>Nationalité (« France », « Jaffa »…), tirée au hasard ; vide dans les sauvegardes d'avant l'étape 30 (complétée au chargement).</summary>
        public string nationality;
        /// <summary>Jaffa : dieu servi avant de rejoindre les forces de la Terre (vide pour un Terrien).</summary>
        public string formerGod;
        public SoldierStatus status;
        public int missions;
        /// <summary>Jour de la mort (jour de campagne + 1 ; 0 = inconnu, ou soldat vivant), affiché au mémorial.</summary>
        public int deathDay;
        /// <summary>Capturé et jamais revenu (étape 63) : le mémorial ne dit pas « mort au combat ».</summary>
        public bool lostInCaptivity;
        /// <summary>Équipement porté (étape 31) : identifiants du catalogue de l'armurerie ; vide = rien.</summary>
        public string weaponId = string.Empty;
        public string armorId = string.Empty;
        public string itemId = string.Empty;
        /// <summary>Seconde arme, une arme de poing (étape 82).</summary>
        public string sidearmId = string.Empty;
        /// <summary>Pièce montée sur l'arme principale (étape 100 ; vide : aucune).</summary>
        public string moduleId = string.Empty;
        /// <summary>Soins restants d'un blessé (étape 33), en « points » : un lit d'infirmerie en retire 2 par heure, sinon 1.</summary>
        public int woundPoints;
        /// <summary>Heures de repos à prendre (étape 86) : chaque mission en ajoute, chaque heure à la base en retire une. Voir CampaignFatigue.</summary>
        public int fatigueHours;
        /// <summary>Ennemis éliminés depuis son arrivée à la base (étape 33).</summary>
        public int kills;
        /// <summary>Tirs et dégâts de toute la carrière (étape 156 ; vide pour une sauvegarde plus ancienne).</summary>
        public Combat.CombatRecord combat = new Combat.CombatRecord();
        /// <summary>Expérience totale (étape 34).</summary>
        public int xp;
        /// <summary>Grade atteint : 0 = premier grade (Recrue, Novice) … 5 = dernier (Capitaine, Prima).</summary>
        public int rank;
        /// <summary>Compétences choisies, une par promotion, dans l'ordre des grades (moins que le grade : choix en attente).</summary>
        public List<string> skills = new List<string>();
        /// <summary>Compétences apprises en plus, contre des points de tactique (étape 114) : elles ne comptent pas comme choix de promotion.</summary>
        public List<string> extraSkills = new List<string>();
        /// <summary>Gène des Anciens (étape 91) : analyse de sang, pouvoir éveillé (nom de fichier ; vide : aucun), missions faites depuis.</summary>
        public AncientGeneStatus gene;
        public string ancientPower = string.Empty;
        public int ancientMissions;
        /// <summary>À l'infirmerie pour l'éveil de son pouvoir, et non pour une blessure.</summary>
        public bool awakening;
        /// <summary>Séquelle (étape 96), vrai pendant qu'il la soigne à l'infirmerie, et vrai pour toujours une fois qu'il l'a surmontée.</summary>
        public Units.SoldierTrauma trauma;
        public bool treating;
        public bool hardened;
        /// <summary>Décorations reçues (étape 144), dans l'ordre.</summary>
        public List<SoldierMedal> medals = new List<SoldierMedal>();
        /// <summary>Passages dans le sarcophage goa'uld (étape 115) depuis sa dernière cure.</summary>
        public int sarcophagusUses;
        /// <summary>Nom du symbiote tok'ra qui partage son corps (étape 162 ; vide : aucun).</summary>
        public string symbiote = string.Empty;
        /// <summary>Qualités et défauts (étape 113, option Soldats inégaux).</summary>
        public SoldierTalent talent;

        /// <summary>Parcours daté (étape 166), tenu à jour par SoldierDiaries.</summary>
        public SoldierDiary diary = new SoldierDiary();

        /// <summary>« Ren « Faucon » Nakamura », ou le nom seul sans surnom.</summary>
        public string FullName => SoldierNicknames.Format(name, nickname);

        /// <summary>Surnom, ou nom sans surnom : comme en combat.</summary>
        public string ShortName => string.IsNullOrEmpty(nickname) ? name : nickname;

        public bool IsAlive => status != SoldierStatus.Dead;

        /// <summary>Compte à la base : ni mort, ni prisonnier de l'ennemi (étape 63).</summary>
        public bool IsInService => status != SoldierStatus.Dead && status != SoldierStatus.Captured;

        /// <summary>Peut partir en mission (ni mort, ni blessé, ni en expédition).</summary>
        public bool IsAvailable => status == SoldierStatus.Active;
    }

    /// <summary>
    /// Toutes les données d'une campagne, sauvegardées dans un fichier (CampaignSaveSystem).
    /// Classe C# simple (pas un composant Unity) : elle survit aux changements de scène dans CampaignSession.
    /// Les champs sont publics pour JsonUtility ; ils ne sont modifiés que par CampaignRules.
    /// </summary>
    [Serializable]
    public sealed class CampaignState
    {
        /// <summary>Version du format de sauvegarde (pour adapter les anciennes sauvegardes plus tard).</summary>
        public int version = 1;

        /// <summary>Date de départ de la campagne (jour 0).</summary>
        public int startYear;
        public int startMonth;
        public int startDay;

        /// <summary>Jours écoulés depuis le début de la campagne.</summary>
        public int day;

        /// <summary>Budget disponible, en dollars.</summary>
        public long budget;

        public int nextSoldierId = 1;
        /// <summary>Points de tactique à dépenser (étape 114, CampaignTactics).</summary>
        public int tacticsPoints;
        public int missionsWon;
        public int missionsLost;
        public List<SoldierRecord> soldiers = new List<SoldierRecord>();
        /// <summary>Ordre des soldats dans les listes, choisi par le joueur (étape 148).</summary>
        public SoldierSort soldierSort;

        /// <summary>Heure du jour (0 à 23) : l'horloge de la base fait avancer le temps heure par heure.</summary>
        public int hour;

        /// <summary>La base : étages, salles, emplacements creusés, couloirs construits et chantiers.</summary>
        public BaseFacility facility = new BaseFacility();

        /// <summary>Ancien format (livraison 27) : nombre d'étages. Repris dans facility par CampaignRules.EnsureBaseLayout.</summary>
        public int floorCount;

        /// <summary>Ancien format (livraison 27) : salles. Reprises dans facility par CampaignRules.EnsureBaseLayout, puis vidées.</summary>
        public List<BaseRoomRecord> rooms = new List<BaseRoomRecord>();

        // --- Budget (étape 29) : financement mensuel selon la confiance du gouvernement ---

        /// <summary>Faux dans les sauvegardes d'avant l'étape 29 : CampaignRules.EnsureFunding initialise alors les champs du budget.</summary>
        public bool fundingInitialized;

        /// <summary>Confiance du gouvernement, de 0 à 100 % : le financement mensuel en dépend.</summary>
        public int confidence;

        /// <summary>Dernier mois financé (année × 12 + mois − 1). Le bilan suivant tombe le 1er du mois d'après.</summary>
        public int lastFundedMonthIndex;

        /// <summary>Missions de la période en cours (remises à zéro à chaque bilan).</summary>
        public int periodVictories;
        public int periodDefeats;
        public int periodDeaths;

        /// <summary>Nombre de bilans d'affilée terminés avec un budget négatif.</summary>
        public int negativeReports;

        /// <summary>Vrai quand la campagne est perdue (trop de bilans négatifs d'affilée, ou Terre envahie : lossReason).</summary>
        public bool campaignLost;

        /// <summary>Bilans mensuels pas encore lus par le joueur (un bilan tombé pendant une mission s'affiche au retour).</summary>
        public List<FundingReport> pendingReports = new List<FundingReport>();

        // --- Personnel (étape 30) ---

        /// <summary>Candidats au recrutement du mois (renouvelés le 1er de chaque mois).</summary>
        public List<RecruitCandidate> candidates = new List<RecruitCandidate>();

        /// <summary>Mois du tirage des candidats (CampaignFunding.GetMonthIndex ; 0 = jamais tirés).</summary>
        public int candidatesMonthIndex;

        /// <summary>Recrues engagées, en route vers la base.</summary>
        public List<IncomingRecruit> incomingRecruits = new List<IncomingRecruit>();

        // --- Armurerie et équipe (étape 31) ---

        /// <summary>Vrai une fois le stock de départ donné et les soldats équipés (nouvelle partie ou ancienne sauvegarde).</summary>
        public bool armoryInitialized;

        /// <summary>Objets rangés à l'armurerie (non portés).</summary>
        public List<ArmoryStock> armory = new List<ArmoryStock>();

        /// <summary>Emplacements de l'équipe : identifiant du soldat, 0 = vide.</summary>
        public List<int> squadSlots = new List<int>();

        /// <summary>Vrai une fois l'équipe remplie la première fois.</summary>
        public bool squadInitialized;

        /// <summary>Équipes SG-1 à SG-4 (étape 126), dans l'ordre ; vide dans les sauvegardes d'avant.</summary>
        public List<SquadTeam> teams = new List<SquadTeam>();

        /// <summary>Bilan de la dernière mission (vide avant la première).</summary>
        public MissionReport lastMission;

        /// <summary>Toutes les missions terminées, de la plus ancienne à la plus récente (étape 61).</summary>
        public List<MissionLogEntry> missionLog = new List<MissionLogEntry>();

        /// <summary>Vrai tant que le RAPPORT DE MISSION n'a pas été lu à la base (le temps reste arrêté, étape 33).</summary>
        public bool missionReportPending;

        // --- Découverte des adresses (étape 35) ---

        /// <summary>Adresses trouvées par les super-ordinateurs, dans l'ordre de leur découverte.</summary>
        public List<DiscoveredAddress> discoveredAddresses = new List<DiscoveredAddress>();

        /// <summary>Calcul accumulé vers la prochaine adresse (1 point par super-ordinateur actif et par heure).</summary>
        public int discoveryPoints;

        /// <summary>Faux dans les sauvegardes d'avant l'étape 35 : CampaignDiscovery.EnsureDiscovery donne alors le super-ordinateur de départ.</summary>
        public bool discoveryInitialized;

        /// <summary>Moment de la dernière sauvegarde (heure réelle, en ticks UTC) : sert à « Continuer ».</summary>
        public long savedAtUtcTicks;

        // --- Sauvegarde et chargement (étape 36) ---

        /// <summary>Numéro de la campagne (1, 2, 3…) : regroupe ses sauvegardes. 0 : partie d'essai jamais sauvegardée.</summary>
        public int campaignId;
        /// <summary>Clé unique de la campagne (étape 160 ; vide pour une sauvegarde plus ancienne) : son numéro peut resservir si ses sauvegardes sont effacées.</summary>
        public string campaignKey = string.Empty;

        /// <summary>Difficulté choisie au début (étape 52) ; Vétéran pour une sauvegarde plus ancienne.</summary>
        public CampaignDifficulty difficulty;
        /// <summary>Options avancées choisies au début (étape 113) ; aucune pour une sauvegarde plus ancienne.</summary>
        public CampaignOption options;

        /// <summary>Mode Ironman : une seule sauvegarde, écrite automatiquement à chaque action ; pas de chargement en cours de partie.</summary>
        public bool ironman;
        /// <summary>Simulation d'entraînement (étape 155) : partie temporaire, jamais sauvegardée.</summary>
        public bool simulation;

        /// <summary>Vrai entre le départ en mission et le bilan : une sauvegarde faite à ce moment recharge directement la mission.</summary>
        public bool missionInProgress;

        /// <summary>Soldats envoyés dans la mission en cours (identifiants, dans l'ordre des positions de départ).</summary>
        public List<int> missionSquad = new List<int>();

        /// <summary>Désignation de la destination de la mission en cours.</summary>
        public string missionDestination = string.Empty;

        /// <summary>Scène de la mission en cours (vide : scène de mission des réglages).</summary>
        public string missionScene = string.Empty;

        /// <summary>Carte de la mission en cours (étape 40) : graine de la carte générée, type, environnement, ou carte de test.</summary>
        public MissionPlan missionPlan = new MissionPlan();

        /// <summary>Combat en cours au moment de la sauvegarde (étape 55) ; vide : la mission reprend à son départ.</summary>
        public MissionSnapshot missionSnapshot = new MissionSnapshot();

        /// <summary>Missions déjà faites sur chaque planète (étape 40d) : le type de la mission suivante en dépend.</summary>
        public List<AddressVisit> addressVisits = new List<AddressVisit>();

        // --- Matériaux, recherche et entraînement (étape 46) ---

        /// <summary>Matériaux récupérés en mission (CampaignMaterials).</summary>
        public int naquadah;
        public int trinium;

        /// <summary>Projets de recherche et programmes d'entraînement payés : en cours, mis de côté ou terminés.</summary>
        public List<ResearchProgress> research = new List<ResearchProgress>();

        /// <summary>Projet en cours au laboratoire et au centre d'entraînement (nom de fichier ; vide : aucun).</summary>
        public string activeResearch = string.Empty;
        /// <summary>
        /// Avance donnée par les dalles des Anciens déchiffrées (étape 125), en points de travail : le projet du laboratoire en prend ce qu'il lui
        /// faut, le reste attend le suivant.
        /// </summary>
        public int studyPoints;
        public string activeTraining = string.Empty;

        /// <summary>Fabrications commandées à l'atelier (étape 47), dans l'ordre : la première avance.</summary>
        public List<ProductionOrder> production = new List<ProductionOrder>();

        /// <summary>Ennemis éliminés par type, zone sécurisée (étape 47) : certaines recherches demandent d'en avoir vaincu un.</summary>
        public List<DefeatedEnemy> defeatedEnemies = new List<DefeatedEnemy>();

        /// <summary>Fiches d'ennemis déjà lues dans le journal (étape 116), par type.</summary>
        public List<string> readArchives = new List<string>();

        // --- Histoire (étape 48) ---

        /// <summary>Faux dans les sauvegardes d'avant l'étape 48 : CampaignStory.EnsureStory commence alors l'histoire.</summary>
        public bool storyInitialized;

        /// <summary>Nombre de chapitres accomplis, donc aussi numéro (à partir de 0) du chapitre en cours.</summary>
        public int storyChapter;

        /// <summary>Nouvelles de l'histoire pas encore lues : le temps reste arrêté.</summary>
        public List<StoryNews> storyNews = new List<StoryNews>();

        /// <summary>Préparatifs de l'invasion, en heures (StoryRules.HoursPerSegment heures par cran).</summary>
        public int invasionPoints;

        /// <summary>Heures avant le départ de la flotte (0 : elle n'est pas prête).</summary>
        public int invasionCountdown;

        /// <summary>Appel à l'aide d'un monde allié en cours (étape 49 ; vide : aucun).</summary>
        public DistressCall distress = new DistressCall();

        /// <summary>Soldats aux mains de l'ennemi (étape 63).</summary>
        public List<CapturedSoldier> captives = new List<CapturedSoldier>();

        /// <summary>Ennemis dans les cellules de la base (étape 80), dans l'ordre des interrogatoires.</summary>
        public List<EnemyPrisoner> enemyPrisoners = new List<EnemyPrisoner>();

        /// <summary>Décisions du commandant (étape 65).</summary>
        public DecisionState decisions = new DecisionState();

        /// <summary>Opération ennemie préparée ou en cours (étape 67).</summary>
        public OperationState operation = new OperationState();

        /// <summary>Vaisseau goa'uld en orbite, à aborder (étape 84).</summary>
        public ShipSighting ship = new ShipSighting();
        /// <summary>Monde envahi par les Réplicateurs, et taille de l'essaim (étape 85).</summary>
        public ReplicatorThreat replicators = new ReplicatorThreat();
        /// <summary>Ashrak lancé à nos trousses (étape 89).</summary>
        public AshrakHunt ashrak = new AshrakHunt();

        /// <summary>Vrai dès qu'un porteur du gène des Anciens a été trouvé (étape 91).</summary>
        public bool ancientGeneFound;

        /// <summary>Piste suivie, adresse après adresse (étape 74).</summary>
        public TrailState trail = new TrailState();

        /// <summary>Cohésion entre soldats et binômes (étape 64).</summary>
        public List<SoldierBond> bonds = new List<SoldierBond>();

        /// <summary>Heures avant le prochain appel à l'aide (0 : pas encore tiré).</summary>
        public int distressDelay;

        /// <summary>Attaques de la base par la porte (étape 56).</summary>
        public BaseAttackState baseAttack = new BaseAttackState();

        /// <summary>Base de repli, où le personnel est évacué si la base tombe (étape 123).</summary>
        public AlphaSiteState alphaSite = new AlphaSiteState();

        /// <summary>Heures avant que le commandement puisse envoyer d'autres volontaires (étape 50 ; 0 : tout de suite).</summary>
        public int supportDelay;

        /// <summary>Répit après un désastre (étape 88) : niveaux de menace en moins, et heures qu'il reste. Voir CampaignRespite.</summary>
        public int respiteLevels;
        public int respiteHours;

        /// <summary>Comptoir d'échange : offres et demande du mois (étape 58).</summary>
        public TradeState trade = new TradeState();

        /// <summary>Expéditions sans combat : propositions et équipe partie (étape 59).</summary>
        public ExpeditionState expedition = new ExpeditionState();

        /// <summary>Sonde envoyée avant une mission (étape 51 ; vide : aucune).</summary>
        public ProbeData probe = new ProbeData();

        /// <summary>Vrai quand le dernier chapitre est accompli.</summary>
        public bool campaignWon;

        /// <summary>Pourquoi la campagne est perdue (utilisé seulement si campaignLost est vrai).</summary>
        public CampaignLossReason lossReason;

        /// <summary>Vrai quand la campagne est terminée, gagnée ou perdue.</summary>
        public bool IsCampaignOver => campaignLost || campaignWon;

        /// <summary>Directive du mois (étape 98).</summary>
        public DirectiveState directives = new DirectiveState();

        /// <summary>Objectif du mois (étape 157).</summary>
        public GoalState goal = new GoalState();

        /// <summary>Spécialistes civils (étape 108).</summary>
        public StaffState staff = new StaffState();

        /// <summary>Sarcophage goa'uld de l'infirmerie (étape 115).</summary>
        public SarcophagusState sarcophagus = new SarcophagusState();

        /// <summary>Percée et inspiration en cours (étape 107).</summary>
        public InsightState insights = new InsightState();

        /// <summary>M.A.L.P. armé (étape 106).</summary>
        public VehicleState vehicle = new VehicleState();

        /// <summary>Le Trust : ses vols, notre enquête, et sa base si elle est trouvée (étape 145).</summary>
        public TrustState trust = new TrustState();
        /// <summary>Les dalles lues, l'avant-poste des Anciens et son E2PZ (étape 147).</summary>
        public OutpostState outpost = new OutpostState();
        /// <summary>Mondes sauvés qui ont signé un traité (étape 150).</summary>
        public List<Treaty> treaties = new List<Treaty>();
        /// <summary>Le Prométhée, premier vaisseau terrien (étape 164).</summary>
        public PrometheusState prometheus = new PrometheusState();
        /// <summary>F-302, éclaireurs ennemis et épave à fouiller (étape 138).</summary>
        public AirspaceState airspace = new AirspaceState();

        /// <summary>Points et paliers des alliances (étape 83).</summary>
        public AllianceState alliances = new AllianceState();

        /// <summary>Bonus des projets terminés et des alliances (recalculés par CampaignResearch.RefreshBonuses).</summary>
        public CampaignBonuses bonuses = new CampaignBonuses();

        /// <summary>Date du jour dans la campagne.</summary>
        public DateTime CurrentDate => new DateTime(startYear, startMonth, startDay).AddDays(day).AddHours(hour);

        /// <summary>Soldats de la base, blessés et équipe en expédition compris (pas les prisonniers) : lits, soldes, renforts.</summary>
        public int LivingSoldierCount
        {
            get
            {
                int count = 0;
                foreach (SoldierRecord soldier in soldiers)
                {
                    if (soldier.IsInService)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public SoldierRecord FindSoldier(int id)
        {
            foreach (SoldierRecord soldier in soldiers)
            {
                if (soldier.id == id)
                {
                    return soldier;
                }
            }
            return null;
        }
    }

    /// <summary>Résultat d'une mission, rapporté de la scène de combat vers la base.</summary>
    [Serializable]
    public sealed class MissionReport
    {
        public bool victory;
        public int turns;
        public List<int> sentSoldierIds = new List<int>();
        public List<int> deadSoldierIds = new List<int>();
        /// <summary>Binômes formés ou renforcés pendant la mission (étape 64).</summary>
        public List<BondNews> bondNews = new List<BondNews>();
        /// <summary>Soldats qui ont lancé au moins une grenade : leur objet est consommé.</summary>
        public List<int> grenadeUserIds = new List<int>();
        /// <summary>Désignation de la planète visitée (étape 32 ; vide pour les missions plus anciennes).</summary>
        public string destination = string.Empty;
        /// <summary>Détail par soldat envoyé (étape 33) : points de vie perdus, ennemis éliminés, chute à terre.</summary>
        public List<SoldierMissionResult> soldierResults = new List<SoldierMissionResult>();
        /// <summary>Confiance du gouvernement avant et après la mission (étape 33).</summary>
        public int confidenceBefore;
        public int confidenceAfter;
        /// <summary>Adresses découvertes par les super-ordinateurs pendant la mission (étape 35), affichées dans le rapport.</summary>
        public List<string> discoveredAddresses = new List<string>();
        /// <summary>Armes récupérées sur les ennemis éliminés, après une victoire (étape 38) : rangées à l'armurerie.</summary>
        public List<RecoveredItem> recoveredItems = new List<RecoveredItem>();

        /// <summary>Matériaux récupérés sur les ennemis éliminés (étape 46 ; après une victoire, bonus de recherche compris).</summary>
        public int naquadah;
        public int trinium;

        /// <summary>Le planeur a été abattu et son épave récupérée (étape 99) : ses matériaux sont dans naquadah et trinium.</summary>
        public bool gliderWreck;
        /// <summary>Un sarcophage goa'uld a été rapporté (étape 115).</summary>
        public bool sarcophagusFound;

        /// <summary>Caches ennemies rapportées (étape 71), même après une mission ratée.</summary>
        public int cacheNaquadah;
        /// <summary>Butin ramassé sur les ennemis (étape 167).</summary>
        public int lootNaquadah;
        public int lootTrinium;
        public int lootTactics;
        public int lootMoney;
        public int cacheTrinium;

        /// <summary>Ennemis éliminés par type, si la zone est sécurisée (étape 47).</summary>
        public List<DefeatedEnemy> defeatedEnemies = new List<DefeatedEnemy>();

        /// <summary>Histoire (étape 48) : chapitre accompli par cette mission (vide : aucun), crans retirés à l'invasion, flotte retenue.</summary>
        public string storyChapter = string.Empty;
        public int invasionReduced;
        public bool fleetDelayed;

        /// <summary>Appel à l'aide (étape 49) : monde perdu, ou matériaux offerts par ses habitants.</summary>
        public bool distressLost;
        public int giftNaquadah;
        public int giftTrinium;
        /// <summary>Évacuation d'un village (étape 105) : habitants sauvés, sur combien.</summary>
        public int villagersSaved;
        /// <summary>Un villageois sauvé travaille maintenant à la base (étape 108).</summary>
        public bool specialistJoined;
        public int villagersTotal;

        /// <summary>Habitants cachés dans un village ou une mine (étape 149).</summary>
        public InhabitantReport inhabitants = new InhabitantReport();

        /// <summary>Escorte (étape 154) : qui était l'émissaire, et son nom.</summary>
        public Objectives.EnvoyKind envoy;
        public string envoyName = string.Empty;

        /// <summary>Exploration (étape 125) : dalles déchiffrées et rapportées, prime comprise dans rewardMoney, et jours d'avance au laboratoire.</summary>
        public int slabsRead;
        public int studyDays;

        /// <summary>Équipe SG qui a fait cette mission (étape 126 ; 0 : une équipe de circonstance).</summary>
        public int teamNumber;

        /// <summary>
        /// Étape 63 : soldats laissés à terre et emmenés par l'ennemi ; puis, au retour d'une mission partie en libérer un : ce soldat, vrai
        /// s'il a été tué pendant l'opération, et le résultat.
        /// </summary>
        public List<int> capturedSoldierIds = new List<int>();

        /// <summary>Opération ennemie empêchée par cette mission (étape 67 ; vide : aucune).</summary>
        public string operationStopped = string.Empty;
        /// <summary>Ennemis capturés et ramenés (étape 80), et ce qu'ils sont devenus au retour (ligne du rapport, vide : aucun).</summary>
        public List<EnemyPrisoner> capturedEnemies = new List<EnemyPrisoner>();
        public string prisonerNews = string.Empty;
        /// <summary>Étape 83 : guerrier des Jaffas libres venu avec l'équipe (vide : aucun), vrai s'il n'en est pas revenu, et points d'alliance.</summary>
        public string allyName = string.Empty;
        public bool allyLost;
        /// <summary>Soldat ramené par le rayon des Asgard (vide : aucun).</summary>
        public string beamedName = string.Empty;
        public string allianceNews = string.Empty;
        /// <summary>Traité signé, scellé ou rompu par cette mission (étape 150 ; vide : aucun changement).</summary>
        public string treatyNews = string.Empty;
        /// <summary>Objectif du mois avancé ou atteint par cette mission (étape 157 ; vide : rien de neuf).</summary>
        public string goalNews = string.Empty;
        /// <summary>Un vaisseau goa'uld a été abordé avec succès (étape 84) ; ses matériaux sont dans giftNaquadah et giftTrinium.</summary>
        public bool shipTaken;
        /// <summary>L'hyperpropulsion qui servira de modèle au Prométhée est rapportée (étape 164).</summary>
        public bool engineTaken;
        /// <summary>L'épave d'un al'kesh a été vidée (étape 138) ; ses matériaux sont dans giftNaquadah et giftTrinium.</summary>
        public bool wreckSearched;
        /// <summary>Un F-302 a mitraillé une bande de terrain pour l'équipe (étape 140) ; son numéro et ses jours de révision.</summary>
        public bool airSupportUsed;
        public int airSupportFighter;
        public int airSupportRestDays;
        /// <summary>Mission sur un monde envahi par les Réplicateurs (étape 85).</summary>
        public bool infested;
        /// <summary>Mission contre le Trust (étape 145), son quartier général pris, et l'argent saisi.</summary>
        public bool trust;
        public bool trustHeadquarters;
        public long trustMoney;
        /// <summary>Mission à l'avant-poste des Anciens (étape 147) ; sinon, dalles lues depuis le début, et combien il en faut.</summary>
        public bool outpost;
        public int outpostSlabs;
        public int outpostNeeded;
        /// <summary>Ce que l'Ashrak est devenu pendant cette mission (étape 89), et la confiance gagnée s'il est vaincu.</summary>
        public AshrakOutcome ashrak;
        public int ashrakConfidence;
        /// <summary>Son voile a été rapporté (étape 118).</summary>
        public bool ashrakVeil;
        /// <summary>Pouvoirs des Anciens qui ont gagné un niveau (étape 91), un par ligne.</summary>
        public string ancientNews = string.Empty;
        /// <summary>Séquelle gardée par un soldat (étape 96 ; vide : aucune).</summary>
        public string traumaNews = string.Empty;
        /// <summary>Décorations gagnées pendant cette mission (étape 144 ; vide : aucune).</summary>
        public string medalNews = string.Empty;
        /// <summary>Faits d'armes de l'escouade (étape 114) : un point de tactique chacun.</summary>
        public TacticalFeat feats;
        /// <summary>M.A.L.P. armé (étape 106) : parti avec l'équipe, perdu, épave récupérée, points de vie à réparer, et ligne du rapport.</summary>
        public bool vehicleSent;
        public bool vehicleLost;
        public bool vehicleWreck;
        public int vehicleDamage;
        public string vehicleNews = string.Empty;
        /// <summary>Mission de capture (étape 81) : le chef est ramené vivant.</summary>
        public bool leaderCaptured;
        /// <summary>Piste commencée, avancée ou terminée par cette mission (étape 74 ; vide : aucune).</summary>
        public string trailNews = string.Empty;
        public int captiveSoldierId;
        /// <summary>Durée du répit gagné par ce désastre (étape 88 ; 0 : aucun).</summary>
        public int respiteHours;
        public bool captiveKilled;
        public CaptiveOutcome captiveOutcome;

        /// <summary>Défense de la base (étape 56) : générateur détruit, et prix de sa réparation.</summary>
        public bool baseGeneratorLost;
        public long repairCost;

        /// <summary>Recherches et programmes terminés pendant la mission (noms affichés).</summary>
        public List<string> finishedProjects = new List<string>();

        /// <summary>Type de la mission et raison de sa fin (étape 40d ; anciens bilans : élimination, sans raison).</summary>
        public MissionType missionType;
        public MissionEndReason endReason;
        /// <summary>Prisonnier ramené d'une mission de sauvetage réussie.</summary>
        public RescuedPrisoner rescued;
        /// <summary>Récompenses d'objectif données au retour (MissionRewards) : argent et adresse de la porte.</summary>
        public long rewardMoney;
        public string rewardAddress = string.Empty;
        /// <summary>Condition de la mission (étape 93) et prime qu'elle a rapportée.</summary>
        public MissionCondition condition;
        public long conditionMoney;

        /// <summary>Ajoute un exemplaire récupéré (regroupé par objet).</summary>
        public void AddRecovered(string itemId, string displayName, int count = 1)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0)
            {
                return;
            }
            recoveredItems ??= new List<RecoveredItem>();
            foreach (RecoveredItem item in recoveredItems)
            {
                if (item.itemId == itemId)
                {
                    item.count += count;
                    return;
                }
            }
            recoveredItems.Add(new RecoveredItem { itemId = itemId, displayName = displayName ?? itemId, count = count });
        }

        /// <summary>Résultat d'un soldat (null s'il n'est pas dans le détail).</summary>
        public SoldierMissionResult FindResult(int soldierId)
        {
            if (soldierResults == null)
            {
                return null;
            }
            foreach (SoldierMissionResult result in soldierResults)
            {
                if (result.soldierId == soldierId)
                {
                    return result;
                }
            }
            return null;
        }

        /// <summary>Vrai si ce bilan décrit une vraie mission (JsonUtility recrée un objet vide sinon).</summary>
        public bool IsValid => sentSoldierIds != null && sentSoldierIds.Count > 0;
    }

    /// <summary>Nombre d'ennemis d'un type éliminés (étape 47) : clé du type (« kull ») et nombre.</summary>
    [Serializable]
    public sealed class DefeatedEnemy
    {
        public string typeKey = string.Empty;
        public int count;

        /// <summary>Ajoute count ennemis d'un type dans une liste (regroupés par type).</summary>
        public static void Add(List<DefeatedEnemy> list, string key, int count)
        {
            if (list == null || string.IsNullOrEmpty(key) || count <= 0)
            {
                return;
            }
            DefeatedEnemy entry = list.Find(candidate => candidate != null && candidate.typeKey == key);
            if (entry == null)
            {
                entry = new DefeatedEnemy { typeKey = key };
                list.Add(entry);
            }
            entry.count += count;
        }

        public static int Count(List<DefeatedEnemy> list, string key)
        {
            DefeatedEnemy entry = list?.Find(candidate => candidate != null && candidate.typeKey == key);
            return entry != null ? entry.count : 0;
        }
    }

    /// <summary>Objet récupéré pendant une mission (étape 38) : identifiant du catalogue, nom affiché, nombre.</summary>
    [Serializable]
    public sealed class RecoveredItem
    {
        public string itemId;
        public string displayName;
        public int count;
    }

    /// <summary>Résultat d'un soldat à la fin d'une mission (étape 33).</summary>
    [Serializable]
    public sealed class SoldierMissionResult
    {
        public int soldierId;
        /// <summary>Points de vie perdus à la fin de la mission (tous, s'il est revenu à terre).</summary>
        public int missingHealth;
        public int maxHealth;
        /// <summary>Ennemis éliminés pendant la mission.</summary>
        public int kills;
        /// <summary>Vrai s'il est tombé à terre pendant la mission (et a survécu).</summary>
        public bool downed;
        /// <summary>Exploits, pour les décorations (étape 144) : il a relevé un camarade à terre ; il a vaincu un ennemi d'exception.</summary>
        public bool savedComrade;
        public bool defeatedChampion;
        /// <summary>Tirs, dégâts et cases parcourues (étape 156).</summary>
        public Combat.CombatRecord combat = new Combat.CombatRecord();
        /// <summary>Expérience gagnée pendant la mission (étape 34).</summary>
        public int xpGained;
        /// <summary>Grade avant et après la mission (promu s'ils diffèrent).</summary>
        public int rankBefore;
        public int rankAfter;
        /// <summary>Surnom gagné pendant cette mission (étape 61 ; vide : aucun).</summary>
        public string nickname = string.Empty;
    }
}
