using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Attaques de la base (étape 56), sauvegardées dans la partie.</summary>
    [Serializable]
    public sealed class BaseAttackState
    {
        /// <summary>Attaques déjà lancées contre la base.</summary>
        public int attacks;

        /// <summary>Heures avant l'attaque annoncée (0 : aucune attaque prévue).</summary>
        public int hoursLeft;

        /// <summary>Vrai quand l'ennemi arrive par la porte : le temps est arrêté jusqu'à la fin du combat.</summary>
        public bool underAttack;

        /// <summary>Étape 129 : cette attaque (annoncée, en cours, ou base à reprendre) est celle des Réplicateurs, pas celle de Montu.</summary>
        public bool replicators;
    }

    /// <summary>Réglages des attaques de la base (étape 56), créés par CampaignSettings.StoryRules.</summary>
    public sealed class BaseAttackRules
    {
        /// <summary>Crans des préparatifs de l'invasion qui déclenchent chaque attaque ; leur nombre est celui des attaques.</summary>
        public int[] Segments = { 5, 9 };
        /// <summary>La première attaque est annoncée au plus tard ce jour-là, même si l'invasion est bien retardée.</summary>
        public int FirstDay = 60;
        /// <summary>Jours entre l'alerte et l'attaque (tirés au hasard ; le joueur ne connaît pas la date exacte).</summary>
        public int MinDays = 5;
        public int MaxDays = 9;
        /// <summary>L'attaque attend qu'il y ait au moins ce nombre de soldats disponibles.</summary>
        public int MinSoldiers = 3;
        /// <summary>Attaque repoussée : confiance en plus de celle d'une victoire, crans retirés à l'invasion.</summary>
        public int VictoryConfidence = 5;
        public int InvasionReduction = 1;
        /// <summary>Générateur de la base détruit pendant le combat : prix de la réparation, confiance perdue.</summary>
        public long GeneratorRepairCost = 150000;
        public int GeneratorConfidence = 3;
        /// <summary>Base perdue : la campagne est terminée (sinon, seulement de la confiance en moins).</summary>
        public bool LossEndsCampaign = true;
        public int LossConfidence = 15;
    }

    /// <summary>La base elle-même, « destination » de la mission de défense (pas de planète, pas d'adresse à composer).</summary>
    public sealed class BaseDefenseDestination : IGateDestination
    {
        public const string BaseDesignation = "Base";

        public string Designation => BaseDesignation;
        public string Description => "Base souterraine : l'ennemi arrive par notre propre porte des étoiles.";
        public int[] Address => Array.Empty<int>();
        public string SceneName => string.Empty;
    }

    /// <summary>
    /// Attaques de la base (étape 56), logique pure et testable. Comme la défense de la base dans XCOM : quand l'invasion avance, l'ennemi
    /// vise la base. Une alerte prévient quelques jours avant ; puis les Jaffas entrent par la porte, le temps s'arrête et le joueur
    /// choisit ses défenseurs. Si la base tombe, la campagne est perdue, sauf avec un Site Alpha (CampaignAlphaSite, étape 123).
    /// </summary>
    public static class CampaignBaseAttack
    {
        /// <summary>Hasard par défaut (les tests passent le leur).</summary>
        private static readonly Random SharedRandom = new Random();

        /// <summary>Destination de la mission de défense.</summary>
        public static readonly IGateDestination Destination = new BaseDefenseDestination();

        /// <summary>La seule mission possible quand le temps est arrêté : défendre la base, ou la reprendre (étape 123).</summary>
        public static IGateDestination GetDestination(CampaignState state) => CampaignAlphaSite.IsBaseLost(state) ? CampaignAlphaSite.Destination : Destination;

        /// <summary>Vrai quand l'ennemi arrive : le temps est arrêté, la seule mission possible est la défense de la base.</summary>
        public static bool IsUnderAttack(CampaignState state) => state?.baseAttack != null && state.baseAttack.underAttack && !state.IsCampaignOver;

        /// <summary>Vrai entre l'alerte et l'attaque.</summary>
        public static bool IsExpected(CampaignState state) => state?.baseAttack != null && state.baseAttack.hoursLeft > 0 && !state.IsCampaignOver;

        /// <summary>Vrai si l'attaque (annoncée, en cours, ou base à reprendre) est celle des Réplicateurs (étape 129).</summary>
        public static bool IsSwarm(CampaignState state) => state?.baseAttack != null && state.baseAttack.replicators;

        /// <summary>
        /// Le temps passe : une attaque est annoncée quand l'invasion est assez avancée, puis elle a lieu. Elle attend le retour d'une
        /// équipe en mission ou en expédition, et elle est repoussée d'un jour tant qu'il n'y a pas assez de soldats disponibles.
        /// </summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, Random random = null)
        {
            BaseAttackRules rules = story?.BaseAttack;
            if (state == null || rules == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            state.baseAttack ??= new BaseAttackState();
            BaseAttackState attack = state.baseAttack;
            for (int i = 0; i < hours && !attack.underAttack; i++)
            {
                if (attack.hoursLeft <= 0)
                {
                    bool swarm = !IsDue(state, story);
                    if (swarm && !CampaignReplicators.TryLeaveForBase(state)) // étape 129 : après celles de Montu, l'essaim
                    {
                        return;
                    }
                    attack.replicators = swarm;
                    int min = Math.Max(1, rules.MinDays) * BaseConstruction.HoursPerDay;
                    attack.hoursLeft = (random ?? SharedRandom).Next(min, Math.Max(min, rules.MaxDays * BaseConstruction.HoursPerDay) + 1);
                    AddNews(state, StoryNewsType.BaseWarning, swarm);
                    continue;
                }
                attack.hoursLeft--;
                if (attack.hoursLeft > 0)
                {
                    continue;
                }
                if (state.missionInProgress || CampaignExpedition.IsActive(state))
                {
                    attack.hoursLeft = 1; // une équipe est encore dehors (mission ou expédition) : l'attaque commence après son retour
                }
                else if (CountAvailable(state) < rules.MinSoldiers)
                {
                    attack.hoursLeft = BaseConstruction.HoursPerDay;
                }
                else
                {
                    attack.underAttack = true;
                    attack.attacks += attack.replicators ? 0 : 1; // compte les attaques de Montu : il choisit la suivante
                    AddNews(state, StoryNewsType.BaseAttack, attack.replicators);
                }
            }
        }

        /// <summary>Vrai s'il est temps d'annoncer l'attaque suivante.</summary>
        private static bool IsDue(CampaignState state, StoryRules story)
        {
            BaseAttackRules rules = story.BaseAttack;
            int next = state.baseAttack.attacks;
            if (rules.Segments == null || next >= rules.Segments.Length)
            {
                return false;
            }
            return CampaignStory.GetSegments(state, story) >= rules.Segments[next] || (next == 0 && rules.FirstDay > 0 && state.day >= rules.FirstDay);
        }

        private static int CountAvailable(CampaignState state)
        {
            int count = 0;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                count += soldier.IsAvailable ? 1 : 0;
            }
            return count;
        }

        /// <summary>
        /// Fin de la défense de la base : attaque repoussée (le générateur peut être à réparer), ou base perdue. L'invasion recule dans
        /// CampaignStory.ApplyMission, comme après un sabotage.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story)
        {
            if (state == null || report == null || report.missionType != MissionType.BaseDefense)
            {
                return;
            }
            BaseAttackRules rules = story?.BaseAttack ?? new BaseAttackRules();
            state.baseAttack ??= new BaseAttackState();
            state.baseAttack.underAttack = false;
            state.baseAttack.hoursLeft = 0;
            int confidence = report.victory ? rules.VictoryConfidence : rules.LossEndsCampaign ? 0 : -rules.LossConfidence;
            if (report.baseGeneratorLost)
            {
                confidence -= rules.GeneratorConfidence;
                report.repairCost = rules.GeneratorRepairCost;
                state.budget -= rules.GeneratorRepairCost;
            }
            state.confidence = Math.Clamp(state.confidence + confidence, 0, 100);
            if (!report.victory && rules.LossEndsCampaign && !CampaignAlphaSite.TryEvacuate(state, story))
            {
                state.campaignLost = true;
                state.lossReason = CampaignLossReason.BaseLost;
            }
            if (report.victory)
            {
                state.baseAttack.replicators = false; // sinon, il faut encore savoir qui tient la base
            }
        }

        private static void AddNews(CampaignState state, StoryNewsType type, bool swarm)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = type, detail = swarm ? CampaignReplicators.SwarmDetail : string.Empty });
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news)
        {
            return news != null && (news.type == StoryNewsType.BaseWarning || news.type == StoryNewsType.BaseAttack);
        }

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.BaseAttack ? "ACTIVATION NON PROGRAMMÉE DE LA PORTE" : "ALERTE : LA BASE EST VISÉE";
        }

        public static string FormatNewsBody(StoryNews news, StoryRules story, CampaignState state = null)
        {
            BaseAttackRules rules = story?.BaseAttack ?? new BaseAttackRules();
            bool swarm = CampaignReplicators.IsSwarmNews(news); // étape 129
            if (news.type == StoryNewsType.BaseAttack)
            {
                return "Les chevrons s'enclenchent, et personne n'est attendu. L'iris s'est ouvert tout seul : l'ennemi utilise un code volé. "
                    + (swarm ? "Ce ne sont pas des pas qu'on entend derrière l'anneau, mais un cliquetis. <b>Les Réplicateurs arrivent.</b>\n\n"
                        + "Lances et zat'nik'tels sans effet : <b>il faut des balles et des grenades</b>.\n\n"
                        : "Les Jaffas de Montu arrivent.\n\n")
                    + "Choisissez les soldats qui défendront la base.\n\n"
                    + (rules.LossEndsCampaign && CampaignAlphaSite.IsBuilt(state) ? "Si tous les défenseurs tombent, le personnel se repliera sur le <b>Site Alpha</b>, et il faudra reprendre la base.\n"
                        : rules.LossEndsCampaign ? "<b>Si tous les défenseurs tombent, la base et la campagne sont perdues.</b>\n"
                        : "Si tous les défenseurs tombent, la confiance du gouvernement s'effondre.\n")
                    + $"Si le générateur de la base est détruit, sa réparation coûtera {CampaignRules.FormatBudget(rules.GeneratorRepairCost)}.";
            }
            string help = "Un <b>poste de sécurité</b> dans la base permet de connaître la date exacte, d'avoir deux gardes de plus et de fermer l'iris une fois.\n\n"
                + $"Gardez au moins {rules.MinSoldiers} soldats en bonne santé et équipés : les blessés ne pourront pas défendre la base.";
            if (swarm)
            {
                return CampaignReplicators.FormatBaseWarning() + help;
            }
            return "Nos alliés ont intercepté un ordre de Montu. Ses troupes se rassemblent devant une porte des étoiles, avec un émetteur volé "
                + "capable d'ouvrir notre iris. Cette fois, c'est la base qu'elles visent.\n\n"
                + "L'attaque est attendue <b>dans les dix prochains jours</b>, sans date précise. Elle ne commencera pas pendant qu'une équipe est dehors, "
                + "mais aucune expédition ne partira avant la fin de l'alerte.\n\n" + help;
        }

        /// <summary>Ligne de l'écran de la base : attaque attendue, ou en cours (vide sinon).</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return CampaignAlphaSite.IsBaseLost(state) ? "LA BASE EST TOMBÉE — le temps est arrêté, il faut la reprendre"
                : IsUnderAttack(state) ? "LA BASE EST ATTAQUÉE — le temps est arrêté"
                : !IsExpected(state) ? string.Empty
                : (IsSwarm(state) ? "Réplicateurs en route vers la base" : "Attaque de la base")
                    + (HasSecurityPost(state) ? $" dans {GetDaysLeft(state)} j (poste de sécurité)" : IsSwarm(state) ? string.Empty : " attendue") + " : gardez des soldats prêts";
        }

        /// <summary>Un poste de sécurité est construit (étape 72) : la date de l'attaque est connue.</summary>
        public static bool HasSecurityPost(CampaignState state)
        {
            List<BaseRoomRecord> rooms = state?.facility?.rooms;
            for (int i = 0; rooms != null && i < rooms.Count; i++)
            {
                if (rooms[i] != null && rooms[i].type == RoomType.SecurityPost)
                {
                    return true;
                }
            }
            return false;
        }

        private static int GetDaysLeft(CampaignState state)
        {
            return (state.baseAttack.hoursLeft + BaseConstruction.HoursPerDay - 1) / BaseConstruction.HoursPerDay;
        }

        /// <summary>Ligne du rapport de mission (vide pour les autres missions).</summary>
        public static string FormatReport(MissionReport report)
        {
            if (report == null || report.missionType != MissionType.BaseDefense)
            {
                return string.Empty;
            }
            if (!report.victory)
            {
                return "La base est tombée.";
            }
            return report.baseGeneratorLost
                ? $"Attaque de la base repoussée, mais le générateur est à réparer : −{CampaignRules.FormatBudget(report.repairCost)}"
                : "Attaque de la base repoussée, générateur intact.";
        }

        /// <summary>Texte de la fenêtre CAMPAGNE PERDUE quand la base est tombée.</summary>
        public static string FormatDefeat(CampaignState state)
        {
            return "La base est tombée. " + (IsSwarm(state) ? "Les Réplicateurs la démontent mur après mur, et chaque machine en fabrique d'autres. "
                    : "Les Jaffas tiennent la salle de la porte, et de nouvelles troupes en sortent toutes les heures. ")
                + $"La montagne est scellée, mais la Terre n'a plus de porte des étoiles pour se défendre.\n\n{StoryText.FormatStatistics(state)}";
        }
    }
}
