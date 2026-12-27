using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Site Alpha (étape 123), sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class AlphaSiteState
    {
        /// <summary>Le site est prêt à accueillir le personnel de la base.</summary>
        public bool built;

        /// <summary>Heures avant la fin des travaux (0 : pas commencés, ou finis).</summary>
        public int hoursLeft;

        /// <summary>La base est tombée : le personnel est sur le Site Alpha, et la seule mission possible est de reprendre la base.</summary>
        public bool baseLost;
    }

    /// <summary>Réglages du Site Alpha (étape 123), dans CampaignSettings.</summary>
    [Serializable]
    public sealed class AlphaSiteRules
    {
        [Tooltip("Décoché : pas de Site Alpha. Si la base tombe, la campagne est perdue.")]
        public bool enabled = true;
        [Min(0)] public long cost = 120000;
        [Min(0)] public int naquadah = 4;
        [Min(0)] public int trinium = 8;
        [Tooltip("Durée des travaux, en jours.")]
        [Range(1, 60)] public int days = 10;
        [Tooltip("La base est tombée : des volontaires du Site Alpha complètent l'effectif jusqu'à ce nombre de soldats disponibles.")]
        [Range(1, 6)] public int garrison = 4;
        [Tooltip("Confiance du gouvernement perdue quand la base tombe.")]
        [Range(0, 50)] public int lossConfidence = 15;
        [Tooltip("Base reprise : confiance gagnée en plus de celle de la victoire, et prix des réparations.")]
        [Range(0, 50)] public int victoryConfidence = 5;
        [Min(0)] public long repairCost = 150000;
        [Tooltip("L'ennemi a subi des pertes en prenant la base : niveaux de menace en moins pour le combat.")]
        [Range(0, 5)] public int threatReduction = 2;

        /// <summary>Recrutement (volontaires) ; donné par CampaignSettings.</summary>
        [NonSerialized] public RecruitmentRules Recruitment;
    }

    /// <summary>Raison pour laquelle le site ne peut pas être fondé.</summary>
    public enum AlphaSiteCheck
    {
        Ok = 0,
        Closed = 1,
        Built = 2,
        InProgress = 3,
        NotEnoughBudget = 4,
        NotEnoughMaterials = 5,
        BaseUnderAttack = 6
    }

    /// <summary>La base occupée, « destination » de la mission de reconquête : l'équipe arrive par la porte, depuis le Site Alpha.</summary>
    public sealed class BaseRecaptureDestination : IGateDestination
    {
        public string Designation => BaseDefenseDestination.BaseDesignation;
        public string Description => "Notre base, aux mains de l'ennemi. L'équipe revient par la porte, depuis le Site Alpha.";
        public int[] Address => Array.Empty<int>();
        public string SceneName => string.Empty;
    }

    /// <summary>
    /// Site Alpha (étape 123), logique pure et testable : une base de repli sur un monde inoccupé, comme dans l'univers de Stargate. Sans lui,
    /// la chute de la base termine la campagne. Avec lui, le personnel est évacué, le temps s'arrête, et le joueur peut reprendre la base avec
    /// les soldats qui lui restent. La campagne n'est perdue que s'il n'y a plus personne pour essayer.
    /// </summary>
    public static class CampaignAlphaSite
    {
        private static readonly Random SharedRandom = new Random();

        /// <summary>Destination de la mission de reconquête.</summary>
        public static readonly IGateDestination Destination = new BaseRecaptureDestination();

        public static bool IsBuilt(CampaignState state) => state?.alphaSite != null && state.alphaSite.built;

        public static bool IsBaseLost(CampaignState state) => state?.alphaSite != null && state.alphaSite.baseLost && !state.IsCampaignOver;

        // ------------------------------------------------------------------
        // Fondation
        // ------------------------------------------------------------------

        public static AlphaSiteCheck Check(CampaignState state, AlphaSiteRules rules)
        {
            if (state == null || rules == null || !rules.enabled || state.IsCampaignOver || !CampaignExpedition.IsOpen(state))
            {
                return AlphaSiteCheck.Closed;
            }
            if (IsBuilt(state))
            {
                return AlphaSiteCheck.Built;
            }
            if (state.alphaSite != null && state.alphaSite.hoursLeft > 0)
            {
                return AlphaSiteCheck.InProgress;
            }
            if (CampaignBaseAttack.IsUnderAttack(state))
            {
                return AlphaSiteCheck.BaseUnderAttack;
            }
            return state.budget < rules.cost ? AlphaSiteCheck.NotEnoughBudget
                : state.naquadah < rules.naquadah || state.trinium < rules.trinium ? AlphaSiteCheck.NotEnoughMaterials : AlphaSiteCheck.Ok;
        }

        /// <summary>Paie et commence les travaux.</summary>
        public static AlphaSiteCheck TryFound(CampaignState state, AlphaSiteRules rules)
        {
            AlphaSiteCheck check = Check(state, rules);
            if (check != AlphaSiteCheck.Ok)
            {
                return check;
            }
            state.budget -= rules.cost;
            state.naquadah -= rules.naquadah;
            state.trinium -= rules.trinium;
            state.alphaSite ??= new AlphaSiteState();
            state.alphaSite.hoursLeft = Math.Max(1, rules.days * BaseConstruction.HoursPerDay);
            return check;
        }

        public static void Progress(CampaignState state, int hours)
        {
            if (state?.alphaSite == null || hours <= 0 || state.alphaSite.hoursLeft <= 0)
            {
                return;
            }
            state.alphaSite.hoursLeft = Math.Max(0, state.alphaSite.hoursLeft - hours);
            if (state.alphaSite.hoursLeft == 0)
            {
                state.alphaSite.built = true;
                AddNews(state, StoryNewsType.AlphaSite);
            }
        }

        // ------------------------------------------------------------------
        // La base tombe, puis elle est reprise
        // ------------------------------------------------------------------

        /// <summary>
        /// La défense de la base a échoué : avec un Site Alpha, tout le monde s'y replie et la campagne continue. Retourne false sans lui.
        /// </summary>
        public static bool TryEvacuate(CampaignState state, StoryRules story, Random random = null)
        {
            AlphaSiteRules rules = story?.AlphaSite;
            if (rules == null || !rules.enabled || !IsBuilt(state))
            {
                return false;
            }
            state.alphaSite.baseLost = true;
            state.baseAttack.underAttack = true; // le temps reste arrêté : une seule chose à faire, y retourner
            state.confidence = Math.Clamp(state.confidence - rules.lossConfidence, 0, 100);
            for (int i = CountAvailable(state); i < rules.garrison && rules.Recruitment != null; i++)
            {
                CampaignRecruitment.JoinNow(state, CampaignRecruitment.DrawCandidate(state, rules.Recruitment, random ?? SharedRandom),
                    story.Expedition?.VolunteerRank != null ? story.Expedition.VolunteerRank(state) : 0);
            }
            AddNews(state, StoryNewsType.BaseFallen, CampaignBaseAttack.IsSwarm(state));
            return true;
        }

        /// <summary>
        /// Fin de la reconquête. Victoire : la base est à nous, elle est à réparer. Échec : on peut recommencer tant qu'il reste un soldat
        /// disponible ; sinon la campagne est perdue.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story)
        {
            if (state == null || report == null || report.missionType != MissionType.Recapture || !IsBaseLost(state))
            {
                return;
            }
            AlphaSiteRules rules = story?.AlphaSite ?? new AlphaSiteRules();
            if (report.victory)
            {
                state.alphaSite.baseLost = false;
                state.baseAttack.underAttack = false;
                state.baseAttack.replicators = false;
                state.baseAttack.hoursLeft = 0;
                state.confidence = Math.Clamp(state.confidence + rules.victoryConfidence, 0, 100);
                report.repairCost = rules.repairCost;
                state.budget -= rules.repairCost;
            }
            else if (CountAvailable(state) == 0)
            {
                state.alphaSite.baseLost = false;
                state.baseAttack.underAttack = false;
                state.campaignLost = true;
                state.lossReason = CampaignLossReason.BaseLost;
            }
        }

        /// <summary>Ennemis moins nombreux que pour une mission de ce moment de la campagne.</summary>
        public static void PreparePlan(MissionPlan plan, StoryRules story)
        {
            if (plan != null && plan.type == MissionType.Recapture)
            {
                plan.threatLevel = EnemyForceRules.ClampLevel(plan.threatLevel - (story?.AlphaSite ?? new AlphaSiteRules()).threatReduction);
            }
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

        private static void AddNews(CampaignState state, StoryNewsType type, bool swarm = false)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = type, detail = swarm ? CampaignReplicators.SwarmDetail : string.Empty });
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news != null && (news.type == StoryNewsType.AlphaSite || news.type == StoryNewsType.BaseFallen);

        public static string FormatNewsTitle(StoryNews news) => news.type == StoryNewsType.BaseFallen ? "LA BASE EST TOMBÉE" : "LE SITE ALPHA EST PRÊT";

        public static string FormatNewsBody(StoryNews news, CampaignState state)
        {
            if (news.type != StoryNewsType.BaseFallen)
            {
                return "Des abris, un générateur, des vivres pour deux mois, et une porte des étoiles dont l'ennemi ne connaît pas l'adresse.\n\n"
                    + "Si la base tombe, le personnel s'y repliera et la campagne continuera : <b>il faudra alors reprendre la base</b> "
                    + "avec les soldats qui restent.";
            }
            return "Le dernier code envoyé par la salle de contrôle a été celui de l'évacuation. Le personnel est en sécurité sur le Site Alpha, "
                + (CampaignReplicators.IsSwarmNews(news) ? "mais les Réplicateurs démontent la base, et la porte de la Terre y passera aussi.\n\n"
                    : "mais les Jaffas tiennent la base, et la porte de la Terre avec elle.\n\n")
                + "Ils ont perdu beaucoup des leurs et n'attendent personne. <b>C'est maintenant qu'il faut la reprendre.</b> Le temps est arrêté "
                + $"jusqu'à l'assaut. Soldats disponibles, volontaires du site compris : <b>{CountAvailable(state)}</b>. "
                + $"{Objectives.BaseDefenseRules.GuardCount} gardes de la base viendront avec l'équipe.\n\n"
                + "Une équipe repoussée pourra recommencer, tant qu'il reste quelqu'un pour y aller.";
        }

        /// <summary>« Site Alpha : prêt dans 4 j », ou vide.</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return state?.alphaSite == null || state.alphaSite.hoursLeft <= 0 ? string.Empty
                : $"Site Alpha : prêt dans {CampaignMedical.FormatDuration(state.alphaSite.hoursLeft)}";
        }

        public static string FormatCost(AlphaSiteRules rules)
        {
            return $"{CampaignRules.FormatBudget(rules.cost)}"
                + (rules.naquadah > 0 ? $", {rules.naquadah} naquadah" : string.Empty) + (rules.trinium > 0 ? $", {rules.trinium} trinium" : string.Empty);
        }

        /// <summary>Ligne de la liste des expéditions.</summary>
        public static string FormatOffer(CampaignState state, AlphaSiteRules rules)
        {
            return "<b>Site Alpha</b>\n" + (IsBuilt(state) ? "Prêt à accueillir le personnel"
                : state.alphaSite != null && state.alphaSite.hoursLeft > 0 ? $"En travaux — {CampaignMedical.FormatDuration(state.alphaSite.hoursLeft)}"
                : $"Base de repli — {rules.days} jours — {FormatCost(rules)}");
        }

        /// <summary>Fiche du site, dans la fenêtre des expéditions.</summary>
        public static string FormatDetails(CampaignState state, AlphaSiteRules rules)
        {
            return "Un monde sans habitants, loin des routes des Goa'uld. De quoi installer une base de repli, si la nôtre tombait un jour.\n\n"
                + "<b>Sans lui</b>, la chute de la base termine la campagne.\n"
                + "<b>Avec lui</b>, le personnel est évacué, et une mission permet de reprendre la base avec les soldats qui restent et deux gardes.\n\n"
                + (IsBuilt(state) ? "<color=#8CFF8C>Le site est prêt.</color>"
                    : state.alphaSite != null && state.alphaSite.hoursLeft > 0 ? $"<b>Travaux :</b> encore {CampaignMedical.FormatDuration(state.alphaSite.hoursLeft)}"
                    : $"<b>Durée :</b> {rules.days} jours, sans envoyer de soldats\n<b>Coût :</b> {FormatCost(rules)}");
        }

        public static string FormatCheck(AlphaSiteCheck check)
        {
            switch (check)
            {
                case AlphaSiteCheck.NotEnoughBudget: return "Budget insuffisant.";
                case AlphaSiteCheck.NotEnoughMaterials: return "Il manque des matériaux.";
                case AlphaSiteCheck.BaseUnderAttack: return "La base est attaquée.";
                case AlphaSiteCheck.InProgress: return "Les travaux sont en cours.";
                default: return string.Empty;
            }
        }

        /// <summary>Ligne du rapport de mission (vide pour les autres missions).</summary>
        public static string FormatReport(MissionReport report)
        {
            return report == null || report.missionType != MissionType.Recapture ? string.Empty
                : report.victory ? $"La base est reprise. Réparations : −{CampaignRules.FormatBudget(report.repairCost)}" : report.infested ? "La base est toujours perdue." : "Les Jaffas tiennent toujours la base.";
        }
    }
}
