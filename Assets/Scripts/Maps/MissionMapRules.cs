using System;
using System.Collections.Generic;

namespace DoorToHeaven.Maps
{
    /// <summary>Type de mission (étape 40). Pour l'instant, seulement l'élimination ; récupération, sauvetage et sabotage suivront.</summary>
    public enum MissionType
    {
        /// <summary>Éliminer tous les ennemis.</summary>
        Elimination = 0
    }

    /// <summary>
    /// Règles qui préparent la génération d'une carte de mission (étape 40) : taille selon le type de mission
    /// (côtés de 48 ou 56 cases pour l'élimination, comme les cartes de XCOM), groupes d'ennemis.
    /// Le tirage utilise la graine de la mission : la même mission redonne la même taille et les mêmes ennemis.
    /// </summary>
    public static class MissionMapRules
    {
        /// <summary>Côtés possibles d'une carte d'élimination, en cases.</summary>
        public static readonly int[] EliminationSides = { 48, 56 };

        /// <summary>
        /// Groupes provisoires, en attendant l'étape sur la difficulté (ennemis selon l'avancement de la campagne) :
        /// un groupe de commandement (officier et guerrier), puis des paires de guerriers jaffas et de gardes au zat.
        /// </summary>
        private static readonly string[][] ProvisionalGroups =
        {
            new[] { "jaffa", "jaffa" },
            new[] { "jaffa", "zat" },
            new[] { "zat", "jaffa" }
        };

        /// <summary>Taille de la carte selon le type de mission.</summary>
        public static (int width, int depth) ChooseSize(MissionType type, MapRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }
            int[] sides = EliminationSides;
            return (sides[random.Next(0, sides.Length)], sides[random.Next(0, sides.Length)]);
        }

        /// <summary>
        /// Groupes d'ennemis provisoires : 3 groupes de 2 (4 groupes sur une carte de 56 × 56), dont un groupe de commandement
        /// avec l'officier jaffa. Les Unas, Goa'uld et super-soldats ne sont pas encore tirés (étape sur la difficulté).
        /// </summary>
        public static List<string[]> CreateProvisionalEnemyGroups(int width, int depth, MapRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }
            int groupCount = width * depth >= 56 * 56 ? 4 : 3;
            var groups = new List<string[]> { new[] { "officier", "jaffa" } };
            while (groups.Count < groupCount)
            {
                groups.Add((string[])ProvisionalGroups[random.Next(0, ProvisionalGroups.Length)].Clone());
            }
            return groups;
        }

        /// <summary>
        /// Réglages complets d'une carte : ceux de l'environnement, la taille et les ennemis tirés avec la graine,
        /// le nombre de soldats envoyés.
        /// </summary>
        public static MapGenerationSettings CreateSettings(MapGenerationSettings environment, MissionType type, int seed, int squadSize)
        {
            MapGenerationSettings settings = environment != null ? environment.Clone() : new MapGenerationSettings();
            // Suite de tirages à part : changer le relief ou les obstacles ne change pas la taille ni les ennemis.
            var random = new MapRandom(unchecked(seed * 31 + 7919));
            (settings.Width, settings.Depth) = ChooseSize(type, random);
            settings.SquadSize = Math.Max(1, Math.Min(9, squadSize));
            settings.EnemyGroups = CreateProvisionalEnemyGroups(settings.Width, settings.Depth, random);
            // Étape 40b : un site principal tiré parmi les cinq sortes, et quelques éléments isolés.
            settings.Site = ChooseSite(random);
            settings.IsolatedStructureCount = random.Next(3, 7);
            return settings;
        }

        /// <summary>Les sortes de sites que peut recevoir une carte générée (étape 40b).</summary>
        public static readonly SiteKind[] SiteKinds =
            { SiteKind.Village, SiteKind.RuinedTemple, SiteKind.Temple, SiteKind.JaffaCamp, SiteKind.EarthOutpost };

        /// <summary>Site principal tiré au hasard parmi les cinq sortes.</summary>
        public static SiteKind ChooseSite(MapRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }
            return SiteKinds[random.Next(0, SiteKinds.Length)];
        }
    }
}
