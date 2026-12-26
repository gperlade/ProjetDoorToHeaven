using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Canons de défense goa'uld (étape 94), logique pure testée : dans quelles missions il y en a, et leur place parmi les ennemis. Un canon
    /// remplace un garde : la mission n'est pas plus difficile, elle est différente. Le piratage lui-même est dans HackRules.
    /// </summary>
    public static class CannonRules
    {
        public const string Key = "canon";

        /// <summary>Niveau de menace à partir duquel l'ennemi installe des canons, puis des canons par deux.</summary>
        public const int MinLevel = 3;
        public const int PairLevel = 6;

        /// <summary>
        /// Vrai si un canon a un sens dans cette mission : l'ennemi tient le terrain au départ (ni défense, ni vaisseau, ni Réplicateurs), et la
        /// mission ne choisit pas elle-même ses gardes (histoire).
        /// </summary>
        public static bool IsPossible(MissionPlan plan)
        {
            return plan != null && plan.IsSet && !plan.testMap && !plan.infested && !plan.IsInsideShip
                && !MissionTypeRules.IsVillageCall(plan.type) && plan.type != MissionType.BaseDefense
                && (plan.siteGuards == null || plan.siteGuards.Length == 0);
        }

        /// <summary>Canons d'une mission, d'après sa graine : 0, 1, ou 2 aux niveaux de menace élevés. À appeler quand le reste du plan est prêt.</summary>
        public static int Draw(MissionPlan plan, int chance)
        {
            if (!IsPossible(plan) || plan.threatLevel < MinLevel)
            {
                return 0;
            }
            // Suite de tirages à part : elle ne change rien à la carte ni aux autres ennemis.
            var random = new MapRandom(unchecked(plan.seed * 79 + 463));
            if (random.Next(0, 100) >= chance)
            {
                return 0;
            }
            return plan.threatLevel >= PairLevel ? 2 : 1;
        }

        /// <summary>
        /// Remplace un garde par canon (le dernier du groupe le plus nombreux, jamais un chef), et ajoute les canons dans un groupe à eux.
        /// À appeler avant l'Ashrak ; la sonde fait le même calcul.
        /// </summary>
        public static void Apply(MapGenerationSettings settings, MissionPlan plan)
        {
            if (settings == null || plan == null || plan.cannons <= 0)
            {
                return;
            }
            var members = new string[plan.cannons];
            for (int i = 0; i < members.Length; i++)
            {
                members[i] = Key;
                RemoveOneGuard(settings.EnemyGroups);
            }
            AshrakSpawn.AddGroup(settings, members, EnemyGroupBehavior.Post);
        }

        /// <summary>Vrai pour le groupe des canons : la carte leur choisit une place à découvert (MapGenerator).</summary>
        public static bool IsCannonGroup(string[] members) => members != null && members.Length > 0 && members[0] == Key;

        private static void RemoveOneGuard(List<string[]> groups)
        {
            int largest = -1;
            for (int i = 0; groups != null && i < groups.Count; i++)
            {
                if (groups[i] != null && groups[i].Length >= 2 && (largest < 0 || groups[i].Length > groups[largest].Length))
                {
                    largest = i;
                }
            }
            if (largest < 0)
            {
                return;
            }
            var smaller = new string[groups[largest].Length - 1];
            Array.Copy(groups[largest], smaller, smaller.Length);
            groups[largest] = smaller;
        }
    }
}
