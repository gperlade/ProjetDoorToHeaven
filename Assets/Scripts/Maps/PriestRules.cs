using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Prêtre goa'uld (étape 119), logique pure testée : dans quelles missions il y en a un, et sa place parmi les ennemis. Il remplace un garde
    /// ordinaire : la mission n'a pas un ennemi de plus. Son arme, le Nish'ta, est dans NishtaRules.
    /// </summary>
    public static class PriestRules
    {
        public const string Key = "pretre";

        /// <summary>Niveau de menace à partir duquel les Goa'uld envoient leurs prêtres, puis en envoient plus souvent.</summary>
        public const int MinLevel = 4;
        public const int FrequentLevel = 6;
        public const int FrequentBonus = 25;

        /// <summary>Gardes qu'il peut remplacer : les simples guerriers. Un chef, un Unas ou un super-soldat garde sa place.</summary>
        private static readonly string[] ReplacedKeys = { "jaffa", "zat", "elite" };

        /// <summary>
        /// Vrai si un prêtre a un sens dans cette mission : des Goa'uld qui tiennent le terrain ou leur vaisseau. Ni défense, ni rafle, ni
        /// Réplicateurs, ni mission de l'histoire qui choisit ses gardes.
        /// </summary>
        public static bool IsPossible(MissionPlan plan)
        {
            return plan != null && plan.IsSet && !plan.testMap && !plan.infested && !MissionTypeRules.IsVillageCall(plan.type)
                && plan.type != MissionType.BaseDefense && (plan.siteGuards == null || plan.siteGuards.Length == 0);
        }

        /// <summary>Un prêtre dans cette mission ? D'après sa graine. À appeler quand le reste du plan est prêt.</summary>
        public static bool Draw(MissionPlan plan, int chance)
        {
            if (!IsPossible(plan) || plan.threatLevel < MinLevel || chance <= 0)
            {
                return false;
            }
            var random = new MapRandom(unchecked(plan.seed * 101 + 727)); // suite à part : la carte et les autres ennemis ne changent pas
            return random.Next(0, 100) < chance + (plan.threatLevel >= FrequentLevel ? FrequentBonus : 0);
        }

        /// <summary>
        /// Met le prêtre à la place d'un garde : le dernier garde ordinaire du groupe le plus nombreux, jamais un chef. Il a ainsi une escorte.
        /// À appeler après les canons ; la sonde fait le même calcul. Sans garde qui convient, rien ne change.
        /// </summary>
        public static void Apply(MapGenerationSettings settings, MissionPlan plan)
        {
            List<string[]> groups = settings?.EnemyGroups;
            if (groups == null || plan == null || !plan.priest)
            {
                return;
            }
            int chosen = -1, place = -1;
            for (int i = 0; i < groups.Count; i++)
            {
                int candidate = FindReplaceable(groups[i]);
                if (candidate > 0 && (chosen < 0 || groups[i].Length > groups[chosen].Length))
                {
                    chosen = i;
                    place = candidate;
                }
            }
            if (chosen < 0)
            {
                return;
            }
            var changed = (string[])groups[chosen].Clone(); // le tableau vient peut-être du fichier des groupes
            changed[place] = Key;
            groups[chosen] = changed;
        }

        /// <summary>Place du dernier garde ordinaire de ce groupe, le chef mis à part (−1 : aucun).</summary>
        private static int FindReplaceable(string[] members)
        {
            for (int i = (members?.Length ?? 0) - 1; i > 0; i--)
            {
                if (Array.IndexOf(ReplacedKeys, members[i]) >= 0)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
