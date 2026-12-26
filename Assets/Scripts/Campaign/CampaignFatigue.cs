using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages de la fatigue (étape 86), créés par CampaignSettings et rangés dans MedicalRules.</summary>
    public sealed class FatigueRules
    {
        /// <summary>Repos à prendre après une mission, en heures.</summary>
        public int MissionHours { get; }
        /// <summary>Repos en plus quand un camarade n'est pas revenu.</summary>
        public int LossHours { get; }
        /// <summary>Au-delà de ce nombre d'heures de repos à prendre, un soldat est fatigué, puis épuisé.</summary>
        public int TiredHours { get; }
        public int ExhaustedHours { get; }
        public int TiredAim { get; }
        public int ExhaustedAim { get; }
        public int TiredShaken { get; }
        public int ExhaustedShaken { get; }

        public FatigueRules(int missionDays = 7, int lossDays = 3, int tiredDays = 8, int exhaustedDays = 16, int tiredAim = 5,
            int exhaustedAim = 10, int tiredShaken = 10, int exhaustedShaken = 25)
        {
            MissionHours = Math.Max(0, missionDays) * BaseConstruction.HoursPerDay;
            LossHours = Math.Max(0, lossDays) * BaseConstruction.HoursPerDay;
            TiredHours = Math.Max(1, tiredDays) * BaseConstruction.HoursPerDay;
            ExhaustedHours = Math.Max(TiredHours, exhaustedDays * BaseConstruction.HoursPerDay);
            TiredAim = Math.Max(0, tiredAim);
            ExhaustedAim = Math.Max(TiredAim, exhaustedAim);
            TiredShaken = Math.Max(0, tiredShaken);
            ExhaustedShaken = Math.Max(TiredShaken, exhaustedShaken);
        }

        /// <summary>Faux si une mission ne fatigue pas (réglage à 0) : rien n'est compté ni affiché.</summary>
        public bool IsEnabled => MissionHours > 0;

        /// <summary>Repos maximal à prendre : quelques jours après le seuil d'épuisement, pas davantage.</summary>
        public int MaxHours => ExhaustedHours + MissionHours;

        public FatigueLevel GetLevel(int hours)
        {
            return !IsEnabled || hours <= TiredHours ? FatigueLevel.Rested : hours <= ExhaustedHours ? FatigueLevel.Tired : FatigueLevel.Exhausted;
        }

        public int GetAimPenalty(FatigueLevel level) => level == FatigueLevel.Exhausted ? ExhaustedAim : level == FatigueLevel.Tired ? TiredAim : 0;

        public int GetShakenBonus(FatigueLevel level)
        {
            return level == FatigueLevel.Exhausted ? ExhaustedShaken : level == FatigueLevel.Tired ? TiredShaken : 0;
        }
    }

    /// <summary>
    /// Fatigue des soldats (étape 86, comme la « volonté » de XCOM 2), logique pure testée. Chaque mission ajoute des heures de repos à
    /// prendre, et chaque heure passée à la base en retire une. Un soldat qui enchaîne les missions finit fatigué, puis épuisé : il peut
    /// toujours partir, mais il vise moins bien. Faire tourner l'équipe suffit à l'éviter.
    /// </summary>
    public static class CampaignFatigue
    {
        public const string TiredColor = "#E0B050";
        public const string ExhaustedColor = "#E07A5F";

        /// <summary>Les heures passent : tous ceux qui sont à la base se reposent (pas en expédition, ni chez l'ennemi).</summary>
        public static void Progress(CampaignState state, int hours, FatigueRules rules)
        {
            if (state?.soldiers == null || hours <= 0 || rules == null)
            {
                return;
            }
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.fatigueHours > 0 && (soldier.status == SoldierStatus.Active || soldier.status == SoldierStatus.Wounded))
                {
                    soldier.fatigueHours = Math.Max(0, soldier.fatigueHours - hours);
                }
            }
        }

        /// <summary>
        /// Retour de mission : appelé quand le temps de la mission est passé. Un soldat libéré en route (étape 63) rentre épuisé.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, FatigueRules rules)
        {
            if (state?.soldiers == null || report?.sentSoldierIds == null || rules == null || !rules.IsEnabled)
            {
                return;
            }
            bool someoneLost = report.capturedSoldierIds.Count > 0;
            foreach (int id in report.deadSoldierIds)
            {
                someoneLost |= report.sentSoldierIds.Contains(id);
            }
            int leave = CampaignDirectives.GetValue(state, DirectiveType.Rest) * BaseConstruction.HoursPerDay; // étape 98
            int missionHours = Math.Max(0, rules.MissionHours - leave);
            foreach (int id in report.sentSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier != null && soldier.IsInService)
                {
                    soldier.fatigueHours = Math.Min(rules.MaxHours, soldier.fatigueHours + missionHours + (someoneLost ? rules.LossHours : 0));
                }
            }
            if (report.captiveOutcome == CaptiveOutcome.Freed)
            {
                SoldierRecord freed = state.FindSoldier(report.captiveSoldierId);
                if (freed != null && freed.IsInService)
                {
                    freed.fatigueHours = rules.MaxHours;
                }
            }
        }

        public static FatigueLevel GetLevel(SoldierRecord soldier, FatigueRules rules)
        {
            return soldier == null || rules == null || !soldier.IsInService ? FatigueLevel.Rested : rules.GetLevel(soldier.fatigueHours);
        }

        /// <summary>Heures avant d'être de nouveau reposé (0 : il l'est déjà).</summary>
        public static int GetHoursLeft(SoldierRecord soldier, FatigueRules rules)
        {
            return GetLevel(soldier, rules) == FatigueLevel.Rested ? 0 : soldier.fatigueHours - rules.TiredHours;
        }

        public static string GetLabel(FatigueLevel level)
        {
            return level == FatigueLevel.Exhausted ? "épuisé" : level == FatigueLevel.Tired ? "fatigué" : string.Empty;
        }

        /// <summary>« fatigué, reposé dans 2 j 5 h », en couleur ; vide pour un soldat reposé.</summary>
        public static string Format(SoldierRecord soldier, FatigueRules rules, bool colored = true)
        {
            FatigueLevel level = GetLevel(soldier, rules);
            if (level == FatigueLevel.Rested)
            {
                return string.Empty;
            }
            string text = $"{GetLabel(level)}, reposé dans {BaseConstruction.FormatDuration(GetHoursLeft(soldier, rules))}";
            return colored ? $"<color={GetColor(level)}>{text}</color>" : text;
        }

        /// <summary>« fatigué : précision −5 », en couleur, pour la préparation de l'équipe ; vide pour un soldat reposé.</summary>
        public static string FormatPenalty(SoldierRecord soldier, FatigueRules rules)
        {
            FatigueLevel level = GetLevel(soldier, rules);
            return level == FatigueLevel.Rested
                ? string.Empty
                : $"<color={GetColor(level)}>{GetLabel(level)} : précision −{rules.GetAimPenalty(level)}</color>";
        }

        /// <summary>« Fatigués : Ren Sato. Épuisés : Kel'dan. » pour le rapport de mission ; vide si tout le monde est reposé.</summary>
        public static string FormatReport(CampaignState state, IReadOnlyList<int> soldierIds, FatigueRules rules)
        {
            var parts = new List<string>();
            for (FatigueLevel level = FatigueLevel.Tired; level <= FatigueLevel.Exhausted; level++)
            {
                var names = new List<string>();
                foreach (int id in soldierIds)
                {
                    SoldierRecord soldier = state?.FindSoldier(id);
                    if (soldier != null && GetLevel(soldier, rules) == level)
                    {
                        names.Add(soldier.ShortName);
                    }
                }
                if (names.Count > 0)
                {
                    string plural = names.Count > 1 ? "s" : string.Empty;
                    parts.Add((level == FatigueLevel.Tired ? "Fatigué" : "Épuisé") + plural + " : " + string.Join(", ", names));
                }
            }
            return parts.Count == 0 ? string.Empty : string.Join(". ", parts) + ". Laissez-leur quelques jours de repos.";
        }

        private static string GetColor(FatigueLevel level) => level == FatigueLevel.Exhausted ? ExhaustedColor : TiredColor;
    }
}
