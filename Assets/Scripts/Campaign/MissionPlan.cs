using System;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Mission en cours (étape 40), gardée dans la partie : la graine de la carte générée, le type de mission et l'environnement,
    /// ou la carte de test faite à la main. « Recommencer la mission » et une sauvegarde faite au départ redonnent donc la même carte ;
    /// une nouvelle visite de l'adresse en donne une autre.
    /// </summary>
    [Serializable]
    public sealed class MissionPlan
    {
        /// <summary>Graine de la carte générée (0 : pas de carte générée).</summary>
        public int seed;
        public MissionType type = MissionType.Elimination;
        /// <summary>Identifiant de l'environnement (« forest »), voir MapEnvironmentData.</summary>
        public string environmentId = string.Empty;
        /// <summary>Mission de test (provisoire) : la carte faite à la main ForestTest au lieu d'une carte générée.</summary>
        public bool testMap;

        /// <summary>Faux pour une mission commencée avant l'étape 40 (sauvegarde ancienne) : elle se joue sur la carte de test.</summary>
        public bool IsSet => testMap || seed != 0;

        public MissionPlan Clone() => (MissionPlan)MemberwiseClone();
    }

    /// <summary>Préparation de la mission au départ par la porte (étape 40).</summary>
    public static class MissionPlanner
    {
        /// <summary>Environnement des cartes générées tant que les autres environnements n'existent pas.</summary>
        public const string DefaultEnvironment = "forest";

        /// <summary>
        /// Mission vers cette destination : élimination en forêt pour l'instant (le type de mission et l'environnement
        /// selon la description de l'adresse viendront avec les étapes suivantes), ou carte de test.
        /// </summary>
        public static MissionPlan CreatePlan(IGateDestination destination, bool testMap, int seed)
        {
            return new MissionPlan
            {
                seed = testMap ? 0 : (seed != 0 ? seed : 1),
                type = MissionType.Elimination,
                environmentId = DefaultEnvironment,
                testMap = testMap
            };
        }

        /// <summary>Nouvelle graine au hasard (jamais 0).</summary>
        public static int NewSeed(Random random)
        {
            return (random ?? new Random()).Next(1, int.MaxValue);
        }

        /// <summary>Vrai pour la mission de test proposée par la porte (destination fixe marquée « carte de test »).</summary>
        public static bool UsesTestMap(IGateDestination destination)
        {
            return destination is GateDestination fixedDestination && fixedDestination.UsesTestMap;
        }
    }
}
