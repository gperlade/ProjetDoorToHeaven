using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Textes de l'histoire (étape 48), logique pure et testée : nouvelles, but en cours, invasion, fin de campagne.</summary>
    public static class StoryText
    {
        /// <summary>« CHAPITRE 2 — LE MÉTAL DES DIEUX ».</summary>
        public static string FormatTitle(int index, StoryChapterData chapter)
        {
            return chapter == null ? string.Empty : $"CHAPITRE {index + 1} — {chapter.Title.ToUpperInvariant()}";
        }

        public static string FormatNewsTitle(StoryNews news, StoryRules rules)
        {
            if (IsDistress(news))
            {
                return CampaignDistress.FormatNewsTitle(news); // étape 49
            }
            if (news.type == StoryNewsType.Support)
            {
                return CampaignSupport.FormatNewsTitle();
            }
            if (CampaignBaseAttack.IsNews(news))
            {
                return CampaignBaseAttack.FormatNewsTitle(news); // étape 56
            }
            if (CampaignAlphaSite.IsNews(news))
            {
                return CampaignAlphaSite.FormatNewsTitle(news); // étape 123
            }
            if (news.type == StoryNewsType.Trade)
            {
                return CampaignTrade.FormatNewsTitle(); // étape 58
            }
            if (CampaignExpedition.IsNews(news))
            {
                return CampaignExpedition.FormatNewsTitle(news); // étape 59
            }
            if (CampaignCaptivity.IsNews(news))
            {
                return CampaignCaptivity.FormatNewsTitle(news); // étape 63
            }
            if (CampaignDecisions.IsNews(news))
            {
                return CampaignDecisions.FormatNewsTitle(news, rules); // étape 65
            }
            if (CampaignOperations.IsNews(news))
            {
                return CampaignOperations.FormatNewsTitle(news); // étape 67
            }
            if (CampaignTrails.IsNews(news))
            {
                return CampaignTrails.FormatNewsTitle(news); // étape 74
            }
            if (CampaignInterrogation.IsNews(news))
            {
                return CampaignInterrogation.FormatNewsTitle(); // étape 80
            }
            if (CampaignShips.IsNews(news))
            {
                return CampaignShips.FormatNewsTitle(); // étape 84
            }
            if (CampaignAirspace.IsNews(news))
            {
                return CampaignAirspace.FormatNewsTitle(news); // étape 138
            }
            if (CampaignReplicators.IsNews(news))
            {
                return CampaignReplicators.FormatNewsTitle(news); // étape 85
            }
            if (CampaignAlliances.IsNews(news))
            {
                return CampaignAlliances.FormatNewsTitle(news); // étape 83
            }
            if (CampaignAshrak.IsNews(news))
            {
                return CampaignAshrak.FormatNewsTitle(); // étape 89
            }
            if (CampaignAncients.IsNews(news))
            {
                return CampaignAncients.FormatNewsTitle(); // étape 91
            }
            if (CampaignInsights.IsNews(news))
            {
                return CampaignInsights.FormatNewsTitle(news); // étape 107
            }
            if (CampaignStaff.IsNews(news))
            {
                return CampaignStaff.FormatNewsTitle(); // étape 108
            }
            if (CampaignSarcophagus.IsNews(news))
            {
                return CampaignSarcophagus.FormatNewsTitle(); // étape 115
            }
            if (CampaignMedals.IsNews(news))
            {
                return CampaignMedals.FormatNewsTitle(); // étape 144
            }
            if (CampaignTrust.IsNews(news))
            {
                return CampaignTrust.FormatNewsTitle(news); // étape 145
            }
            if (CampaignOutpost.IsNews(news))
            {
                return CampaignOutpost.FormatNewsTitle(news); // étape 147
            }
            if (CampaignGoals.IsNews(news))
            {
                return CampaignGoals.FormatNewsTitle(); // étape 157
            }
            if (CampaignPrometheus.IsNews(news))
            {
                return CampaignPrometheus.FormatNewsTitle(news); // étape 164
            }
            if (CampaignFinale.IsNews(news))
            {
                return CampaignFinale.FormatNewsTitle(); // étape 165
            }
            return news.type == StoryNewsType.FleetReady ? "LA FLOTTE D'INVASION EST PRÊTE" : FormatTitle(news.chapter, GetChapter(news, rules));
        }

        private static bool IsDistress(StoryNews news)
        {
            return news.type == StoryNewsType.DistressCall || news.type == StoryNewsType.DistressLost;
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules rules)
        {
            if (IsDistress(news))
            {
                return CampaignDistress.FormatNewsBody(news, state, rules);
            }
            if (news.type == StoryNewsType.Support)
            {
                return CampaignSupport.FormatNewsBody(news, rules);
            }
            if (CampaignBaseAttack.IsNews(news))
            {
                return CampaignBaseAttack.FormatNewsBody(news, rules, state);
            }
            if (CampaignAlphaSite.IsNews(news))
            {
                return CampaignAlphaSite.FormatNewsBody(news, state);
            }
            if (news.type == StoryNewsType.Trade)
            {
                return CampaignTrade.FormatNewsBody();
            }
            if (CampaignExpedition.IsNews(news))
            {
                return CampaignExpedition.FormatNewsBody(news, state, rules);
            }
            if (CampaignCaptivity.IsNews(news))
            {
                return CampaignCaptivity.FormatNewsBody(news, state, rules);
            }
            if (CampaignDecisions.IsNews(news))
            {
                return CampaignDecisions.FormatNewsBody(news, state, rules);
            }
            if (CampaignOperations.IsNews(news))
            {
                return CampaignOperations.FormatNewsBody(news, state, rules);
            }
            if (CampaignTrails.IsNews(news))
            {
                return CampaignTrails.FormatNewsBody(news, state, rules);
            }
            if (CampaignMedals.IsNews(news))
            {
                return CampaignMedals.FormatNewsBody(news, state);
            }
            if (CampaignTrust.IsNews(news))
            {
                return CampaignTrust.FormatNewsBody(news, state, rules);
            }
            if (CampaignOutpost.IsNews(news))
            {
                return CampaignOutpost.FormatNewsBody(news, state, rules);
            }
            if (CampaignGoals.IsNews(news))
            {
                return CampaignGoals.FormatNewsBody(news, rules);
            }
            if (CampaignInterrogation.IsNews(news))
            {
                return CampaignInterrogation.FormatNewsBody(news);
            }
            if (CampaignShips.IsNews(news))
            {
                return CampaignShips.FormatNewsBody(news, state, rules);
            }
            if (CampaignAirspace.IsNews(news))
            {
                return CampaignAirspace.FormatNewsBody(news, state, rules);
            }
            if (CampaignReplicators.IsNews(news))
            {
                return CampaignReplicators.FormatNewsBody(news, state, rules);
            }
            if (CampaignAlliances.IsNews(news))
            {
                return CampaignAlliances.FormatNewsBody(news);
            }
            if (CampaignAshrak.IsNews(news))
            {
                return CampaignAshrak.FormatNewsBody(news);
            }
            if (CampaignAncients.IsNews(news))
            {
                return CampaignAncients.FormatNewsBody(news, rules);
            }
            if (CampaignInsights.IsNews(news))
            {
                return CampaignInsights.FormatNewsBody(news);
            }
            if (CampaignStaff.IsNews(news))
            {
                return CampaignStaff.FormatNewsBody(state); // étape 108
            }
            if (CampaignSarcophagus.IsNews(news))
            {
                return CampaignSarcophagus.FormatNewsBody(rules?.Sarcophagus); // étape 115
            }
            if (CampaignPrometheus.IsNews(news))
            {
                return CampaignPrometheus.FormatNewsBody(news, state, rules); // étape 164
            }
            if (CampaignFinale.IsNews(news))
            {
                return CampaignFinale.FormatNewsBody(state, rules); // étape 165
            }
            if (news.type == StoryNewsType.FleetReady)
            {
                return "Les vaisseaux de l'ennemi sont terminés. Il ne leur reste qu'à embarquer leurs troupes : ils partiront pour la Terre dans "
                    + $"<b>{FormatCountdown(state)}</b>.\n\n"
                    + "Pour les arrêter, faites reculer leurs préparatifs avant cette date : accomplissez l'objectif en cours, "
                    + "ou réussissez une mission de sabotage.\n\n"
                    + (CampaignPrometheus.IsArmed(state) ? "Si la flotte part, le Prométhée ira à sa rencontre. Il peut la repousser une fois." : "Si la flotte part, la campagne est perdue.");
            }
            StoryChapterData chapter = GetChapter(news, rules);
            return chapter == null ? string.Empty : $"{chapter.Briefing}\n\n<b>Objectif :</b> {chapter.Goal}";
        }

        private static StoryChapterData GetChapter(StoryNews news, StoryRules rules)
        {
            return rules != null && news.chapter >= 0 && news.chapter < rules.Chapters.Count ? rules.Chapters[news.chapter] : null;
        }

        /// <summary>But du chapitre en cours : « Objectif : … ».</summary>
        public static string FormatGoal(CampaignState state, StoryRules rules)
        {
            StoryChapterData chapter = CampaignStory.GetCurrent(state, rules);
            return chapter != null ? "Objectif : " + chapter.Goal : string.Empty;
        }

        /// <summary>« INVASION DE LA TERRE », ou « LA FLOTTE PART DANS 12 j 4 h ».</summary>
        public static string FormatInvasionTitle(CampaignState state)
        {
            return state != null && state.invasionCountdown > 0 ? $"LA FLOTTE PART DANS {FormatCountdown(state)}" : "PRÉPARATIFS DE L'INVASION";
        }

        /// <summary>« Préparatifs de l'invasion : 3 / 12 », ou le délai avant le départ.</summary>
        public static string FormatInvasion(CampaignState state, StoryRules rules)
        {
            return state != null && state.invasionCountdown > 0
                ? $"La flotte part dans {FormatCountdown(state)}"
                : $"Préparatifs de l'invasion : {CampaignStory.GetSegments(state, rules)} / {rules.SegmentCount}";
        }

        private static string FormatCountdown(CampaignState state)
        {
            return CampaignMedical.FormatDuration(state.invasionCountdown);
        }

        /// <summary>Lignes du rapport de mission : chapitre accompli, invasion retardée (vide si rien n'a changé).</summary>
        public static string FormatReport(MissionReport report)
        {
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(report?.storyChapter))
            {
                lines.Add($"<b>Mission de l'histoire accomplie : « {report.storyChapter} »</b>");
            }
            if (report != null && report.invasionReduced > 0)
            {
                lines.Add($"Préparatifs de l'invasion : −{report.invasionReduced}{(report.fleetDelayed ? " — la flotte ne part plus" : string.Empty)}");
            }
            return string.Join("\n", lines);
        }

        /// <summary>Texte de la fenêtre CAMPAGNE GAGNÉE : la fin de l'histoire et le bilan de la campagne.</summary>
        public static string FormatVictory(CampaignState state, StoryRules rules)
        {
            return $"{(rules != null ? rules.Epilogue : string.Empty)}\n\n{FormatStatistics(state)}".TrimStart('\n');
        }

        /// <summary>Texte de la fenêtre CAMPAGNE PERDUE quand la flotte est partie.</summary>
        public static string FormatInvasionDefeat(CampaignState state)
        {
            return "La flotte est partie. Ses vaisseaux ont franchi l'orbite de la Lune en quelques heures, et la porte des étoiles est "
                + $"tombée aux mains des Jaffas. Il n'y a plus personne pour répondre aux appels de la base.\n\n{FormatStatistics(state)}";
        }

        /// <summary>Noms écrits dans la fenêtre de fin ; au-delà, seulement leur nombre (le mémorial est dans BILAN COMPLET, étape 111).</summary>
        private const int MaxFallenNames = 6;

        /// <summary>Résumé de la campagne : durée, missions, ennemis éliminés, morts au combat.</summary>
        public static string FormatStatistics(CampaignState state)
        {
            var fallen = new List<string>();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (!soldier.IsAlive)
                {
                    fallen.Add(soldier.name);
                }
            }
            var builder = new StringBuilder();
            builder.Append($"Durée de la campagne : {state.day} jour{(state.day > 1 ? "s" : string.Empty)}");
            builder.Append($"\nMissions réussies : {state.missionsWon} — échouées : {state.missionsLost}");
            builder.Append($"\nEnnemis éliminés : {CampaignEpilogue.CountKills(state)}");
            builder.Append($"\nSoldats en vie : {state.LivingSoldierCount}");
            builder.Append(fallen.Count == 0 ? "\nAucun mort au combat"
                : fallen.Count > MaxFallenNames ? $"\nMorts au combat : {fallen.Count}"
                : $"\nMorts au combat ({fallen.Count}) : {string.Join(", ", fallen)}");
            return builder.ToString();
        }
    }
}
