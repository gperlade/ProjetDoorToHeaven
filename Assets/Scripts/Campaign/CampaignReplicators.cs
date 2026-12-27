using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Monde envahi par les Réplicateurs (étape 85), sauvegardé dans la partie : son adresse, le temps qui reste, la taille de l'essaim.</summary>
    [Serializable]
    public sealed class ReplicatorThreat
    {
        public DiscoveredAddress address = new DiscoveredAddress();
        public MissionType mission;
        /// <summary>Heures avant qu'ils aient tout démonté et quittent ce monde.</summary>
        public int hoursLeft;
        /// <summary>Heures avant le prochain monde envahi (0 : pas encore tiré).</summary>
        public int hoursToNext;
        /// <summary>Taille de l'essaim, de 0 à InfestationRules.MaxSwarm : elle monte avec chaque monde abandonné.</summary>
        public int swarm;
        /// <summary>Mondes nettoyés depuis le début de la campagne.</summary>
        public int cleansed;
        /// <summary>Étape 129 : l'essaim a trouvé l'adresse de la Terre ; il attaquera la base dès qu'aucune autre attaque n'est prévue.</summary>
        public bool seeksBase;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool IsActive => hoursLeft > 0 && address != null && !string.IsNullOrEmpty(address.designation);
    }

    /// <summary>Réglages des mondes envahis (étape 85), créés par CampaignSettings.StoryRules.</summary>
    public sealed class ReplicatorRules
    {
        /// <summary>Premier monde envahi, puis délai entre deux, en jours (tirés au hasard entre les deux).</summary>
        public int FirstMinDays = 48;
        public int FirstMaxDays = 58;
        public int MinDays = 34;
        public int MaxDays = 48;
        /// <summary>Jours en moins avant le monde suivant, par taille d'essaim.</summary>
        public int DaysPerSwarm = 6;
        /// <summary>Jours pour intervenir.</summary>
        public int StayDays = 12;
        /// <summary>Monde nettoyé : trinium des blocs récupérés, en plus de celui des ennemis détruits.</summary>
        public int Trinium = 10;
        /// <summary>Chances sur 100 que l'essaim soit à bord d'un vaisseau à la dérive au lieu d'une planète.</summary>
        public int ShipChance = 35;
        /// <summary>Étape 129 : taille à partir de laquelle un monde abandonné envoie l'essaim attaquer la base (0 : jamais).</summary>
        public int BaseSwarm = 2;
    }

    /// <summary>
    /// Réplicateurs (étape 85), logique pure et testable. Des machines faites de blocs, que les armes à énergie n'arrêtent pas : ni amies ni
    /// alliées des Goa'uld, elles démontent tout ce qu'elles trouvent. De temps en temps, les Asgard signalent un monde envahi. Le nettoyer
    /// leur plaît beaucoup ; l'abandonner fait grandir l'essaim, donc le nombre de Réplicateurs des missions suivantes.
    /// </summary>
    public static class CampaignReplicators
    {
        /// <summary>Le mot « Réplicateurs » annonce l'essaim (InfestationRules.IsInfested) ; la première phrase choisit la carte.</summary>
        public const string PlanetDetail = "Réplicateurs : ils démontent tout ce qui contient du métal.";
        public const string ShipDescription = "Vaisseau goa'uld à la dérive. Réplicateurs à bord : l'équipage ne répond plus.";

        /// <summary>Détail d'une nouvelle d'attaque de la base : elle vient des Réplicateurs (étape 129).</summary>
        public const string SwarmDetail = "essaim";

        private static readonly Random SharedRandom = new Random();

        public static bool IsActive(CampaignState state) => state?.replicators != null && state.replicators.IsActive;

        /// <summary>Vrai si cette adresse mène au monde envahi.</summary>
        public static bool IsTarget(CampaignState state, string designation)
        {
            return IsActive(state) && !string.IsNullOrEmpty(designation) && state.replicators.address.designation == designation;
        }

        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            if (IsActive(state))
            {
                result.Insert(0, state.replicators.address);
            }
        }

        /// <summary>Le temps passe : un monde est envahi, ou il ne reste plus rien à en sauver.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            ReplicatorRules rules = story?.Replicators;
            if (state == null || rules == null || discovery == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            state.replicators ??= new ReplicatorThreat();
            ReplicatorThreat threat = state.replicators;
            for (int i = 0; i < hours; i++)
            {
                if (threat.IsActive)
                {
                    if (--threat.hoursLeft <= 0)
                    {
                        Spread(state, rules, random);
                    }
                    continue;
                }
                if (threat.hoursToNext <= 0)
                {
                    // Première fois : compté depuis le début de la campagne (une partie plus ancienne attend au moins quelques jours).
                    int first = DrawHours(rules.FirstMinDays, rules.FirstMaxDays, random) - state.day * BaseConstruction.HoursPerDay;
                    threat.hoursToNext = Math.Max(6 * BaseConstruction.HoursPerDay, first);
                }
                if (--threat.hoursToNext == 0)
                {
                    Invade(state, rules, discovery, random);
                }
            }
        }

        /// <summary>Un monde est envahi : son adresse, sa mission, et une nouvelle à lire.</summary>
        public static void Invade(CampaignState state, ReplicatorRules rules, DiscoveryRules discovery, Random random = null)
        {
            random ??= SharedRandom;
            state.replicators ??= new ReplicatorThreat();
            ReplicatorThreat threat = state.replicators;
            DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, discovery, random);
            address.description = random.Next(100) < rules.ShipChance ? ShipDescription
                : discovery.Environments[random.Next(discovery.Environments.Count)] + ". " + PlanetDetail;
            threat.address = address;
            threat.mission = random.Next(2) == 0 ? MissionType.Elimination : MissionType.Sabotage;
            threat.hoursLeft = Math.Max(1, rules.StayDays) * BaseConstruction.HoursPerDay;
            threat.hoursToNext = 0;
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.ReplicatorsFound, detail = address.designation });
        }

        /// <summary>Personne n'est venu : l'essaim repart plus nombreux.</summary>
        private static void Spread(CampaignState state, ReplicatorRules rules, Random random)
        {
            ReplicatorThreat threat = state.replicators;
            string designation = threat.address.designation;
            threat.swarm = Math.Min(InfestationRules.MaxSwarm, threat.swarm + 1);
            threat.seeksBase |= rules.BaseSwarm > 0 && threat.swarm >= rules.BaseSwarm;
            Leave(state, rules, random);
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.ReplicatorsSpread, chapter = threat.swarm, detail = designation });
        }

        /// <summary>
        /// Étape 129 : vrai une seule fois quand l'essaim se met en route vers la base (CampaignBaseAttack.Progress l'annonce, puis le lance).
        /// </summary>
        public static bool TryLeaveForBase(CampaignState state)
        {
            if (state?.replicators == null || !state.replicators.seeksBase)
            {
                return false;
            }
            state.replicators.seeksBase = false;
            return true;
        }

        /// <summary>L'adresse n'est plus proposée ; plus l'essaim est grand, plus le monde suivant est envahi tôt.</summary>
        private static void Leave(CampaignState state, ReplicatorRules rules, Random random)
        {
            ReplicatorThreat threat = state.replicators;
            threat.address = new DiscoveredAddress();
            threat.hoursLeft = 0;
            int less = threat.swarm * Math.Max(0, rules.DaysPerSwarm);
            threat.hoursToNext = DrawHours(Math.Max(5, rules.MinDays - less), Math.Max(5, rules.MaxDays - less), random);
        }

        private static int DrawHours(int minDays, int maxDays, Random random)
        {
            int min = Math.Max(1, minDays) * BaseConstruction.HoursPerDay;
            return random.Next(min, Math.Max(min, maxDays * BaseConstruction.HoursPerDay) + 1);
        }

        /// <summary>Départ de l'équipe : le nombre de Réplicateurs dépend de la taille de l'essaim.</summary>
        public static void PreparePlan(CampaignState state, IGateDestination destination, MissionPlan plan)
        {
            if (plan == null || destination == null)
            {
                return;
            }
            bool atHome = plan.IsInsideBase && CampaignBaseAttack.IsSwarm(state); // étape 129 : chez nous, à repousser ou à déloger
            plan.infested |= atHome;
            if (!plan.infested)
            {
                return;
            }
            plan.swarm = atHome || IsTarget(state, destination.Designation) ? InfestationRules.ClampSwarm(state.replicators.swarm) : 0;
        }

        /// <summary>
        /// Retour de mission. Réussie : le monde est nettoyé et l'essaim diminue. Manquée : l'adresse reste, tant qu'il reste du temps.
        /// Les points des Asgard sont donnés par CampaignAlliances.ApplyMission, juste après.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, Random random = null)
        {
            if (state == null || report == null)
            {
                return;
            }
            if (CampaignBaseAttack.IsSwarm(state) && (report.missionType == MissionType.BaseDefense || report.missionType == MissionType.Recapture))
            {
                report.infested = true;
                if (report.victory && state.replicators != null)
                {
                    state.replicators.swarm = 0; // étape 129 : l'essaim entier était venu
                    state.replicators.seeksBase = false;
                }
                return;
            }
            if (!IsTarget(state, report.destination))
            {
                return;
            }
            report.infested = true;
            if (!report.victory)
            {
                return;
            }
            ReplicatorRules rules = story?.Replicators ?? new ReplicatorRules();
            report.giftTrinium = rules.Trinium;
            state.trinium += rules.Trinium;
            state.replicators.cleansed++;
            state.replicators.swarm = Math.Max(0, state.replicators.swarm - 1);
            Leave(state, rules, random ?? SharedRandom);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news)
        {
            return news.type == StoryNewsType.ReplicatorsFound || news.type == StoryNewsType.ReplicatorsSpread;
        }

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.ReplicatorsFound ? "RÉPLICATEURS" : "L'ESSAIM GRANDIT";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            ReplicatorRules rules = story?.Replicators ?? new ReplicatorRules();
            if (news.type == StoryNewsType.ReplicatorsSpread)
            {
                bool found = rules.BaseSwarm > 0 && news.chapter >= rules.BaseSwarm; // étape 129
                return $"Notre dernière sonde sur {news.detail} n'a filmé que de la terre nue. Plus une machine, plus un outil, plus un clou : les "
                    + "Réplicateurs ont tout démonté, puis ils sont partis.\n\n"
                    + $"<b>Taille de l'essaim : {news.chapter} sur {InfestationRules.MaxSwarm}.</b> "
                    + (found ? "La sonde n'est pas rentrée. Son émetteur contient l'adresse de la Terre et le code de l'iris : <b>ils sauront s'en servir</b>.\n\n" : string.Empty)
                    + "Il attaquera le prochain monde plus tôt, et plus nombreux. "
                    + "Nettoyer un monde envahi le fera diminuer.";
            }
            bool ship = IsTarget(state, news.detail) && EnvironmentResolver.Resolve(state.replicators.address.description).EnvironmentId == EnvironmentChoice.Ship;
            string place = ship ? $"un vaisseau goa'uld dérive près de {news.detail}, et son équipage ne répond plus"
                : $"un monde habité, {news.detail}, vient de cesser de répondre";
            string time = IsTarget(state, news.detail) ? FormatTimeLeft(state) : $"{rules.StayDays} j";
            return $"Les Asgard nous écrivent : {place}. Des araignées de métal, faites de petits blocs, y démontent toutes les machines pour en "
                + "fabriquer d'autres comme elles.\n\n"
                + "Lances, zat'nik'tels : <b>aucune arme à énergie ne les arrête</b>. Les balles, les grenades et les coups, si. Une Mère les assemble "
                + "sans fin, il faut la trouver.\n\n"
                + $"<b>Temps pour intervenir : {time}</b> (bouton COMPOSER LA PORTE).\n\n"
                + $"Monde nettoyé : l'estime des Asgard, et {CampaignMaterials.Format(0, rules.Trinium)} tiré des blocs.\n"
                + "Sinon, l'essaim repartira plus grand" + (ThreatensBase(state, rules) ? ", <b>et il trouvera le chemin de la Terre</b>." : ".");
        }

        /// <summary>Vrai si l'abandon du monde envahi enverrait l'essaim jusqu'à la base (étape 129).</summary>
        public static bool ThreatensBase(CampaignState state, ReplicatorRules rules)
        {
            return rules != null && rules.BaseSwarm > 0 && IsActive(state) && state.replicators.swarm + 1 >= rules.BaseSwarm;
        }

        public static bool IsSwarmNews(StoryNews news) => news != null && news.detail == SwarmDetail;

        /// <summary>Début de l'alerte : l'essaim vient chez nous (étape 129).</summary>
        public static string FormatBaseWarning()
        {
            return "Les Asgard suivent l'essaim depuis son dernier monde. Il ne cherche plus de métal au hasard : il a démonté notre sonde, lu l'adresse de "
                + "la Terre, et recopié le code qui ouvre l'iris.\n\n"
                + "<b>Les Réplicateurs seront là dans les dix prochains jours.</b> Aucune arme à énergie ne les arrête : préparez des armes à balles et des "
                + "grenades. Leur Mère viendra avec la dernière vague.\n\n"
                + "L'essaim entier fera le voyage. <b>Repoussé, il n'en restera rien.</b>\n\n"
                + "L'attaque ne commencera pas pendant qu'une équipe est dehors, mais aucune expédition ne partira avant la fin de l'alerte.\n\n";
        }

        public static string FormatTimeLeft(CampaignState state)
        {
            return IsActive(state) ? CampaignMedical.FormatDuration(state.replicators.hoursLeft) : string.Empty;
        }

        /// <summary>« Réplicateurs : G4K-731 — 7 j 3 h », ou vide.</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return IsActive(state) ? $"Réplicateurs : {state.replicators.address.designation} — {FormatTimeLeft(state)}" : string.Empty;
        }

        /// <summary>Deux lignes pour la fenêtre de la porte : le délai, et l'avertissement sur les armes.</summary>
        public static string FormatDestination(CampaignState state)
        {
            int swarm = IsActive(state) ? state.replicators.swarm : 0;
            return $"<b>RÉPLICATEURS</b> — {FormatTimeLeft(state)} pour intervenir" + (swarm > 0 ? $", essaim {swarm} sur {InfestationRules.MaxSwarm}" : string.Empty)
                + "\nLances et zat'nik'tels sans effet : il faut des balles et des grenades.";
        }

        /// <summary>Ligne du rapport de mission (vide si la mission n'était pas sur un monde envahi).</summary>
        public static string FormatReport(MissionReport report)
        {
            if (report != null && report.infested && (report.missionType == MissionType.BaseDefense || report.missionType == MissionType.Recapture))
            {
                return report.victory ? "L'essaim entier est détruit : les Réplicateurs repartent de rien." : "Les Réplicateurs démontent la base.";
            }
            return report == null || !report.infested ? string.Empty
                : report.victory ? "Monde nettoyé : l'essaim des Réplicateurs diminue. Tiré des blocs : " + CampaignMaterials.Format(0, report.giftTrinium)
                : "Les Réplicateurs sont toujours là : une autre équipe peut encore y aller avant qu'ils aient tout démonté.";
        }
    }
}
