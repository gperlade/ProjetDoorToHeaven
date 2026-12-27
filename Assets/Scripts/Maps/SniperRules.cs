using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Tireur d'élite jaffa (étape 137), logique pure testée : dans quelles missions il y en a un, et sa place parmi les ennemis. Il remplace un garde
    /// ordinaire du site, et monte sur un toit s'il y en a un (LookoutRules). Sa façon de tirer est dans UnitPreparedShot.
    /// </summary>
    public static class SniperRules
    {
        public const string Key = "tireur";

        /// <summary>Niveau de menace à partir duquel l'ennemi a des tireurs d'élite, puis en a plus souvent.</summary>
        public const int MinLevel = 3;
        public const int FrequentLevel = 6;
        public const int FrequentBonus = 20;

        /// <summary>Gardes qu'il peut remplacer : les simples guerriers. Un chef, un Unas ou un super-soldat garde sa place.</summary>
        private static readonly string[] ReplacedKeys = { "jaffa", "zat", "elite" };

        /// <summary>
        /// Un tireur d'élite dans cette mission ? D'après sa graine, dans les mêmes missions qu'un canon : l'ennemi tient un terrain ouvert. Avant le
        /// niveau 6, jamais avec un prêtre : une seule menace particulière à la fois. À appeler quand le reste du plan est prêt.
        /// </summary>
        public static bool Draw(MissionPlan plan, int chance)
        {
            if (!CannonRules.IsPossible(plan) || plan.threatLevel < MinLevel || chance <= 0 || (plan.priest && plan.threatLevel < FrequentLevel && chance < 100))
            {
                return false;
            }
            var random = new MapRandom(unchecked(plan.seed * 107 + 853)); // suite à part : la carte et les autres ennemis ne changent pas
            return random.Next(0, 100) < chance + (plan.threatLevel >= FrequentLevel ? FrequentBonus : 0);
        }

        /// <summary>
        /// Met le tireur à la place du dernier garde ordinaire du site, sinon d'un autre groupe ; jamais d'un chef. À appeler après les canons et
        /// le prêtre ; la sonde fait le même calcul. Sans garde qui convient, rien ne change.
        /// </summary>
        public static void Apply(MapGenerationSettings settings, MissionPlan plan)
        {
            List<string[]> groups = settings?.EnemyGroups;
            if (groups == null || plan == null || !plan.sniper)
            {
                return;
            }
            for (int i = 0; i < groups.Count; i++) // le premier groupe garde le site
            {
                for (int place = (groups[i]?.Length ?? 0) - 1; place > 0; place--)
                {
                    if (Array.IndexOf(ReplacedKeys, groups[i][place]) >= 0)
                    {
                        var changed = (string[])groups[i].Clone(); // le tableau vient peut-être du fichier des groupes
                        changed[place] = Key;
                        groups[i] = changed;
                        return;
                    }
                }
            }
        }
    }
}
