using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Objectifs du mois. Sauvegardé dans la partie : ne pas changer les numéros.</summary>
    public enum GoalType
    {
        None = 0,
        Victories = 1,
        CleanVictories = 2,
        Captures = 3,
        Worlds = 4,
        Research = 5,
        Kills = 6,
        Leaders = 7,
        Materials = 8
    }

    /// <summary>Ce que le gouvernement promet. Sauvegardé dans la partie : ne pas changer les numéros.</summary>
    public enum GoalReward
    {
        Money = 0,
        Materials = 1,
        Specialist = 2
    }

    /// <summary>Un objectif : ce qu'il faut faire, et combien de fois (CampaignSettings). « {0} » est remplacé par le nombre.</summary>
    [Serializable]
    public sealed class GoalProfile
    {
        public GoalType type;
        [Tooltip("« réussir {0} missions » : la suite de « Objectif du mois : ».")]
        public string text = string.Empty;
        [Min(1)] public int target = 2;
    }

    /// <summary>Règles de l'objectif du mois (étape 157).</summary>
    [Serializable]
    public sealed class GoalRules
    {
        [Tooltip("Décoché : le gouvernement ne demande rien.")]
        public bool enabled = true;
        [Tooltip("Prime en dollars.")]
        [Min(0)] public int money = 80000;
        [Tooltip("Prime en matériaux.")]
        [Min(0)] public int naquadah = 8;
        [Min(0)] public int trinium = 12;
        [Tooltip("Confiance gagnée, quelle que soit la prime.")]
        [Range(0, 20)] public int confidence = 3;
        public GoalProfile[] profiles = CreateDefaults();

        public GoalProfile Find(GoalType type)
        {
            return type == GoalType.None || profiles == null ? null : Array.Find(profiles, profile => profile != null && profile.type == type);
        }

        public static GoalProfile[] CreateDefaults()
        {
            return new[]
            {
                Create(GoalType.Victories, 3, "réussir {0} missions"),
                Create(GoalType.CleanVictories, 2, "réussir {0} missions sans perdre personne"),
                Create(GoalType.Captures, 1, "ramener {0} ennemi vivant"),
                Create(GoalType.Worlds, 2, "envoyer une équipe sur {0} mondes nouveaux"),
                Create(GoalType.Research, 2, "terminer {0} projets de recherche ou d'entraînement"),
                Create(GoalType.Kills, 15, "mettre {0} ennemis hors de combat"),
                Create(GoalType.Leaders, 2, "vaincre {0} chefs ennemis (officier, Goa'uld…)"),
                Create(GoalType.Materials, 15, "rapporter {0} naquadah ou trinium de mission")
            };
        }

        private static GoalProfile Create(GoalType type, int target, string text)
        {
            return new GoalProfile { type = type, target = target, text = text };
        }
    }

    /// <summary>Objectif du mois, sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class GoalState
    {
        /// <summary>Objectif en cours (None : aucun, ou pas encore donné).</summary>
        public GoalType type;
        public GoalReward reward;
        /// <summary>Nombre à atteindre, retenu quand l'objectif est donné.</summary>
        public int target;
        /// <summary>Ce qui est déjà fait, pour les objectifs comptés au retour de mission.</summary>
        public int progress;
        /// <summary>Projets terminés ou mondes visités quand l'objectif a été donné : seuls les suivants comptent.</summary>
        public int baseline;
        /// <summary>Atteint : la prime est versée, il n'y a plus rien à faire ce mois-ci.</summary>
        public bool reached;
        /// <summary>Mois en cours (0 : la campagne commence, ou sauvegarde d'avant l'étape 157).</summary>
        public int monthIndex;
        /// <summary>Objectifs donnés et atteints depuis le début, pour le bilan de la campagne.</summary>
        public int givenCount;
        public int reachedCount;
    }

    /// <summary>
    /// Objectif du mois (étape 157), logique pure testée. Comme les demandes du Conseil de XCOM : avec chaque bilan mensuel, le gouvernement
    /// demande une chose précise. La prime est versée dès que c'est fait ; ne pas y arriver ne coûte rien.
    /// </summary>
    public static class CampaignGoals
    {
        private const string Good = "#8CFF8C";
        private const string Gold = "#FFD75E";

        /// <summary>Ennemis qui comptent comme des chefs.</summary>
        private static readonly string[] LeaderKeys = { "officier", "goauld", "pretre", "ashrak", "montu", "mere", "cellule", "directeur" };
        private static readonly Random SharedRandom = new Random();

        /// <summary>Vrai si un objectif est en cours et pas encore atteint.</summary>
        public static bool IsRunning(CampaignState state) => state?.goal != null && state.goal.type != GoalType.None && !state.goal.reached;

        // ------------------------------------------------------------------
        // Le mois change
        // ------------------------------------------------------------------

        /// <summary>
        /// Appelé quand le temps passe, après le bilan mensuel : vérifie l'objectif en cours (une recherche a pu se terminer), puis, au
        /// changement de mois, le remplace et l'écrit dans le bilan.
        /// </summary>
        public static void Progress(CampaignState state, StoryRules story, Random random = null)
        {
            GoalRules rules = story?.Goals;
            if (state == null || rules == null || !rules.enabled || state.IsCampaignOver)
            {
                return;
            }
            GoalState goal = state.goal ??= new GoalState();
            int month = CampaignFunding.GetMonthIndex(state.CurrentDate);
            if (goal.monthIndex == 0)
            {
                goal.monthIndex = month; // le premier objectif vient avec le premier bilan
                return;
            }
            if (TryReach(state, story))
            {
                state.storyNews ??= new List<StoryNews>();
                state.storyNews.Add(new StoryNews { type = StoryNewsType.GoalReached, chapter = (int)goal.type, detail = FormatReward(goal.reward, rules) });
            }
            if (goal.monthIndex == month)
            {
                return;
            }
            goal.monthIndex = month;
            FundingReport report = state.pendingReports != null && state.pendingReports.Count > 0 ? state.pendingReports[state.pendingReports.Count - 1] : null;
            if (report != null && IsRunning(state))
            {
                report.missedGoal = $"{FormatText(goal, rules)} ({GetProgress(state)}/{goal.target})";
            }
            Give(state, story, random ?? SharedRandom);
            if (report != null && IsRunning(state))
            {
                report.newGoal = FormatText(goal, rules);
                report.newGoalReward = FormatReward(goal.reward, rules);
            }
        }

        /// <summary>Donne un nouvel objectif, possible et différent du précédent.</summary>
        internal static void Give(CampaignState state, StoryRules story, Random random)
        {
            GoalState goal = state.goal ??= new GoalState();
            var possible = new List<GoalProfile>();
            foreach (GoalProfile profile in story.Goals.profiles ?? Array.Empty<GoalProfile>())
            {
                if (profile != null && profile.type != GoalType.None && profile.type != goal.type && IsPossible(state, profile.type))
                {
                    possible.Add(profile);
                }
            }
            if (possible.Count == 0)
            {
                goal.type = GoalType.None;
                return;
            }
            Set(state, possible[random.Next(possible.Count)], DrawReward(state, story, random));
        }

        internal static void Set(CampaignState state, GoalProfile profile, GoalReward reward)
        {
            GoalState goal = state.goal ??= new GoalState();
            goal.type = profile.type;
            goal.target = Math.Max(1, profile.target);
            goal.reward = reward;
            goal.progress = 0;
            goal.reached = false;
            goal.givenCount++;
            goal.baseline = Count(state, profile.type);
        }

        /// <summary>Faux si la base n'a pas de quoi remplir cet objectif.</summary>
        private static bool IsPossible(CampaignState state, GoalType type)
        {
            switch (type)
            {
                case GoalType.Research: return HasRoom(state, RoomType.Laboratory);
                case GoalType.Worlds: return HasRoom(state, RoomType.Supercomputer);
                default: return true;
            }
        }

        private static bool HasRoom(CampaignState state, RoomType type)
        {
            return state.facility?.rooms != null && state.facility.rooms.Exists(room => room != null && room.type == type);
        }

        /// <summary>De l'argent une fois sur deux, sinon des matériaux, ou un spécialiste s'il reste de la place.</summary>
        private static GoalReward DrawReward(CampaignState state, StoryRules story, Random random)
        {
            int roll = random.Next(100);
            if (roll < 50)
            {
                return GoalReward.Money;
            }
            return roll < 80 || !CampaignStaff.HasPlace(state, story.Staff) ? GoalReward.Materials : GoalReward.Specialist;
        }

        // ------------------------------------------------------------------
        // Compter, et récompenser
        // ------------------------------------------------------------------

        /// <summary>
        /// Retour de mission, avant que le temps passe : elle compte dans le mois où elle a commencé. Le résultat est écrit dans le rapport.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story)
        {
            GoalRules rules = story?.Goals;
            if (report == null || rules == null || !rules.enabled || !IsRunning(state) || state.IsCampaignOver)
            {
                return;
            }
            GoalState goal = state.goal;
            int before = GetProgress(state);
            goal.progress += CountMission(report, goal.type);
            if (TryReach(state, story))
            {
                report.goalNews = $"<color={Good}><b>Objectif du mois atteint</b> : {FormatText(goal, rules)}\nPrime : {FormatReward(goal.reward, rules)}</color>";
                return;
            }
            int now = GetProgress(state);
            // Un monde nouveau était déjà compté : la visite est notée juste avant.
            if (now > before || (goal.type == GoalType.Worlds && IsFirstVisit(state, report.destination)))
            {
                report.goalNews = $"Objectif du mois : {FormatText(goal, rules)} ({now}/{goal.target})";
            }
        }

        private static bool IsFirstVisit(CampaignState state, string designation)
        {
            return !string.IsNullOrEmpty(designation) && state.addressVisits != null
                && state.addressVisits.Exists(visit => visit != null && visit.designation == designation && visit.visits == 1);
        }

        /// <summary>Ce qu'une mission apporte à cet objectif.</summary>
        private static int CountMission(MissionReport report, GoalType type)
        {
            switch (type)
            {
                case GoalType.Victories:
                    return report.victory ? 1 : 0;
                case GoalType.CleanVictories:
                    return report.victory && report.deadSoldierIds.Count == 0 && report.capturedSoldierIds.Count == 0 ? 1 : 0;
                case GoalType.Captures:
                    return report.capturedEnemies != null ? report.capturedEnemies.Count : 0;
                case GoalType.Kills:
                    int kills = 0;
                    foreach (SoldierMissionResult result in report.soldierResults)
                    {
                        kills += Math.Max(0, result.kills);
                    }
                    return kills;
                case GoalType.Leaders:
                    int leaders = 0;
                    foreach (string key in LeaderKeys)
                    {
                        leaders += DefeatedEnemy.Count(report.defeatedEnemies, key);
                    }
                    return leaders;
                case GoalType.Materials:
                    return report.naquadah + report.trinium + report.cacheNaquadah + report.cacheTrinium + report.lootNaquadah + report.lootTrinium + report.giftNaquadah + report.giftTrinium;
                default:
                    return 0;
            }
        }

        /// <summary>Total de la campagne, pour les objectifs qui se comptent aussi entre deux missions.</summary>
        private static int Count(CampaignState state, GoalType type)
        {
            switch (type)
            {
                case GoalType.Research:
                    int completed = 0;
                    foreach (ResearchProgress project in state.research ?? new List<ResearchProgress>())
                    {
                        completed += project != null && project.completed ? 1 : 0;
                    }
                    return completed;
                case GoalType.Worlds:
                    return state.addressVisits != null ? state.addressVisits.Count : 0;
                default:
                    return 0;
            }
        }

        /// <summary>Ce qui est fait ce mois-ci, sans dépasser le nombre demandé.</summary>
        public static int GetProgress(CampaignState state)
        {
            GoalState goal = state?.goal;
            return goal == null || goal.type == GoalType.None ? 0
                : Math.Clamp(goal.progress + Count(state, goal.type) - goal.baseline, 0, goal.target);
        }

        /// <summary>Verse la prime si l'objectif vient d'être atteint.</summary>
        private static bool TryReach(CampaignState state, StoryRules story)
        {
            if (!IsRunning(state) || GetProgress(state) < state.goal.target)
            {
                return false;
            }
            GoalRules rules = story.Goals;
            state.goal.reached = true;
            state.goal.reachedCount++;
            state.confidence = Math.Clamp(state.confidence + rules.confidence, 0, 100);
            if (state.goal.reward == GoalReward.Specialist && !CampaignStaff.Join(state, story.Staff))
            {
                state.goal.reward = GoalReward.Money; // la dernière place a été prise entre-temps
            }
            switch (state.goal.reward)
            {
                case GoalReward.Money:
                    state.budget += rules.money;
                    break;
                case GoalReward.Materials:
                    state.naquadah += rules.naquadah;
                    state.trinium += rules.trinium;
                    break;
            }
            return true;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        private static string FormatText(GoalState goal, GoalRules rules)
        {
            GoalProfile profile = rules.Find(goal.type);
            return profile == null ? string.Empty : string.Format(profile.text, goal.target);
        }

        /// <summary>« 80 000 $, confiance +3 ».</summary>
        public static string FormatReward(GoalReward reward, GoalRules rules)
        {
            string gift = reward == GoalReward.Materials ? CampaignMaterials.Format(rules.naquadah, rules.trinium)
                : reward == GoalReward.Specialist ? "un spécialiste civil" : CampaignRules.FormatBudget(rules.money);
            return rules.confidence > 0 ? $"{gift}, confiance +{rules.confidence}" : gift;
        }

        /// <summary>Lignes du bilan mensuel : l'objectif manqué, puis le nouveau (vide : aucun des deux).</summary>
        public static string FormatMonth(FundingReport report)
        {
            var lines = new List<string>(2);
            if (!string.IsNullOrEmpty(report?.missedGoal))
            {
                lines.Add($"<color=#B8B8B8>Objectif manqué, sans conséquence : {report.missedGoal}</color>");
            }
            if (!string.IsNullOrEmpty(report?.newGoal))
            {
                lines.Add($"<color={Gold}><b>Objectif du mois : {report.newGoal}</b>\nPrime dès que c'est fait : {report.newGoalReward}</color>");
            }
            return string.Join("\n", lines);
        }

        /// <summary>Ligne de la liste des chantiers ; vide s'il n'y a pas d'objectif.</summary>
        public static string FormatProgressLine(CampaignState state, StoryRules story)
        {
            if (story?.Goals == null || state?.goal == null || state.goal.type == GoalType.None)
            {
                return string.Empty;
            }
            string text = FormatText(state.goal, story.Goals);
            return state.goal.reached ? $"<color={Good}>Objectif du mois atteint : {text}</color>"
                : $"<color={Gold}>Objectif du mois : {text} ({GetProgress(state)}/{state.goal.target})</color>";
        }

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.GoalReached;

        public static string FormatNewsTitle() => "OBJECTIF DU MOIS ATTEINT";

        public static string FormatNewsBody(StoryNews news, StoryRules story)
        {
            GoalProfile profile = story?.Goals?.Find((GoalType)news.chapter);
            string text = profile != null ? string.Format(profile.text, profile.target) : string.Empty;
            return $"Le gouvernement avait demandé : <b>{text}</b>.\n\nC'est fait, et dans les temps. À Washington, ceux qui défendent le programme "
                + $"ont enfin un bon argument.\n\nPrime : <b>{news.detail}</b>";
        }
    }
}
