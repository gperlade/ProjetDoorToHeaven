using System;
using System.Collections.Generic;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages des pistes (étape 74), créés par CampaignSettings.StoryRules.</summary>
    public sealed class TrailRules
    {
        public IReadOnlyList<TrailData> Trails = Array.Empty<TrailData>();
        /// <summary>Premier jour où un indice peut être trouvé, et jours d'attente après la fin d'une piste.</summary>
        public int FirstDay = 8;
        public int DelayDays = 12;
        /// <summary>Chances, en %, qu'une mission ordinaire réussie donne un indice.</summary>
        public int Chance = 40;
        /// <summary>Mission de test de la porte : elle ne donne jamais d'indice.</summary>
        public string TestDesignation = string.Empty;
        /// <summary>De quoi donner la récompense (recrues, expérience, adresses), comme pour une décision.</summary>
        public DecisionRules Rewards = new DecisionRules();

        public TrailData Find(string id)
        {
            foreach (TrailData trail in Trails)
            {
                if (trail != null && trail.name == id)
                {
                    return trail;
                }
            }
            return null;
        }
    }

    /// <summary>Piste suivie en ce moment, sauvegardée dans la partie.</summary>
    [Serializable]
    public sealed class TrailState
    {
        /// <summary>Fichier de la piste (vide : aucune).</summary>
        public string id = string.Empty;
        public string title = string.Empty;
        /// <summary>Étape en cours (0 : la première), et copie de ce qu'il faut savoir d'elle.</summary>
        public int step;
        public int stepCount;
        public MissionType mission;
        public int extraThreat;
        public DiscoveredAddress address = new DiscoveredAddress();
        /// <summary>Jour à partir duquel une autre piste peut commencer.</summary>
        public int nextDay;
        public List<string> seen = new List<string>();

        public bool Exists => !string.IsNullOrEmpty(id) && address != null && !string.IsNullOrEmpty(address.designation);
    }

    /// <summary>
    /// Pistes (étape 74), logique pure et testable : une mission ordinaire réussie peut donner un indice, qui mène à une adresse, puis à une
    /// autre, jusqu'à une grosse récompense. Une seule piste à la fois, sans limite de temps : après un échec, on peut réessayer.
    /// </summary>
    public static class CampaignTrails
    {
        private static readonly Random SharedRandom = new Random();

        // ------------------------------------------------------------------
        // La mission de l'étape en cours
        // ------------------------------------------------------------------

        /// <summary>Vrai si cette adresse est l'étape en cours de la piste.</summary>
        public static bool IsTarget(CampaignState state, string designation)
        {
            return !string.IsNullOrEmpty(designation) && state?.trail != null && state.trail.Exists && state.trail.address.designation == designation;
        }

        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            if (state?.trail != null && state.trail.Exists)
            {
                result.Insert(0, state.trail.address);
            }
        }

        /// <summary>La fin d'une piste est mieux gardée.</summary>
        public static void PreparePlan(CampaignState state, IGateDestination destination, MissionPlan plan)
        {
            if (plan != null && destination != null && IsTarget(state, destination.Designation))
            {
                plan.threatLevel = EnemyForceRules.ClampLevel(plan.threatLevel + state.trail.extraThreat);
                plan.envoy = Objectives.EscortRules.Draw(plan.seed, false); // étape 171 : l'adresse d'une piste est provisoire, elle ne signe pas de traité
            }
        }

        // ------------------------------------------------------------------
        // Retour de mission
        // ------------------------------------------------------------------

        /// <summary>
        /// Étape réussie : la suivante, ou la récompense. Sinon, une mission ordinaire réussie peut donner le premier indice d'une piste.
        /// À appeler après les autres systèmes : le rapport dit alors si la mission était celle de l'histoire, d'une opération ou d'un prisonnier.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            TrailRules rules = story?.Trails;
            if (state == null || report == null || !report.victory || rules == null || discovery == null || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            TrailState trail = state.trail ??= new TrailState();
            trail.seen ??= new List<string>();
            if (IsTarget(state, report.destination))
            {
                Advance(state, report, story, discovery, random);
            }
            else if (!trail.Exists && CanStart(state, report, rules) && random.Next(100) < rules.Chance && Draw(state, rules, random) is TrailData found)
            {
                Begin(state, found, discovery, random);
                report.trailNews = $"Un indice ouvre une piste : « {found.Title} » ({trail.address.designation}).";
            }
        }

        /// <summary>Les missions qui ont déjà leur propre récompense ne donnent pas d'indice.</summary>
        private static bool CanStart(CampaignState state, MissionReport report, TrailRules rules)
        {
            bool ordinary = !MissionTypeRules.IsEnemyAttack(report.missionType)
                && string.IsNullOrEmpty(report.storyChapter) && string.IsNullOrEmpty(report.operationStopped) && report.captiveSoldierId == 0
                && !string.IsNullOrEmpty(report.destination) && report.destination != rules.TestDesignation;
            return ordinary && state.day >= Math.Max(rules.FirstDay, state.trail.nextDay);
        }

        private static TrailData Draw(CampaignState state, TrailRules rules, Random random)
        {
            List<TrailData> possible = Collect(state, rules);
            if (possible.Count == 0 && state.trail.seen.Count > 0)
            {
                state.trail.seen.RemoveRange(0, state.trail.seen.Count - 1); // toutes suivies : on recommence, sans reprendre la dernière
                possible = Collect(state, rules);
            }
            return possible.Count > 0 ? possible[random.Next(possible.Count)] : null;
        }

        private static List<TrailData> Collect(CampaignState state, TrailRules rules)
        {
            var possible = new List<TrailData>();
            foreach (TrailData trail in rules.Trails)
            {
                if (trail != null && trail.Steps.Length > 0 && state.day >= trail.MinDay && !state.trail.seen.Contains(trail.name))
                {
                    possible.Add(trail);
                }
            }
            return possible;
        }

        /// <summary>Commence cette piste : sa première adresse est connue.</summary>
        internal static void Begin(CampaignState state, TrailData data, DiscoveryRules discovery, Random random)
        {
            TrailState trail = state.trail ??= new TrailState();
            trail.id = data.name;
            trail.title = data.Title;
            trail.seen.Remove(data.name);
            trail.seen.Add(data.name);
            OpenStep(state, data, 0, discovery, random);
        }

        private static void OpenStep(CampaignState state, TrailData data, int index, DiscoveryRules discovery, Random random)
        {
            TrailState trail = state.trail;
            TrailStep step = data.Steps[index];
            trail.step = index;
            trail.stepCount = data.Steps.Length;
            trail.mission = step.mission;
            trail.extraThreat = step.extraThreat;
            trail.address = CampaignDiscovery.CreateAddress(state, discovery, random);
            if (!string.IsNullOrEmpty(step.place))
            {
                trail.address.description = step.place;
            }
            AddNews(state, StoryNewsType.TrailStep, data.name, index);
        }

        private static void Advance(CampaignState state, MissionReport report, StoryRules story, DiscoveryRules discovery, Random random)
        {
            TrailState trail = state.trail;
            TrailData data = story.Trails.Find(trail.id);
            if (data != null && trail.step + 1 < data.Steps.Length)
            {
                OpenStep(state, data, trail.step + 1, discovery, random);
                report.trailNews = $"Piste « {trail.title} » : l'équipe a trouvé la suite ({trail.address.designation}).";
                return;
            }

            // Fin de la piste. Son fichier a pu être retiré du jeu entre-temps : elle se ferme alors sans récompense.
            report.trailNews = $"Piste « {trail.title} » : l'équipe est arrivée au bout.";
            string title = trail.title;
            trail.id = string.Empty;
            trail.address = new DiscoveredAddress();
            trail.nextDay = state.day + Math.Max(0, story.Trails.DelayDays);
            if (data != null)
            {
                // La fin de la piste d'abord : la récompense peut faire franchir un palier d'alliance, annoncé ensuite (étape 83).
                StoryNews ending = AddNews(state, StoryNewsType.TrailEnd, string.Empty, 0);
                ending.detail = $"{title}\n{data.Ending}\n\n{CampaignDecisions.Apply(state, data.Reward, story, story.Trails.Rewards, random)}";
            }
        }

        private static StoryNews AddNews(CampaignState state, StoryNewsType type, string detail, int step)
        {
            state.storyNews ??= new List<StoryNews>();
            var news = new StoryNews { type = type, detail = detail, chapter = step };
            state.storyNews.Add(news);
            return news;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.TrailStep || news.type == StoryNewsType.TrailEnd;

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.TrailEnd ? "LE BOUT DE LA PISTE" : news.chapter == 0 ? "UN INDICE" : "LA PISTE CONTINUE";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            if (news.type == StoryNewsType.TrailEnd)
            {
                int end = news.detail.IndexOf('\n');
                return end < 0 ? $"<b>« {news.detail} »</b>" : $"<b>« {news.detail.Substring(0, end)} »</b>\n\n{news.detail.Substring(end + 1).TrimEnd()}";
            }
            TrailData data = story?.Trails?.Find(news.detail);
            if (data == null || news.chapter < 0 || news.chapter >= data.Steps.Length)
            {
                return "La piste s'est refroidie.";
            }
            TrailStep step = data.Steps[news.chapter];
            string text = $"<b>« {data.Title} »</b> — étape {news.chapter + 1} sur {data.Steps.Length}\n\n{step.clue}\n\n"
                + $"<b>Au bout de la piste :</b> {CampaignDecisions.FormatEffects(data.Reward)}.";
            bool current = state?.trail != null && state.trail.Exists && state.trail.id == news.detail && state.trail.step == news.chapter;
            return current
                ? $"{text}\n\n<b>Prochaine adresse : {state.trail.address.designation}</b>, {MissionTypeRules.GetName(step.mission).ToLowerInvariant()}. "
                    + "Rien ne presse : elle reste ouverte (bouton COMPOSER LA PORTE)."
                : text;
        }

        /// <summary>« PISTE : « Le trésor… » — étape 2 sur 3. Au bout : naquadah +14 » (fenêtre de la porte), ou vide.</summary>
        public static string FormatDestination(CampaignState state, string designation, StoryRules story)
        {
            if (!IsTarget(state, designation))
            {
                return string.Empty;
            }
            TrailData data = story?.Trails?.Find(state.trail.id);
            string reward = data != null ? $"\nAu bout : {CampaignDecisions.FormatEffects(data.Reward)}" : string.Empty;
            string threat = state.trail.extraThreat > 0 ? " — bien gardée" : string.Empty;
            return $"<b>PISTE</b> : « {state.trail.title} » — étape {state.trail.step + 1} sur {state.trail.stepCount}{threat}{reward}";
        }

        /// <summary>Ligne de la liste des travaux (vide sans piste).</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return state?.trail != null && state.trail.Exists
                ? $"Piste « {state.trail.title} » : étape {state.trail.step + 1} sur {state.trail.stepCount}, sur {state.trail.address.designation}"
                : string.Empty;
        }
    }
}
