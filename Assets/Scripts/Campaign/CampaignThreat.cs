using System;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Niveau de menace de la campagne (étape 40e), de 1 à 8 : il monte avec le temps qui passe et avec les missions gagnées, comme dans XCOM.
    /// Il choisit les ennemis des missions et n'est pas montré au joueur. Une défaite ne le fait pas baisser, mais un désastre donne un répit (CampaignRespite, étape 88).
    /// </summary>
    public static class CampaignThreat
    {
        public const int DefaultDaysPerLevel = 45;
        public const int DefaultVictoriesPerLevel = 5;

        /// <summary>Niveau après ce nombre de jours et de victoires : +1 tous les daysPerLevel jours, +1 toutes les victoriesPerLevel victoires.</summary>
        public static int GetLevel(int days, int victories, int daysPerLevel = DefaultDaysPerLevel, int victoriesPerLevel = DefaultVictoriesPerLevel)
        {
            // Les deux progrès s'ajoutent avant l'arrondi : 15 jours et 2 victoires sur 3 comptent ensemble pour un niveau.
            double progress = Math.Max(0, days) / (double)Math.Max(1, daysPerLevel) + Math.Max(0, victories) / (double)Math.Max(1, victoriesPerLevel);
            return EnemyForceRules.ClampLevel(EnemyForceRules.MinLevel + (int)Math.Floor(progress + 0.0001));
        }

        public static int GetLevel(CampaignState state, CampaignSettings settings)
        {
            if (state == null)
            {
                return EnemyForceRules.MinLevel;
            }
            if (settings == null)
            {
                return GetLevel(state.day, state.missionsWon);
            }
            int time = settings.GetDifficulty(state.difficulty).threatTimePercent; // étape 52
            return GetLevel(state.day, state.missionsWon, DifficultyLevel.Scale(settings.DaysPerThreatLevel, time),
                DifficultyLevel.Scale(settings.VictoriesPerThreatLevel, time));
        }
    }
}
