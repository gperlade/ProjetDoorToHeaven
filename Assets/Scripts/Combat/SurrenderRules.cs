using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Sommation (étape 139), logique pure testée : chances qu'un ennemi dépose les armes quand un soldat l'y invite. Il faut une raison :
    /// son chef est tombé, il est blessé, isolé ou secoué. Un Jaffa sait parler aux siens, l'Archéologue connaît leur langue.
    /// </summary>
    public static class SurrenderRules
    {
        /// <summary>Portée de la voix, en cases (diagonales comprises).</summary>
        public const int Range = 8;
        /// <summary>Un camarade à cette distance ou moins suffit pour qu'il ne se sente pas isolé.</summary>
        public const int AloneRadius = 8;

        public const int LeaderFallenChance = 30;
        public const int WoundedChance = 25;
        public const int AloneChance = 20;
        public const int ShakenChance = 10;

        /// <summary>En dessous, il ne sert à rien de demander : l'action n'est pas proposée.</summary>
        public const int MinChance = 20;
        /// <summary>Jamais gagné d'avance.</summary>
        public const int MaxChance = 90;

        /// <summary>
        /// Chances sur 100 (0 : il n'écoutera pas). isWounded : la moitié de ses points de vie ou moins. loyalty : dévotion du type d'ennemi.
        /// persuasion : talent du soldat qui parle.
        /// </summary>
        public static int GetChance(bool isLeaderFallen, bool isWounded, bool isAlone, bool isShaken, int loyalty, int persuasion)
        {
            int reasons = (isLeaderFallen ? LeaderFallenChance : 0) + (isWounded ? WoundedChance : 0) + (isAlone ? AloneChance : 0)
                + (isShaken ? ShakenChance : 0);
            if (reasons == 0)
            {
                return 0;
            }
            int chance = Mathf.Min(MaxChance, reasons + persuasion - loyalty);
            return chance < MinChance ? 0 : chance;
        }

        /// <summary>Vrai pour un ennemi que les autres suivent : officier, Goa'uld ou prêtre. Sa chute les fait douter. L'Ashrak, lui, agit seul.</summary>
        public static bool IsLeader(EnemyTypeData type)
        {
            return type != null && !type.IsCloaked && (type.AuraAimBonus > 0 || type.EnergyShield > 0 || type.Key == PriestRules.Key);
        }
    }
}
