using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>Fiches des Réplicateurs (étape 85), rangées dans EnemyForces.asset pour que la scène de mission les trouve sans être reconstruite.</summary>
    [Serializable]
    public sealed class InfestationSettings
    {
        [Tooltip("Petit Réplicateur : l'essaim.")]
        public EnemyTypeData replicator;
        [Tooltip("Mère : elle garde le site et fabrique les autres.")]
        public EnemyTypeData mother;

        /// <summary>Fiche de cette clé (null : ce n'est pas un Réplicateur, ou la fiche manque).</summary>
        public EnemyTypeData Find(string key)
        {
            return replicator != null && replicator.Key == key ? replicator : mother != null && mother.Key == key ? mother : null;
        }
    }

    /// <summary>
    /// Mission sur un monde envahi par les Réplicateurs (étape 85), logique pure testée. Pas un seul Goa'uld : une Mère garde le site, de petits
    /// groupes courent sur la carte, et la Mère en fabrique d'autres tant qu'elle est debout. Comme les « Perdus » de XCOM 2, chacun est
    /// fragile, et en détruire un d'un tir rend le point d'action.
    /// </summary>
    public static class InfestationRules
    {
        public const string ReplicatorKey = "replicateur";
        public const string MotherKey = "mere";

        /// <summary>Taille de l'essaim, de 0 à ce nombre : elle monte chaque fois qu'un monde envahi est abandonné.</summary>
        public const int MaxSwarm = 3;
        /// <summary>Phases ennemies de repos entre deux séries : une série tous les deux tours.</summary>
        public const int RestTurns = 0;
        /// <summary>Les ennemis sont nommés par une lettre : 16 au départ et 9 fabriqués ensuite, pas plus.</summary>
        public const int MaxCopies = 9;

        /// <summary>Mot qui, dans la description d'une adresse, annonce les Réplicateurs.</summary>
        private const string Word = "réplicateur";

        public static bool IsInfested(string description)
        {
            return !string.IsNullOrEmpty(description) && description.IndexOf(Word, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Missions possibles : ni prisonnier ni chef à prendre, ni village à défendre.</summary>
        public static MissionType GetMission(MissionType wanted)
        {
            return wanted == MissionType.Sabotage || wanted == MissionType.Recovery ? wanted : MissionType.Elimination;
        }

        /// <summary>Un village ou des ruines, jamais un camp jaffa.</summary>
        public static SiteKind GetSite(int seed) => (seed & 1) == 0 ? SiteKind.Village : SiteKind.RuinedTemple;

        /// <summary>Réplicateurs d'un groupe : 4, un de plus pour un grand essaim tant qu'il n'y a que trois groupes.</summary>
        public static int GetGroupSize(int level, int swarm)
        {
            return GetGroupCount(level) > 3 || ClampSwarm(swarm) < 2 ? 4 : 5;
        }

        private static int GetGroupCount(int level) => EnemyForceRules.ClampLevel(level) >= 6 ? 4 : 3;

        /// <summary>Le groupe de la Mère d'abord, sur le site, puis ceux qui sont dispersés.</summary>
        public static List<string[]> CreateGroups(int level, int swarm)
        {
            int size = GetGroupSize(level, swarm);
            var groups = new List<string[]>();
            for (int i = 0; i < GetGroupCount(level); i++)
            {
                var group = new string[size];
                for (int j = 0; j < size; j++)
                {
                    group[j] = i == 0 && j == 0 ? MotherKey : ReplicatorKey;
                }
                groups.Add(group);
            }
            return groups;
        }

        /// <summary>Réplicateurs fabriqués à chaque série.</summary>
        public static int GetCopiesPerWave(int level, int swarm)
        {
            return EnemyForceRules.ClampLevel(level) >= 4 || ClampSwarm(swarm) >= 1 ? 3 : 2;
        }

        /// <summary>Séries que la Mère peut fabriquer avant d'être à court de métal.</summary>
        public static int GetWaveCount(int level, int swarm)
        {
            int waves = 2 + (EnemyForceRules.ClampLevel(level) >= 4 ? 1 : 0) + (ClampSwarm(swarm) >= 1 ? 1 : 0);
            return Math.Min(waves, MaxCopies / GetCopiesPerWave(level, swarm));
        }

        /// <summary>Réplicateurs d'une vague au plus : les ennemis sont nommés par une lettre, et la base peut en voir passer quatre.</summary>
        public const int MaxAssault = 6;

        /// <summary>
        /// Étape 129 : une vague de l'attaque de la base. L'essaim passe la porte, de plus en plus nombreux ; la Mère ferme la marche.
        /// wave : numéro de la vague, à partir de 0.
        /// </summary>
        public static List<string> CreateAssault(int level, int swarm, int wave, int waveCount, int squadSize)
        {
            int size = 4 + (EnemyForceRules.ClampLevel(level) >= 5 ? 1 : 0) + (ClampSwarm(swarm) >= 3 ? 1 : 0) + (wave >= waveCount / 2 ? 1 : 0) - (squadSize <= 2 ? 1 : 0);
            var keys = new List<string>();
            for (int i = 0; i < Math.Min(MaxAssault, size); i++)
            {
                keys.Add(i == 0 && wave == waveCount - 1 ? MotherKey : ReplicatorKey);
            }
            return keys;
        }

        /// <summary>Remplace les ennemis tirés d'après la menace par l'essaim. À appeler après MissionMapRules.CreateSettings.</summary>
        public static void Apply(MapGenerationSettings settings, int seed, int level, int swarm)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
            settings.EnemyGroups = CreateGroups(level, swarm);
            settings.GroupBehaviors = EnemyGroupRules.Draw(settings.EnemyGroups.Count, level, new MapRandom(unchecked(seed * 61 + 211)));
            for (int i = 0; i < settings.GroupBehaviors.Count; i++)
            {
                if (settings.GroupBehaviors[i] == EnemyGroupBehavior.Sentinel)
                {
                    settings.GroupBehaviors[i] = EnemyGroupBehavior.Patrol; // aucun besoin de radio : ils pensent ensemble (EnemyAwareness)
                }
            }
            settings.GroupBehaviors[0] = EnemyGroupBehavior.Post; // la Mère et ses gardiens restent sur le site
        }

        public static int ClampSwarm(int swarm) => Math.Max(0, Math.Min(MaxSwarm, swarm));
    }
}
