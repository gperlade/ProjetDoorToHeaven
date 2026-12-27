using System;
using System.Collections.Generic;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ordre des soldats dans les listes (étape 148). Les valeurs sont sauvegardées : ne pas les renuméroter.</summary>
    public enum SoldierSort
    {
        /// <summary>Du plus ancien au plus récent.</summary>
        Arrival = 0,
        Rank = 1,
        Class = 2,
        /// <summary>Les plus reposés d'abord, puis les blessés, les absents et les prisonniers.</summary>
        State = 3
    }

    /// <summary>
    /// Tri des soldats (étape 148), logique pure et testable : le même ordre pour la fenêtre PERSONNEL et la préparation de l'équipe.
    /// À égalité, le grade puis l'ancienneté départagent : l'ordre ne change jamais tout seul.
    /// </summary>
    public static class SoldierSorting
    {
        private const int Count = 4;

        public static SoldierSort GetNext(SoldierSort sort) => (SoldierSort)(((int)sort + 1) % Count);

        public static string GetName(SoldierSort sort)
        {
            switch (sort)
            {
                case SoldierSort.Rank: return "GRADE";
                case SoldierSort.Class: return "CLASSE";
                case SoldierSort.State: return "ÉTAT";
                default: return "ARRIVÉE";
            }
        }

        /// <summary>Les soldats dans l'ordre demandé (nouvelle liste : celle de la campagne garde l'ordre d'arrivée).</summary>
        public static List<SoldierRecord> Sort(IReadOnlyList<SoldierRecord> soldiers, SoldierSort sort, Func<string, string> getClassName = null)
        {
            var sorted = new List<SoldierRecord>(soldiers ?? Array.Empty<SoldierRecord>());
            if (sort == SoldierSort.Arrival)
            {
                return sorted;
            }
            var arrival = new Dictionary<SoldierRecord, int>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                arrival[sorted[i]] = i;
            }
            sorted.Sort((first, second) =>
            {
                int order = Compare(first, second, sort, getClassName);
                order = order != 0 ? order : second.rank.CompareTo(first.rank);
                order = order != 0 ? order : second.xp.CompareTo(first.xp);
                return order != 0 ? order : arrival[first].CompareTo(arrival[second]);
            });
            return sorted;
        }

        private static int Compare(SoldierRecord first, SoldierRecord second, SoldierSort sort, Func<string, string> getClassName)
        {
            switch (sort)
            {
                case SoldierSort.Class:
                    return string.Compare(GetClass(first, getClassName), GetClass(second, getClassName), StringComparison.CurrentCultureIgnoreCase);
                case SoldierSort.State:
                    int byGroup = GetGroup(first).CompareTo(GetGroup(second));
                    return byGroup != 0 ? byGroup : GetWait(first).CompareTo(GetWait(second));
                default:
                    return 0;
            }
        }

        private static string GetClass(SoldierRecord soldier, Func<string, string> getClassName)
        {
            return (getClassName != null ? getClassName(soldier.classId) : soldier.classId) ?? string.Empty;
        }

        private static int GetGroup(SoldierRecord soldier)
        {
            switch (soldier.status)
            {
                case SoldierStatus.Active: return 0;
                case SoldierStatus.Wounded: return 1;
                case SoldierStatus.Away: return 2;
                case SoldierStatus.Captured: return 3;
                default: return 4;
            }
        }

        /// <summary>Repos à prendre, ou soins restants : le plus vite prêt d'abord.</summary>
        private static int GetWait(SoldierRecord soldier) => soldier.status == SoldierStatus.Wounded ? soldier.woundPoints : soldier.fatigueHours;
    }
}
