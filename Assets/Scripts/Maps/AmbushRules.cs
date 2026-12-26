using System;
using System.Collections.Generic;
using DoorToHeaven.AI;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Embuscade sur le chemin du retour d'une expédition (étape 122), logique pure testée. Comme les embuscades des opérations secrètes de
    /// XCOM 2 : une très petite équipe commence loin de la porte et n'a pas à éliminer tout le monde, mais à rentrer. Elle a vu le piège à
    /// temps : elle commence dissimulée. Une patrouille la cherche sur le chemin, d'autres ennemis gardent la porte, et des renforts arrivent
    /// derrière elle une fois l'alerte donnée.
    /// </summary>
    public static class AmbushRules
    {
        /// <summary>Distance de marche entre le départ de l'équipe et la porte, en cases (de quoi tenir quatre à sept tours).</summary>
        public const int MinWalk = 22;
        public const int MaxWalk = 30;
        /// <summary>L'équipe se place à ce nombre de pas au plus de son point de départ.</summary>
        public const int StartRadius = 3;

        /// <summary>
        /// Patrouille sur le chemin : distance de marche depuis l'équipe, distance à vol d'oiseau (assez pour ne pas la voir d'entrée), et
        /// détour possible par rapport au chemin le plus court.
        /// </summary>
        public const int BlockersMinWalk = 14;
        public const int BlockersMaxWalk = 20;
        public const int BlockersMinDistance = 14;
        public const int MaxDetour = 8;
        /// <summary>Groupe qui garde la porte : distance de marche depuis la zone d'arrivée, et depuis l'équipe.</summary>
        public const int GateGuardsMinWalk = 3;
        public const int GateGuardsMaxWalk = 10;
        public const int GateGuardsMinSquadWalk = 14;

        /// <summary>Numéros des deux groupes.</summary>
        public const int BlockersGroup = 1;
        public const int GateGuardsGroup = 2;

        /// <summary>Tours de répit entre deux vagues de renforts, une fois l'alerte donnée.</summary>
        public const int RestTurns = 1;
        /// <summary>Jusqu'à ce niveau, les renforts arrivent un par un.</summary>
        public const int SingleWaveMaxLevel = 5;

        /// <summary>Vagues de renforts : une, puis deux à partir du niveau 3.</summary>
        public static int GetWaveCount(int level) => EnemyForceRules.ClampLevel(level) >= 3 ? 2 : 1;

        /// <summary>
        /// Nombre d'ennemis de chaque groupe, pour deux soldats : 2 et 1, puis 2 et 2 au niveau 6 (mesuré avec le robot : au-delà, deux
        /// soldats n'ont plus de chance). Un de plus en face par soldat supplémentaire (missions d'essai).
        /// </summary>
        public static (int blockers, int gateGuards) GetGroupSizes(int level, int squadSize)
        {
            int extra = Math.Max(0, squadSize - 2);
            return (2 + (extra + 1) / 2, (EnemyForceRules.ClampLevel(level) >= 6 ? 2 : 1) + extra / 2);
        }

        /// <summary>Remplace les ennemis tirés pour une mission ordinaire : les deux groupes, tirés comme des renforts de ce niveau.</summary>
        public static void Apply(MapGenerationSettings settings, EnemyForceTable forces, int level, int seed)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
            (int blockers, int gateGuards) = GetGroupSizes(level, settings.SquadSize);
            var random = new MapRandom(unchecked(seed * 103 + 827));
            settings.EnemyGroups = new List<string[]>
            {
                DrawGroup(forces, level, blockers, random), DrawGroup(forces, level, gateGuards, random)
            };
            settings.GroupBehaviors = new List<EnemyGroupBehavior> { EnemyGroupBehavior.Patrol, EnemyGroupBehavior.Post };
        }

        private static string[] DrawGroup(EnemyForceTable forces, int level, int size, MapRandom random)
        {
            var members = new List<string>(ReinforcementRules.DrawWave(forces, level, int.MaxValue, random, size));
            while (members.Count < size)
            {
                members.Add(MapLayout.DefaultEnemyType);
            }
            return members.ToArray();
        }
    }
}
