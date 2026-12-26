using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>Fatigue d'un soldat (étape 86). Les numéros ne sont pas enregistrés : l'état vient des heures de repos à prendre.</summary>
    public enum FatigueLevel
    {
        Rested = 0,
        Tired = 1,
        Exhausted = 2
    }

    /// <summary>
    /// Fatigue d'un soldat pendant une mission (étape 86), posée par la campagne (CampaignMissionBridge) sur ceux qui n'ont pas assez
    /// dormi : ils visent un peu moins bien et sont plus facilement secoués. Elle ne change pas en mission. Hors campagne : personne.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitFatigue : MonoBehaviour
    {
        public FatigueLevel Level { get; private set; }

        /// <summary>Points de précision perdus (positif).</summary>
        public int AimPenalty { get; private set; }

        /// <summary>Chance en plus, en %, d'être secoué quand un camarade tombe.</summary>
        public int ShakenBonus { get; private set; }

        /// <summary>« Fatigué », « Épuisé ».</summary>
        public string Label { get; private set; } = string.Empty;

        public void Configure(FatigueLevel level, int aimPenalty, int shakenBonus, string label)
        {
            Level = level;
            AimPenalty = Mathf.Max(0, aimPenalty);
            ShakenBonus = Mathf.Max(0, shakenBonus);
            Label = label ?? string.Empty;
        }

        /// <summary>Malus de visée de ce personnage (0 s'il est reposé, ou sans fatigue).</summary>
        public static int GetAimPenalty(Unit unit, out string label)
        {
            label = string.Empty;
            if (unit == null || !unit.TryGetComponent(out UnitFatigue fatigue) || fatigue.Level == FatigueLevel.Rested)
            {
                return 0;
            }
            label = fatigue.Label;
            return fatigue.AimPenalty;
        }

        public static int GetShakenBonus(Component unit)
        {
            return unit != null && unit.TryGetComponent(out UnitFatigue fatigue) && fatigue.Level != FatigueLevel.Rested ? fatigue.ShakenBonus : 0;
        }

        /// <summary>« Fatigué : précision −5, plus facilement secoué », ou vide.</summary>
        public static string Format(Unit unit)
        {
            return GetAimPenalty(unit, out string label) > 0 && unit.TryGetComponent(out UnitFatigue fatigue)
                ? $"{label} : précision −{fatigue.AimPenalty}, plus facilement secoué"
                : string.Empty;
        }
    }
}
