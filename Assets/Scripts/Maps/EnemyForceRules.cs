using System;
using System.Collections.Generic;

namespace DoorToHeaven.Maps
{
    /// <summary>Un groupe d'ennemis possible (étape 40e) : ses membres, et les niveaux de menace où il peut apparaître.</summary>
    public sealed class EnemyForceGroup
    {
        /// <summary>Clés des types (« jaffa », « officier »…), le chef d'abord.</summary>
        public readonly string[] Members;
        public readonly int MinLevel;
        public readonly int MaxLevel;
        /// <summary>Chances d'être tiré, par rapport aux autres groupes possibles.</summary>
        public readonly int Weight;
        /// <summary>Vrai : garde le site principal (premier groupe de la carte). Faux : groupe dispersé.</summary>
        public readonly bool GuardsSite;
        /// <summary>Vrai : une seule fois par mission (groupes les plus dangereux).</summary>
        public readonly bool OncePerMission;

        public EnemyForceGroup(string[] members, int minLevel, int maxLevel, int weight, bool guardsSite = false, bool oncePerMission = false)
        {
            Members = members ?? Array.Empty<string>();
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            Weight = Math.Max(0, weight);
            GuardsSite = guardsSite;
            OncePerMission = oncePerMission;
        }

        public bool IsAvailable(int level) => Members.Length > 0 && Weight > 0 && level >= MinLevel && level <= MaxLevel;
    }

    /// <summary>Tous les groupes d'ennemis possibles. En jeu, ils viennent du fichier EnemyForces.asset (EnemyForceData).</summary>
    public sealed class EnemyForceTable
    {
        public readonly IReadOnlyList<EnemyForceGroup> Groups;

        public EnemyForceTable(IReadOnlyList<EnemyForceGroup> groups)
        {
            Groups = groups ?? Array.Empty<EnemyForceGroup>();
        }

        /// <summary>
        /// Valeurs de départ : guerriers jaffas et gardes au zat au début, puis Unas (2), Goa'uld (4), gardes d'élite (5)
        /// et super-soldats (6). Les petits groupes du début disparaissent peu à peu.
        /// </summary>
        public static EnemyForceTable CreateDefault()
        {
            return new EnemyForceTable(new[]
            {
                // Garde du site
                Site(1, 3, 3, "officier", "jaffa"),
                Site(1, 4, 1, "officier", "zat"),
                Site(2, 5, 3, "officier", "jaffa", "jaffa"),
                Site(3, 6, 2, "officier", "jaffa", "zat"),
                Site(4, 8, 2, "goauld", "jaffa", "jaffa"),
                Site(5, 8, 2, "officier", "elite", "zat"),
                Site(5, 8, 3, "goauld", "elite", "elite"),
                Site(7, 8, 3, "goauld", "kull", "elite"),
                // Groupes dispersés
                Group(1, 4, 3, "jaffa", "jaffa"),
                Group(1, 5, 3, "jaffa", "zat"),
                Group(2, 6, 2, "unas", "jaffa"),
                Group(3, 8, 3, "jaffa", "jaffa", "zat"),
                new EnemyForceGroup(new[] { "unas", "unas" }, 3, 8, 1, false, true),
                Group(5, 8, 3, "elite", "jaffa", "zat"),
                Group(5, 8, 2, "elite", "elite"),
                Group(6, 8, 2, "officier", "elite", "jaffa"),
                Group(6, 7, 2, "kull"),
                Group(7, 8, 2, "kull", "elite", "zat"),
                new EnemyForceGroup(new[] { "kull", "kull" }, 8, 8, 2, false, true)
            });
        }

        private static EnemyForceGroup Site(int minLevel, int maxLevel, int weight, params string[] members)
        {
            return new EnemyForceGroup(members, minLevel, maxLevel, weight, true);
        }

        private static EnemyForceGroup Group(int minLevel, int maxLevel, int weight, params string[] members)
        {
            return new EnemyForceGroup(members, minLevel, maxLevel, weight);
        }
    }

    /// <summary>
    /// Ennemis d'une mission selon le niveau de menace (étape 40e), de 1 (début de campagne) à 8. Comme le « force level » de XCOM 2 :
    /// il décide des groupes possibles et de leur nombre. Il n'est jamais montré au joueur (seulement écrit dans la Console).
    /// </summary>
    public static class EnemyForceRules
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 8;
        /// <summary>À partir de ce nombre de cases (56 × 56), une carte est grande et peut recevoir un groupe de plus.</summary>
        public const int LargeMapCells = 56 * 56;

        public static int ClampLevel(int level) => Math.Max(MinLevel, Math.Min(MaxLevel, level));

        /// <summary>Nombre de groupes : 3 au début ; un de plus sur une grande carte dès le niveau 5 ; 4 partout aux niveaux 7 et 8.</summary>
        public static int GetGroupCount(int level, int cells)
        {
            int clamped = ClampLevel(level);
            return clamped >= 7 || (clamped >= 5 && cells >= LargeMapCells) ? 4 : 3;
        }

        /// <summary>
        /// Tire les groupes d'une mission : d'abord celui qui garde le site, puis les groupes dispersés.
        /// La même graine et le même niveau redonnent les mêmes ennemis.
        /// </summary>
        public static List<string[]> Draw(EnemyForceTable table, int level, int cells, MapRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }
            table ??= EnemyForceTable.CreateDefault();
            int clamped = ClampLevel(level);
            int count = GetGroupCount(clamped, cells);
            var used = new HashSet<EnemyForceGroup>();
            var groups = new List<string[]>(count);
            for (int i = 0; i < count; i++)
            {
                EnemyForceGroup group = Choose(table, clamped, i == 0, used, random);
                if (group.OncePerMission)
                {
                    used.Add(group);
                }
                groups.Add((string[])group.Members.Clone());
            }
            return groups;
        }

        private static EnemyForceGroup Choose(EnemyForceTable table, int level, bool guardsSite, HashSet<EnemyForceGroup> used, MapRandom random)
        {
            int total = 0;
            foreach (EnemyForceGroup group in table.Groups)
            {
                total += IsPossible(group, level, guardsSite, used) ? group.Weight : 0;
            }
            if (total == 0)
            {
                return Fallback; // liste vide ou incomplète : la mission a quand même des ennemis
            }
            int roll = random.Next(0, total);
            foreach (EnemyForceGroup group in table.Groups)
            {
                if (!IsPossible(group, level, guardsSite, used))
                {
                    continue;
                }
                roll -= group.Weight;
                if (roll < 0)
                {
                    return group;
                }
            }
            return Fallback;
        }

        private static readonly EnemyForceGroup Fallback = new EnemyForceGroup(new[] { "jaffa", "jaffa" }, MinLevel, MaxLevel, 1);

        private static bool IsPossible(EnemyForceGroup group, int level, bool guardsSite, HashSet<EnemyForceGroup> used)
        {
            return group != null && group.GuardsSite == guardsSite && group.IsAvailable(level) && !used.Contains(group);
        }
    }
}
