using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Nouvelle de l'histoire à lire à la base. L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum StoryNewsType
    {
        /// <summary>Un chapitre commence (chapter : son numéro dans la liste).</summary>
        Chapter = 0,
        /// <summary>La flotte d'invasion est prête : le compte à rebours commence.</summary>
        FleetReady = 1,
        /// <summary>Un village allié est attaqué (étape 49 ; detail : son adresse).</summary>
        DistressCall = 2,
        /// <summary>L'appel à l'aide est resté sans réponse (detail : son adresse).</summary>
        DistressLost = 3,
        /// <summary>Le commandement envoie des volontaires (étape 50 ; chapter : leur nombre).</summary>
        Support = 4,
        /// <summary>L'ennemi prépare une attaque de la base (étape 56).</summary>
        BaseWarning = 5,
        /// <summary>La base est attaquée par la porte (étape 56) : le temps est arrêté jusqu'au combat.</summary>
        BaseAttack = 6,
        /// <summary>La base apprend l'existence du comptoir d'échange (étape 58).</summary>
        Trade = 7,
        /// <summary>Les expéditions deviennent possibles (étape 59).</summary>
        Expeditions = 8,
        /// <summary>Une expédition est rentrée (étape 59 ; detail : le compte rendu).</summary>
        ExpeditionBack = 9,
        /// <summary>Soldat capturé (étape 63 ; chapter : le soldat, detail : l'adresse) : retrouvé, emmené ailleurs, ou perdu.</summary>
        CaptiveFound = 10,
        CaptiveMoved = 11,
        CaptiveLost = 12,
        /// <summary>Décision à prendre (étape 65 ; detail : son fichier), puis ce qui est arrivé (detail : titre, puis texte).</summary>
        Decision = 13,
        DecisionResult = 14,
        /// <summary>Opération ennemie (étape 67 ; detail : son nom) : découverte, puis commencée.</summary>
        OperationPrepared = 15,
        OperationStarted = 16,
        /// <summary>Piste (étape 74) : une adresse à suivre (detail : son fichier, chapter : l'étape), puis la récompense (detail : titre, puis texte).</summary>
        TrailStep = 17,
        TrailEnd = 18,
        /// <summary>Un prisonnier a parlé (étape 80 ; detail : son type, puis le texte et ce qui a changé).</summary>
        Interrogation = 19,
        /// <summary>Un palier d'alliance est atteint, ou un allié nous aide (étape 83 ; detail : titre, puis texte).</summary>
        Alliance = 20,
        /// <summary>Un vaisseau goa'uld peut être abordé (étape 84 ; detail : son adresse).</summary>
        ShipSighted = 21,
        /// <summary>Réplicateurs (étape 85) : un monde est envahi (detail : son adresse), puis abandonné (chapter : taille de l'essaim).</summary>
        ReplicatorsFound = 22,
        ReplicatorsSpread = 23,
        /// <summary>Un Ashrak est lancé à nos trousses (étape 89 ; chapter : ceux déjà vaincus).</summary>
        AshrakHunt = 24,
        /// <summary>Des porteurs du gène des Anciens sont connus (étape 91 ; chapter : 0 la première fois ; detail : leurs noms).</summary>
        AncientGene = 25,
        /// <summary>Idées du laboratoire (étape 107 ; detail : le projet, puis ses effets ; chapter : jours pour en profiter).</summary>
        Breakthrough = 26,
        Inspiration = 27,
        /// <summary>Le gouvernement envoie un spécialiste civil (étape 108).</summary>
        Specialist = 28,
        /// <summary>Un sarcophage goa'uld est installé à l'infirmerie (étape 115).</summary>
        Sarcophagus = 29,
        /// <summary>Une expédition est tombée dans une embuscade : combattre ou fuir (étape 122).</summary>
        ExpeditionAmbush = 30,
        /// <summary>Site Alpha (étape 123) : la base de repli est prête, puis la base est tombée et il faut la reprendre.</summary>
        AlphaSite = 31,
        BaseFallen = 32,
        /// <summary>Un al'kesh photographie nos défenses (étape 138 ; chapter : combien sont déjà venus, celui-ci compris).</summary>
        ScoutSighted = 33,
        /// <summary>Un soldat reçoit une décoration, au commandant d'en choisir l'effet (étape 144 ; chapter : MedalType ; detail : son numéro).</summary>
        MedalEarned = 34,
        /// <summary>Le Trust (étape 145) : il a frappé (chapter : TrustStrikeKind ; detail : la perte), une base est trouvée (chapter : 1 pour le quartier
        /// général ; detail : son adresse), il est tombé.</summary>
        TrustStrike = 35,
        TrustFound = 36,
        TrustFallen = 37,
        /// <summary>L'avant-poste des Anciens (étape 147) : son adresse est trouvée (detail), l'E2PZ est à la base et attend un choix, les drones ont
        /// abattu un al'kesh (detail : l'adresse de l'épave).</summary>
        OutpostFound = 38,
        OutpostTaken = 39,
        DronesFired = 40,
        /// <summary>L'objectif du mois est atteint entre deux missions (étape 157 ; chapter : GoalType ; detail : la prime).</summary>
        GoalReached = 41,
        /// <summary>Le Prométhée (étape 164) : une étape est terminée (chapter : laquelle), puis il a repoussé la flotte (chapter : crans restants).</summary>
        Prometheus = 42,
        PrometheusBattle = 43,
        /// <summary>Le dernier chapitre commence (étape 165) : les alliés qui répondent à l'appel.</summary>
        Finale = 44,
        /// <summary>L'al'kesh est reparti sans être intercepté (étape 174 ; chapter : la confiance perdue).</summary>
        ScoutLeft = 45
    }

    /// <summary>Nouvelle pas encore lue, sauvegardée dans la partie.</summary>
    [Serializable]
    public sealed class StoryNews
    {
        public StoryNewsType type;
        public int chapter;
        public string detail = string.Empty;
        /// <summary>Soldat dont parle une décision (étape 161 ; 0 : personne).</summary>
        public int soldierId;
    }

    /// <summary>Pourquoi la campagne est perdue. L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum CampaignLossReason
    {
        /// <summary>Trop de bilans négatifs : le gouvernement arrête le programme.</summary>
        Funding = 0,
        /// <summary>La flotte est partie : la Terre est envahie (étape 48).</summary>
        Invasion = 1,
        /// <summary>La base est tombée pendant une attaque (étape 56).</summary>
        BaseLost = 2
    }

    /// <summary>Règles de l'histoire (créées par CampaignSettings.StoryRules) : chapitres et préparatifs de l'invasion.</summary>
    public sealed class StoryRules
    {
        /// <summary>Spécialistes civils (étape 108 ; null : aucun).</summary>
        public StaffRules Staff { get; set; }
        /// <summary>Sarcophage goa'uld (étape 115), pour le texte de sa découverte.</summary>
        public SarcophagusRules Sarcophagus { get; set; }
        /// <summary>Décorations (étape 144 ; null : aucune).</summary>
        public MedalRules Medals { get; set; }
        /// <summary>Le Trust (étape 145 ; null : il n'existe pas).</summary>
        public TrustRules Trust { get; set; }
        /// <summary>L'avant-poste des Anciens (étape 147 ; null : il n'existe pas).</summary>
        public OutpostRules Outpost { get; set; }
        /// <summary>Traités avec les mondes sauvés (étape 150 ; null : aucun).</summary>
        public TreatyRules Treaties { get; set; }
        /// <summary>Le Prométhée (étape 164 ; null : il n'existe pas).</summary>
        public PrometheusRules Prometheus { get; set; }
        /// <summary>Objectif du mois (étape 157 ; null : aucun).</summary>
        public GoalRules Goals { get; set; }

        public StoryRules(IReadOnlyList<StoryChapterData> chapters, int daysPerSegment, int segmentCount, int countdownDays,
            int sabotageReduction, string epilogue = "", DistressRules distress = null, SupportRules support = null,
            BaseAttackRules baseAttack = null, TradeRules trade = null, ExpeditionRules expedition = null,
            CaptivityRules captivity = null, BondRules bonds = null,
            DecisionRules decisions = null, OperationRules operations = null, TrailRules trails = null,
            InterrogationRules interrogation = null, AllianceRules alliances = null, ShipRules ships = null, ReplicatorRules replicators = null,
            RespiteRules respite = null, AshrakRules ashrak = null, AncientRules ancients = null, DirectiveRules directives = null)
        {
            Directives = directives;
            Ashrak = ashrak;
            Ancients = ancients;
            Respite = respite;
            Replicators = replicators;
            Ships = ships;
            Alliances = alliances;
            Interrogation = interrogation;
            Trails = trails;
            Operations = operations;
            Decisions = decisions;
            Bonds = bonds;
            Captivity = captivity;
            Expedition = expedition;
            Trade = trade;
            Distress = distress;
            Support = support;
            BaseAttack = baseAttack;
            var known = new List<StoryChapterData>();
            foreach (StoryChapterData chapter in chapters ?? Array.Empty<StoryChapterData>())
            {
                if (chapter != null && (chapter.IsMission || chapter.Research != null))
                {
                    known.Add(chapter);
                }
            }
            Chapters = known;
            HoursPerSegment = Math.Max(1, daysPerSegment) * BaseConstruction.HoursPerDay;
            SegmentCount = Math.Max(1, segmentCount);
            CountdownHours = Math.Max(1, countdownDays) * BaseConstruction.HoursPerDay;
            SabotageReduction = Math.Max(0, sabotageReduction);
            Epilogue = epilogue ?? string.Empty;
        }

        public IReadOnlyList<StoryChapterData> Chapters { get; }
        /// <summary>Temps pour un cran des préparatifs.</summary>
        public int HoursPerSegment { get; }
        /// <summary>Nombre de crans avant que la flotte soit prête.</summary>
        public int SegmentCount { get; }
        /// <summary>Délai entre « la flotte est prête » et son départ (campagne perdue).</summary>
        public int CountdownHours { get; }
        /// <summary>Crans retirés par une mission de sabotage ordinaire réussie.</summary>
        public int SabotageReduction { get; }
        /// <summary>Appels à l'aide des mondes alliés (étape 49 ; null : aucun).</summary>
        public DistressRules Distress { get; }
        /// <summary>Renfort du commandement quand il ne reste presque plus de soldats (étape 50 ; null : aucun).</summary>
        public SupportRules Support { get; }
        /// <summary>Soldats capturés (étape 63 ; null : un soldat laissé derrière est mort).</summary>
        public CaptivityRules Captivity { get; }
        /// <summary>Décisions du commandant (étape 65 ; null : aucune).</summary>
        public DecisionRules Decisions { get; }
        /// <summary>Binômes (étape 64 ; null : aucun).</summary>
        public BondRules Bonds { get; }
        /// <summary>Opérations ennemies (étape 67 ; null : aucune).</summary>
        public OperationRules Operations { get; }
        /// <summary>Interrogatoire des ennemis capturés (étape 80 ; null : aucun).</summary>
        public InterrogationRules Interrogation { get; }
        /// <summary>Alliances (étape 83 ; null : aucune).</summary>
        public AllianceRules Alliances { get; }
        /// <summary>Vaisseaux goa'uld à aborder (étape 84 ; null : aucun).</summary>
        public ShipRules Ships { get; }
        /// <summary>Mondes envahis par les Réplicateurs (étape 85 ; null : aucun).</summary>
        public ReplicatorRules Replicators { get; }
        /// <summary>Répit après un désastre (étape 88 ; null : jamais).</summary>
        public RespiteRules Respite { get; }
        /// <summary>Traque de l'Ashrak (étape 89 ; null : jamais).</summary>
        public AshrakRules Ashrak { get; }
        /// <summary>Gène des Anciens (étape 91 ; null : jamais).</summary>
        public AncientRules Ancients { get; }
        /// <summary>Directives du mois (étape 98 ; null : aucune).</summary>
        public DirectiveRules Directives { get; }
        /// <summary>Pistes (étape 74 ; null : aucune).</summary>
        public TrailRules Trails { get; }
        /// <summary>Attaques de la base (étape 56 ; null : aucune).</summary>
        public BaseAttackRules BaseAttack { get; }
        /// <summary>Comptoir d'échange (étape 58 ; null : aucun).</summary>
        public TradeRules Trade { get; }
        /// <summary>Expéditions (étape 59 ; null : aucune).</summary>
        public ExpeditionRules Expedition { get; }
        /// <summary>Texte de la victoire.</summary>
        public string Epilogue { get; }
        /// <summary>M.A.L.P. armé (étape 106 ; null : valeurs d'origine).</summary>
        public VehicleRules Vehicle { get; set; }
        /// <summary>Espace aérien (étape 138 ; null : aucun éclaireur).</summary>
        public AirspaceRules Airspace { get; set; }
        /// <summary>Site Alpha (étape 123 ; null : la chute de la base termine la campagne).</summary>
        public AlphaSiteRules AlphaSite { get; set; }
    }

    /// <summary>
    /// Histoire de la campagne (étape 48), logique pure et testable. Comme dans XCOM : une suite d'objectifs mène à la mission finale,
    /// pendant que l'ennemi avance vers la fin du monde. Les préparatifs de l'invasion montent d'un cran tous les quelques jours ;
    /// un chapitre accompli ou un sabotage les fait reculer. Quand la jauge est pleine, la flotte part après un dernier délai :
    /// si rien ne l'a retardée, la campagne est perdue. Le dernier chapitre accompli gagne la campagne.
    /// </summary>
    public static class CampaignStory
    {
        // ------------------------------------------------------------------
        // Chapitres
        // ------------------------------------------------------------------

        /// <summary>Une seule fois par partie (nouvelle partie, ou sauvegarde d'avant l'étape 48) : le premier chapitre commence.</summary>
        public static void EnsureStory(CampaignState state, StoryRules rules)
        {
            if (state == null || rules == null || rules.Chapters.Count == 0)
            {
                return;
            }
            state.storyNews ??= new List<StoryNews>();
            if (!state.storyInitialized)
            {
                state.storyInitialized = true;
                state.storyChapter = 0;
                state.storyNews.Add(new StoryNews { type = StoryNewsType.Chapter, chapter = 0 });
            }
            CompleteResearchChapters(state, rules);
        }

        /// <summary>Chapitre en cours (null : pas d'histoire, ou histoire terminée).</summary>
        public static StoryChapterData GetCurrent(CampaignState state, StoryRules rules)
        {
            return state != null && rules != null && state.storyInitialized && state.storyChapter >= 0 && state.storyChapter < rules.Chapters.Count
                ? rules.Chapters[state.storyChapter]
                : null;
        }

        /// <summary>Destination de la mission de l'histoire en cours (null : le chapitre est une recherche, ou aucun chapitre).</summary>
        public static GateDestination GetDestination(CampaignState state, StoryRules rules)
        {
            StoryChapterData chapter = GetCurrent(state, rules);
            return chapter != null ? chapter.Destination : null;
        }

        /// <summary>Vrai si cette adresse est celle de la mission de l'histoire en cours.</summary>
        public static bool IsStoryDestination(CampaignState state, StoryRules rules, string designation)
        {
            GateDestination destination = GetDestination(state, rules);
            return destination != null && !string.IsNullOrEmpty(designation) && destination.Designation == designation;
        }

        /// <summary>Complète la mission de l'histoire avant le départ : ennemis au moins aussi forts que prévu, garde du site, site, prisonnier.</summary>
        public static void PreparePlan(CampaignState state, StoryRules rules, IGateDestination destination, MissionPlan plan)
        {
            if (plan == null || destination == null || !IsStoryDestination(state, rules, destination.Designation))
            {
                return;
            }
            StoryChapterData chapter = GetCurrent(state, rules);
            plan.threatLevel = Math.Max(plan.threatLevel, chapter.MinThreatLevel);
            plan.site = chapter.Site;
            plan.siteGuards = (string[])chapter.SiteGuards.Clone();
            plan.captiveClassId = chapter.CaptiveClassId;
        }

        /// <summary>
        /// Retour de mission : la mission de l'histoire réussie termine son chapitre ; un sabotage ordinaire réussi retarde l'invasion.
        /// Le bilan garde ce qui a changé, pour le rapport de mission.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules rules)
        {
            if (state == null || report == null || rules == null || !report.victory || state.IsCampaignOver)
            {
                return;
            }
            int before = GetSegments(state, rules);
            bool fleetReady = state.invasionCountdown > 0;
            if (IsStoryDestination(state, rules, report.destination))
            {
                report.storyChapter = GetCurrent(state, rules).Title;
                CompleteChapter(state, rules);
                CompleteResearchChapters(state, rules);
            }
            else if (report.missionType == MissionType.Sabotage && !report.infested) // étape 85 : rien à voir avec la flotte de Montu
            {
                ReduceInvasion(state, rules, rules.SabotageReduction);
            }
            else if (MissionTypeRules.IsVillageCall(report.missionType) && rules.Distress != null)
            {
                ReduceInvasion(state, rules, rules.Distress.InvasionReduction); // étape 49 : un monde allié sauvé
            }
            else if ((report.missionType == MissionType.BaseDefense || report.missionType == MissionType.Recapture) && !report.infested && rules.BaseAttack != null)
            {
                ReduceInvasion(state, rules, rules.BaseAttack.InvasionReduction); // étape 56 : ses troupes d'assaut sont perdues
            }
            if (report.shipTaken && rules.Ships != null)
            {
                ReduceInvasion(state, rules, rules.Ships.InvasionReduction); // étape 84 : un vaisseau de moins dans sa flotte
            }
            report.invasionReduced = Math.Max(0, before - GetSegments(state, rules));
            report.fleetDelayed = fleetReady && state.invasionCountdown == 0 && !state.campaignWon;
        }

        private static void CompleteChapter(CampaignState state, StoryRules rules)
        {
            ReduceInvasion(state, rules, rules.Chapters[state.storyChapter].InvasionReduction);
            state.storyChapter++;
            if (state.storyChapter >= rules.Chapters.Count)
            {
                state.campaignWon = true;
                return;
            }
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Chapter, chapter = state.storyChapter });
            if (CampaignFinale.IsLastChapter(state, rules))
            {
                state.storyNews.Add(new StoryNews { type = StoryNewsType.Finale }); // étape 165
            }
        }

        /// <summary>Termine les chapitres de recherche dont le projet est fini (il a pu l'être avant que le chapitre commence).</summary>
        private static void CompleteResearchChapters(CampaignState state, StoryRules rules)
        {
            while (!state.IsCampaignOver && GetCurrent(state, rules) is StoryChapterData chapter && !chapter.IsMission
                && CampaignResearch.IsCompleted(state, chapter.Research))
            {
                CompleteChapter(state, rules);
            }
        }

        // ------------------------------------------------------------------
        // Préparatifs de l'invasion
        // ------------------------------------------------------------------

        /// <summary>Crans atteints, de 0 à SegmentCount.</summary>
        public static int GetSegments(CampaignState state, StoryRules rules)
        {
            return state == null || rules == null ? 0 : Math.Max(0, Math.Min(rules.SegmentCount, state.invasionPoints / rules.HoursPerSegment));
        }

        /// <summary>Le temps passe : recherches de l'histoire terminées, préparatifs de l'invasion, départ de la flotte.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules rules)
        {
            if (state == null || rules == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            CompleteResearchChapters(state, rules);
            if (state.IsCampaignOver)
            {
                return;
            }
            if (state.invasionCountdown > 0)
            {
                state.invasionCountdown = Math.Max(0, state.invasionCountdown - hours);
                if (state.invasionCountdown == 0 && !CampaignPrometheus.TryRepel(state, rules)) // étape 164
                {
                    state.campaignLost = true;
                    state.lossReason = CampaignLossReason.Invasion;
                }
                return;
            }
            int full = rules.HoursPerSegment * rules.SegmentCount;
            hours = CampaignOperations.ScaleHours(state, hours, Math.Max(0, 100 + CampaignOperations.GetEffects(state).invasionSpeed // étape 67
                - CampaignDirectives.GetValue(state, DirectiveType.Invasion) - CampaignOutpost.GetInvasionPercent(state, rules.Outpost) // étapes 98 et 147
                - CampaignTreaties.GetTotal(state, TreatyGift.Watch, rules.Treaties))); // étape 150
            state.invasionPoints = Math.Min(full, state.invasionPoints + hours);
            if (state.invasionPoints >= full)
            {
                state.invasionCountdown = rules.CountdownHours;
                state.storyNews ??= new List<StoryNews>();
                state.storyNews.Add(new StoryNews { type = StoryNewsType.FleetReady });
            }
        }

        /// <summary>Fait avancer les préparatifs de ce nombre de crans (étape 49) ; sans effet sur une flotte déjà prête.</summary>
        public static void AdvanceInvasion(CampaignState state, StoryRules rules, int segments)
        {
            if (state != null && rules != null && segments > 0 && state.storyInitialized)
            {
                // Une heure avant le dernier cran au plus : c'est Progress qui annonce la flotte.
                int most = rules.HoursPerSegment * rules.SegmentCount - 1;
                state.invasionPoints = Math.Max(state.invasionPoints, Math.Min(most, state.invasionPoints + segments * rules.HoursPerSegment));
            }
        }

        /// <summary>Fait reculer les préparatifs de ce nombre de crans ; une flotte déjà prête ne part plus.</summary>
        public static void ReduceInvasion(CampaignState state, StoryRules rules, int segments)
        {
            if (state == null || rules == null || segments <= 0)
            {
                return;
            }
            state.invasionPoints = Math.Max(0, state.invasionPoints - segments * rules.HoursPerSegment);
            state.invasionCountdown = 0;
        }
    }
}
