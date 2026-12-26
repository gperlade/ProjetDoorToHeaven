using System;
using System.Collections.Generic;
using DoorToHeaven.AI;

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
        /// Réglages complets d'une carte : ceux de l'environnement, la taille et les ennemis tirés avec la graine,
        /// le nombre de soldats envoyés. threatLevel et forces (étape 40e) : niveau de menace et groupes d'ennemis possibles
        /// (null : valeurs de départ). Le niveau change les ennemis, pas la taille ni le site.
        /// </summary>
        public static MapGenerationSettings CreateSettings(MapGenerationSettings environment, MissionType type, int seed, int squadSize,
            int threatLevel = EnemyForceRules.MinLevel, EnemyForceTable forces = null)
        {
            MapGenerationSettings settings = environment != null ? environment.Clone() : new MapGenerationSettings();
            // Suite de tirages à part : changer le relief ou les obstacles ne change pas la taille ni les ennemis.
            var random = new MapRandom(unchecked(seed * 31 + 7919));
            (settings.Width, settings.Depth) = ChooseSize(type, random);
            settings.SquadSize = Math.Max(1, Math.Min(9, squadSize));
            int cells = settings.Width * settings.Depth;
            settings.EnemyGroups = EnemyForceRules.Draw(forces, threatLevel, cells, new MapRandom(unchecked(seed * 53 + 101)));
            settings.GroupBehaviors = EnemyGroupRules.Draw(settings.EnemyGroups.Count, threatLevel, new MapRandom(unchecked(seed * 61 + 211)));
            // Avant l'étape 40e, les ennemis étaient tirés ici. Ces tirages restent faits : une graine garde le même site.
            for (int i = cells >= EnemyForceRules.LargeMapCells ? 3 : 2; i > 0; i--)
            {
                random.Next(0, 3);
            }
            // Étape 40b : un site principal tiré parmi les cinq sortes, et quelques éléments isolés.
            // Étape 40c : chances de chaque sorte selon l'environnement (égales en forêt : mêmes tirages qu'avant).
            // Étape 40d : un artefact est plutôt dans un temple, un prisonnier dans un camp… (élimination : tirage inchangé).
            settings.Mission = type;
            settings.Site = ChooseSite(random, MissionTypeRules.ApplySiteFactors(type, settings.SiteWeights));
            settings.IsolatedStructureCount = random.Next(3, 7);
            if (type == MissionType.Defense)
            {
                // Étape 49 : personne sur la carte au départ, tous les ennemis arrivent par les anneaux (MissionMapBuilder).
                settings.EnemyGroups.Clear();
                settings.GroupBehaviors.Clear();
            }
            else if (type == MissionType.Evacuation)
            {
                // Étape 105 : occupés par la rafle, ni patrouilles ni sentinelles (EnemyTurnController.Raid les envoie vers les habitants).
                for (int i = 0; i < settings.GroupBehaviors.Count; i++)
                {
                    settings.GroupBehaviors[i] = EnemyGroupBehavior.Assault;
                }
            }
            else if (type == MissionType.Ambush)
            {
                AmbushRules.Apply(settings, forces, threatLevel, seed); // étape 122 : peu d'ennemis, placés sur le chemin de la porte
            }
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

        /// <summary>
        /// Mission de l'histoire (étape 48) : site imposé (None : celui qui a été tiré) et groupe qui garde ce site
        /// (vide : celui qui a été tiré). Les autres groupes restent tirés au hasard.
        /// </summary>
        public static void ApplyStory(MapGenerationSettings settings, SiteKind site, string[] siteGuards)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
            if (site != SiteKind.None)
            {
                settings.Site = site;
            }
            if (site == SiteKind.GoauldShip)
            {
                // Étape 84 : la taille du vaisseau ; les murs cachent l'escouade, les ennemis peuvent être plus près que dehors.
                settings.Width = ShipPlanner.Width;
                settings.Depth = ShipPlanner.Depth;
                settings.MinEnemyDistance = ShipPlanner.MinEnemyDistance;
            }
            if (siteGuards != null && siteGuards.Length > 0 && settings.EnemyGroups.Count > 0)
            {
                settings.EnemyGroups[0] = (string[])siteGuards.Clone();
            }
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
