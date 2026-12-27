using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Appui aérien d'un F-302 (étape 140), logique pure testée : dans quelles missions, et quelle bande de terrain il mitraille. Même passage que
    /// le planeur de la mort (GliderRules), mais c'est le joueur qui choisit la bande, et tous ceux qui s'y trouvent sont touchés.
    /// </summary>
    public static class AirSupportRules
    {
        /// <summary>Le soldat qui désigne la bande doit en voir le milieu, à cette distance au plus (en cases).</summary>
        public const float DesignationRange = 30f;
        public const int ActionCost = 1;

        /// <summary>Vrai si un F-302 peut voler au-dessus de cette mission : à ciel ouvert, sans tempête, avec une radio qui passe.</summary>
        public static bool CanFly(MissionPlan plan)
        {
            return plan != null && !plan.testMap && !plan.IsInsideShip && !plan.IsInsideBase && plan.condition != MissionCondition.Sandstorm
                && plan.condition != MissionCondition.Blizzard && !MissionConditionRules.CutsTransmissions(plan.condition);
        }

        /// <summary>Bande centrée sur cette case, dans la largeur (isAlongX) ou dans la profondeur de la carte, gardée entière au bord.</summary>
        public static RectInt GetStrip(GridPosition center, bool isAlongX, int width, int depth)
        {
            int sizeX = isAlongX ? GliderRules.StripLength : GliderRules.ShotSize;
            int sizeZ = isAlongX ? GliderRules.ShotSize : GliderRules.StripLength;
            return new RectInt(Mathf.Clamp(center.X - sizeX / 2, 0, Mathf.Max(0, width - sizeX)),
                Mathf.Clamp(center.Z - sizeZ / 2, 0, Mathf.Max(0, depth - sizeZ)), sizeX, sizeZ);
        }

        /// <summary>« 3 ennemis, 1 des nôtres » ; « personne en vue » si la bande est vide.</summary>
        public static string FormatVictims(int enemies, int soldiers)
        {
            var parts = new List<string>();
            if (enemies > 0)
            {
                parts.Add(enemies > 1 ? $"{enemies} ennemis" : "1 ennemi");
            }
            if (soldiers > 0)
            {
                parts.Add($"<color=#FF7A5C>{soldiers} des nôtres</color>");
            }
            return parts.Count == 0 ? "personne en vue" : string.Join(", ", parts);
        }
    }
}
