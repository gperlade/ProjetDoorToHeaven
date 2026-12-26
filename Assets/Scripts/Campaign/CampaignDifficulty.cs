using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Difficulté choisie au début d'une campagne (étape 52), comme dans XCOM 2. L'ordre est sauvegardé : ne jamais renuméroter.
    /// 0 est la difficulté normale : une sauvegarde d'avant l'étape 52 ne change donc pas.
    /// </summary>
    public enum CampaignDifficulty
    {
        [InspectorName("Vétéran")] Veteran = 0,
        [InspectorName("Recrue")] Rookie = 1,
        [InspectorName("Commandant")] Commander = 2,
        [InspectorName("Légende")] Legend = 3
    }

    /// <summary>Effets d'une difficulté. « Vétéran » est la référence : 100 % partout, aucun bonus.</summary>
    [Serializable]
    public sealed class DifficultyLevel
    {
        public CampaignDifficulty id;
        public string name = string.Empty;
        [TextArea(1, 3)] public string description = string.Empty;
        [Tooltip("Budget de départ, en % de celui des réglages.")]
        [Range(10, 300)] public int startingBudgetPercent = 100;
        [Tooltip("Financement mensuel, en % de celui des réglages.")]
        [Range(10, 300)] public int fundingPercent = 100;
        [Tooltip("Temps (jours et victoires) pour un niveau de menace, en %. Plus grand : les ennemis dangereux arrivent plus tard.")]
        [Range(10, 300)] public int threatTimePercent = 100;
        [Tooltip("Temps pour un cran des préparatifs de l'invasion, en %.")]
        [Range(10, 300)] public int invasionTimePercent = 100;
        [Tooltip("Visée des ennemis, en plus ou en moins.")]
        [Range(-30, 30)] public int enemyAim;
        [Tooltip("Points de vie des ennemis, en plus ou en moins (1 au moins).")]
        [Range(-3, 5)] public int enemyHealth;
        [Tooltip("Soldats garantis par le renfort du commandement, en plus ou en moins (-10 : aucun renfort).")]
        [Range(-10, 4)] public int supportSoldiers;
        [Tooltip("Après un désastre (étape 88) : niveaux de menace en moins, au plus (0 : jamais de répit).")]
        [Range(0, 7)] public int respiteLevels = 4;

        public static int Scale(int value, int percent) => Math.Max(1, (int)Math.Round(value * percent / 100.0, MidpointRounding.AwayFromZero));

        public static long Scale(long value, int percent) => value * percent / 100;
    }

    /// <summary>Les quatre difficultés (valeurs de départ, modifiables dans CampaignSettings.asset).</summary>
    public static class DifficultyRules
    {
        /// <summary>De la plus facile à la plus dure, dans l'ordre des boutons du menu.</summary>
        public static DifficultyLevel[] CreateDefaults()
        {
            return new[]
            {
                new DifficultyLevel
                {
                    id = CampaignDifficulty.Rookie, name = "Recrue",
                    description = "Pour découvrir le jeu : ennemis moins précis et moins résistants, plus d'argent, invasion plus lente.",
                    startingBudgetPercent = 120, fundingPercent = 115, threatTimePercent = 130, invasionTimePercent = 125,
                    enemyAim = -10, enemyHealth = -1, supportSoldiers = 1, respiteLevels = 5
                },
                new DifficultyLevel
                {
                    id = CampaignDifficulty.Veteran, name = "Vétéran",
                    description = "La difficulté normale."
                },
                new DifficultyLevel
                {
                    id = CampaignDifficulty.Commander, name = "Commandant",
                    description = "Ennemis plus précis, qui se renforcent plus vite. Moins d'argent, et l'invasion presse.",
                    startingBudgetPercent = 90, fundingPercent = 90, threatTimePercent = 80, invasionTimePercent = 90,
                    enemyAim = 5, supportSoldiers = -1, respiteLevels = 2
                },
                new DifficultyLevel
                {
                    id = CampaignDifficulty.Legend, name = "Légende",
                    description = "Ennemis précis et résistants, budget serré, aucun renfort du commandement. Chaque erreur se paie.",
                    startingBudgetPercent = 80, fundingPercent = 85, threatTimePercent = 65, invasionTimePercent = 80,
                    enemyAim = 10, enemyHealth = 1, supportSoldiers = -10, respiteLevels = 0
                }
            };
        }

        private static readonly DifficultyLevel Normal = new DifficultyLevel { name = "Vétéran" };

        /// <summary>Effets de cette difficulté (ceux de Vétéran si elle manque dans la liste).</summary>
        public static DifficultyLevel Find(IReadOnlyList<DifficultyLevel> levels, CampaignDifficulty id)
        {
            DifficultyLevel normal = null;
            if (levels != null)
            {
                foreach (DifficultyLevel level in levels)
                {
                    if (level != null && level.id == id)
                    {
                        return level;
                    }
                    if (level != null && level.id == CampaignDifficulty.Veteran)
                    {
                        normal = level;
                    }
                }
            }
            return normal ?? Normal;
        }

        /// <summary>« Commandant », pour la liste des sauvegardes.</summary>
        public static string GetName(CampaignDifficulty id)
        {
            switch (id)
            {
                case CampaignDifficulty.Rookie: return "Recrue";
                case CampaignDifficulty.Commander: return "Commandant";
                case CampaignDifficulty.Legend: return "Légende";
                default: return "Vétéran";
            }
        }

        /// <summary>Effets chiffrés, pour le menu : « Budget de départ 900 000 $ · visée des ennemis +5 ».</summary>
        public static string FormatEffects(DifficultyLevel level, long startingBudget)
        {
            var parts = new List<string> { "Budget de départ " + CampaignRules.FormatBudget(DifficultyLevel.Scale(startingBudget, level.startingBudgetPercent)) };
            AddPercent(parts, "financement", level.fundingPercent);
            AddBonus(parts, "visée des ennemis", level.enemyAim);
            AddBonus(parts, "PV des ennemis", level.enemyHealth);
            return string.Join(" · ", parts);
        }

        private static void AddPercent(List<string> parts, string label, int percent)
        {
            if (percent != 100)
            {
                AddBonus(parts, label, percent - 100, " %");
            }
        }

        private static void AddBonus(List<string> parts, string label, int bonus, string unit = "")
        {
            if (bonus != 0)
            {
                parts.Add($"{label} {(bonus > 0 ? "+" : "−")}{Math.Abs(bonus)}{unit}");
            }
        }
    }
}
