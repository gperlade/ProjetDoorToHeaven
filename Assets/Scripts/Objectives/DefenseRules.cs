using System;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Règles d'une mission de défense (étape 49, logique pure testée) : protéger le générateur d'un village allié jusqu'à ce que son
    /// bouclier soit levé. Tous les ennemis arrivent par les anneaux de transport, en vagues ; dans chaque vague, un ennemi sur deux
    /// court vers le générateur, les autres se battent normalement.
    /// </summary>
    public static class DefenseRules
    {
        /// <summary>Points rendus au générateur par une réparation, et nombre de réparations par mission.</summary>
        public const int RepairAmount = 4;
        public const int MaxRepairs = 3;

        /// <summary>Explosion du générateur détruit : rayon en cases et dégâts à tous les personnages de la zone.</summary>
        public const int BlastRadius = 2;
        public const int BlastDamage = 3;

        /// <summary>Tours entre l'arrivée de la dernière vague et la levée du bouclier.</summary>
        public const int TurnsAfterLastWave = 3;

        /// <summary>Distance recherchée entre les anneaux et le générateur, en cases.</summary>
        public const float RingDistance = 12f;

        /// <summary>
        /// Nombre de vagues selon le niveau de menace : 3, puis 4 à partir du niveau 3, puis 5 à partir du niveau 6
        /// (une de plus depuis l'étape 70 : ces missions étaient les plus faciles du jeu).
        /// </summary>
        public static int GetWaveCount(int level)
        {
            int clamped = EnemyForceRules.ClampLevel(level);
            return clamped >= 6 ? 5 : clamped >= 3 ? 4 : 3;
        }

        /// <summary>Tours de répit entre l'arrivée d'une vague et l'annonce de la suivante (aucun à partir du niveau 3).</summary>
        public static int GetRestTurns(int level)
        {
            return EnemyForceRules.ClampLevel(level) >= 3 ? 0 : 1;
        }

        /// <summary>
        /// Tour à la fin duquel le bouclier se lève. La première vague est annoncée à la fin du tour 1 et arrive à la fin du tour 2 ;
        /// la suivante est annoncée après le répit et arrive un tour plus tard. Niveaux 1 à 5 : tour 11 ; niveau 6 et plus : tour 13.
        /// </summary>
        public static int GetShieldTurn(int level)
        {
            int lastArrival = 2 + (GetWaveCount(level) - 1) * (2 + GetRestTurns(level));
            return lastArrival + TurnsAfterLastWave;
        }

        /// <summary>Points du générateur : 13 au niveau 1, 20 au niveau 8 (les ennemis frappent plus fort).</summary>
        public static int GetDeviceHealth(int level)
        {
            return 12 + EnemyForceRules.ClampLevel(level);
        }

        /// <summary>Vrai si le membre n° index de la vague (à partir de 0) court vers le générateur au lieu de se battre.</summary>
        public static bool IsAttacker(int index)
        {
            return index >= 0 && index % 2 == 0;
        }

        /// <summary>« Bouclier prêt dans 5 tours », « Bouclier prêt à la fin de ce tour ».</summary>
        public static string FormatShield(int turnsLeft)
        {
            return turnsLeft <= 1 ? "Bouclier prêt à la fin de ce tour" : $"Bouclier prêt dans {turnsLeft} tours";
        }

        /// <summary>« Vagues à venir : 2 », « Dernière vague arrivée ».</summary>
        public static string FormatWaves(int wavesLeft)
        {
            return wavesLeft > 0 ? $"Vagues à venir : {wavesLeft}" : "Dernière vague arrivée";
        }
    }
}
