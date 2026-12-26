using System;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Règles de l'évacuation d'un village (étape 105, logique pure testée), comme les missions de terreur et de représailles de XCOM : les
    /// Jaffas emmènent les habitants par les anneaux, un par tour. Un soldat qui passe à côté d'un villageois l'envoie vers la porte.
    /// Gagné quand assez d'habitants sont sauvés ; perdu quand il n'en reste plus assez.
    /// </summary>
    public static class EvacuationRules
    {
        /// <summary>Habitants sur la carte, et nombre à sauver pour réussir.</summary>
        public const int VillagerCount = 12;
        public const int Needed = 5;

        /// <summary>Habitants déjà en fuite, entre la porte et le village ; distance de marche depuis la zone d'arrivée.</summary>
        public const int FleeingCount = 4;
        public const int FleeingMinDistance = 9;
        public const int FleeingMaxDistance = 20;

        /// <summary>Écart entre deux habitants, en cases.</summary>
        public const float MinGap = 3f;

        /// <summary>Premier tour à la fin duquel l'ennemi emmène quelqu'un.</summary>
        public const int FirstTurn = 3;

        /// <summary>Niveau de menace à partir duquel l'ennemi emmène quelqu'un à chaque tour ; avant, il souffle un tour sur trois.</summary>
        public const int SteadyLevel = 5;

        /// <summary>Tous sauvés, ou presque : confiance en plus.</summary>
        public const int NearlyAll = VillagerCount - 2;
        public const int NearlyAllConfidence = 2;

        /// <summary>Habitants emmenés au plus à la fin de ce tour.</summary>
        public static int GetTaken(int level, int turn)
        {
            return turn < FirstTurn || (EnemyForceRules.ClampLevel(level) < SteadyLevel && (turn - FirstTurn) % 3 == 2) ? 0 : 1;
        }

        /// <summary>Perdu : il n'en reste plus assez, même en sauvant tous les autres.</summary>
        public static bool IsFailed(int total, int lost) => total - lost < Math.Min(Needed, total);

        public static bool IsDone(int total, int saved) => saved >= Math.Min(Needed, total);

        /// <summary>Naquadah offert en plus : 1 par habitant sauvé au-delà du nécessaire.</summary>
        public static int GetExtraGift(int saved) => Math.Max(0, saved - Needed);

        public static int GetExtraConfidence(int saved) => saved >= NearlyAll ? NearlyAllConfidence : 0;

        /// <summary>« Sauvés : 3 / 5   Restants : 5   Emmenés : 2 ».</summary>
        public static string FormatCount(int saved, int remaining, int lost)
        {
            return $"<b>Sauvés : {saved} / {Needed}</b>   Restants : {remaining}   Perdus : {lost}";
        }
    }
}
