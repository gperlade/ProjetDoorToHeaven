using System;
using System.Collections.Generic;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Règles des pièces d'armes trouvées en mission (étape 100), créées par CampaignSettings.</summary>
    public sealed class ModuleRules
    {
        /// <summary>Pièces du catalogue qu'on peut trouver (identifiants).</summary>
        public IReadOnlyList<string> Ids { get; set; } = Array.Empty<string>();
        /// <summary>Chance qu'un officier éliminé en laisse une, en %.</summary>
        public int OfficerChance { get; set; } = 35;
        /// <summary>Chance que chaque cache prise en contienne une, en %.</summary>
        public int CacheChance { get; set; } = 15;
    }

    /// <summary>
    /// Pièces d'armes (étape 100), logique pure testée : comme dans XCOM 2, elles se trouvent sur le terrain. Un officier en laisse parfois une,
    /// un Ashrak toujours, et une cache peut en contenir une. Une au plus par mission, et d'abord une sorte que la base a peu.
    /// </summary>
    public static class CampaignModules
    {
        private const string OfficerKey = "officier";

        /// <summary>Chance de rapporter une pièce de cette mission, en %.</summary>
        public static int GetChance(MissionReport report, ModuleRules rules)
        {
            if (report == null || rules == null || rules.Ids.Count == 0)
            {
                return 0;
            }
            int chance = (report.cacheNaquadah > 0 ? rules.CacheChance : 0) + (report.cacheTrinium > 0 ? rules.CacheChance : 0);
            foreach (DefeatedEnemy defeated in report.defeatedEnemies)
            {
                if (defeated.count > 0 && defeated.typeKey == AshrakSpawn.Key)
                {
                    return 100;
                }
                chance += defeated.count > 0 && defeated.typeKey == OfficerKey ? rules.OfficerChance : 0;
            }
            return Math.Min(100, chance);
        }

        /// <summary>
        /// Pièce trouvée pendant cette mission (vide : aucune). Le tirage suit la graine de la mission : la recommencer ne le change pas.
        /// </summary>
        public static string Draw(CampaignState state, MissionReport report, ModuleRules rules, int seed)
        {
            int chance = GetChance(report, rules);
            var random = new Random(unchecked(seed * 53 + 100));
            if (chance <= 0 || random.Next(100) >= chance)
            {
                return string.Empty;
            }
            int fewest = int.MaxValue;
            var possible = new List<string>();
            foreach (string id in rules.Ids)
            {
                int owned = CountOwned(state, id);
                if (owned < fewest)
                {
                    fewest = owned;
                    possible.Clear();
                }
                if (owned == fewest)
                {
                    possible.Add(id);
                }
            }
            return possible[random.Next(possible.Count)];
        }

        /// <summary>Exemplaires de cette pièce que la base possède, en stock ou montés.</summary>
        public static int CountOwned(CampaignState state, string id)
        {
            int count = CampaignArmory.GetStock(state, id);
            foreach (SoldierRecord soldier in state.soldiers)
            {
                count += soldier.IsAlive && soldier.moduleId == id ? 1 : 0;
            }
            return count;
        }
    }
}
