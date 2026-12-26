using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Idées du laboratoire (étape 107), telles qu'elles sont sauvegardées. Un identifiant vide : aucune.</summary>
    [Serializable]
    public sealed class InsightState
    {
        /// <summary>Projet inspiré : lancé à temps, la moitié du travail est déjà faite.</summary>
        public string inspiredId = string.Empty;
        public int inspiredHours;
        /// <summary>Percée proposée : une petite recherche qui disparaît si elle n'est pas lancée à temps.</summary>
        public string breakthroughId = string.Empty;
        public int breakthroughHours;
    }

    /// <summary>Réglages des idées du laboratoire (CampaignSettings).</summary>
    public sealed class InsightRules
    {
        /// <summary>Chances sur 100, à la fin d'une recherche, qu'elle donne une percée ; sinon, une inspiration.</summary>
        public int BreakthroughChance = 35;
        public int InspirationChance = 40;
        /// <summary>Jours pour en profiter.</summary>
        public int Days = 10;
    }

    /// <summary>
    /// Percées et inspirations (étape 107, comme dans XCOM 2 : La Guerre des élus), logique pure et testable. La fin d'une recherche au
    /// laboratoire peut ouvrir une percée (un petit bonus définitif) ou en faire avancer une autre de moitié ; il faut s'y mettre vite.
    /// Le tirage dépend de la partie, pas du hasard de l'instant : recharger une sauvegarde donne la même idée.
    /// </summary>
    public static class CampaignInsights
    {
        public static InsightState Ensure(CampaignState state) => state.insights ??= new InsightState();

        /// <summary>Percée proposée en ce moment, pas encore lancée (null : aucune).</summary>
        public static ResearchData GetBreakthrough(CampaignState state, TechnologyRules rules)
        {
            return state != null && Ensure(state).breakthroughHours > 0 ? rules?.Find(state.insights.breakthroughId) : null;
        }

        public static bool IsInspired(CampaignState state, ResearchData project)
        {
            return state != null && project != null && Ensure(state).inspiredHours > 0 && state.insights.inspiredId == project.Id;
        }

        /// <summary>Une percée n'existe que pendant qu'elle est proposée, ou une fois lancée.</summary>
        public static bool IsHidden(CampaignState state, ResearchData project)
        {
            return project.IsBreakthrough && !CampaignResearch.IsPaid(state, project)
                && !(Ensure(state).breakthroughHours > 0 && state.insights.breakthroughId == project.Id);
        }

        /// <summary>Travail déjà fait au lancement de ce projet ; l'idée est alors utilisée.</summary>
        public static int UseOnStart(CampaignState state, ResearchData project)
        {
            int points = 0;
            if (IsInspired(state, project))
            {
                points = CampaignResearch.GetRequiredPoints(project) / 2;
                state.insights.inspiredId = string.Empty;
                state.insights.inspiredHours = 0;
            }
            if (Ensure(state).breakthroughId == project.Id)
            {
                state.insights.breakthroughId = string.Empty;
                state.insights.breakthroughHours = 0;
            }
            return points;
        }

        public static void Progress(CampaignState state, int hours)
        {
            if (state == null || hours <= 0)
            {
                return;
            }
            InsightState insights = Ensure(state);
            insights.inspiredHours = Math.Max(0, insights.inspiredHours - hours);
            insights.breakthroughHours = Math.Max(0, insights.breakthroughHours - hours);
        }

        /// <summary>
        /// Une recherche vient de se terminer : elle peut donner une idée. Jamais la première de la partie, ni une percée (pas de réaction en
        /// chaîne) ; jamais deux idées du même genre à la fois.
        /// </summary>
        public static void OnCompleted(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            InsightRules insightRules = rules?.Insights;
            if (state == null || project == null || insightRules == null || project.Branch != ResearchBranch.Laboratory || project.IsBreakthrough
                || CountCompleted(state, rules) < 2)
            {
                return;
            }
            var random = new Random(GetSeed(state, project));
            int roll = random.Next(100);
            if (roll < insightRules.BreakthroughChance)
            {
                if (TryOffer(state, rules, random, true))
                {
                    return;
                }
                roll = insightRules.BreakthroughChance; // plus de percée à trouver : une inspiration à la place
            }
            if (roll < insightRules.BreakthroughChance + insightRules.InspirationChance)
            {
                TryOffer(state, rules, random, false);
            }
        }

        internal static bool TryOffer(CampaignState state, TechnologyRules rules, Random random, bool breakthrough)
        {
            InsightState insights = Ensure(state);
            if ((breakthrough ? insights.breakthroughHours : insights.inspiredHours) > 0)
            {
                return false;
            }
            var choices = new List<ResearchData>();
            foreach (ResearchData candidate in rules.Projects)
            {
                if (candidate.Branch == ResearchBranch.Laboratory && candidate.IsBreakthrough == breakthrough && !CampaignResearch.IsPaid(state, candidate)
                    && state.storyChapter >= candidate.RequiredChapters && CampaignResearch.HasPrerequisites(state, candidate)
                    && CampaignResearch.HasDefeated(state, candidate.RequiredEnemy))
                {
                    choices.Add(candidate);
                }
            }
            if (choices.Count == 0)
            {
                return false;
            }
            ResearchData chosen = choices[random.Next(choices.Count)];
            int hours = Math.Max(1, rules.Insights.Days) * BaseConstruction.HoursPerDay;
            if (breakthrough)
            {
                insights.breakthroughId = chosen.Id;
                insights.breakthroughHours = hours;
            }
            else
            {
                insights.inspiredId = chosen.Id;
                insights.inspiredHours = hours;
            }
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews
            {
                type = breakthrough ? StoryNewsType.Breakthrough : StoryNewsType.Inspiration,
                chapter = rules.Insights.Days,
                detail = breakthrough ? $"{chosen.DisplayName}\n{ResearchText.FormatEffects(chosen, rules)}" : chosen.DisplayName
            });
            return true;
        }

        private static int CountCompleted(CampaignState state, TechnologyRules rules)
        {
            int count = 0;
            foreach (ResearchData project in rules.Projects)
            {
                count += project.Branch == ResearchBranch.Laboratory && CampaignResearch.IsCompleted(state, project) ? 1 : 0;
            }
            return count;
        }

        private static int GetSeed(CampaignState state, ResearchData project)
        {
            int seed = unchecked(state.day * 397 + state.missionsWon * 31 + state.missionsLost * 17 + state.soldiers.Count);
            foreach (char letter in project.Id)
            {
                seed = unchecked(seed * 31 + letter);
            }
            return seed & int.MaxValue;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Breakthrough || news.type == StoryNewsType.Inspiration;

        public static string FormatNewsTitle(StoryNews news) => news.type == StoryNewsType.Breakthrough ? "PERCÉE SCIENTIFIQUE" : "INSPIRATION AU LABORATOIRE";

        public static string FormatNewsBody(StoryNews news)
        {
            string[] parts = news.detail.Split(new[] { '\n' }, 2);
            if (news.type == StoryNewsType.Inspiration)
            {
                return "La dernière recherche a donné une idée à nos Scientifiques pour la suivante.\n\n"
                    + $"<b>{parts[0]}</b> demandera <b>deux fois moins de temps</b>, si elle est lancée dans les <b>{news.chapter} jours</b>.";
            }
            return "Un résultat inattendu ouvre une piste que personne ne cherchait.\n\n"
                + $"<b>{parts[0]}</b>\n{(parts.Length > 1 ? parts[1] : string.Empty)}\n\n"
                + $"Cette petite recherche est proposée au laboratoire pendant <b>{news.chapter} jours</b>. Passé ce délai, l'idée est perdue. "
                + "Le projet en cours, mis de côté, garde son avancement.";
        }

        /// <summary>Ce que la liste des projets dit en plus : « PERCÉE, encore 6 j », « INSPIRATION, encore 6 j » (vide : rien).</summary>
        public static string FormatMark(CampaignState state, ResearchData project)
        {
            if (state == null || project == null || CampaignResearch.IsPaid(state, project))
            {
                return string.Empty;
            }
            if (project.IsBreakthrough)
            {
                return $"PERCÉE, encore {CampaignMedical.FormatDuration(Ensure(state).breakthroughHours)}";
            }
            return IsInspired(state, project) ? $"INSPIRATION, encore {CampaignMedical.FormatDuration(state.insights.inspiredHours)}" : string.Empty;
        }
    }
}
