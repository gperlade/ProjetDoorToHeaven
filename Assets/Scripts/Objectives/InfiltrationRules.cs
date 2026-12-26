using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Goa'uld cachés parmi les habitants d'un village à évacuer (étape 112), comme les « Sans-visage » de XCOM 2. Logique pure testée : combien, et
    /// lesquels. Le démasquage est dans EvacuationObjective.
    /// </summary>
    public static class InfiltrationRules
    {
        /// <summary>Fiche de l'ennemi démasqué (EnemyType_Infiltre).</summary>
        public const string Key = "infiltre";

        /// <summary>Niveau de menace du premier infiltré possible, et d'un second.</summary>
        public const int MinLevel = 3;
        public const int PairLevel = 6;

        /// <summary>Distance à laquelle un porteur de symbiote sent celui d'un autre, en cases.</summary>
        public const float SenseRange = 6f;

        /// <summary>Numéro du premier groupe d'infiltrés : chacun est seul dans le sien.</summary>
        public const int GroupBase = 900;

        public static bool IsPossible(MissionPlan plan) => plan != null && plan.type == MissionType.Evacuation && !plan.testMap && plan.threatLevel >= MinLevel;

        /// <summary>Infiltrés d'une mission, d'après sa graine : 0, 1, ou 2 aux niveaux de menace élevés (une chance sur deux d'avoir le second).</summary>
        public static int Draw(MissionPlan plan, int chance)
        {
            if (!IsPossible(plan))
            {
                return 0;
            }
            var random = new MapRandom(unchecked(plan.seed * 101 + 577)); // suite à part : la carte ne change pas
            if (random.Next(0, 100) >= chance)
            {
                return 0;
            }
            return plan.threatLevel >= PairLevel && random.Next(0, 2) == 0 ? 2 : 1;
        }

        /// <summary>Numéros des habitants qui mentent. Jamais un de ceux qui ont déjà fui le village (les premiers de la liste), sauf s'il n'y a qu'eux.</summary>
        public static List<int> Choose(int villagerCount, int count, int seed)
        {
            var options = new List<int>();
            for (int i = Mathf.Min(EvacuationRules.FleeingCount, Mathf.Max(0, villagerCount - count)); i < villagerCount; i++)
            {
                options.Add(i);
            }
            var random = new MapRandom(unchecked(seed * 103 + 41));
            var chosen = new List<int>();
            while (chosen.Count < count && options.Count > 0)
            {
                int index = random.Next(0, options.Count);
                chosen.Add(options[index]);
                options.RemoveAt(index);
            }
            chosen.Sort();
            return chosen;
        }

        public static bool CanSense(GridPosition from, GridPosition villager)
        {
            int dx = from.X - villager.X, dz = from.Z - villager.Z;
            return dx * dx + dz * dz <= SenseRange * SenseRange;
        }
    }
}
