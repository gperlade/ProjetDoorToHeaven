using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Réglages d'une nouvelle campagne (Assets/Data/Campaign/CampaignSettings.asset), modifiables dans l'Inspector :
    /// budget et date de départ, soldats de départ, classes connues, noms des scènes, nombre d'emplacements de sauvegarde.
    /// </summary>
    [CreateAssetMenu(fileName = "CampaignSettings", menuName = "Door to Heaven/Réglages de campagne")]
    public sealed class CampaignSettings : ScriptableObject
    {
        /// <summary>Un soldat présent au début de la campagne.</summary>
        [Serializable]
        public struct StartingSoldier
        {
            public string name;
            public SoldierClassData soldierClass;

            public StartingSoldier(string soldierName, SoldierClassData classData)
            {
                name = soldierName;
                soldierClass = classData;
            }
        }

        [Header("Départ")]
        [Tooltip("Budget au début de la campagne, en dollars.")]
        [SerializeField, Min(0)] private long startingBudget = 1000000;
        [SerializeField, Range(2000, 2100)] private int startYear = 2027;
        [SerializeField, Range(1, 12)] private int startMonth = 1;
        [SerializeField, Range(1, 28)] private int startDay = 1;
        [Tooltip("Soldats présents au début de la campagne, dans l'ordre de la liste. Seule la classe compte : le nom et la nationalité sont tirés au hasard à chaque nouvelle partie.")]
        [SerializeField] private StartingSoldier[] startingSoldiers = Array.Empty<StartingSoldier>();

        [Header("Données")]
        [Tooltip("Toutes les classes de soldats : une sauvegarde désigne une classe par le nom de son fichier.")]
        [SerializeField] private SoldierClassData[] classes = Array.Empty<SoldierClassData>();

        [Tooltip("Fiches des salles de la base (une par type).")]
        [SerializeField] private RoomData[] rooms = Array.Empty<RoomData>();

        [Header("Construction")]
        [Tooltip("Prix du creusement d'un emplacement de roche, en dollars.")]
        [SerializeField, Min(0)] private long digCost = 50000;
        [Tooltip("Durée du creusement, en jours.")]
        [SerializeField, Min(0)] private int digDays = 2;
        [Tooltip("Prix d'un couloir (sur un emplacement creusé), en dollars.")]
        [SerializeField, Min(0)] private long corridorCost = 25000;
        [Tooltip("Durée de construction d'un couloir, en jours.")]
        [SerializeField, Min(0)] private int corridorDays = 1;
        [Tooltip("Part du prix d'une salle rendue quand on la démolit, en pourcentage.")]
        [SerializeField, Range(0, 100)] private int demolishRefundPercent = 50;
        [Tooltip("Durée d'une démolition, en heures. Le remboursement est versé à la fin.")]
        [SerializeField, Min(0)] private int demolishHours = 6;

        [Header("Budget (bilan le 1er de chaque mois)")]
        [Tooltip("Financement mensuel à 100 % de confiance, en dollars.")]
        [SerializeField, Min(0)] private long baseFunding = 600000;
        [Tooltip("Part du financement versée même si la confiance est plus basse, en pourcentage (étape 57). 0 : pas de minimum.")]
        [SerializeField, Range(0, 100)] private int minFundingPercent = 40;
        [Tooltip("Confiance du gouvernement au début de la campagne, en pourcentage.")]
        [SerializeField, Range(0, 100)] private int startingConfidence = 60;
        [Tooltip("Confiance gagnée pour une mission réussie.")]
        [SerializeField] private int victoryConfidence = 5;
        [Tooltip("Confiance perdue pour une mission échouée (valeur négative).")]
        [SerializeField] private int defeatConfidence = -10;
        [Tooltip("Confiance perdue par soldat mort (valeur négative).")]
        [SerializeField] private int deathConfidence = -3;
        [Tooltip("Solde mensuelle d'un soldat vivant, en dollars.")]
        [SerializeField, Min(0)] private long soldierPay = 5000;
        [Tooltip("Nombre de bilans négatifs d'affilée qui mettent fin à la campagne.")]
        [SerializeField, Range(1, 6)] private int negativeReportsForDefeat = 2;

        [Header("Recrutement (étape 30)")]
        [Tooltip("Prix d'une recrue, en dollars.")]
        [SerializeField, Min(0)] private long recruitCost = 25000;
        [Tooltip("Délai d'arrivée d'une recrue à la base, en jours.")]
        [SerializeField, Min(0)] private int recruitArrivalDays = 3;
        [Tooltip("Nombre de candidats proposés chaque mois.")]
        [SerializeField, Range(1, 8)] private int candidateCount = 4;
        [Tooltip("Classes que peuvent avoir les candidats (le Jaffa n'en fait pas partie : il s'obtiendra autrement).")]
        [SerializeField] private SoldierClassData[] recruitableClasses = Array.Empty<SoldierClassData>();

        [Header("Armurerie (étape 31)")]
        [Tooltip("Catalogue de l'armurerie : armes, armures et objets, prix et stock de départ.")]
        [SerializeField] private ArmoryCatalog armoryCatalog;

        [Header("Porte des étoiles (étape 32)")]
        [Tooltip("Destinations fixes proposées par l'écran de la porte. Les super-ordinateurs en découvrent d'autres (étape 35).")]
        [SerializeField] private GateDestination[] destinations = Array.Empty<GateDestination>();
        [Tooltip("Mission de test (provisoire, étape 40) : la carte faite à la main ForestTest, proposée en dernier par la porte.")]
        [SerializeField] private GateDestination testDestination;
        [Tooltip("Proposer la mission de test à la porte. À décocher quand elle ne sera plus utile.")]
        [SerializeField] private bool showTestDestination = true;

        [Header("Découverte des adresses (étape 35)")]
        [Tooltip("Heures de calcul d'un seul super-ordinateur pour trouver une adresse (240 = 10 jours). Avec 2 super-ordinateurs actifs, 2 fois plus vite.")]
        [SerializeField, Min(1)] private int hoursPerAddress = 240;
        [Tooltip("Environnements tirés au hasard pour décrire une planète découverte (vide : liste proposée par le jeu).")]
        [SerializeField] private string[] discoveryEnvironments = Array.Empty<string>();
        [Tooltip("Détails tirés au hasard pour décrire une planète découverte (vide : liste proposée par le jeu).")]
        [SerializeField] private string[] discoveryDetails = Array.Empty<string>();

        [Header("Soins (étape 33)")]
        [Tooltip("Durée des soins par PV manquant au retour de mission, en heures (avec un lit d'infirmerie).")]
        [SerializeField, Min(1)] private int hoursPerMissingHealth = 48;
        [Tooltip("Les blessés sans lit d'infirmerie guérissent ce nombre de fois plus lentement.")]
        [SerializeField, Range(1, 5)] private int noBedSlowdown = 2;

        [Header("Fatigue (étape 86)")]
        [Tooltip("Jours de repos à prendre après chaque mission (0 : pas de fatigue).")]
        [SerializeField, Range(0, 30)] private int fatigueMissionDays = 7;
        [Tooltip("Jours de repos en plus pour toute l'équipe quand un camarade n'est pas revenu.")]
        [SerializeField, Range(0, 30)] private int fatigueLossDays = 3;
        [Tooltip("Au-delà de ce nombre de jours de repos à prendre, un soldat est fatigué.")]
        [SerializeField, Range(1, 30)] private int fatigueTiredDays = 8;
        [Tooltip("Au-delà de ce nombre de jours de repos à prendre, un soldat est épuisé.")]
        [SerializeField, Range(1, 60)] private int fatigueExhaustedDays = 16;
        [Tooltip("Points de précision perdus par un soldat fatigué, puis épuisé.")]
        [SerializeField, Range(0, 30)] private int fatigueTiredAim = 5;
        [SerializeField, Range(0, 30)] private int fatigueExhaustedAim = 10;
        [Tooltip("Chance en plus, en %, d'être secoué quand un camarade tombe : soldat fatigué, puis épuisé.")]
        [SerializeField, Range(0, 100)] private int fatigueTiredShaken = 10;
        [SerializeField, Range(0, 100)] private int fatigueExhaustedShaken = 25;

        [Header("Séquelles (étape 96) : un soldat gravement blessé peut en garder une, soignée à l'infirmerie")]
        [Tooltip("Chances sur 100 pour un soldat revenu à terre (tout à 0 : jamais de séquelle).")]
        [SerializeField, Range(0, 100)] private int traumaDownedChance = 35;
        [Tooltip("Chances sur 100 pour un soldat qui a perdu au moins la moitié de ses points de vie.")]
        [SerializeField, Range(0, 100)] private int traumaWoundedChance = 12;
        [Tooltip("Chances en plus pour un soldat épuisé.")]
        [SerializeField, Range(0, 100)] private int traumaExhaustedChance = 10;
        [Tooltip("Chances sur 100 pour un soldat libéré de l'ennemi.")]
        [SerializeField, Range(0, 100)] private int traumaCaptiveChance = 50;
        [Tooltip("Prix des soins, et jours dans un lit d'infirmerie.")]
        [SerializeField, Min(0)] private int traumaTreatmentCost = 10000;
        [SerializeField, Range(1, 30)] private int traumaTreatmentDays = 6;

        [Header("Décorations (étape 144) : un exploit en mission donne une médaille, et le choix d'un effet définitif")]
        [Tooltip("Décorations au plus après une mission. 0 : jamais de décoration.")]
        [SerializeField, Range(0, 6)] private int medalsPerMission = 2;
        [Tooltip("Décorations au plus par soldat.")]
        [SerializeField, Range(1, 6)] private int medalsPerSoldier = 3;
        [Tooltip("Missions pour la Médaille de l'Air, puis ennemis éliminés dans une même mission pour l'Étoile de bronze.")]
        [SerializeField, Range(1, 50)] private int medalAirMissions = 10;
        [SerializeField, Range(1, 20)] private int medalStarKills = 3;

        [Header("Sarcophage goa'uld (étape 115) : un blessé guéri tout de suite, au risque de devenir dépendant")]
        [Tooltip("Chances sur 100 d'en trouver un en battant un seigneur goa'uld, puis en abordant un vaisseau (0 et 0 : jamais).")]
        [SerializeField, Range(0, 100)] private int sarcophagusLordChance = 25;
        [SerializeField, Range(0, 100)] private int sarcophagusShipChance = 60;
        [Tooltip("Jours de recharge après chaque usage.")]
        [SerializeField, Range(1, 60)] private int sarcophagusRechargeDays = 10;
        [Tooltip("Chances sur 100 de dépendance ajoutées par chaque usage déjà fait sur le même soldat.")]
        [SerializeField, Range(0, 100)] private int sarcophagusAddictionChance = 40;

        [Header("Progression (étape 34)")]
        [Tooltip("Expérience, seuils et noms des grades. Les améliorations et les compétences de chaque grade sont dans la fiche de chaque classe.")]
        [SerializeField] private ProgressionSettings progression;

        [Header("Recherche et entraînement (étape 46)")]
        [Tooltip("Projets du laboratoire et programmes du centre d'entraînement, dans l'ordre d'affichage (Assets/Data/Research).")]
        [SerializeField] private ResearchData[] researchProjects = Array.Empty<ResearchData>();
        [Tooltip("Les soldats disponibles de cette classe accélèrent le laboratoire.")]
        [SerializeField] private SoldierClassData researcherClass;
        [Tooltip("Vitesse en plus par Scientifique disponible, en %.")]
        [SerializeField, Range(0, 50)] private int researcherBonusPercent = 10;
        [Tooltip("Nombre de Scientifiques comptés au plus.")]
        [SerializeField, Range(0, 20)] private int maxResearchers = 5;
        [Tooltip("Même aide pour les super-ordinateurs : classes des soldats qui déchiffrent les adresses (étape 75).")]
        [SerializeField] private SoldierClassData[] addressHelperClasses = Array.Empty<SoldierClassData>();
        [Tooltip("Même aide pour le centre d'entraînement : classe des instructeurs (étape 75).")]
        [SerializeField] private SoldierClassData trainerClass;

        [Header("Histoire (étape 48)")]
        [Tooltip("Chapitres de l'histoire, dans l'ordre (Assets/Data/Story). Le dernier gagne la campagne. Liste vide : campagne sans fin.")]
        [SerializeField] private StoryChapterData[] storyChapters = Array.Empty<StoryChapterData>();
        [Tooltip("Texte de la fenêtre CAMPAGNE GAGNÉE.")]
        [SerializeField, TextArea(4, 10)] private string storyEpilogue = string.Empty;
        [Tooltip("Les préparatifs de l'invasion avancent d'un cran tous les X jours.")]
        [SerializeField, Min(1)] private int invasionDaysPerSegment = 9;
        [Tooltip("Nombre de crans avant que la flotte soit prête.")]
        [SerializeField, Range(4, 20)] private int invasionSegments = 12;
        [Tooltip("Jours entre « la flotte est prête » et son départ (campagne perdue).")]
        [SerializeField, Min(1)] private int invasionCountdownDays = 20;
        [Tooltip("Crans retirés par une mission de sabotage ordinaire réussie.")]
        [SerializeField, Range(0, 6)] private int sabotageInvasionReduction = 1;

        [Header("Appels à l'aide (étape 49) : missions de défense d'un village allié")]
        [Tooltip("Proposer des missions de défense.")]
        [SerializeField] private bool distressCalls = true;
        [Tooltip("Premier appel : entre X et Y jours après le début de la campagne.")]
        [SerializeField] private Vector2Int firstDistressDays = new Vector2Int(14, 20);
        [Tooltip("Appels suivants : entre X et Y jours après la fin du précédent.")]
        [SerializeField] private Vector2Int distressDays = new Vector2Int(25, 40);
        [Tooltip("Jours pour répondre.")]
        [SerializeField, Range(1, 15)] private int distressAnswerDays = 5;
        [Tooltip("Chances sur 100 qu'un appel à l'aide soit une rafle : évacuer les villageois, au lieu de défendre leur générateur (étape 105).")]
        [SerializeField, Range(0, 100)] private int evacuationChance = 50;
        [Tooltip("Village sauvé : confiance gagnée en plus de celle d'une victoire.")]
        [SerializeField, Min(0)] private int distressSavedConfidence = 3;
        [Tooltip("Village sauvé : naquadah (x) et trinium (y) offerts.")]
        [SerializeField] private Vector2Int distressGift = new Vector2Int(8, 4);
        [Tooltip("Village sauvé : crans retirés à l'invasion.")]
        [SerializeField, Range(0, 6)] private int distressInvasionReduction = 1;
        [Tooltip("Village perdu ou appel sans réponse : confiance perdue.")]
        [SerializeField, Min(0)] private int distressLostConfidence = 5;
        [Tooltip("Village perdu ou appel sans réponse : crans gagnés par l'invasion.")]
        [SerializeField, Range(0, 6)] private int distressInvasionAdvance = 1;

        [Header("Renfort du commandement (étape 50) : filet de sécurité après une lourde défaite")]
        [Tooltip("S'il reste moins de soldats en vie (recrues en route comprises), le commandement envoie des volontaires gratuits pour revenir à ce nombre. 0 : jamais.")]
        [SerializeField, Range(0, 8)] private int supportSoldiers = 4;
        [Tooltip("Jours avant de pouvoir recevoir un autre renfort.")]
        [SerializeField, Min(1)] private int supportDelayDays = 30;
        [Tooltip("Armure donnée avec chaque volontaire (vide : aucune).")]
        [SerializeField] private Combat.ArmorData supportArmor;
        [Tooltip("Fonds d'urgence (étape 88) : quand un renfort arrive, le budget est ramené à cette somme s'il est plus bas. 0 : jamais.")]
        [SerializeField, Min(0)] private int supportBudget = 100000;

        [Header("Répit après un désastre (étape 88) : l'ennemi nous croit vaincus")]
        [Tooltip("Défaite où l'équipe a perdu au moins cette part de ses soldats, en %.")]
        [SerializeField, Range(1, 100)] private int respiteLossPercent = 50;
        [Tooltip("Niveaux de menace en moins à chaque désastre (le maximum dépend de la difficulté). 0 : jamais.")]
        [SerializeField, Range(0, 7)] private int respiteLevelsPerDisaster = 2;
        [Tooltip("Durée du répit, en jours.")]
        [SerializeField, Range(0, 120)] private int respiteDays = 30;

        [Header("Soldats capturés (étape 63) : un soldat laissé à terre est emmené par l'ennemi")]
        [Tooltip("Décoché : un soldat laissé derrière est mort.")]
        [SerializeField] private bool captivity = true;
        [Tooltip("Soldats emmenés au plus après une mission (les plus gradés) ; les autres sont morts.")]
        [SerializeField, Range(1, 6)] private int captivesPerMission = 2;
        [Tooltip("Sa trace est retrouvée entre X et Y jours après.")]
        [SerializeField] private Vector2Int captiveTraceDays = new Vector2Int(5, 10);
        [Tooltip("Jours pour aller le chercher, avant que l'ennemi l'emmène ailleurs.")]
        [SerializeField, Range(1, 30)] private int captiveAnswerDays = 8;
        [Tooltip("Nombre de fois où l'ennemi peut l'emmener ailleurs avant que sa trace soit perdue pour toujours.")]
        [SerializeField, Range(0, 5)] private int captiveTransfers = 1;
        [Tooltip("Confiance perdue s'il ne revient jamais.")]
        [SerializeField, Min(0)] private int captiveLostConfidence = 3;
        [Tooltip("Points de vie à soigner quand il revient.")]
        [SerializeField, Min(0)] private int captiveMissingHealth = 3;

        private CaptivityRules CreateCaptivityRules()
        {
            return !captivity ? null : new CaptivityRules
            {
                MaxPerMission = captivesPerMission, TraceMinDays = captiveTraceDays.x, TraceMaxDays = captiveTraceDays.y,
                AnswerDays = captiveAnswerDays, MaxTransfers = captiveTransfers, LostConfidence = captiveLostConfidence,
                MissingHealth = captiveMissingHealth
            };
        }

        [Header("Binômes (étape 64) : deux soldats qui partent souvent ensemble combattent mieux côte à côte")]
        [Tooltip("Décoché : aucun binôme.")]
        [SerializeField] private bool bonds = true;
        [Tooltip("Distance pour que le lien agisse, en cases.")]
        [SerializeField, Range(1, 20)] private int bondRadius = 6;
        [Tooltip("Points de cohésion : par mission ensemble (x), en plus si elle est gagnée (y), par expédition ensemble (z).")]
        [SerializeField] private Vector3Int bondPoints = new Vector3Int(1, 1, 2);
        [Tooltip("Quand l'un tombe : visée en plus pour l'autre (x), pendant ce nombre de tours (y).")]
        [SerializeField] private Vector2Int bondFallen = new Vector2Int(10, 2);
        [SerializeField] private BondLevel[] bondLevels = BondRules.CreateDefaultLevels();

        private BondRules CreateBondRules()
        {
            return !bonds || bondLevels == null || bondLevels.Length == 0 ? null : new BondRules
            {
                Radius = bondRadius, MissionPoints = bondPoints.x, VictoryPoints = bondPoints.y, ExpeditionPoints = bondPoints.z,
                FallenAim = bondFallen.x, FallenTurns = bondFallen.y, Levels = bondLevels
            };
        }

        [Header("Décisions (étape 65) : des situations où le commandant doit choisir")]
        [Tooltip("Fichiers de Assets/Data/Decisions. Liste vide : aucune décision.")]
        [SerializeField] private CampaignDecisionData[] decisions = Array.Empty<CampaignDecisionData>();
        [Tooltip("La première arrive entre ces deux jours de campagne.")]
        [SerializeField] private Vector2Int decisionFirstDay = new Vector2Int(8, 12);
        [Tooltip("Jours entre deux décisions (minimum, maximum).")]
        [SerializeField] private Vector2Int decisionDelayDays = new Vector2Int(12, 20);
        [Tooltip("Points de vie perdus par un soldat blessé dans une décision.")]
        [SerializeField, Range(1, 8)] private int decisionWound = 3;

        public CampaignDecisionData[] Decisions => decisions;

        /// <summary>Outils d'éditeur, tests.</summary>
        public void SetDecisions(CampaignDecisionData[] list)
        {
            decisions = list ?? Array.Empty<CampaignDecisionData>();
            storyRules = null;
        }

        private DecisionRules CreateDecisionRules()
        {
            if (decisions == null || decisions.Length == 0)
            {
                return null;
            }
            DecisionRules rules = CreateEffectRules();
            rules.Decisions = decisions;
            rules.FirstDayMin = decisionFirstDay.x;
            rules.FirstDayMax = decisionFirstDay.y;
            rules.DelayMin = decisionDelayDays.x;
            rules.DelayMax = decisionDelayDays.y;
            return rules;
        }

        /// <summary>De quoi appliquer les effets d'une décision ou la récompense d'une piste.</summary>
        private DecisionRules CreateEffectRules()
        {
            return new DecisionRules
            {
                WoundHealth = decisionWound, Medical = MedicalRules, Progression = ProgressionRules, Discovery = DiscoveryRules,
                Recruitment = RecruitmentRules
            };
        }

        [Header("Pistes (étape 74) : des adresses qui se suivent, avec une récompense au bout")]
        [Tooltip("Fichiers de Assets/Data/Trails. Liste vide : aucune piste.")]
        [SerializeField] private TrailData[] trails = Array.Empty<TrailData>();
        [Tooltip("Chances, en %, qu'une mission ordinaire réussie donne le premier indice d'une piste.")]
        [SerializeField, Range(0, 100)] private int trailChance = 40;
        [Tooltip("Premier jour de campagne où un indice peut être trouvé (x), et jours d'attente après la fin d'une piste (y).")]
        [SerializeField] private Vector2Int trailDays = new Vector2Int(8, 12);

        public TrailData[] Trails => trails;

        /// <summary>Outils d'éditeur, tests.</summary>
        public void SetTrails(TrailData[] list)
        {
            trails = list ?? Array.Empty<TrailData>();
            storyRules = null;
        }

        private TrailRules CreateTrailRules()
        {
            return trails == null || trails.Length == 0 ? null : new TrailRules
            {
                Trails = trails, Chance = trailChance, FirstDay = trailDays.x, DelayDays = trailDays.y, Rewards = CreateEffectRules(),
                TestDesignation = testDestination != null ? testDestination.Designation : string.Empty
            };
        }

        [Header("Ennemis capturés (étape 80) : interrogés dans les cellules du poste de sécurité")]
        [Tooltip("Cellules de chaque poste de sécurité.")]
        [SerializeField, Range(1, 6)] private int cellsPerSecurityPost = 2;
        [Tooltip("Prisonnier remis au commandement, faute de cellule : dollars (x) et confiance (y).")]
        [SerializeField] private Vector2Int prisonerTransfer = new Vector2Int(20000, 1);
        [Tooltip("Durée et résultats possibles pour chaque type d'ennemi. Liste vide : tous sont remis au commandement.")]
        [SerializeField] private InterrogationProfile[] interrogations = InterrogationRules.CreateDefaults();

        private InterrogationRules CreateInterrogationRules()
        {
            return new InterrogationRules
            {
                Profiles = interrogations ?? Array.Empty<InterrogationProfile>(), CellsPerPost = cellsPerSecurityPost,
                TransferBudget = prisonerTransfer.x, TransferConfidence = prisonerTransfer.y, Rewards = CreateEffectRules()
            };
        }

        [Header("Pièces d'armes (étape 100) : trouvées en mission, montées sur l'arme principale")]
        [Tooltip("Chance qu'un officier éliminé en laisse une, en %. Une au plus par mission ; un Ashrak en laisse toujours une.")]
        [SerializeField, Range(0, 100)] private int moduleOfficerChance = 35;
        [Tooltip("Chance que chaque cache ennemie prise en contienne une, en %.")]
        [SerializeField, Range(0, 100)] private int moduleCacheChance = 15;
        [Tooltip("Valeur d'une pièce pour le comptoir d'échange, en dollars.")]
        [SerializeField, Min(0)] private long moduleValue = 15000;

        public ModuleRules ModuleRules
        {
            get
            {
                var ids = new List<string>();
                foreach (ArmoryOffer offer in ArmoryRules.Offers)
                {
                    if (offer.Slot == EquipmentSlot.Module)
                    {
                        ids.Add(offer.Id);
                    }
                }
                return new ModuleRules { Ids = ids, OfficerChance = moduleOfficerChance, CacheChance = moduleCacheChance };
            }
        }

        [Header("Directives du mois (étape 98) : une politique à choisir après chaque bilan")]
        [SerializeField] private DirectiveRules directives = new DirectiveRules();

        [Header("Objectif du mois (étape 157) : ce que le gouvernement demande avec chaque bilan")]
        [SerializeField] private GoalRules goals = new GoalRules();

        [Header("Alliances (étape 83) : Tok'ra, Jaffas libres, Asgard")]
        [SerializeField] private AllianceRules alliances = new AllianceRules();

        /// <summary>Alliances, avec de quoi donner les cadeaux des paliers.</summary>
        private AllianceRules GetAllianceRules()
        {
            alliances ??= new AllianceRules();
            alliances.Rewards = CreateEffectRules();
            return alliances;
        }

        [Header("Opérations ennemies (étape 67) : ce que l'ennemi prépare, et qu'une mission peut empêcher")]
        [Tooltip("Décoché : aucune opération.")]
        [SerializeField] private bool enemyOperationsEnabled = true;
        [Tooltip("La première est découverte entre ces deux jours de campagne.")]
        [SerializeField] private Vector2Int operationFirstDay = new Vector2Int(26, 32);
        [Tooltip("Jours pour l'empêcher (x), puis durée de ses effets (y).")]
        [SerializeField] private Vector2Int operationDays = new Vector2Int(8, 31);
        [Tooltip("Jours entre la fin d'une opération et la suivante (minimum, maximum).")]
        [SerializeField] private Vector2Int operationDelayDays = new Vector2Int(16, 26);
        [Tooltip("Confiance gagnée quand une opération est empêchée, en plus de celle de la victoire.")]
        [SerializeField, Range(0, 20)] private int operationStoppedConfidence = 2;
        [SerializeField] private EnemyOperation[] enemyOperations = OperationRules.CreateDefaults();

        private OperationRules CreateOperationRules()
        {
            return !enemyOperationsEnabled || enemyOperations == null || enemyOperations.Length == 0 ? null : new OperationRules
            {
                Operations = enemyOperations, FirstDayMin = operationFirstDay.x, FirstDayMax = operationFirstDay.y,
                PrepareDays = operationDays.x, DurationDays = operationDays.y,
                DelayMin = operationDelayDays.x, DelayMax = operationDelayDays.y, StoppedConfidence = operationStoppedConfidence
            };
        }

        [Header("Attaque de la base (étape 56) : l'ennemi arrive par notre porte des étoiles")]
        [Tooltip("La base peut être attaquée.")]
        [SerializeField] private bool baseAttacks = true;
        [Tooltip("Crans des préparatifs de l'invasion qui déclenchent chaque attaque : autant d'attaques que de lignes.")]
        [SerializeField] private int[] baseAttackSegments = { 5, 9 };
        [Tooltip("La première attaque est annoncée au plus tard ce jour-là, même si l'invasion est retardée (0 : jamais).")]
        [SerializeField, Min(0)] private int firstBaseAttackDay = 60;
        [Tooltip("Jours entre l'alerte et l'attaque : entre X et Y, tirés au hasard.")]
        [SerializeField] private Vector2Int baseAttackDays = new Vector2Int(5, 9);
        [Tooltip("L'attaque attend qu'il y ait ce nombre de soldats en bonne santé.")]
        [SerializeField, Range(1, 6)] private int baseAttackMinSoldiers = 3;
        [Tooltip("Attaque repoussée : confiance gagnée en plus de celle d'une victoire.")]
        [SerializeField, Min(0)] private int baseDefendedConfidence = 5;
        [Tooltip("Attaque repoussée : crans retirés à l'invasion.")]
        [SerializeField, Range(0, 6)] private int baseDefendedInvasionReduction = 1;
        [Tooltip("Générateur détruit pendant l'attaque : prix de la réparation.")]
        [SerializeField, Min(0)] private long baseGeneratorRepairCost = 150000;
        [Tooltip("Générateur détruit pendant l'attaque : confiance perdue.")]
        [SerializeField, Min(0)] private int baseGeneratorConfidence = 3;
        [Tooltip("Coché : si la base tombe, la campagne est perdue (comme dans XCOM). Décoché : seulement de la confiance en moins.")]
        [SerializeField] private bool baseLossEndsCampaign = true;
        [Tooltip("Confiance perdue si la base tombe et que la campagne continue.")]
        [SerializeField, Min(0)] private int baseLossConfidence = 15;

        private BaseAttackRules CreateBaseAttackRules()
        {
            return !baseAttacks ? null : new BaseAttackRules
            {
                Segments = baseAttackSegments, FirstDay = firstBaseAttackDay, MinDays = baseAttackDays.x, MaxDays = baseAttackDays.y,
                MinSoldiers = baseAttackMinSoldiers, VictoryConfidence = baseDefendedConfidence, InvasionReduction = baseDefendedInvasionReduction,
                GeneratorRepairCost = baseGeneratorRepairCost, GeneratorConfidence = baseGeneratorConfidence,
                LossEndsCampaign = baseLossEndsCampaign, LossConfidence = baseLossConfidence
            };
        }

        private SupportRules CreateSupportRules(int soldiers)
        {
            return supportSoldiers <= 0 || soldiers <= 0 ? null : new SupportRules(soldiers, supportDelayDays, ArmoryCatalog.GetId(supportArmor), RecruitmentRules,
                state => CampaignSupport.GetVolunteerRank(CampaignThreat.GetLevel(state, this)), supportBudget);
        }

        private DistressRules CreateDistressRules()
        {
            return !distressCalls ? null : new DistressRules
            {
                FirstMinDays = firstDistressDays.x, FirstMaxDays = firstDistressDays.y, MinDays = distressDays.x, MaxDays = distressDays.y,
                AnswerDays = distressAnswerDays, EvacuationChance = evacuationChance, SavedConfidence = distressSavedConfidence, GiftNaquadah = distressGift.x,
                GiftTrinium = distressGift.y, InvasionReduction = distressInvasionReduction, LostConfidence = distressLostConfidence,
                InvasionAdvance = distressInvasionAdvance, AlliedChance = treatyMaxWorlds > 0 ? treatyAttackChance : 0
            };
        }

        [Header("Site Alpha (étape 123) : une base de repli si la nôtre tombe")]
        [SerializeField] private AlphaSiteRules alphaSite = new AlphaSiteRules();

        private AlphaSiteRules GetAlphaSiteRules()
        {
            alphaSite ??= new AlphaSiteRules();
            alphaSite.Recruitment = RecruitmentRules;
            return alphaSite;
        }

        [Header("Vaisseaux goa'uld à aborder (étape 84)")]
        [Tooltip("De temps en temps, un ha'tak s'arrête quelques jours et peut être abordé par sa porte.")]
        [SerializeField] private bool shipBoarding = true;
        [Tooltip("Premier vaisseau : entre X et Y jours après le début de la campagne.")]
        [SerializeField] private Vector2Int firstShipDays = new Vector2Int(30, 38);
        [Tooltip("Vaisseaux suivants : entre X et Y jours après le départ du précédent.")]
        [SerializeField] private Vector2Int shipDays = new Vector2Int(28, 42);
        [Tooltip("Jours pendant lesquels il reste en orbite.")]
        [SerializeField, Range(1, 20)] private int shipStayDays = 8;
        [Tooltip("Abordage réussi : naquadah (x) et trinium (y) pris à bord.")]
        [SerializeField] private Vector2Int shipCargo = new Vector2Int(12, 12);
        [Tooltip("Abordage réussi : crans retirés à l'invasion.")]
        [SerializeField, Range(0, 6)] private int shipInvasionReduction = 1;

        private ShipRules CreateShipRules()
        {
            return !shipBoarding ? null : new ShipRules
            {
                FirstMinDays = firstShipDays.x, FirstMaxDays = firstShipDays.y, MinDays = shipDays.x, MaxDays = shipDays.y,
                StayDays = shipStayDays, TrackedDays = prometheusShipDays, Naquadah = shipCargo.x, Trinium = shipCargo.y, InvasionReduction = shipInvasionReduction
            };
        }

        [Header("Réplicateurs (étape 85)")]
        [Tooltip("De temps en temps, un monde est envahi par les Réplicateurs ; s'il est abandonné, l'essaim grandit.")]
        [SerializeField] private bool replicatorWorlds = true;
        [Tooltip("Premier monde envahi : entre X et Y jours après le début de la campagne.")]
        [SerializeField] private Vector2Int firstReplicatorDays = new Vector2Int(48, 58);
        [Tooltip("Mondes suivants : entre X et Y jours après la fin du précédent.")]
        [SerializeField] private Vector2Int replicatorDays = new Vector2Int(34, 48);
        [Tooltip("Jours de moins avant le monde suivant, par taille d'essaim (0 à 3).")]
        [SerializeField, Range(0, 12)] private int replicatorDaysPerSwarm = 6;
        [Tooltip("Jours pour intervenir.")]
        [SerializeField, Range(1, 30)] private int replicatorStayDays = 12;
        [Tooltip("Monde nettoyé : trinium tiré des blocs.")]
        [SerializeField, Min(0)] private int replicatorTrinium = 10;
        [Tooltip("Chances sur 100 que l'essaim soit à bord d'un vaisseau à la dérive au lieu d'une planète.")]
        [SerializeField, Range(0, 100)] private int replicatorShipChance = 35;
        [Tooltip("Étape 129 : taille de l'essaim (1 à 3) à partir de laquelle un monde abandonné envoie les Réplicateurs attaquer la base. 0 : jamais.")]
        [SerializeField, Range(0, 3)] private int replicatorBaseSwarm = 2;

        private ReplicatorRules CreateReplicatorRules()
        {
            return !replicatorWorlds ? null : new ReplicatorRules
            {
                FirstMinDays = firstReplicatorDays.x, FirstMaxDays = firstReplicatorDays.y, MinDays = replicatorDays.x, MaxDays = replicatorDays.y,
                DaysPerSwarm = replicatorDaysPerSwarm, StayDays = replicatorStayDays, Trinium = replicatorTrinium, ShipChance = replicatorShipChance,
                BaseSwarm = replicatorBaseSwarm
            };
        }

        [Header("Ashrak (étape 89) : un assassin invisible suit nos équipes")]
        [Tooltip("De temps en temps, l'ennemi envoie un Ashrak. Il peut surgir dans n'importe quelle mission, jusqu'à sa mort ou sa capture.")]
        [SerializeField] private bool ashrakHunts = true;
        [Tooltip("Premier Ashrak : entre X et Y jours après le début de la campagne.")]
        [SerializeField] private Vector2Int firstAshrakDays = new Vector2Int(36, 46);
        [Tooltip("Suivant : entre X et Y jours après la mort ou la capture du précédent.")]
        [SerializeField] private Vector2Int ashrakDays = new Vector2Int(35, 55);
        [Tooltip("Ashraks envoyés pendant toute la campagne, au plus.")]
        [SerializeField, Range(0, 10)] private int maxAshraks = 3;
        [Tooltip("Chances sur 100 qu'il vienne dans une mission.")]
        [SerializeField, Range(0, 100)] private int ashrakChance = 35;
        [Tooltip("Chances en plus après chaque mission où il n'est pas venu.")]
        [SerializeField, Range(0, 100)] private int ashrakChancePerMission = 25;
        [Tooltip("Ashrak vaincu : confiance gagnée.")]
        [SerializeField, Range(0, 30)] private int ashrakConfidence = 5;
        [Tooltip("Ashrak vaincu : crans retirés à l'invasion.")]
        [SerializeField, Range(0, 6)] private int ashrakInvasionReduction = 1;

        private AshrakRules CreateAshrakRules()
        {
            return !ashrakHunts ? null : new AshrakRules
            {
                FirstMinDays = firstAshrakDays.x, FirstMaxDays = firstAshrakDays.y, MinDays = ashrakDays.x, MaxDays = ashrakDays.y,
                MaxHunters = maxAshraks, Chance = ashrakChance, ChancePerQuietMission = ashrakChancePerMission,
                Confidence = ashrakConfidence, InvasionReduction = ashrakInvasionReduction
            };
        }

        [Header("Conditions de mission (étape 93) : météo et situations particulières")]
        [Tooltip("Chances sur 100 qu'une mission ait une condition particulière (0 : jamais). Jamais à la première mission.")]
        [SerializeField, Range(0, 100)] private int conditionChance = 50;
        [Tooltip("Prime pour une victoire contre une garnison renforcée, en dollars.")]
        [SerializeField, Min(0)] private int garrisonReward = 40000;

        public int ConditionChance => conditionChance;

        [Header("Canons de défense goa'uld (étape 94)")]
        [Tooltip("Chances sur 100 qu'un canon remplace un garde, à partir du niveau de menace 3 (deux canons à partir du niveau 6). 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int cannonChance = 35;

        public int CannonChance => cannonChance;

        [Header("Anneaux de transport sur la carte (étape 97)")]
        [Tooltip("Chances sur 100 que la carte ait deux plateformes d'anneaux, à partir du niveau de menace 2 (le double à bord d'un vaisseau). 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int ringChance = 30;

        public int RingChance => ringChance;

        [Header("Guetteur sur un toit (étape 103)")]
        [Tooltip("Chances sur 100 qu'un garde du site soit posté sur un toit, à partir du niveau de menace 2, si le site a un toit plat avec une échelle. 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int lookoutChance = 50;

        public int LookoutChance => lookoutChance;

        [Header("Maisons à étage (étape 146)")]
        [Tooltip("Part des maisons à toit plat, avec une échelle, qui reçoivent un étage (villages, dépendances des temples, donjons). 0 : aucune.")]
        [SerializeField, Range(0, 100)] private int upperFloorShare = Maps.UpperFloorRules.DefaultShare;

        public int UpperFloorShare => upperFloorShare;

        [Header("Habitants cachés (étape 149)")]
        [Tooltip("Habitants cachés dans un village, ou mineurs captifs dans une mine, que les soldats peuvent aider et à qui ils peuvent parler. 0 : aucun.")]
        [SerializeField, Range(0, 6)] private int inhabitants = Maps.InhabitantRules.DefaultCount;

        public int Inhabitants => inhabitants;

        [Header("Infiltrés (étape 112) : un Goa'uld caché parmi les villageois à évacuer")]
        [Tooltip("Chances sur 100 qu'un villageois soit un Goa'uld, à partir du niveau de menace 3 (parfois deux à partir du niveau 6). 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int infiltratorChance = 65;

        public int InfiltratorChance => infiltratorChance;

        [Header("Prêtre goa'uld (étape 119) : son Nish'ta retourne un soldat contre les siens")]
        [Tooltip("Chances sur 100 qu'un prêtre remplace un garde, à partir du niveau de menace 4 (25 de plus à partir du niveau 6). 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int priestChance = 35;

        public int PriestChance => priestChance;

        [Header("Tireur d'élite (étape 137) : il vise un soldat pendant un tour, et tire au suivant")]
        [Tooltip("Chances sur 100 qu'un tireur d'élite remplace un garde du site, à partir du niveau de menace 3 (20 de plus à partir du niveau 6). 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int sniperChance = 35;

        public int SniperChance => sniperChance;

        [Header("Lieux de mission (étape 143) : mine de naquadah, pyramide, forteresse")]
        [Tooltip("Chances sur 100 qu'une mission se passe dans un de ces lieux au lieu d'un village, d'un temple, d'un camp ou d'un avant-poste. 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int newSiteChance = 40;

        public int NewSiteChance => newSiteChance;

        [Header("Gène des Anciens (étape 91) : quelques soldats ont un pouvoir à éveiller")]
        [Tooltip("Pouvoirs proposés à un porteur (Assets/Data/Skills/Skill_Ancient…). Vide : personne ne porte le gène.")]
        [SerializeField] private SkillData[] ancientPowers = Array.Empty<SkillData>();
        [Tooltip("Chances sur 100 qu'un humain porte le gène (au moins un porteur à la fin de la recherche).")]
        [SerializeField, Range(0, 100)] private int geneCarrierChance = 30;
        [Tooltip("Prix de l'éveil d'un pouvoir, en dollars.")]
        [SerializeField, Min(0)] private int awakeningCost = 30000;
        [Tooltip("Jours passés dans un lit d'infirmerie pour l'éveil.")]
        [SerializeField, Range(0, 30)] private int awakeningDays = 8;
        [Tooltip("Missions à faire pour que le pouvoir gagne un niveau (3 niveaux).")]
        [SerializeField, Range(1, 10)] private int missionsPerAncientLevel = 3;

        /// <summary>Outils d'éditeur, tests : pouvoirs des Anciens.</summary>
        public void SetAncientPowers(SkillData[] powers)
        {
            ancientPowers = powers ?? Array.Empty<SkillData>();
            storyRules = null;
        }

        public SkillData[] AncientPowers => ancientPowers;

        private AncientRules CreateAncientRules()
        {
            return ancientPowers == null || ancientPowers.Length == 0 ? null : new AncientRules
            {
                Powers = ancientPowers, CarrierChance = geneCarrierChance, AwakeningCost = awakeningCost, AwakeningDays = awakeningDays,
                MissionsPerLevel = missionsPerAncientLevel
            };
        }

        [Header("M.A.L.P. armé (étape 106) : sa fiche est dans sa fabrication, à l'atelier")]
        [Tooltip("Jours de réparation par point de vie perdu en mission.")]
        [SerializeField, Range(0, 10)] private int vehicleRepairDays = 1;
        [Tooltip("Trinium repris sur son épave quand la zone est sécurisée.")]
        [SerializeField, Min(0)] private int vehicleWreckTrinium = 4;

        private VehicleRules CreateVehicleRules()
        {
            return new VehicleRules { Data = VehicleData, RepairDaysPerPoint = vehicleRepairDays, WreckTrinium = vehicleWreckTrinium };
        }

        /// <summary>Fiche du véhicule que l'atelier sait construire (null : aucun).</summary>
        public SoldierClassData VehicleData
        {
            get
            {
                foreach (WorkshopRecipe recipe in workshopRecipes ?? Array.Empty<WorkshopRecipe>())
                {
                    if (recipe != null && recipe.IsVehicle)
                    {
                        return recipe.Vehicle;
                    }
                }
                return null;
            }
        }

        [Header("Espace aérien (étape 138) : des al'kesh à intercepter avec des F-302")]
        [Tooltip("De temps en temps, un al'kesh vient photographier nos défenses.")]
        [SerializeField] private bool enemyScouts = true;
        [Tooltip("Premier éclaireur : entre X et Y jours après le début de la campagne.")]
        [SerializeField] private Vector2Int firstScoutDays = new Vector2Int(44, 54);
        [Tooltip("Éclaireurs suivants : entre X et Y jours après le précédent.")]
        [SerializeField] private Vector2Int scoutDays = new Vector2Int(26, 40);
        [Tooltip("Jours que l'al'kesh passe au-dessus de la Terre (étape 174) : un F-302 dure 7 jours à construire.")]
        [SerializeField, Range(1, 25)] private int scoutStayDays = 10;
        [Tooltip("Confiance perdue quand il repart avec ses images (rien pour le tout premier, si la base n'a pas de F-302).")]
        [SerializeField, Range(0, 30)] private int scoutPassedConfidence = 4;
        [Tooltip("Confiance gagnée quand il est abattu.")]
        [SerializeField, Range(0, 30)] private int scoutShotDownConfidence = 3;
        [Tooltip("Places du hangar : F-302 au plus.")]
        [SerializeField, Range(1, 3)] private int maxFighters = 3;
        [Tooltip("Coque d'un F-302.")]
        [SerializeField, Range(1, 20)] private int fighterHull = 6;
        [Tooltip("Jours de réparation par point de coque perdu.")]
        [SerializeField, Range(0, 10)] private int fighterRepairDays = 2;
        [Tooltip("Coque de l'al'kesh : menace 1 à 3, 4 à 6, 7 et 8.")]
        [SerializeField] private Vector3Int scoutHulls = new Vector3Int(10, 17, 23);
        [Tooltip("Passes avant qu'il saute en hyperespace.")]
        [SerializeField, Range(1, 10)] private int interceptionRounds = 5;
        [Tooltip("Naquadah dépensé par un missile.")]
        [SerializeField, Range(0, 20)] private int missileNaquadah = 2;
        [Tooltip("Jours pour fouiller l'épave d'un al'kesh abattu.")]
        [SerializeField, Range(1, 30)] private int wreckDays = 9;
        [Tooltip("Épave fouillée : naquadah (X) et trinium (Y) récupérés, en plus du reste.")]
        [SerializeField] private Vector2Int wreckMaterials = new Vector2Int(8, 14);
        [Tooltip("Épave fouillée : jours de travail offerts au laboratoire.")]
        [SerializeField, Range(0, 20)] private int wreckLabDays = 3;

        [Tooltip("Étape 140 : dégâts de chaque tir d'un F-302 en appui pendant une mission. 0 : pas d'appui.")]
        [SerializeField, Range(0, 10)] private int airSupportDamage = 4;
        [Tooltip("Jours de révision du F-302 après un appui.")]
        [SerializeField, Range(0, 30)] private int airSupportRestDays = 6;

        /// <summary>Règles de l'espace aérien (null : aucun éclaireur).</summary>
        private AirspaceRules CreateAirspaceRules()
        {
            return !enemyScouts ? null : new AirspaceRules
            {
                FirstMinDays = firstScoutDays.x, FirstMaxDays = firstScoutDays.y, MinDays = scoutDays.x, MaxDays = scoutDays.y, StayDays = scoutStayDays,
                PassedConfidence = scoutPassedConfidence, ShotDownConfidence = scoutShotDownConfidence, MaxFighters = maxFighters,
                FighterHull = fighterHull, RepairDaysPerPoint = fighterRepairDays, Rounds = interceptionRounds, MissileNaquadah = missileNaquadah,
                ScoutHulls = new[] { Mathf.Max(1, scoutHulls.x), Mathf.Max(1, scoutHulls.y), Mathf.Max(1, scoutHulls.z) },
                WreckDays = wreckDays, WreckNaquadah = wreckMaterials.x, WreckTrinium = wreckMaterials.y, WreckLabDays = wreckLabDays,
                SupportDamage = airSupportDamage, SupportRestDays = airSupportRestDays,
                ThreatLevel = state => CampaignThreat.GetLevel(state, this)
            };
        }

        [Header("Le Trust (étape 145) : des hommes de la Terre volent la base ; une enquête mène à leurs cellules")]
        [Tooltip("Le Trust existe.")]
        [SerializeField] private bool trust = true;
        [Tooltip("Premier vol : entre X et Y jours après le début de la campagne.")]
        [SerializeField] private Vector2Int firstTrustDays = new Vector2Int(24, 30);
        [Tooltip("Vols suivants : entre X et Y jours après le précédent, ou après une cellule détruite.")]
        [SerializeField] private Vector2Int trustDays = new Vector2Int(22, 30);
        [Tooltip("Part du budget volée, en % (de 20 000 $ à 120 000 $).")]
        [SerializeField, Range(0, 50)] private int trustMoneyPercent = 8;
        [Tooltip("Part du naquadah et du trinium volée, en %.")]
        [SerializeField, Range(0, 100)] private int trustMaterialsPercent = 25;
        [Tooltip("Jours de travail effacés au laboratoire.")]
        [SerializeField, Range(0, 20)] private int trustLaboratoryDays = 3;
        [Tooltip("Confiance perdue quand la presse reçoit un dossier.")]
        [SerializeField, Range(0, 30)] private int trustPressConfidence = 5;
        [Tooltip("Prix d'une enquête.")]
        [SerializeField, Min(0)] private long trustInvestigationCost = 30000;
        [Tooltip("Jours d'enquête : X d'ordinaire, Y avec un poste de sécurité actif.")]
        [SerializeField] private Vector2Int trustInvestigationDays = new Vector2Int(5, 3);
        [Tooltip("Jours pour attaquer une base trouvée.")]
        [SerializeField, Range(1, 30)] private int trustStayDays = 10;
        [Tooltip("Cellules à détruire avant de trouver le quartier général.")]
        [SerializeField, Range(0, 6)] private int trustCells = 2;

        /// <summary>Règles du Trust (null : il n'existe pas).</summary>
        private TrustRules CreateTrustRules()
        {
            return !trust ? null : new TrustRules
            {
                FirstMinDays = firstTrustDays.x, FirstMaxDays = firstTrustDays.y, MinDays = trustDays.x, MaxDays = trustDays.y,
                MoneyPercent = trustMoneyPercent, MaterialsPercent = trustMaterialsPercent, LaboratoryDays = trustLaboratoryDays,
                PressConfidence = trustPressConfidence, InvestigationCost = trustInvestigationCost,
                InvestigationDays = Mathf.Max(1, trustInvestigationDays.x), SecurityPostDays = Mathf.Max(1, trustInvestigationDays.y),
                StayDays = trustStayDays, CellsBeforeHeadquarters = trustCells
            };
        }

        [Header("Le Prométhée (étape 164) : le premier vaisseau terrien, en trois étapes à l'atelier")]
        [Tooltip("Il peut être construit.")]
        [SerializeField] private bool prometheus = true;
        [Tooltip("Confiance gagnée : X à chaque étape terminée, Y quand il repousse la flotte d'invasion.")]
        [SerializeField] private Vector2Int prometheusConfidence = new Vector2Int(5, 10);
        [Tooltip("Préparatifs de l'invasion qui restent à l'ennemi après la bataille, en %.")]
        [SerializeField, Range(0, 90)] private int prometheusInvasionLeft = 50;
        [Tooltip("Avec ses moteurs : durée des expéditions en moins, en %.")]
        [SerializeField, Range(0, 90)] private int prometheusExpeditionPercent = 25;
        [Tooltip("Avec ses moteurs : jours de plus pour aborder un ha'tak.")]
        [SerializeField, Range(0, 30)] private int prometheusShipDays = 4;

        /// <summary>Règles du Prométhée (null : il n'existe pas).</summary>
        private PrometheusRules CreatePrometheusRules()
        {
            return !prometheus ? null : new PrometheusRules
            {
                StageConfidence = prometheusConfidence.x, BattleConfidence = prometheusConfidence.y, InvasionLeftPercent = prometheusInvasionLeft,
                ExpeditionPercent = prometheusExpeditionPercent, ShipDays = prometheusShipDays
            };
        }

        [Header("L'avant-poste des Anciens (étape 147) : les dalles des missions d'exploration mènent à un E2PZ")]
        [Tooltip("L'avant-poste existe.")]
        [SerializeField] private bool ancientOutpost = true;
        [Tooltip("Dalles à lire avant de trouver son adresse : X la première fois, Y de plus après un échec.")]
        [SerializeField] private Vector2Int outpostSlabs = new Vector2Int(4, 2);
        [Tooltip("Jours pour y aller avant que l'ennemi l'ait vidé.")]
        [SerializeField, Range(1, 60)] private int outpostStayDays = 14;
        [Tooltip("Confiance gagnée quand l'E2PZ est rapporté.")]
        [SerializeField, Range(0, 50)] private int outpostConfidence = 10;
        [Tooltip("Premier choix, la base : énergie en plus.")]
        [SerializeField, Range(0, 100)] private int outpostEnergy = 20;
        [Tooltip("Premier choix, la base : travail de chaque salle en plus, en %.")]
        [SerializeField, Range(0, 100)] private int outpostSpeedPercent = 15;
        [Tooltip("Second choix, le fauteuil : crans d'invasion retirés une fois.")]
        [SerializeField, Range(0, 10)] private int outpostInvasionDrop = 3;
        [Tooltip("Second choix, le fauteuil : ralentissement de l'invasion ensuite, en %.")]
        [SerializeField, Range(0, 90)] private int outpostInvasionPercent = 25;

        /// <summary>Règles de l'avant-poste (null : il n'existe pas).</summary>
        private OutpostRules CreateOutpostRules()
        {
            return !ancientOutpost ? null : new OutpostRules
            {
                SlabsNeeded = Mathf.Max(1, outpostSlabs.x), SlabsAfterFailure = Mathf.Max(1, outpostSlabs.y), StayDays = outpostStayDays,
                Confidence = outpostConfidence, Energy = outpostEnergy, SpeedPercent = outpostSpeedPercent,
                InvasionDrop = outpostInvasionDrop, InvasionPercent = outpostInvasionPercent
            };
        }

        [Header("Traités (étape 150) : un monde sauvé apporte quelque chose à la base")]
        [Tooltip("Traités signés au plus. 0 : aucun traité.")]
        [SerializeField, Range(0, 12)] private int treatyMaxWorlds = 6;
        [Tooltip("Naquadah (X) d'un monde de mineurs et trinium (Y) d'un monde de forgerons, chaque mois. Doublé pour une alliance scellée, comme tout le reste.")]
        [SerializeField] private Vector2Int treatyMaterials = new Vector2Int(3, 5);
        [Tooltip("Guérisseurs : soins à l'infirmerie, en % de plus.")]
        [SerializeField, Range(0, 50)] private int treatyHealingPercent = 8;
        [Tooltip("Érudits : vitesse de chaque laboratoire, en % de plus.")]
        [SerializeField, Range(0, 50)] private int treatyResearchPercent = 5;
        [Tooltip("Guetteurs : ralentissement de l'invasion, en %.")]
        [SerializeField, Range(0, 30)] private int treatyWatchPercent = 5;
        [Tooltip("Chances sur 100 qu'un appel à l'aide vienne d'un monde allié, s'il y en a.")]
        [SerializeField, Range(0, 100)] private int treatyAttackChance = 60;

        private TreatyRules treatyRules;

        /// <summary>Règles des traités, partagées par l'histoire, le budget et les salles (null : aucun traité).</summary>
        private TreatyRules TreatyRules => treatyMaxWorlds <= 0 ? null : treatyRules ??= new TreatyRules
        {
            MaxWorlds = treatyMaxWorlds, Naquadah = Mathf.Max(0, treatyMaterials.x), Trinium = Mathf.Max(0, treatyMaterials.y),
            HealingPercent = treatyHealingPercent, ResearchPercent = treatyResearchPercent, WatchPercent = treatyWatchPercent
        };

        [Header("Réentraînement (étape 148) : un soldat oublie ses compétences et les choisit à nouveau, au centre d'entraînement")]
        [Tooltip("Prix d'un réentraînement, en dollars.")]
        [SerializeField, Min(0)] private int retrainCost = 20000;
        [Tooltip("Jours de repos à prendre ensuite, ajoutés à sa fatigue.")]
        [SerializeField, Range(0, 30)] private int retrainRestDays = 5;

        public RetrainRules RetrainRules => new RetrainRules { Cost = retrainCost, RestDays = retrainRestDays };

        [Header("Comptoir d'échange (étape 58) : vendre les surplus, acheter ce que la Terre ne vend pas")]
        [Tooltip("Le comptoir existe.")]
        [SerializeField] private bool tradePost = true;
        [Tooltip("Jour de campagne où la base apprend son existence.")]
        [SerializeField, Min(0)] private int tradeOpeningDay = 20;
        [Tooltip("Prix payé à la base pour un naquadah, en dollars.")]
        [SerializeField, Min(0)] private long naquadahSellPrice = 4000;
        [Tooltip("Prix payé à la base pour un trinium, en dollars.")]
        [SerializeField, Min(0)] private long triniumSellPrice = 2500;
        [Tooltip("Part de la valeur d'un équipement payée à la base, en pourcentage.")]
        [SerializeField, Range(0, 100)] private int resalePercent = 25;
        [Tooltip("Prix en plus pour la marchandise demandée ce mois-ci, en pourcentage.")]
        [SerializeField, Range(0, 200)] private int tradeDemandBonus = 50;
        [Tooltip("Nombre d'offres à acheter chaque mois.")]
        [SerializeField, Range(0, 6)] private int tradeOffers = 4;
        [Tooltip("Valeur d'une arme récupérée que l'atelier ne sait pas fabriquer (lance jaffa), en dollars.")]
        [SerializeField, Min(0)] private long capturedWeaponValue = 16000;

        private TradeRules CreateTradeRules()
        {
            if (!tradePost)
            {
                return null;
            }
            var equipment = new List<string>();
            foreach (ArmoryOffer offer in ArmoryRules.Offers)
            {
                if (!offer.ForSale)
                {
                    equipment.Add(offer.Id);
                }
            }
            return new TradeRules
            {
                OpeningDay = tradeOpeningDay, NaquadahPrice = naquadahSellPrice, TriniumPrice = triniumSellPrice, ResalePercent = resalePercent,
                DemandBonusPercent = tradeDemandBonus, OfferCount = tradeOffers, Equipment = equipment, RecoveredWeapons = GetRecoveredWeapons(),
                EquipmentValue = GetEquipmentValue, Armory = ArmoryRules, Recruitment = RecruitmentRules, Discovery = DiscoveryRules,
                VolunteerRank = state => CampaignSupport.GetVolunteerRank(CampaignThreat.GetLevel(state, this))
            };
        }

        [Header("Expéditions (étape 59) : une petite équipe part quelques jours")]
        [Tooltip("Les expéditions sont possibles.")]
        [SerializeField] private bool expeditions = true;
        [Tooltip("Jour de campagne où elles deviennent possibles.")]
        [SerializeField, Min(0)] private int expeditionOpeningDay = 6;
        [Tooltip("Nombre de soldats envoyés.")]
        [SerializeField, Range(1, 4)] private int expeditionTeamSize = 2;
        [Tooltip("Nombre de propositions.")]
        [SerializeField, Range(1, 8)] private int expeditionOffers = 3;
        [Tooltip("Les sortes d'expéditions, avec leur durée, leur récompense et leur risque.")]
        [SerializeField] private ExpeditionTemplate[] expeditionTemplates = CampaignExpedition.CreateDefaultTemplates();

        [Tooltip("Une embuscade au retour peut être jouée à deux soldats (étape 122). Décoché : un soldat rentre blessé, sans combat.")]
        [SerializeField] private bool expeditionAmbush = true;

        private ExpeditionRules CreateExpeditionRules()
        {
            return !expeditions ? null : new ExpeditionRules
            {
                OpeningDay = expeditionOpeningDay, TeamSize = expeditionTeamSize, OfferCount = expeditionOffers, FlightPercent = prometheusExpeditionPercent, Templates = expeditionTemplates,
                PlayableAmbush = expeditionAmbush,
                Progression = ProgressionRules, Medical = MedicalRules, Discovery = DiscoveryRules, Recruitment = RecruitmentRules,
                VolunteerRank = state => CampaignSupport.GetVolunteerRank(CampaignThreat.GetLevel(state, this))
            };
        }

        /// <summary>Valeur d'un équipement : son prix d'achat, sinon le prix de sa fabrication (matériaux compris), sinon celle d'une arme prise à l'ennemi.</summary>
        private long GetEquipmentValue(string id)
        {
            ArmoryOffer offer = ArmoryRules.Find(id);
            if (offer == null)
            {
                return 0;
            }
            if (offer.ForSale)
            {
                return offer.Price;
            }
            if (offer.Slot == EquipmentSlot.Module)
            {
                return moduleValue; // étape 100
            }
            foreach (WorkshopRecipe recipe in workshopRecipes)
            {
                if (recipe != null && recipe.ProductId == id)
                {
                    long used = recipe.UsedWeapon != null ? capturedWeaponValue : 0;
                    return (recipe.Cost + recipe.Naquadah * naquadahSellPrice + recipe.Trinium * triniumSellPrice + used) / recipe.Quantity;
                }
            }
            return capturedWeaponValue;
        }

        /// <summary>Armes laissées par les ennemis des groupes connus, chacune une fois.</summary>
        private List<string> GetRecoveredWeapons()
        {
            var weapons = new List<string>();
            if (enemyForces == null)
            {
                return weapons;
            }
            foreach (Maps.EnemyForceData.Group group in enemyForces.Groups)
            {
                foreach (Units.EnemyTypeData member in group.members)
                {
                    string id = member != null ? ArmoryCatalog.GetId(member.RecoveredWeapon) : string.Empty;
                    if (id.Length > 0 && !weapons.Contains(id))
                    {
                        weapons.Add(id);
                    }
                }
            }
            return weapons;
        }

        [Header("Sonde envoyée avant une mission (étape 51)")]
        [Tooltip("Prix d'une sonde, en dollars.")]
        [SerializeField, Min(0)] private long probeCost = 20000;
        [Tooltip("Jours pendant lesquels ses informations restent bonnes.")]
        [SerializeField, Range(1, 10)] private int probeValidDays = 2;
        [Tooltip("Groupes d'ennemis possibles : le même fichier que dans la scène de mission (EnemyForces).")]
        [SerializeField] private Maps.EnemyForceData enemyForces;

        private ProbeRules probeRules;

        /// <summary>Règles de la sonde (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public ProbeRules ProbeRules => probeRules ??= new ProbeRules(probeCost, probeValidDays, enemyForces != null ? enemyForces.CreateTable() : null,
            GetEnemyName) { TrustForces = enemyForces != null ? enemyForces.CreateTrustTable() : null };

        public Maps.EnemyForceData EnemyForces => enemyForces;

        /// <summary>Outils d'éditeur : groupes d'ennemis annoncés par la sonde.</summary>
        public void SetEnemyForces(Maps.EnemyForceData forces)
        {
            enemyForces = forces;
            storyRules = null; // armes demandées par le comptoir (étape 58)
            probeRules = null;
        }

        /// <summary>« jaffa » → « Guerrier jaffa », d'après les fiches des groupes d'ennemis. Personnage unique : sa clé (« Montu »).</summary>
        public string GetEnemyName(string key)
        {
            Units.EnemyTypeData type = enemyForces != null ? enemyForces.Find(key) : null;
            if (type != null)
            {
                return type.DisplayName;
            }
            return string.IsNullOrEmpty(key) ? string.Empty : char.ToUpperInvariant(key[0]) + key.Substring(1);
        }

        [Header("Missions")]
        [Tooltip("Jours qui passent pendant une mission.")]
        [SerializeField, Min(0)] private int missionDurationDays = 1;
        [Tooltip("Nombre maximum de soldats dans l'équipe (positions de départ de la carte CombatTest). Le joueur en envoie de 1 à ce nombre.")]
        [SerializeField, Range(1, 9)] private int missionSquadSize = 4;

        [Header("Difficulté (étape 40e) : niveau de menace de 1 à 8, jamais montré au joueur")]
        [Tooltip("La menace monte d'un niveau tous les X jours de campagne.")]
        [SerializeField, Min(1)] private int daysPerThreatLevel = CampaignThreat.DefaultDaysPerLevel;
        [Tooltip("La menace monte aussi d'un niveau toutes les X missions gagnées.")]
        [SerializeField, Min(1)] private int victoriesPerThreatLevel = CampaignThreat.DefaultVictoriesPerLevel;

        [Header("Difficultés proposées au début d'une campagne (étape 52), de la plus facile à la plus dure")]
        [SerializeField] private DifficultyLevel[] difficultyLevels = DifficultyRules.CreateDefaults();

        /// <summary>Difficulté des règles gardées en mémoire (FundingRules, StoryRules) : elles sont recréées si la campagne en cours en a une autre.</summary>
        private CampaignDifficulty rulesDifficulty;
        private CampaignOption rulesOptions; // étape 113, de même

        public DifficultyLevel[] DifficultyLevels => difficultyLevels;

        public DifficultyLevel GetDifficulty(CampaignDifficulty id) => DifficultyRules.Find(difficultyLevels, id);

        /// <summary>Difficulté de la campagne en cours (Vétéran hors campagne).</summary>
        private DifficultyLevel CurrentDifficulty
        {
            get
            {
                CampaignDifficulty current = CampaignSession.Current != null ? CampaignSession.Current.difficulty : CampaignDifficulty.Veteran;
                CampaignOption options = CampaignSession.Current != null ? CampaignSession.Current.options : CampaignOption.None;
                if (current != rulesDifficulty || options != rulesOptions)
                {
                    rulesDifficulty = current;
                    rulesOptions = options;
                    fundingRules = null;
                    storyRules = null;
                }
                return GetDifficulty(current);
            }
        }

        [Header("Récompenses d'objectif (étape 40d)")]
        [Tooltip("Prime pour un artefact rapporté (en plus d'une nouvelle adresse), en dollars.")]
        [SerializeField, Min(0)] private long recoveryReward = 40000;
        [Tooltip("Prime pour un générateur détruit, en dollars.")]
        [SerializeField, Min(0)] private long sabotageReward = 50000;
        [Tooltip("Confiance gagnée pour un générateur détruit, en plus de celle d'une victoire.")]
        [SerializeField, Min(0)] private int sabotageConfidence = 3;
        [Tooltip("Mission de capture (étape 81) : prime pour un chef ramené vivant (la moitié s'il est éliminé), et confiance s'il est vivant.")]
        [SerializeField, Min(0)] private int captureReward = 60000;
        [SerializeField, Range(0, 20)] private int captureConfidence = 3;
        [Tooltip("Mission d'escorte (étape 154) : prime, en dollars, en plus des points d'alliance ou du traité.")]
        [SerializeField, Min(0)] private int escortReward = 60000;

        [Header("Scènes (elles doivent être dans la liste de build)")]
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private string baseScene = "Base";
        [SerializeField] private string missionScene = "CombatTest";

        [Header("Sauvegarde (étape 36)")]
        [Tooltip("Sauvegardes automatiques gardées par campagne (les plus anciennes sont effacées).")]
        [SerializeField, Range(1, 10)] private int maxAutosaves = 3;

        public long StartingBudget => startingBudget;
        public int StartYear => startYear;
        public int StartMonth => startMonth;
        public int StartDay => startDay;
        public StartingSoldier[] StartingSoldiers => startingSoldiers;
        public int MissionDurationDays => missionDurationDays;
        public int MissionSquadSize => missionSquadSize;
        public int DaysPerThreatLevel => daysPerThreatLevel;
        public int VictoriesPerThreatLevel => victoriesPerThreatLevel;
        public string MainMenuScene => mainMenuScene;
        public string BaseScene => baseScene;
        public string MissionScene => missionScene;
        public int MaxAutosaves => maxAutosaves;
        public RoomData[] Rooms => rooms;

        /// <summary>Prix et durées du creusement et des couloirs, remboursement et durée des démolitions.</summary>
        public ConstructionPrices ConstructionPrices => new ConstructionPrices(
            digCost, digDays * BaseConstruction.HoursPerDay, corridorCost, corridorDays * BaseConstruction.HoursPerDay, demolishRefundPercent, demolishHours);

        private FundingRules fundingRules;

        [Header("Exploration (étape 125) : ce que rapportent les dalles des Anciens")]
        [SerializeField] private StudySettings study = new StudySettings();

        /// <summary>Récompenses d'objectif (étape 40d).</summary>
        public MissionRewardRules RewardRules => new MissionRewardRules(recoveryReward, sabotageReward, sabotageConfidence, captureReward, captureConfidence, garrisonReward)
        {
            Study = study ?? new StudySettings(),
            EscortMoney = escortReward
        };

        /// <summary>Règles du budget (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public FundingRules FundingRules
        {
            get
            {
                DifficultyLevel difficulty = CurrentDifficulty;
                return fundingRules ??= new FundingRules(DifficultyLevel.Scale(baseFunding, difficulty.fundingPercent), startingConfidence,
                    victoryConfidence, defeatConfidence, deathConfidence, soldierPay, negativeReportsForDefeat, FindRoom, minFundingPercent)
                    { Treaties = TreatyRules };
            }
        }

        private RecruitmentRules recruitmentRules;
        private MedicalRules medicalRules;
        private ProgressionRules progressionRules;
        private DiscoveryRules discoveryRules;

        [Tooltip("Fabrications de l'atelier (étape 47), dans l'ordre d'affichage (Assets/Data/Workshop).")]
        [SerializeField] private WorkshopRecipe[] workshopRecipes = Array.Empty<WorkshopRecipe>();

        public WorkshopRecipe[] WorkshopRecipes => workshopRecipes;

        /// <summary>Fabrications (outils d'éditeur, tests).</summary>
        public void SetWorkshopRecipes(WorkshopRecipe[] recipes)
        {
            workshopRecipes = recipes ?? Array.Empty<WorkshopRecipe>();
            storyRules = null; // valeur des équipements au comptoir (étape 58)
            technologyRules = null;
        }

        private StoryRules storyRules;

        /// <summary>Règles de l'histoire et de l'invasion (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public StoryRules StoryRules
        {
            get
            {
                DifficultyLevel difficulty = CurrentDifficulty;
                return storyRules ??= new StoryRules(storyChapters, GetInvasionDays(difficulty),
                    invasionSegments, invasionCountdownDays, sabotageInvasionReduction, storyEpilogue, CreateDistressRules(),
                    CreateSupportRules(supportSoldiers + difficulty.supportSoldiers), CreateBaseAttackRules(), CreateTradeRules(),
                    CreateExpeditionRules(), CreateCaptivityRules(), CreateBondRules(), CreateDecisionRules(),
                    CreateOperationRules(), CreateTrailRules(), CreateInterrogationRules(), GetAllianceRules(), CreateShipRules(), CreateReplicatorRules(),
                    new RespiteRules(respiteLossPercent, respiteLevelsPerDisaster, difficulty.respiteLevels, respiteDays), CreateAshrakRules(), CreateAncientRules(), directives)
                    { Vehicle = CreateVehicleRules(), Staff = StaffRules, Sarcophagus = MedicalRules.Sarcophagus, AlphaSite = GetAlphaSiteRules(),
                        Airspace = CreateAirspaceRules(),
                        Medals = new MedalRules { PerMission = medalsPerMission, PerSoldier = medalsPerSoldier, MissionsForAir = medalAirMissions, KillsForStar = medalStarKills },
                        Trust = CreateTrustRules(), Outpost = CreateOutpostRules(), Treaties = TreatyRules, Goals = goals, Prometheus = CreatePrometheusRules() };
            }
        }

        /// <summary>Jours pour un cran des préparatifs : selon la difficulté, et l'option Invasion lente (étape 113).</summary>
        private int GetInvasionDays(DifficultyLevel difficulty)
        {
            int days = DifficultyLevel.Scale(invasionDaysPerSegment, difficulty.invasionTimePercent);
            return CampaignOptionRules.Has(rulesOptions, CampaignOption.SlowInvasion) ? DifficultyLevel.Scale(days, CampaignOptionRules.InvasionPercent) : days;
        }

        public StoryChapterData[] StoryChapters => storyChapters;

        /// <summary>Outils d'éditeur, tests : chapitres et texte de la victoire.</summary>
        public void SetStory(StoryChapterData[] chapters, string epilogue)
        {
            storyChapters = chapters ?? Array.Empty<StoryChapterData>();
            storyEpilogue = epilogue ?? string.Empty;
            storyRules = null;
            discoveryRules = null; // les adresses de l'histoire ne sont jamais tirées au hasard
        }

        private TechnologyRules technologyRules;

        [Header("Percées et inspirations du laboratoire (étape 107)")]
        [Tooltip("Chances sur 100 qu'une recherche terminée ouvre une percée (petit projet provisoire). 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int breakthroughChance = 35;
        [Tooltip("Chances sur 100 qu'elle inspire une autre recherche, alors deux fois moins longue. 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int inspirationChance = 40;
        [Tooltip("Jours pour en profiter.")]
        [SerializeField, Range(1, 60)] private int insightDays = 10;

        [Header("Spécialistes civils (étape 108)")]
        [Tooltip("Nombre de spécialistes au plus (il y en a un au départ).")]
        [SerializeField, Range(1, 20)] private int staffMaxCount = 8;
        [Tooltip("Prix d'un engagement ; un seul par mois.")]
        [SerializeField, Min(0)] private int staffHireCost = 50000;
        [Tooltip("Travail en plus de la salle où il est affecté, en %.")]
        [SerializeField, Range(0, 100)] private int staffSpeedPercent = 25;
        [Tooltip("Énergie en plus du générateur où il est affecté.")]
        [SerializeField, Range(0, 20)] private int staffGeneratorEnergy = 3;
        [Tooltip("Confiance du gouvernement au bilan du mois à partir de laquelle il envoie un spécialiste (101 : jamais).")]
        [SerializeField, Range(0, 101)] private int staffReportConfidence = 70;
        [Tooltip("Villageois sauvés pendant une évacuation à partir desquels l'un d'eux devient spécialiste.")]
        [SerializeField, Range(1, 20)] private int staffSavedVillagers = 8;

        [Header("Salles voisines (étape 141)")]
        [Tooltip("Travail en plus d'une salle qui touche la salle qui lui est utile (laboratoire et super-ordinateur, atelier et armurerie…), en %. 0 : aucun.")]
        [SerializeField, Range(0, 100)] private int neighborPercent = 10;
        [Tooltip("Énergie en plus de chaque générateur qui en touche un autre. 0 : aucune.")]
        [SerializeField, Range(0, 20)] private int neighborEnergy = 2;

        private StaffRules staffRules;

        /// <summary>Règles des spécialistes civils, partagées par la recherche, l'atelier, les soins et les adresses.</summary>
        public StaffRules StaffRules => staffRules ??= new StaffRules
        {
            MaxCount = staffMaxCount, HireCost = staffHireCost, SpeedPercent = staffSpeedPercent, GeneratorEnergy = staffGeneratorEnergy,
            ReportConfidence = staffReportConfidence, SavedVillagers = staffSavedVillagers,
            NeighborPercent = neighborPercent, NeighborEnergy = neighborEnergy, // étape 141
            OutpostPercent = outpostSpeedPercent, OutpostEnergy = outpostEnergy, // étape 147
            Treaties = TreatyRules // étape 150
        };

        public ResearchData[] ResearchProjects => researchProjects;

        /// <summary>Règles de la recherche et de l'entraînement (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public TechnologyRules TechnologyRules => technologyRules ??= new TechnologyRules(researchProjects, FindRoom, GetClassId(researcherClass),
            researcherBonusPercent, maxResearchers, ProgressionRules, workshopRecipes, trainerClass != null ? GetClassId(trainerClass) : string.Empty)
        {
            Alliances = alliances, // étape 83 : leurs bonus permanents
            Staff = StaffRules, // étape 108
            Airspace = CreateAirspaceRules(), // étape 138
            Prometheus = CreatePrometheusRules(), // étape 164
            Insights = new InsightRules { BreakthroughChance = breakthroughChance, InspirationChance = inspirationChance, Days = insightDays } // étape 107
        };

        /// <summary>Outils d'éditeur : projets de recherche et d'entraînement, classe qui aide le laboratoire.</summary>
        public void SetResearch(ResearchData[] projects, SoldierClassData helperClass)
        {
            researchProjects = projects ?? Array.Empty<ResearchData>();
            researcherClass = helperClass;
            technologyRules = null;
        }

        /// <summary>Outils d'éditeur : soldats qui aident les super-ordinateurs et le centre d'entraînement (étape 75), si rien n'est réglé.</summary>
        public void EnsureHelpers(SoldierClassData[] addressHelpers, SoldierClassData trainer)
        {
            if (addressHelperClasses != null && addressHelperClasses.Length > 0)
            {
                return;
            }
            addressHelperClasses = addressHelpers ?? Array.Empty<SoldierClassData>();
            trainerClass = trainer;
            technologyRules = null;
            discoveryRules = null;
        }

        /// <summary>Taille de l'équipe d'une campagne : celle des réglages, plus les programmes d'entraînement terminés (étape 46).</summary>
        public int GetSquadSize(CampaignState state)
        {
            return CampaignResearch.GetSquadSize(state, missionSquadSize);
        }

        /// <summary>Règles de la découverte des adresses (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public DiscoveryRules DiscoveryRules => discoveryRules ??= new DiscoveryRules(hoursPerAddress, FindRoom, discoveryEnvironments,
            discoveryDetails, GetKnownDestinations())
        {
            HelperClassIds = addressHelperClasses == null ? Array.Empty<string>() : Array.ConvertAll(addressHelperClasses, GetClassId),
            HelperBonusPercent = researcherBonusPercent, MaxHelpers = maxResearchers, Staff = StaffRules
        };

        /// <summary>Destinations fixes et adresses de l'histoire : une adresse découverte n'en reprend aucune.</summary>
        private List<IGateDestination> GetKnownDestinations()
        {
            var known = new List<IGateDestination>(destinations);
            foreach (StoryChapterData chapter in storyChapters)
            {
                if (chapter != null && chapter.IsMission)
                {
                    known.Add(chapter.Destination);
                }
            }
            return known;
        }

        public ProgressionSettings Progression => progression;

        /// <summary>Règles de la progression (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public ProgressionRules ProgressionRules => progressionRules ??= CreateProgressionRules();

        private ProgressionRules CreateProgressionRules()
        {
            Func<string, IReadOnlyList<PromotionStep>> promotions =
                classId => FindClass(classId) is SoldierClassData data ? data.Promotions : Array.Empty<PromotionStep>();
            // Arbre de compétences de la classe (étape 37) : aucun si la classe n'en a pas (compétences réservées).
            Func<string, IReadOnlyList<Skills.SkillTreeNode>> skillTree =
                classId => FindClass(classId) is SoldierClassData data && data.SkillTree != null ? data.SkillTree.Nodes : null;
            if (progression == null)
            {
                return ProgressionRules.CreateDefault(GetOrigin, promotions, skillTree);
            }
            return new ProgressionRules(progression.XpPerKill, progression.XpPerMission, progression.XpVictoryBonus,
                progression.RankThresholds, progression.EarthRanks, progression.JaffaRanks, GetOrigin, promotions, skillTree);
        }

        /// <summary>Réglage appliqué par les outils d'éditeur.</summary>
        public void SetProgression(ProgressionSettings settings)
        {
            progression = settings;
            progressionRules = null;
        }

        /// <summary>Règles des soins (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public MedicalRules MedicalRules => medicalRules ??= new MedicalRules(hoursPerMissingHealth, noBedSlowdown, FindRoom,
            new FatigueRules(fatigueMissionDays, fatigueLossDays, fatigueTiredDays, fatigueExhaustedDays, fatigueTiredAim, fatigueExhaustedAim,
                fatigueTiredShaken, fatigueExhaustedShaken),
            new TraumaRules
            {
                DownedChance = traumaDownedChance, WoundedChance = traumaWoundedChance, ExhaustedChance = traumaExhaustedChance,
                CaptiveChance = traumaCaptiveChance, TreatmentCost = traumaTreatmentCost, TreatmentDays = traumaTreatmentDays
            })
        {
            Staff = StaffRules,
            Sarcophagus = new SarcophagusRules
            {
                LordChance = sarcophagusLordChance, ShipChance = sarcophagusShipChance, RechargeDays = sarcophagusRechargeDays,
                AddictionChance = sarcophagusAddictionChance
            }
        };

        private ArmoryRules armoryRules;

        /// <summary>Nom d'une classe (son identifiant si elle est inconnue).</summary>
        public string GetClassName(string classId)
        {
            SoldierClassData classData = FindClass(classId);
            return classData != null ? classData.DisplayName : classId;
        }

        /// <summary>Classes de soldats connues.</summary>
        public SoldierClassData[] Classes => classes;

        /// <summary>Relit le catalogue de l'armurerie (après un changement par les outils d'éditeur).</summary>
        public void ResetArmoryRules()
        {
            armoryRules = null;
        }

        public ArmoryCatalog ArmoryCatalog => armoryCatalog;

        /// <summary>Règles de l'armurerie (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public ArmoryRules ArmoryRules => armoryRules ??= CreateArmoryRules();

        private ArmoryRules CreateArmoryRules()
        {
            var offers = armoryCatalog != null ? armoryCatalog.CreateOffers() : new System.Collections.Generic.List<ArmoryOffer>();
            return new ArmoryRules(offers,
                classId => FindClass(classId) is SoldierClassData data ? data.AllowedWeaponCategories : Array.Empty<Combat.WeaponCategory>(),
                classId => FindClass(classId) is SoldierClassData data ? ArmoryCatalog.GetId(data.Weapon) : string.Empty,
                classId => FindClass(classId) is SoldierClassData data ? ArmoryCatalog.GetId(data.Armor) : string.Empty,
                armoryCatalog != null ? ArmoryCatalog.GetId(armoryCatalog.StartingItem) : string.Empty,
                missionSquadSize,
                classId => FindClass(classId) is SoldierClassData data ? ArmoryCatalog.GetId(data.Sidearm) : string.Empty);
        }

        /// <summary>Outils d'éditeur : catalogue de l'armurerie.</summary>
        public GateDestination[] Destinations => destinations;

        public GateDestination TestDestination => testDestination;

        /// <summary>Vrai si la porte propose la mission de test.</summary>
        public bool ShowTestDestination => showTestDestination && testDestination != null;

        /// <summary>
        /// Destinations proposées par la porte : la mission de l'histoire (étape 48), les destinations fixes, les adresses découvertes,
        /// puis la mission de test (si elle est proposée).
        /// </summary>
        public void GetGateDestinations(CampaignState state, System.Collections.Generic.List<IGateDestination> result)
        {
            CampaignDiscovery.GetAvailableDestinations(destinations, state, result);
            CampaignTrails.AddDestinations(state, result); // étape 74, sous la mission de l'histoire
            GateDestination story = CampaignStory.GetDestination(state, StoryRules);
            if (story != null)
            {
                result.Insert(0, story);
            }
            CampaignShips.AddDestinations(state, result); // étape 84
            CampaignAirspace.AddDestinations(state, result); // étape 138
            CampaignTrust.AddDestinations(state, result); // étape 145
            CampaignOutpost.AddDestinations(state, result); // étape 147
            CampaignReplicators.AddDestinations(state, result); // étape 85
            CampaignOperations.AddDestinations(state, result); // étape 67
            CampaignCaptivity.AddDestinations(state, result); // étape 63
            if (CampaignDistress.GetDestination(state) is IGateDestination distress)
            {
                result.RemoveAll(destination => destination.Designation == distress.Designation); // étape 150 : un allié attaqué, déjà dans la liste
                result.Insert(0, distress); // étape 49 : l'urgence d'abord
            }
            if (ShowTestDestination)
            {
                result.Add(testDestination);
            }
        }

        /// <summary>Outils d'éditeur : destination de la mission de test.</summary>
        public void SetTestDestination(GateDestination destination)
        {
            testDestination = destination;
        }

        /// <summary>Destination de cette désignation (null si elle n'est pas dans la liste).</summary>
        public GateDestination FindDestination(string designation)
        {
            if (string.IsNullOrEmpty(designation))
            {
                return null;
            }
            foreach (GateDestination destination in destinations)
            {
                if (destination != null && destination.Designation == designation)
                {
                    return destination;
                }
            }
            return null;
        }

        /// <summary>Scène de la mission d'une destination (celle des réglages si la destination n'en précise pas).</summary>
        public string GetMissionScene(IGateDestination destination)
        {
            return destination != null && !string.IsNullOrEmpty(destination.SceneName) ? destination.SceneName : missionScene;
        }

        /// <summary>Réglage appliqué par les outils d'éditeur.</summary>
        public void SetDestinations(GateDestination[] list)
        {
            destinations = list ?? Array.Empty<GateDestination>();
            discoveryRules = null;
        }

        public void SetArmoryCatalog(ArmoryCatalog catalog)
        {
            armoryCatalog = catalog;
            armoryRules = null;
        }

        /// <summary>Outils d'éditeur : armure donnée avec chaque volontaire (étape 50).</summary>
        public void SetSupportArmor(Combat.ArmorData armor)
        {
            supportArmor = armor;
            storyRules = null;
        }

        /// <summary>Règles du recrutement (créées une fois ; recréées si les réglages changent dans l'Inspector).</summary>
        public RecruitmentRules RecruitmentRules => recruitmentRules ??= CreateRecruitmentRules();

        public SoldierClassData[] RecruitableClasses => recruitableClasses;

        private RecruitmentRules CreateRecruitmentRules()
        {
            var classIds = new System.Collections.Generic.List<string>();
            foreach (SoldierClassData classData in recruitableClasses)
            {
                if (classData != null)
                {
                    classIds.Add(GetClassId(classData));
                }
            }
            return new RecruitmentRules(recruitCost, recruitArrivalDays * BaseConstruction.HoursPerDay, candidateCount, classIds, GetOrigin);
        }

        /// <summary>Origine d'une classe (Terre si elle est inconnue).</summary>
        public SoldierOrigin GetOrigin(string classId)
        {
            SoldierClassData classData = FindClass(classId);
            return classData != null ? classData.Origin : SoldierOrigin.Earth;
        }

        private void OnValidate()
        {
            fundingRules = null;
            recruitmentRules = null;
            armoryRules = null;
            staffRules = null;
            treatyRules = null;
            medicalRules = null;
            discoveryRules = null;
            progressionRules = null;
            technologyRules = null;
            storyRules = null;
            probeRules = null;
        }

        /// <summary>Outils d'éditeur : classes des candidats au recrutement.</summary>
        public void SetRecruitableClasses(SoldierClassData[] classData)
        {
            recruitableClasses = classData ?? Array.Empty<SoldierClassData>();
            recruitmentRules = null;
        }

        /// <summary>Fiche d'un type de salle (null si elle manque).</summary>
        public RoomData FindRoom(RoomType type)
        {
            foreach (RoomData room in rooms)
            {
                if (room != null && room.Type == type)
                {
                    return room;
                }
            }
            return null;
        }

        /// <summary>Outils d'éditeur : fiches des salles.</summary>
        public void SetRooms(RoomData[] roomData)
        {
            rooms = roomData ?? Array.Empty<RoomData>();
        }

        /// <summary>Identifiant d'une classe dans les sauvegardes : le nom de son fichier de données.</summary>
        public static string GetClassId(SoldierClassData classData)
        {
            return classData != null ? classData.name : string.Empty;
        }

        /// <summary>Fichier de classe correspondant à un identifiant de sauvegarde (null s'il est inconnu).</summary>
        public SoldierClassData FindClass(string classId)
        {
            foreach (SoldierClassData classData in classes)
            {
                if (classData != null && classData.name == classId)
                {
                    return classData;
                }
            }
            foreach (StartingSoldier soldier in startingSoldiers)
            {
                if (soldier.soldierClass != null && soldier.soldierClass.name == classId)
                {
                    return soldier.soldierClass;
                }
            }
            return null;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique du fichier).</summary>
        public void Configure(long budget, int year, int month, int dayOfMonth, StartingSoldier[] soldiers, SoldierClassData[] knownClasses, int squadSize)
        {
            missionSquadSize = Mathf.Clamp(squadSize, 1, 9);
            startingBudget = Math.Max(0, budget);
            startYear = year;
            startMonth = month;
            startDay = dayOfMonth;
            startingSoldiers = soldiers ?? Array.Empty<StartingSoldier>();
            classes = knownClasses ?? Array.Empty<SoldierClassData>();
        }
    }
}
