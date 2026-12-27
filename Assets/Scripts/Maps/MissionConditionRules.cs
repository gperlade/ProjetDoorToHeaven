using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Objectives;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Condition particulière d'une mission (étape 93), tirée au départ et gardée dans le plan de la mission : la météo du monde visité, ou
    /// ce qui se passe sur place. Les nombres sont sauvegardés : ne jamais les changer.
    /// </summary>
    public enum MissionCondition
    {
        [InspectorName("Aucune")] None = 0,
        [InspectorName("Pluie battante")] Rain = 1,
        [InspectorName("Tempête de sable")] Sandstorm = 2,
        [InspectorName("Blizzard")] Blizzard = 3,
        [InspectorName("Brouillard épais")] Fog = 4,
        [InspectorName("Faible gravité")] LowGravity = 5,
        [InspectorName("Éruption solaire")] SolarFlare = 6,
        [InspectorName("Dépôt de munitions")] AmmoDepot = 7,
        [InspectorName("Convoi de ravitaillement")] SupplyConvoy = 8,
        [InspectorName("Garnison renforcée")] Garrison = 9
    }

    /// <summary>
    /// Règles des conditions de mission (étape 93), logique pure testée, sur le modèle des « sitreps » de XCOM 2 : un seul effet marquant par
    /// condition, le même pour les deux camps (sauf la garnison, qui rapporte une prime). La sonde les annonce avant le départ.
    /// </summary>
    public static class MissionConditionRules
    {
        /// <summary>La vue n'est jamais réduite davantage, même par une nuit de tempête (20 cases → 10).</summary>
        public const float MinVisionFactor = 0.5f;
        public const float FogVisionFactor = 0.6f;
        public const float StormVisionFactor = 0.75f;
        /// <summary>Sous la pluie, un garde au repos remarque une escouade discrète de moins loin.</summary>
        public const float RainNoticeFactor = 0.7f;
        /// <summary>Dans la tempête de sable, un tir de loin (au-delà de LongShotCells) a moins de chances de toucher.</summary>
        public const int LongShotPenalty = 15;
        public const float LongShotCells = 8f;
        public const int LowGravityMovement = 2;
        public const int LowGravityThrow = 4;
        public const int BlizzardMovement = -1;
        /// <summary>Part des caisses et des tonneaux remplacés par des conteneurs et des fûts qui explosent.</summary>
        public const float AmmoDepotShare = 0.7f;
        /// <summary>Tas de caisses et de fûts en plus dans un dépôt de munitions.</summary>
        public const int AmmoDepotClusters = 6;
        /// <summary>Niveau de menace à partir duquel une garnison peut être renforcée, et ennemis en plus.</summary>
        public const int GarrisonMinLevel = 2;
        public const int GarrisonMaxSize = 3;

        // ------------------------------------------------------------------
        // Tirage
        // ------------------------------------------------------------------

        /// <summary>Condition de cette mission, tirée d'après sa graine (None le plus souvent selon chance, de 0 à 100).</summary>
        public static MissionCondition Draw(MissionPlan plan, int chance)
        {
            if (plan == null || !plan.IsSet)
            {
                return MissionCondition.None;
            }
            // Suite de tirages à part : elle ne change rien à la carte ni aux ennemis.
            var random = new MapRandom(unchecked(plan.seed * 67 + 389));
            if (random.Next(0, 100) >= chance)
            {
                return MissionCondition.None;
            }
            var options = new List<(MissionCondition condition, int weight)>();
            int total = 0;
            foreach (MissionCondition condition in (MissionCondition[])Enum.GetValues(typeof(MissionCondition)))
            {
                int weight = IsPossible(plan, condition) ? GetWeight(plan, condition) : 0;
                if (weight > 0)
                {
                    options.Add((condition, weight));
                    total += weight;
                }
            }
            int roll = total > 0 ? random.Next(0, total) : 0;
            foreach ((MissionCondition condition, int weight) in options)
            {
                roll -= weight;
                if (roll < 0)
                {
                    return condition;
                }
            }
            return MissionCondition.None;
        }

        public static bool IsWeather(MissionCondition condition)
        {
            return condition >= MissionCondition.Rain && condition <= MissionCondition.Fog;
        }

        /// <summary>
        /// Vrai si la condition a un sens dans cette mission : la météo du bon climat, jamais sous terre ni à bord d'un vaisseau ; pas de garnison
        /// ni de convoi là où il n'y a pas d'ennemi au départ ; une éruption solaire seulement quand l'ennemi compte sur des renforts.
        /// </summary>
        public static bool IsPossible(MissionPlan plan, MissionCondition condition)
        {
            if (plan == null || !plan.IsSet || plan.testMap || plan.IsInsideBase || plan.IsInsideShip)
            {
                return false;
            }
            bool defense = plan.type == MissionType.Defense || plan.type == MissionType.Ambush;
            switch (condition)
            {
                case MissionCondition.Rain:
                    return plan.environmentId == EnvironmentChoice.Forest && !MissionTypeRules.IsEnemyAttack(plan.type); // en défense, personne n'approche en silence
                case MissionCondition.Fog:
                    return plan.environmentId != EnvironmentChoice.Desert;
                case MissionCondition.Sandstorm:
                    return plan.environmentId == EnvironmentChoice.Desert;
                case MissionCondition.Blizzard:
                    return plan.environmentId == EnvironmentChoice.Snow;
                case MissionCondition.LowGravity:
                    return true;
                case MissionCondition.AmmoDepot:
                    return !plan.infested;
                case MissionCondition.SolarFlare:
                    return !plan.infested && !defense && ReinforcementRules.GetWaveCount(plan.type, plan.threatLevel) > 0;
                case MissionCondition.SupplyConvoy:
                    return !plan.infested && !MissionTypeRules.IsEnemyAttack(plan.type); // il faut des caches
                case MissionCondition.Garrison:
                    // Une mission de l'histoire choisit elle-même ses gardes.
                    return !plan.infested && !defense && plan.threatLevel >= GarrisonMinLevel && (plan.siteGuards == null || plan.siteGuards.Length == 0);
                default:
                    return false;
            }
        }

        /// <summary>La météo sort à peu près une fois sur deux ; un monde brumeux a surtout du brouillard.</summary>
        private static int GetWeight(MissionPlan plan, MissionCondition condition)
        {
            switch (condition)
            {
                case MissionCondition.Rain: return plan.misty ? 1 : 4;
                case MissionCondition.Fog: return plan.misty ? 5 : 2;
                case MissionCondition.Sandstorm: return 6;
                case MissionCondition.Blizzard: return 4;
                case MissionCondition.LowGravity: return 1;
                case MissionCondition.SolarFlare: return 1;
                case MissionCondition.AmmoDepot: return 2;
                default: return 1;
            }
        }

        // ------------------------------------------------------------------
        // Effets
        // ------------------------------------------------------------------

        /// <summary>Multiplicateur de la distance de vue des deux camps, moment de la journée compris.</summary>
        public static float GetVisionFactor(MissionCondition condition, TimeOfDay time)
        {
            float weather = condition == MissionCondition.Fog ? FogVisionFactor
                : condition == MissionCondition.Sandstorm || condition == MissionCondition.Blizzard ? StormVisionFactor : 1f;
            return Math.Max(MinVisionFactor, TimeOfDayRules.VisionFactor(time) * weather);
        }

        /// <summary>Multiplicateur de la distance à laquelle un garde au repos remarque une escouade discrète.</summary>
        public static float GetNoticeFactor(MissionCondition condition) => condition == MissionCondition.Rain ? RainNoticeFactor : 1f;

        /// <summary>Cases ajoutées (ou retirées) à chaque déplacement, pour tout le monde.</summary>
        public static int GetMovementBonus(MissionCondition condition)
        {
            return condition == MissionCondition.LowGravity ? LowGravityMovement : condition == MissionCondition.Blizzard ? BlizzardMovement : 0;
        }

        /// <summary>Cases ajoutées à la portée des grenades et des objets lancés.</summary>
        public static int GetThrowBonus(MissionCondition condition) => condition == MissionCondition.LowGravity ? LowGravityThrow : 0;

        /// <summary>Malus d'un tir à cette distance, en points de pourcentage (0 : aucun).</summary>
        public static int GetShotPenalty(MissionCondition condition, float distanceInCells)
        {
            return condition == MissionCondition.Sandstorm && distanceInCells > LongShotCells ? LongShotPenalty : 0;
        }

        /// <summary>L'éruption solaire coupe les transmissions : ni renforts, ni planeur, ni sentinelle qui prévient les autres, ni Asgard.</summary>
        public static bool CutsTransmissions(MissionCondition condition) => condition == MissionCondition.SolarFlare;

        /// <summary>Contenu d'une cache multiplié par ce nombre.</summary>
        public static int GetCacheFactor(MissionCondition condition) => condition == MissionCondition.SupplyConvoy ? 2 : 1;

        /// <summary>
        /// Garnison renforcée : un groupe de plus, tiré comme une vague de renforts. Dépôt de munitions : des tas de caisses en plus.
        /// À appeler après ApplyStory et avant l'Ashrak ; la sonde fait le même calcul.
        /// </summary>
        public static void Apply(MapGenerationSettings settings, MissionPlan plan, EnemyForceTable forces)
        {
            if (settings == null || plan == null)
            {
                return;
            }
            settings.DepotClusterCount = plan.condition == MissionCondition.AmmoDepot ? AmmoDepotClusters : 0;
            if (plan.condition != MissionCondition.Garrison)
            {
                return;
            }
            string[] members = ReinforcementRules.DrawWave(forces, plan.threatLevel, 4, new MapRandom(unchecked(plan.seed * 73 + 157)), GarrisonMaxSize);
            AshrakSpawn.AddGroup(settings, members, EnemyGroupBehavior.Post);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static string GetName(MissionCondition condition)
        {
            switch (condition)
            {
                case MissionCondition.Rain: return "Pluie battante";
                case MissionCondition.Sandstorm: return "Tempête de sable";
                case MissionCondition.Blizzard: return "Blizzard";
                case MissionCondition.Fog: return "Brouillard épais";
                case MissionCondition.LowGravity: return "Faible gravité";
                case MissionCondition.SolarFlare: return "Éruption solaire";
                case MissionCondition.AmmoDepot: return "Dépôt de munitions";
                case MissionCondition.SupplyConvoy: return "Convoi de ravitaillement";
                case MissionCondition.Garrison: return "Garnison renforcée";
                default: return string.Empty;
            }
        }

        /// <summary>Ce qui raccourcit la vue en ce moment, pour l'écrire après une distance : le temps qu'il fait, sinon la nuit.</summary>
        public static string GetDarkness(MissionCondition condition)
        {
            switch (condition)
            {
                case MissionCondition.Fog: return "brouillard";
                case MissionCondition.Sandstorm: return "tempête de sable";
                case MissionCondition.Blizzard: return "blizzard";
                default: return "nuit";
            }
        }

        /// <summary>Effet en une courte phrase, sans majuscule ni point.</summary>
        public static string GetEffect(MissionCondition condition)
        {
            switch (condition)
            {
                case MissionCondition.Rain: return "les gardes au repos vous remarquent de moins loin";
                case MissionCondition.Sandstorm: return $"on voit moins loin, −{LongShotPenalty} pour toucher au-delà de {LongShotCells:0} cases";
                case MissionCondition.Blizzard: return "on voit moins loin, chaque déplacement perd 1 case";
                case MissionCondition.Fog: return "personne ne voit à plus de 12 cases";
                case MissionCondition.LowGravity: return $"+{LowGravityMovement} cases par déplacement, +{LowGravityThrow} cases pour les lancers";
                case MissionCondition.SolarFlare: return "transmissions coupées, aucun renfort ennemi, aucune aide des Asgard";
                case MissionCondition.AmmoDepot: return "la plupart des caisses et des fûts explosent";
                case MissionCondition.SupplyConvoy: return "les caches contiennent deux fois plus de matériaux";
                case MissionCondition.Garrison: return "un groupe ennemi de plus, une prime en cas de victoire";
                default: return string.Empty;
            }
        }

        /// <summary>« Pluie battante : les gardes au repos vous remarquent de moins loin » ; vide sans condition.</summary>
        public static string Format(MissionCondition condition)
        {
            return condition == MissionCondition.None ? string.Empty : $"{GetName(condition)} : {GetEffect(condition)}";
        }
    }
}
