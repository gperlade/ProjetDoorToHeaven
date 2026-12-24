using System;
using System.Collections.Generic;

namespace DoorToHeaven.Maps
{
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
            // Étape 40d : la même taille pour tous les types (le site et l'objectif restent à la même distance de la porte).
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
            // Étape 40c : chances de chaque sorte selon l'environnement (égales en forêt : mêmes tirages qu'avant).
            // Étape 40d : un artefact est plutôt dans un temple, un prisonnier dans un camp… (élimination : tirage inchangé).
            settings.Mission = type;
            settings.Site = ChooseSite(random, MissionTypeRules.ApplySiteFactors(type, settings.SiteWeights));
            settings.IsolatedStructureCount = random.Next(3, 7);
            return settings;
        }

        /// <summary>Les sortes de sites que peut recevoir une carte générée (étape 40b).</summary>
        public static readonly SiteKind[] SiteKinds =
            { SiteKind.Village, SiteKind.RuinedTemple, SiteKind.Temple, SiteKind.JaffaCamp, SiteKind.EarthOutpost };

        /// <summary>
        /// Site principal tiré au hasard parmi les cinq sortes. weights (étape 40c) : chances de chaque sorte, dans l'ordre de SiteKinds
        /// (par exemple 2, 3, 3, 3, 1 : l'avant-poste terrien sort 1 fois sur 12). Null ou toutes égales : chances égales.
        /// </summary>
        public static SiteKind ChooseSite(MapRandom random, int[] weights = null)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }
            int total = 0;
            bool allEqual = true;
            for (int i = 0; i < SiteKinds.Length; i++)
            {
                total += SiteWeight(weights, i);
                allEqual &= SiteWeight(weights, i) == SiteWeight(weights, 0);
            }
            if (weights == null || allEqual || total <= 0)
            {
                return SiteKinds[random.Next(0, SiteKinds.Length)];
            }
            int roll = random.Next(0, total);
            for (int i = 0; i < SiteKinds.Length; i++)
            {
                roll -= SiteWeight(weights, i);
                if (roll < 0)
                {
                    return SiteKinds[i];
                }
            }
            return SiteKinds[SiteKinds.Length - 1];
        }

        private static int SiteWeight(int[] weights, int index)
        {
            return weights != null && index < weights.Length ? Math.Max(0, weights[index]) : 0;
        }

        // ------------------------------------------------------------------
        // Étape 40c : particularités tirées de la description de l'adresse
        // ------------------------------------------------------------------

        /// <summary>Part de la carte couverte par les mares d'un marais, la mer d'un littoral, la lave d'un plateau volcanique.</summary>
        public const float PondCoverage = 0.08f;
        public const float SeaCoverage = 0.12f;
        public const float LavaCoverage = 0.05f;

        /// <summary>
        /// Applique aux réglages de l'environnement la particularité de la carte : canyon (plus de falaises et de hauteurs),
        /// végétation dense (plus d'arbres), terrain ouvert (moins d'arbres, autant de rochers), et l'eau ou la lave.
        /// </summary>
        public static void ApplyVariant(MapGenerationSettings settings, TerrainVariant terrain, LiquidKind liquid)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
            switch (terrain)
            {
                case TerrainVariant.Canyon:
                    settings.MaxLevel = Math.Max(2, settings.MaxLevel);
                    settings.HillCoverage = Math.Min(0.45f, Math.Max(0.36f, settings.HillCoverage * 1.7f));
                    settings.HighGroundShare = Math.Max(0.5f, settings.HighGroundShare);
                    settings.ReliefScale = Math.Max(6f, settings.ReliefScale * 0.85f);
                    // Les grandes hauteurs coupées du reste sont reliées par une rampe plutôt qu'aplanies.
                    settings.ConnectIsolatedHighGround = true;
                    break;
                case TerrainVariant.Dense:
                    settings.TreeDensity *= 1.8f;
                    settings.ForestPatchiness *= 0.7f;
                    break;
                case TerrainVariant.Open:
                    settings.TreeDensity *= 0.35f;
                    break;
            }
            settings.Liquid = liquid;
            settings.LiquidCoverage = liquid == LiquidKind.Sea ? SeaCoverage : liquid == LiquidKind.Lava ? LavaCoverage : PondCoverage;
        }
    }
}
