using System;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Mission en cours (étape 40), gardée dans la partie : la graine de la carte générée, le type de mission et l'environnement,
    /// ou la carte de test faite à la main. « Recommencer la mission » et une sauvegarde faite au départ redonnent donc la même carte ;
    /// une nouvelle visite de l'adresse en donne une autre.
    /// </summary>
    [Serializable]
    public sealed class MissionPlan
    {
        /// <summary>Graine de la carte générée (0 : pas de carte générée).</summary>
        public int seed;
        public MissionType type = MissionType.Elimination;
        /// <summary>Identifiant de l'environnement (« forest », « desert », « snow »), voir MapEnvironmentData.</summary>
        public string environmentId = string.Empty;
        /// <summary>Mission de test (provisoire) : la carte faite à la main ForestTest au lieu d'une carte générée.</summary>
        public bool testMap;

        // Étape 40c : particularités tirées de la description de l'adresse, et moment de la journée.
        // Une sauvegarde plus ancienne ne les a pas : forêt sans particularité, de jour (la carte reste la même).
        public TerrainVariant terrain;
        public LiquidKind liquid;
        public bool misty;
        public TimeOfDay timeOfDay;

        /// <summary>Niveau de menace au départ (étape 40e, 1 à 8) : il choisit les ennemis. 0 (sauvegarde plus ancienne) : niveau 1.</summary>
        public int threatLevel;

        // Étape 48 : une mission de l'histoire impose sa garde, son site ou son prisonnier (vides : tirés d'après la graine).
        public string[] siteGuards = Array.Empty<string>();
        public SiteKind site = SiteKind.None;
        public string captiveClassId = string.Empty;
        /// <summary>Soldat de la base à libérer (étape 63 ; 0 : un inconnu).</summary>
        public int captiveSoldierId;

        /// <summary>Une sonde est passée avant l'équipe (étape 51) : les ennemis qu'elle a vus dehors sont signalés au début de la mission.</summary>
        public bool probed;

        /// <summary>Un poste de sécurité fonctionne dans la base attaquée (étape 72) : quatre gardes au lieu de deux, et l'iris peut être fermé.</summary>
        public bool securityPost;

        // Étape 83 : aides de nos alliés (CampaignAlliances.PreparePlan).
        /// <summary>Les Tok'ra ont signalé les gardes du site : leur position est connue au début de la mission.</summary>
        public bool guardsReported;
        /// <summary>Guerrier des Jaffas libres qui accompagne l'équipe (vide : aucun).</summary>
        public string allyName = string.Empty;
        /// <summary>Un soldat à terre qui va mourir est ramené à la base, une fois (Asgard).</summary>
        public bool emergencyBeam;

        /// <summary>À bord d'un vaisseau ennemi, le Prométhée armé l'occupe : aucun renfort (étape 164, CampaignPrometheus.PreparePlan).</summary>
        public bool shipCover;

        /// <summary>Aides de nos alliés dans la mission finale (étape 165, CampaignFinale.PreparePlan).</summary>
        public FinaleHelp finaleHelp;

        /// <summary>Le M.A.L.P. armé accompagne l'équipe (étape 106, CampaignVehicles.PreparePlan).</summary>
        public bool vehicle;

        // Étape 85 : monde envahi par les Réplicateurs, et taille de l'essaim (InfestationRules).
        public bool infested;
        public int swarm;

        /// <summary>Base du Trust (étape 145) : des humains armés comme nous à la place des Goa'uld (TrustForceRules).</summary>
        public bool trust;

        // Étape 89 : un Ashrak suit l'équipe, et le soldat qu'il vient tuer (CampaignAshrak.PreparePlan).
        public bool ashrak;
        public int ashrakTargetId;

        /// <summary>Météo ou situation particulière (étape 93, MissionConditionRules).</summary>
        public MissionCondition condition;

        /// <summary>Canons de défense goa'uld (étape 94, CannonRules) : chacun remplace un garde.</summary>
        public int cannons;

        /// <summary>Anneaux de transport sur la carte (étape 97, RingPadRules).</summary>
        public bool rings;

        /// <summary>Un garde posté sur un toit, si le site en a un (étape 103, LookoutRules).</summary>
        public bool lookout;

        /// <summary>Part des maisons possibles qui ont un étage, en % (étape 146, UpperFloorRules). 0 pour une mission commencée avant.</summary>
        public int upperFloors;

        /// <summary>Habitants cachés, si le site est un village ou une mine (étape 149, InhabitantRules). 0 pour une mission commencée avant.</summary>
        public int inhabitants;

        /// <summary>Goa'uld cachés parmi les villageois à évacuer (étape 112, InfiltrationRules).</summary>
        public int infiltrators;

        /// <summary>Un prêtre goa'uld remplace un garde (étape 119, PriestRules).</summary>
        public bool priest;

        /// <summary>Dégâts de chaque tir d'un F-302 en appui (étape 140, AirSupportRules) ; 0 : aucun appareil prêt.</summary>
        public int airSupport;
        /// <summary>Un tireur d'élite remplace un garde du site (étape 137, SniperRules).</summary>
        public bool sniper;

        /// <summary>Personne à conduire aux anneaux, dans une mission d'escorte (étape 154, EscortRules).</summary>
        public Objectives.EnvoyKind envoy;

        /// <summary>Options avancées de la campagne (étape 113), lues en combat par MissionConditions.</summary>
        public CampaignOption options;

        // Étape 52 : effets de la difficulté de la campagne sur les ennemis (0 : aucun).
        public int enemyAimBonus;
        public int enemyHealthBonus;

        /// <summary>Faux pour une mission commencée avant l'étape 40 (sauvegarde ancienne) : elle se joue sur la carte de test.</summary>
        public bool IsSet => testMap || seed != 0;

        /// <summary>La mission se passe à bord d'un vaisseau goa'uld (étape 84) : ni planeur, ni nuit, un plan de salles.</summary>
        public bool IsInsideShip => environmentId == EnvironmentChoice.Ship;
        /// <summary>Dans notre base : elle est attaquée (étape 56), ou à reprendre (étape 123).</summary>
        public bool IsInsideBase => environmentId == EnvironmentChoice.Base;

        /// <summary>
        /// Site imposé à la carte : le vaisseau, sinon celui de l'histoire ou de l'étape 143, sinon un village ou des ruines pour les Réplicateurs
        /// (None : tiré d'après la graine).
        /// </summary>
        public SiteKind ImposedSite => IsInsideShip ? SiteKind.GoauldShip : infested && site == SiteKind.None ? InfestationRules.GetSite(seed) : site;

        public MissionPlan Clone() => (MissionPlan)MemberwiseClone();
    }

    /// <summary>Préparation de la mission au départ par la porte (étape 40).</summary>
    public static class MissionPlanner
    {
        /// <summary>Environnement d'une description inconnue, et de la carte de test.</summary>
        public const string DefaultEnvironment = EnvironmentChoice.Forest;

        /// <summary>
        /// Mission vers cette destination, du type donné (étape 40d : MissionAssignment), ou carte de test (élimination).
        /// Étape 40c : l'environnement et ses particularités viennent de la description de l'adresse (EnvironmentResolver),
        /// le moment de la journée est tiré d'après la graine. La carte de test reste en forêt, de jour.
        /// </summary>
        public static MissionPlan CreatePlan(IGateDestination destination, bool testMap, int seed, MissionType type = MissionType.Elimination)
        {
            return CreatePlanFromDescription(destination?.Description, testMap, seed, type);
        }

        /// <summary>
        /// Mission complète pour un départ de campagne : nouvelle carte, type annoncé par la porte (étape 40d), ennemis selon l'avancement
        /// de la campagne (étape 40e), mission de l'histoire (étape 48).
        /// </summary>
        public static MissionPlan CreateCampaignPlan(CampaignState state, CampaignSettings settings, IGateDestination destination, Random random = null)
        {
            MissionPlan plan = CreatePlan(destination, UsesTestMap(destination), NewSeed(random), MissionAssignment.GetType(state, destination));
            plan.threatLevel = CampaignRespite.GetMissionLevel(state, settings); // répit compris (étape 88)
            plan.options = state != null ? state.options : CampaignOption.None; // étape 113
            if (settings != null && state != null)
            {
                DifficultyLevel difficulty = settings.GetDifficulty(state.difficulty);
                plan.enemyAimBonus = difficulty.enemyAim;
                plan.enemyHealthBonus = difficulty.enemyHealth;
            }
            EnemyOperation effects = CampaignOperations.GetEffects(state); // étape 67
            plan.enemyAimBonus += effects.enemyAim;
            plan.enemyHealthBonus += effects.enemyHealth;
            plan.threatLevel = EnemyForceRules.ClampLevel(plan.threatLevel + effects.threatLevels);
            plan.securityPost = plan.type == MissionType.BaseDefense && settings != null
                && CampaignResearch.CountActiveRooms(state, BaseManagement.RoomType.SecurityPost, settings.TechnologyRules) > 0;
            plan.upperFloors = settings != null ? settings.UpperFloorShare : 0; // étape 146
            // Étape 154 : l'émissaire de ce monde ne vient que s'il peut encore signer un traité.
            plan.envoy = Objectives.EscortRules.Draw(plan.seed, settings != null && CampaignTreaties.CanSign(state, destination, settings.StoryRules.Treaties));
            CampaignCaptivity.PreparePlan(state, destination, plan); // étape 63
            CampaignTrails.PreparePlan(state, destination, plan); // étape 74
            CampaignAirspace.PreparePlan(state, destination, plan); // étape 138
            CampaignAirspace.PrepareSupport(state, settings != null ? settings.StoryRules : null, plan); // étape 140
            CampaignStory.PreparePlan(state, settings != null ? settings.StoryRules : null, destination, plan);
            CampaignReplicators.PreparePlan(state, destination, plan); // étape 85
            CampaignTrust.PreparePlan(state, destination, settings != null ? settings.StoryRules : null, plan); // étape 145
            CampaignOutpost.PreparePlan(state, destination, settings != null ? settings.StoryRules : null, plan); // étape 147
            CampaignAlliances.PreparePlan(state, settings != null ? settings.StoryRules : null, plan); // étape 83
            CampaignVehicles.PreparePlan(state, plan); // étape 106
            CampaignPrometheus.PreparePlan(state, plan); // étape 164
            CampaignFinale.PreparePlan(state, settings != null ? settings.StoryRules : null, destination, plan); // étape 165
            CampaignAlphaSite.PreparePlan(plan, settings != null ? settings.StoryRules : null); // étape 123
            if (settings != null && state != null && state.missionsWon + state.missionsLost > 0)
            {
                plan.condition = MissionConditionRules.Draw(plan, settings.ConditionChance); // étape 93, jamais à la première mission
                plan.cannons = CannonRules.Draw(plan, settings.CannonChance); // étape 94
                plan.rings = RingPadRules.Draw(plan, settings.RingChance); // étape 97
                plan.lookout = LookoutRules.Draw(plan, settings.LookoutChance); // étape 103
                plan.infiltrators = Objectives.InfiltrationRules.Draw(plan, settings.InfiltratorChance); // étape 112
                plan.priest = PriestRules.Draw(plan, settings.PriestChance); // étape 119
                plan.sniper = SniperRules.Draw(plan, settings.SniperChance); // étape 137, après le prêtre
                plan.inhabitants = InhabitantRules.IsPossible(plan) ? settings.Inhabitants : 0; // étape 149
                plan.site = SiteVarietyRules.IsPossible(plan) ? SiteVarietyRules.Draw(plan, settings.NewSiteChance) : plan.site; // étape 143
            }
            return plan;
        }

        /// <summary>Mission d'après la seule description de l'adresse (scène lancée hors campagne, tests).</summary>
        public static MissionPlan CreatePlanFromDescription(string description, bool testMap, int seed, MissionType type = MissionType.Elimination)
        {
            int planSeed = testMap ? 0 : (seed != 0 ? seed : 1);
            bool insideBase = !testMap && (type == MissionType.BaseDefense || type == MissionType.Recapture); // étape 56 : sous terre, toujours la même lumière
            EnvironmentChoice choice = testMap ? EnvironmentChoice.Default
                : insideBase ? new EnvironmentChoice(EnvironmentChoice.Base, TerrainVariant.Standard, LiquidKind.None, false)
                : EnvironmentResolver.Resolve(description);
            bool infested = !testMap && !insideBase && InfestationRules.IsInfested(description); // étape 85
            return new MissionPlan
            {
                seed = planSeed,
                infested = infested,
                envoy = Objectives.EscortRules.Draw(planSeed, true),
                type = testMap ? MissionType.Elimination : infested ? InfestationRules.GetMission(type) : type, // la carte de test n'a ni porte ni objectif
                environmentId = choice.EnvironmentId,
                testMap = testMap,
                terrain = choice.Terrain,
                liquid = choice.Liquid,
                misty = choice.Misty,
                timeOfDay = testMap || insideBase || choice.EnvironmentId == EnvironmentChoice.Ship ? TimeOfDay.Day : TimeOfDayRules.Draw(planSeed)
            };
        }

        /// <summary>Nouvelle graine au hasard (jamais 0).</summary>
        public static int NewSeed(Random random)
        {
            return (random ?? new Random()).Next(1, int.MaxValue);
        }

        /// <summary>Vrai pour la mission de test proposée par la porte (destination fixe marquée « carte de test »).</summary>
        public static bool UsesTestMap(IGateDestination destination)
        {
            return destination is GateDestination fixedDestination && fixedDestination.UsesTestMap;
        }
    }
}
