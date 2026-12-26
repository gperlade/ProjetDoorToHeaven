using System;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>Réglages des caches ennemies (étape 71), dans EnemyForces.asset.</summary>
    [Serializable]
    public sealed class CacheSettings
    {
        [Tooltip("Décoché : aucune cache dans les missions.")]
        public bool enabled = true;
        [Tooltip("Naquadah de la première cache au niveau de menace 1 (+1 tous les 2 niveaux).")]
        [Range(0, 20)] public int naquadah = 4;
        [Tooltip("Trinium de la seconde cache au niveau de menace 1 (+1 tous les 2 niveaux).")]
        [Range(0, 20)] public int trinium = 4;
        [Tooltip("Tours accordés en plus du trajet (1 tour pour 6 cases) avant que l'ennemi n'évacue une cache.")]
        [Range(1, 20)] public int extraTurns = 4;
    }

    /// <summary>
    /// Caches ennemies (étape 71), logique pure testée : deux caisses de matériaux à prendre avant leur évacuation. Facultatives, elles
    /// récompensent une escouade qui avance (le « Meld » de XCOM). Leurs cases sont choisies par MapGenerator.
    /// </summary>
    public static class CacheRules
    {
        /// <summary>Distance de marche entre l'arrivée et chaque cache (minimum, maximum), et écart entre les deux, en cases.</summary>
        public static readonly Vector2Int[] Distances = { new Vector2Int(12, 22), new Vector2Int(24, 44) };
        public const int MinGap = 10;
        public const int MinObjectiveGap = 6;

        public const int MinTurns = 6;
        public const int MaxTurns = 12;

        /// <summary>Aucune cache quand l'escouade défend un lieu : elle ne doit pas en sortir.</summary>
        public static bool HasCaches(CacheSettings settings, MissionType type)
        {
            return settings != null && settings.enabled && type != MissionType.Defense && type != MissionType.BaseDefense;
        }

        /// <summary>Dernier tour pour prendre une cache.</summary>
        public static int GetTurnLimit(CacheSettings settings, int walkingDistance)
        {
            int travel = (Math.Max(0, walkingDistance) + MissionTypeRules.CellsPerTurn - 1) / MissionTypeRules.CellsPerTurn;
            return Math.Max(MinTurns, Math.Min(MaxTurns, settings.extraTurns + travel));
        }

        /// <summary>Contenu de la cache n° index : du naquadah, puis du trinium.</summary>
        public static (int naquadah, int trinium) GetContent(CacheSettings settings, int index, int level)
        {
            int bonus = (EnemyForceRules.ClampLevel(level) - 1) / 2;
            return index % 2 == 0 ? (settings.naquadah + bonus, 0) : (0, settings.trinium + bonus);
        }

        /// <summary>« Caches ennemies : 2 à prendre, la première est évacuée dans 4 tours ». Vide s'il n'en reste aucune.</summary>
        public static string FormatHud(int remaining, int turnsLeft)
        {
            if (remaining <= 0)
            {
                return string.Empty;
            }
            string when = turnsLeft <= 1 ? "à la fin de ce tour" : $"dans {turnsLeft} tours";
            string text = remaining == 1 ? $"Cache ennemie à prendre : évacuée {when}" : $"{remaining} caches ennemies à prendre : la première est évacuée {when}";
            return turnsLeft <= 2 ? $"<color=#FFB040>{text}</color>" : $"<color=#E8D27A>{text}</color>";
        }

        /// <summary>Repère au-dessus d'un coffre : « NAQUADAH » et les tours restants.</summary>
        public static string FormatMarker(bool isNaquadah, int turnsLeft)
        {
            string name = isNaquadah ? "NAQUADAH" : "TRINIUM";
            return name + (turnsLeft <= 1 ? "\ndernier tour" : $"\n{turnsLeft} tours");
        }

        /// <summary>« +4 naquadah » au-dessus du soldat.</summary>
        public static string FormatTaken(int naquadah, int trinium) => "+" + CampaignMaterials.Format(naquadah, trinium);

        /// <summary>Ligne du rapport de mission (vide : rien).</summary>
        public static string FormatReport(MissionReport report)
        {
            string materials = report != null ? CampaignMaterials.Format(report.cacheNaquadah, report.cacheTrinium) : string.Empty;
            return materials.Length > 0 ? "Caches ennemies : " + materials : string.Empty;
        }
    }
}
