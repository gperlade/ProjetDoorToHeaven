using System;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages du répit après un désastre (étape 88), créés par CampaignSettings.StoryRules.</summary>
    public sealed class RespiteRules
    {
        /// <summary>Part de l'équipe perdue, en %, à partir de laquelle une défaite est un désastre.</summary>
        public int LossPercent { get; }
        /// <summary>Niveaux de menace en moins à chaque désastre, et au plus (selon la difficulté ; 0 : jamais de répit).</summary>
        public int LevelsPerDisaster { get; }
        public int MaxLevels { get; }
        /// <summary>Durée du répit ; un nouveau désastre la fait repartir de zéro.</summary>
        public int Hours { get; }

        public RespiteRules(int lossPercent = 50, int levelsPerDisaster = 2, int maxLevels = 4, int days = 30)
        {
            LossPercent = Math.Max(1, lossPercent);
            MaxLevels = Math.Max(0, maxLevels);
            LevelsPerDisaster = Math.Min(MaxLevels, Math.Max(0, levelsPerDisaster));
            Hours = Math.Max(0, days) * BaseConstruction.HoursPerDay;
        }
    }

    /// <summary>
    /// Répit après un désastre (étape 88), logique pure testée. Quand une équipe est anéantie, l'ennemi nous croit vaincus et envoie ses
    /// meilleures troupes ailleurs : les missions sont moins dures pendant un mois, le temps de former d'autres soldats. L'invasion, elle,
    /// ne ralentit pas : attendre ne sauve personne.
    /// </summary>
    public static class CampaignRespite
    {
        /// <summary>Équipe trop petite pour qu'une perte soit un désastre aux yeux de l'ennemi.</summary>
        private const int MinSquad = 3;

        /// <summary>Menace des missions : celle de la campagne, moins le répit en cours.</summary>
        public static int GetMissionLevel(CampaignState state, CampaignSettings settings)
        {
            int level = CampaignThreat.GetLevel(state, settings);
            return state == null ? level : EnemyForceRules.ClampLevel(level - Math.Max(0, state.respiteLevels));
        }

        public static bool IsDisaster(MissionReport report, RespiteRules rules)
        {
            if (report?.sentSoldierIds == null || rules == null || report.victory || report.sentSoldierIds.Count < MinSquad)
            {
                return false;
            }
            int lost = 0;
            foreach (int id in report.sentSoldierIds)
            {
                lost += report.deadSoldierIds.Contains(id) || report.capturedSoldierIds.Contains(id) ? 1 : 0;
            }
            return lost * 100 >= report.sentSoldierIds.Count * rules.LossPercent;
        }

        /// <summary>Retour de mission : un désastre commence, prolonge ou renforce le répit.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story)
        {
            RespiteRules rules = story?.Respite;
            if (state == null || state.IsCampaignOver || rules == null || rules.LevelsPerDisaster <= 0 || rules.Hours <= 0 || !IsDisaster(report, rules))
            {
                return;
            }
            state.respiteLevels = Math.Min(rules.MaxLevels, state.respiteLevels + rules.LevelsPerDisaster);
            state.respiteHours = rules.Hours;
            report.respiteHours = rules.Hours;
        }

        public static void Progress(CampaignState state, int hours)
        {
            if (state == null || state.respiteLevels <= 0 || hours <= 0)
            {
                return;
            }
            state.respiteHours -= hours;
            if (state.respiteHours <= 0)
            {
                state.respiteHours = 0;
                state.respiteLevels = 0;
            }
        }

        /// <summary>Ligne du rapport de mission ; vide sans désastre.</summary>
        public static string FormatReport(MissionReport report)
        {
            return report == null || report.respiteHours <= 0
                ? string.Empty
                : "<color=#8CC8FF>L'ennemi nous croit vaincus : ses meilleures troupes partent sur un autre front. Les missions seront moins dures "
                    + $"pendant {CampaignMedical.FormatDuration(report.respiteHours)}.</color>";
        }
    }
}
